using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Um avião da partida. Existe em todos os aparelhos, mas o voo é calculado em um só: o de quem pilota ou pilotou por último
/// (o dono deste objeto na rede). Os outros mostram uma cópia. Qualquer jogador pode sentar se o assento estiver livre:
/// o servidor confere, marca quem é o piloto e passa o cálculo para o aparelho dele.
/// </summary>
[DefaultExecutionOrder(-50)] // antes da origem flutuante, como em NetworkPlayer
public class NetworkAircraft : NetworkBehaviour
{
    const ulong Nobody = ulong.MaxValue;
    const float SendInterval = 0.1f, IdleSendInterval = 0.5f; // segundos; parado e vazio, avisa menos
    const float SeatTimeout = 3f; // segundos esperando a resposta do servidor
    const float BoardingDistance = 40f; // metros

    public static readonly List<NetworkAircraft> All = new List<NetworkAircraft>();

    readonly NetworkVariable<byte> model = new NetworkVariable<byte>();
    readonly NetworkVariable<ulong> pilot = new NetworkVariable<ulong>(Nobody);

    /// <summary>O avião deste aparelho: o de verdade ou a cópia. Nulo até chegar a primeira posição.</summary>
    public AircraftController Aircraft { get; private set; }

    public bool IsPilotedBy(ulong client) => pilot.Value == client;
    public bool HasPilot => pilot.Value != Nobody;
    public bool HasPassengers => NetworkPlayer.All.Exists(person => person.IsPassengerOf(this));
    public bool HasOtherPassengers => NetworkPlayer.All.Exists(person => !person.IsOwner && person.IsPassengerOf(this));

    AircraftReplica replica;
    AircraftController prepared; // só no servidor, até o objeto aparecer na rede
    byte preparedModel;
    float nextSend, askedAt = float.NegativeInfinity;
    bool seated, unwanted;

    static ulong Me => NetworkManager.Singleton.LocalClientId;

    public static NetworkAircraft Of(AircraftController aircraft) => aircraft ? All.Find(item => item.Aircraft == aircraft) : null;

    /// <summary>Só no servidor.</summary>
    /// <param name="existing">Um avião que já está na cena do servidor, ou nulo para o dono apresentar o dele.</param>
    public void Publish(int model, ulong owner, AircraftController existing)
    {
        (preparedModel, prepared) = ((byte)model, existing);
        NetworkObject.SpawnWithOwnership(owner);
    }

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        if (IsServer) model.Value = preparedModel;
        if (!IsOwner) return;

        AircraftSpawner spawner = AircraftSpawner.Instance;
        AircraftController own = prepared ? prepared : spawner.Mine;
        if (!own || Of(own))
        {
            unwanted = true; // o jogador já trocou de avião de novo
            return;
        }
        Attach(own);
        if (own == spawner.Mine) NetworkPlayer.Local.SetAnnounced(this);
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        AircraftSpawner spawner = AircraftSpawner.Instance;
        if (!Aircraft || !spawner) return;
        Aircraft.AskSeat = null;
        Aircraft.TakenByOther = null;
        if (!NetworkGame.Instance.IsClosing || !spawner.ShouldKeep(Aircraft, IsServer)) spawner.Remove(Aircraft);
        Aircraft = null;
    }

    void Attach(AircraftController aircraft)
    {
        Aircraft = aircraft;
        Aircraft.AskSeat = AskSeat;
        Aircraft.TakenByOther = TakenByOther;
        replica = Aircraft.GetComponent<AircraftReplica>();
        UpdateAuthority();
    }

    protected override void OnOwnershipChanged(ulong previous, ulong current)
    {
        base.OnOwnershipChanged(previous, current);
        if (Aircraft) UpdateAuthority();
    }

    void UpdateAuthority()
    {
        if (IsOwner)
        {
            if (replica) replica.enabled = false;
            return;
        }
        if (!replica) replica = Aircraft.gameObject.AddComponent<AircraftReplica>();
        replica.enabled = true;
        replica.Restart();
    }

    bool TakenByOther(Seat seat)
    {
        if (seat.IsPilot) return HasPilot && !IsPilotedBy(Me);
        int index = IndexOf(seat);
        return NetworkPlayer.All.Exists(person => !person.IsOwner && person.SitsIn(this, index));
    }

    public int IndexOf(Seat seat)
    {
        for (int i = 0; i < Aircraft.Seats.Count; i++) if (Aircraft.Seats[i] == seat) return i;
        return -1;
    }

    void AskSeat(PlayerController player, Seat seat)
    {
        if (!seat.IsPilot)
        {
            NetworkPlayer.Local.AskSeat(this, IndexOf(seat));
            return;
        }
        if (HasPilot || Time.unscaledTime < askedAt + SeatTimeout) return;
        askedAt = Time.unscaledTime;
        RequestSeatRpc();
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (unwanted)
        {
            DiscardRpc();
            unwanted = false;
        }
        if (!Aircraft) return;

        // O lugar foi dado: senta assim que o avião passar a ser calculado aqui.
        if (askedAt > 0f && IsOwner && IsPilotedBy(Me))
        {
            askedAt = float.NegativeInfinity;
            BoardIfNear(Aircraft.Seats[0]);
            if (!Aircraft.IsLocalPilot) LeaveSeatRpc();
        }

        bool nowSeated = Aircraft.IsLocalPilot;
        if (seated && !nowSeated) LeaveSeatRpc();
        if (nowSeated && !seated && !HasPilot) RequestSeatRpc(); // entrou na partida já voando
        seated = nowSeated;
    }

    /// <summary>O servidor deu o lugar. Se o jogador já se afastou, ele não senta.</summary>
    public void BoardIfNear(Seat seat)
    {
        PlayerController player = PlayerController.Local;
        if ((player.transform.position - Aircraft.transform.position).sqrMagnitude < BoardingDistance * BoardingDistance) Aircraft.Board(player, seat);
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner || !Aircraft || Time.fixedTime < nextSend) return;
        bool idle = !HasPilot && Aircraft.rb.linearVelocity.sqrMagnitude < 0.25f;
        nextSend = Time.fixedTime + (idle ? IdleSendInterval : SendInterval);
        SendStateRpc(Aircraft.GetState());
    }

    // Se um envio se perder, o próximo já traz tudo: não vale a pena repetir.
    [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
    void SendStateRpc(AircraftState state, RpcParams info = default)
    {
        if (IsOwner || info.Receive.SenderClientId != OwnerClientId) return; // de quem pilotava antes, atrasado
        if (!Aircraft) Attach(AircraftSpawner.Instance.Build(model.Value, FloatingOrigin.ToScene(state.position), state.rotation));
        replica.Receive(state);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestSeatRpc(RpcParams info = default)
    {
        ulong client = info.Receive.SenderClientId;
        if (HasPilot) return;
        pilot.Value = client;
        if (OwnerClientId != client) NetworkObject.ChangeOwnership(client);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void LeaveSeatRpc(RpcParams info = default)
    {
        if (IsPilotedBy(info.Receive.SenderClientId)) pilot.Value = Nobody;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    void DiscardRpc() => NetworkObject.Despawn();
}
