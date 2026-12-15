using System;
using System.Collections.Generic;
using UnityEngine;

public class AircraftController : MonoBehaviour, IVehicle, IInteractable
{
    [Header("Weight")]
    public float emptyWeight = 12000f;
    public float FuelWeight = 70000f;

    public float StartVelocity = 0f;
    public Transform Transform => transform;
    public Quaternion Rotation => transform.rotation;

    public Rigidbody rb;
    public float Velocity;
    public PlayerController player;

    /// <summary>Quem está no comando agora. Nulo se ninguém está sentado no assento do piloto.</summary>
    public PlayerController Pilot => player && player.Piloted == this ? player : null;
    /// <summary>Pilotado pelo jogador deste aparelho.</summary>
    public bool IsLocalPilot => Pilot && Pilot.IsLocal;
    /// <summary>Pilotado em outro aparelho: aqui ele só é mostrado, sem calcular o voo (ver AircraftReplica).</summary>
    public bool IsRemote { get; private set; }
    /// <summary>Qual avião da lista (AircraftCatalog) este é. 0 = o primeiro.</summary>
    public int Model;
    /// <summary>No multiplayer, quem decide se dá para sentar é o servidor: o NetworkAircraft pergunta a ele, e a resposta chama Board.</summary>
    [NonSerialized] public Action<PlayerController, Seat> AskSeat;
    /// <summary>No multiplayer: se alguém de outro aparelho está neste assento.</summary>
    [NonSerialized] public Predicate<Seat> TakenByOther;
    /// <summary>Todos os assentos, na mesma ordem em todos os aparelhos: piloto, copiloto e passageiros.</summary>
    public IReadOnlyList<Seat> Seats => seats;
    readonly List<Seat> seats = new List<Seat>();
    public bool CarriesOthers => TakenByOther != null && seats.Exists(TakenByOther);
    public AircraftInput Controls => AircraftInput;
    public List<AircraftEngine> Engines => ThrottleSystem.Engines;

    public Transform PilotSeat;
    public Transform ExitPoint;

    /// <summary>Nulo se este avião não tem piloto automático.</summary>
    public Autopilot Autopilot { get; private set; }

    [Header("Unitys")]
    [SerializeField] private Transform CenterOfMass;

    [Header("System")]
    private AircraftEngineController ThrottleSystem;
    private AircraftInput AircraftInput;
    private AircraftAerodynamics Aerodynamics;
    private AircraftFlightPath FlightPath;
    private AircraftData AircraftData;

    private LandingGearController LandingGearController;
    private LandingGearRetraction LandingGearRetraction;



    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        AircraftInput = GetComponent<AircraftInput>();
        Aerodynamics = GetComponent<AircraftAerodynamics>();
        FlightPath = GetComponent<AircraftFlightPath>();
        AircraftData = GetComponent<AircraftData>();
        ThrottleSystem = GetComponentInChildren<AircraftEngineController>();
        LandingGearController = GetComponentInChildren<LandingGearController>();
        LandingGearRetraction = GetComponentInChildren<LandingGearRetraction>();

