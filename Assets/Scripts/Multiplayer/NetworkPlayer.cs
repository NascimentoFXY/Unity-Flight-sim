using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Uma pessoa da partida: nome e personagem. No aparelho dela, envia onde o personagem está; nos outros, mostra.
/// Os aviões são à parte (NetworkAircraft), porque não pertencem a ninguém.
/// </summary>
[DefaultExecutionOrder(-50)] // antes da origem flutuante: no meio do salto, o avião já andou e quem está dentro ainda não
public class NetworkPlayer : NetworkBehaviour
{
    const float SendInterval = 0.1f; // segundos
    const float MaxParkSpeed = 5f; // m/s
    const byte NoNumber = byte.MaxValue;

    public static readonly List<NetworkPlayer> All = new List<NetworkPlayer>();

    /// <summary>O jogador deste aparelho, enquanto está em uma partida.</summary>
    public static NetworkPlayer Local { get; private set; }

    readonly NetworkVariable<byte> number = new NetworkVariable<byte>(NoNumber);
    readonly NetworkVariable<FixedString64Bytes> displayName =
        new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>Ordem de chegada. O 0 é quem criou a partida.</summary>
    public int Number => number.Value == NoNumber ? 0 : number.Value;

    // O assento de passageiro que o servidor deu a ele. Some sozinho se ele cair da partida.
    readonly NetworkVariable<SeatTicket> seat = new NetworkVariable<SeatTicket>(SeatTicket.None);
    SeatTicket asked = SeatTicket.None, reported = SeatTicket.None;
    float askedAt;
    const float SeatTimeout = 3f; // segundos esperando a resposta do servidor

    public bool SitsIn(NetworkAircraft aircraft, int index) => IsPassengerOf(aircraft) && seat.Value.seat == index;
    public bool IsPassengerOf(NetworkAircraft aircraft) => !seat.Value.IsNone && seat.Value.aircraft == aircraft.NetworkObjectId;

    WalkerReplica walkerReplica;
    float nextSend;
    bool arrived;
    ulong announced = NoAircraft; // o avião que este jogador trouxe, na rede

    const ulong NoAircraft = ulong.MaxValue;

    public override void OnNetworkSpawn()
    {
        if (IsServer) number.Value = FreeNumber();
        All.Add(this);
        if (!IsOwner) return;
        Local = this;
        displayName.Value = PlayerName.Value;
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        if (Local == this) Local = null;
        if (walkerReplica) Destroy(walkerReplica.gameObject);
    }

    static byte FreeNumber()
    {
        byte free = 0;
        while (All.Exists(player => player.number.Value == free)) free++;
        return free;
    }

    public void Rename(string value)
    {
        if (IsOwner) displayName.Value = value;
    }

    /// <summary>Pede um assento de passageiro ou de copiloto. O jogador senta quando o servidor responder.</summary>
    public void AskSeat(NetworkAircraft aircraft, int index)
    {
        asked = new SeatTicket { aircraft = aircraft.NetworkObjectId, seat = index };
        askedAt = Time.unscaledTime;
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || !arrived) return;

        if (!asked.IsNone && seat.Value.Equals(asked) && reported.Equals(asked))
        {
            NetworkAircraft aircraft = NetworkAircraft.All.Find(item => item.NetworkObjectId == asked.aircraft);
            if (aircraft && aircraft.Aircraft) aircraft.BoardIfNear(aircraft.Aircraft.Seats[asked.seat]);
            asked = SeatTicket.None;
        }
        else if (Time.unscaledTime > askedAt + SeatTimeout) asked = SeatTicket.None;

        // O servidor sabe do lugar pedido ou, sem pedido, de onde o jogador está: levantar, por exemplo, libera o assento.
        SeatTicket current = asked.IsNone ? GetSeat() : asked;
        if (current.Equals(reported)) return;
        reported = current;
        SetSeatRpc(current);
    }

    static SeatTicket GetSeat()
    {
        PlayerController player = PlayerController.Local;
        NetworkAircraft aircraft = player.Seat && !player.Seat.IsPilot ? NetworkAircraft.Of(player.currentVehicle as AircraftController) : null;
        return aircraft ? new SeatTicket { aircraft = aircraft.NetworkObjectId, seat = aircraft.IndexOf(player.Seat) } : SeatTicket.None;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    void SetSeatRpc(SeatTicket wanted)
    {
        bool taken = !wanted.IsNone && All.Exists(person => person != this && person.seat.Value.Equals(wanted));
        seat.Value = taken ? SeatTicket.None : wanted;
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner || number.Value == NoNumber) return;
        if (!arrived) Arrive();

        if (Time.fixedTime < nextSend) return;
        nextSend = Time.fixedTime + SendInterval;
        SendWalkerRpc(GetWalker());
    }

    void Arrive()
    {
        arrived = true;
        AircraftSpawner spawner = AircraftSpawner.Instance;
        AircraftController mine = spawner.Mine;

        // Aviões que já estavam na cena: os do servidor valem para todos; os dos outros aparelhos saem.
        foreach (AircraftController other in FindObjectsByType<AircraftController>(FindObjectsSortMode.None))
        {
            if (other == mine || NetworkAircraft.Of(other)) continue;
            if (IsServer) NetworkGame.Instance.PublishAircraft(other.Model, OwnerClientId, other);
            else spawner.Remove(other);
        }

        // Todos começam no mesmo lugar da cena: sem isto, os aviões ficariam um dentro do outro.
        // Quem entra (ou volta, se a conexão caiu) já voando continua o voo.
        bool parked = mine.GetAircraftData().isGrounded && mine.rb.linearVelocity.magnitude < MaxParkSpeed;
        if (Number > 0 && parked) spawner.Park();
        AnnounceAircraft();
    }

    /// <summary>Avisa a partida que este jogador está com um avião novo. O que ele tinha trazido antes sai, se ninguém estiver usando.</summary>
    public void AnnounceAircraft()
    {
        if (!arrived) return;
        NetworkAircraft old = NetworkAircraft.All.Find(item => item.NetworkObjectId == announced);
        ulong discarded = old && old.IsOwner && !old.HasOtherPassengers ? announced : NoAircraft;
        announced = NoAircraft; // antes do pedido: no servidor ele é atendido na hora, e o SetAnnounced já marca o novo
        ReplaceAircraftRpc((byte)AircraftSpawner.Instance.Model, discarded);
    }

    /// <summary>O NetworkAircraft chama quando o avião deste jogador passa a existir na rede.</summary>
    public void SetAnnounced(NetworkAircraft aircraft) => announced = aircraft.NetworkObjectId;

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    void ReplaceAircraftRpc(byte model, ulong oldAircraft)
    {
        NetworkAircraft old = NetworkAircraft.All.Find(item => item.NetworkObjectId == oldAircraft);
        if (old && old.OwnerClientId == OwnerClientId) old.NetworkObject.Despawn();
        NetworkGame.Instance.PublishAircraft(model, OwnerClientId, null);
    }

    static WalkerState GetWalker()
    {
        PlayerController player = PlayerController.Local;
        Transform body = player.transform;

        Rigidbody floor = player.PlayerMovement.StandingOn;
        AircraftController vehicle = player.isOnVehicle ? player.currentVehicle as AircraftController
                                   : floor ? floor.GetComponent<AircraftController>() : null;
        NetworkAircraft aircraft = NetworkAircraft.Of(vehicle);

        if (!aircraft)
            return new WalkerState { vehicle = WalkerState.NoVehicle, position = FloatingOrigin.ToWorld(body.position), yaw = body.eulerAngles.y };

        Transform cabin = vehicle.transform;
        Quaternion rotation = player.Seat ? player.Seat.transform.rotation : body.rotation; // sentado, de frente para onde o assento aponta
        return new WalkerState
        {
            vehicle = aircraft.NetworkObjectId,
            position = new Double3(cabin.InverseTransformPoint(body.position)),
            yaw = (Quaternion.Inverse(cabin.rotation) * rotation).eulerAngles.y,
        };
    }

    // Se um envio se perder, o próximo já traz tudo: não vale a pena repetir.
    [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
    void SendWalkerRpc(WalkerState walker)
    {
        if (!walkerReplica) walkerReplica = WalkerReplica.Create(PlayerController.Local, this);
        walkerReplica.Receive(walker);
    }

    /// <summary>O nome que aparece em cima do personagem.</summary>
    public string DisplayName => displayName.Value.ToString();
}