        if (CenterOfMass != null)
            rb.centerOfMass = CenterOfMass.localPosition;
        Autopilot = GetComponent<Autopilot>();
        FindSeats();
    }

    void FindSeats()
    {
        Seat pilot = Seat.Make(PilotSeat.gameObject, Seat.Role.Pilot);
        seats.AddRange(GetComponentsInChildren<Seat>(true));
        if (!seats.Exists(seat => seat.Kind == Seat.Role.Copilot)) seats.Add(CreateCopilotSeat());

        // Um só de piloto. A ordem dos passageiros é a da Hierarchy.
        Seat copilot = seats.Find(seat => seat.Kind == Seat.Role.Copilot);
        seats.RemoveAll(seat => seat.IsPilot || seat == copilot);
        seats.InsertRange(0, new[] { pilot, copilot });
    }

    // Enquanto o modelo não tem o banco do copiloto: um objeto vazio, espelhado do assento do piloto.
    // Com um Seat "Copilot" feito à mão no avião, este não é criado.
    Seat CreateCopilotSeat()
    {
        var item = new GameObject("CopilotSeat");
        item.layer = gameObject.layer;
        item.transform.SetParent(PilotSeat.parent, false);
        Vector3 place = transform.InverseTransformPoint(PilotSeat.position);
        item.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(-place.x, place.y, place.z)), PilotSeat.rotation);
        return Seat.Make(item, Seat.Role.Copilot);
    }

    void Start()
    {
        if (!rb.isKinematic && StartVelocity != 0f) rb.linearVelocity = StartVelocity * transform.forward;
    }
    void Update()
    {
        if (IsLocalPilot && Input.GetKey(KeyCode.Z)) transform.position += Vector3.up * AircraftData.Altitude * 1.5f * Time.fixedDeltaTime;
    }
    void FixedUpdate()
    {


        rb.mass = emptyWeight + FuelWeight;
        if (IsRemote) return;
        if (IsLocalPilot) FlightPath.ShowFlightPath(rb);
        Aerodynamics.CalculateAerodynamics(
            AircraftData.Altitude,
            AircraftInput.pitchInput,
            AircraftInput.yawInput,
            AircraftInput.rollInput
         );    }
    public void OnInteract(PlayerController player)
    {
        Seat seat = ChooseSeat(player.PlayerCamera.transform);
        if (!seat) return;
        if (AskSeat != null) AskSeat(player, seat);
        else Board(player, seat);
    }

    const float SeatReach = 3f, SeatAngle = 30f; // metros e graus

    // O assento livre para onde ele olha. Sem nenhum por perto, o primeiro livre: piloto, copiloto, passageiros.
    Seat ChooseSeat(Transform view)
    {
        Seat best = null;
        float bestAngle = SeatAngle;
        foreach (Seat seat in seats)
        {
            Vector3 toSeat = seat.AimPoint - view.position;
            float angle = Vector3.Angle(view.forward, toSeat);
            if (toSeat.magnitude > SeatReach || angle >= bestAngle || !IsFree(seat)) continue;
            (best, bestAngle) = (seat, angle);
        }
        return best ? best : seats.Find(IsFree);
    }

    bool IsFree(Seat seat) => !(PlayerController.Local && PlayerController.Local.Seat == seat) && !(TakenByOther != null && TakenByOther(seat));

    /// <summary>Senta, se o lugar estiver livre. Qualquer jogador pode usar qualquer assento de qualquer avião.</summary>
    public void Board(PlayerController player, Seat seat)
    {
        if (player.isOnVehicle || !IsFree(seat)) return;
        if (seat.IsPilot && IsRemote) return; // o voo ainda é calculado em outro aparelho
        player.EnterVehicle(seat, this);
        if (seat.IsPilot) this.player = player;
    }

    public void Leave(PlayerController player)
    {
        if (ReferenceEquals(player.currentVehicle, this)) StandInside(player);
    }

    /// <summary>Põe o personagem de pé no piso: ao lado do assento em que estava ou, se não era deste avião, perto do ExitPoint.</summary>
    public void StandInside(PlayerController player)
    {
        Physics.SyncTransforms();
        Vector3 exit = GetExit(player.Seat), feet = exit;
        // Esse ponto pode estar um pouco dentro ou acima do piso. Preso no piso, o personagem seria empurrado para fora do avião.
        foreach (RaycastHit hit in Physics.RaycastAll(feet + Vector3.up, Vector3.down, 3f, ~(1 << PlayerController.Layer), QueryTriggerInteraction.Ignore))
            if (hit.rigidbody == rb && (feet == exit || hit.point.y > feet.y)) feet = hit.point;

        if (Pilot == player) this.player = null;
        player.ExitVehicle(feet + Vector3.up * 0.02f, rb.GetPointVelocity(feet));
        player.PlayerMovement.Face(transform.eulerAngles.y);
    }

    Vector3 GetExit(Seat seat)
    {
        if (!seat || !seats.Contains(seat)) return ExitPoint.position;
        if (seat.Exit) return seat.Exit.position;
        if (seat.Kind != Seat.Role.Passenger) return ExitPoint.position;
        Vector3 place = transform.InverseTransformPoint(seat.transform.position);
        return transform.TransformPoint(new Vector3(0f, place.y, place.z)); // o corredor fica no meio da cabine
    }

    public void ConsumeFuel(float amount)
    {
        FuelWeight = Mathf.Max(FuelWeight - amount, 0f);
    }
    /// <summary>Recolhe ou baixa o trem. No chão ele não recolhe, e sem a animação não faz nada.</summary>
    public void ToggleGear()
    {
        if (!LandingGearRetraction || !LandingGearRetraction.CanRetract) return;
        if (AircraftInput.GearDown && LandingGearRetraction.OnGround) return;
        AircraftInput.SetGear(!AircraftInput.GearDown);
    }
    public void ReciveInput(InputData input)
    {
        if (Autopilot) input = Autopilot.Fly(input);

        AircraftInput.UpdateInput(input);
    }
    public void SetRemote(bool remote)
    {
        IsRemote = remote;
        rb.isKinematic = remote;
        // O voo é calculado no outro aparelho: aqui as rodas só gastariam processamento.
        if (LandingGearController) LandingGearController.enabled = !remote;
        foreach (WheelCollider wheel in GetComponentsInChildren<WheelCollider>()) wheel.enabled = !remote;
    }

    /// <summary>Põe o avião parado em um lugar da cena.</summary>
    public void Place(Vector3 position, Quaternion rotation)
    {
        rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(position, rotation);
        rb.position = position;
        rb.rotation = rotation;
        Physics.SyncTransforms();
        AircraftInput.SetThrottle(0f);
    }

    /// <summary>Altura do avião em relação ao chão quando ele está sobre as rodas, com a suspensão um pouco apertada.</summary>
    public float GroundClearance
    {
        get
        {
            float lowest = 0f;
            foreach (WheelCollider wheel in GetComponentsInChildren<WheelCollider>(true))
                lowest = Mathf.Min(lowest, transform.InverseTransformPoint(wheel.transform.TransformPoint(wheel.center)).y - wheel.radius - wheel.suspensionDistance * 0.5f);
            return -lowest;
        }
    }

    /// <summary>Tudo o que os outros aparelhos precisam saber deste avião.</summary>
    public AircraftState GetState()
    {
        int engines = 0;
        for (int i = 0; i < Engines.Count; i++) if (Engines[i].IsOn) engines |= 1 << i;
        return new AircraftState
        {
            time = Time.timeAsDouble,
            position = FloatingOrigin.ToWorld(rb.position),
            rotation = rb.rotation,
            velocity = rb.linearVelocity,
            pitch = AircraftInput.pitchInput,
            roll = AircraftInput.rollInput,
            yaw = AircraftInput.yawInput,
            brake = AircraftInput.brakeInput,
            throttle = AircraftInput.Throttle,
            trim = AircraftInput.Trim,
            flaps = (byte)AircraftInput.Flaps,
            engines = (byte)engines,
            gearDown = AircraftInput.GearDown,
            fuel = FuelWeight,
        };
    }

    /// <summary>Põe comandos e motores como estão no aparelho de quem pilota. A posição é com o AircraftReplica.</summary>
    /// <param name="first">Primeira vez: os motores já aparecem girando.</param>
    public void ApplyControls(in AircraftState state, bool first)
    {
        AircraftInput.Apply(state);
        FuelWeight = state.fuel;
        for (int i = 0; i < Engines.Count; i++) Engines[i].SetOn((state.engines & 1 << i) != 0, first);
    }

    public Rigidbody GetRigidbody()
    {
        return rb;
    }
    public AircraftData GetAircraftData()
    {
        return AircraftData;
    }



    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.forward);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.right);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up);
    }



}
