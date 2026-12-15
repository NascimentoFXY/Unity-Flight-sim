using UnityEngine;

public class PlayerController : MonoBehaviour
{
    /// <summary>O jogador deste aparelho. Só ele lê os comandos, tem câmera e aparece na interface.</summary>
    public static PlayerController Local { get; private set; }

    [Tooltip("Desligue para representar um jogador que está em outro aparelho.")]
    [SerializeField] private bool isLocal = true;
    public bool IsLocal => isLocal;

    public CameraManager cameraManeger;
    public GameObject root;
    public Camera PlayerCamera;
    public PlayerMovement PlayerMovement;
    public IVehicle currentVehicle;
    public LayerMask layerMask;
    private Rigidbody PlayerRB;

    public bool isOnVehicle => currentVehicle != null;
    /// <summary>Onde ele está sentado, ou nulo.</summary>
    public Seat Seat { get; private set; }
    /// <summary>O avião que ele pilota. Nulo a pé ou em um assento de passageiro ou de copiloto.</summary>
    public AircraftController Piloted => Seat && Seat.IsPilot ? currentVehicle as AircraftController : null;
    private CapsuleCollider CapsuleCollider;

    public enum CameraMode
    {
        firstPerson,
        cockpit
    }

    public CameraMode CurrentCameraMode;
    bool isInteracting = false;
    public static int Layer => LayerMask.NameToLayer("player");
    const float MaxDepth = 20f; // metros abaixo do mar

    void Awake()
    {
        // Fora da camada dos veículos: senão o raio do "usar" e o do chão acertariam o próprio personagem.
        gameObject.layer = Layer;
        PlayerRB = GetComponent<Rigidbody>();
        CapsuleCollider = GetComponent<CapsuleCollider>();
        PlayerMovement = GetComponent<PlayerMovement>();
        if (isLocal && !Local) // só existe um por aparelho; os outros são de outras pessoas
        {
            Local = this;
            TargetManager.Instance.SetTarget(transform);
        }
        else BecomeRemote();
    }

    /// <summary>Vira a representação de alguém que está em outro aparelho: sem comandos, sem câmera e sem física própria.</summary>
    public void BecomeRemote()
    {
        isLocal = false;
        if (Local == this) Local = null;
        foreach (Camera cam in GetComponentsInChildren<Camera>(true)) cam.gameObject.SetActive(false);
        PlayerRB.isKinematic = true;
        PlayerMovement.enabled = false;
        enabled = false;
    }

    // Update is called once per frame
    void Update()
    {

        InputData input = new InputData
        {
            Pitch = GameInput.Vertical,
            Roll = -GameInput.Horizontal,
            Yaw = GameInput.Yaw,
            Throttle = GameInput.ThrottleUp ? 1f
                     : GameInput.Brake ? -1f : 0,
            Brake = GameInput.Brake ? 1f : 0f

        };

        if (Seat && Seat.IsPilot)
        {
            currentVehicle.ReciveInput(input);
        }
        if (GameInput.InteractPressed)
        {
           
            isInteracting = true;
        }

    }

    void FixedUpdate()
    {

        if (isInteracting)
        {
            isInteracting = false;
            if (isOnVehicle) currentVehicle.Leave(this);
            else HandlerInteractableRaycast();
        }
        if (!isOnVehicle)
        {
            InputData input = new InputData
            {
                Pitch = GameInput.Vertical,
                Roll = GameInput.Horizontal,
                Yaw = GameInput.Yaw,
                Sprint = GameInput.Sprint ? 1 : 0
            };
            PlayerMovement.HandlerMovement(input);
            if (transform.position.y < SceneLinks.SeaHeight - MaxDepth && AircraftSpawner.Instance) AircraftSpawner.Instance.Restart();
        }
        // Quaternion inheritedRotation = isOnVehicle ? currentVehicle.Rotation : Quaternion.Euler(Vector3.zero);
        Quaternion inheritedRotation = Quaternion.Euler(Vector3.zero);
        PlayerMovement.CameraControl(inheritedRotation);

    }

    // O que está na mira. Sem nada na mira, vale o veículo em que ele está pisando: dentro do avião, dá para sentar olhando para qualquer lado.
    void HandlerInteractableRaycast()
    {
        RaycastHit hit;
        if (Physics.Raycast(PlayerCamera.transform.position, PlayerCamera.transform.forward, out hit, 15f, layerMask))
        {
            IInteractable Interactable = hit.transform.GetComponentInParent<IInteractable>();
            if (Interactable != null)
            {
                Interactable.OnInteract(this);
                return;
            }
        }
        Rigidbody floor = PlayerMovement.StandingOn;
        if (floor && floor.TryGetComponent(out IInteractable vehicle)) vehicle.OnInteract(this);
    }

    static readonly Vector3 SeatOffset = new Vector3(0, 1f, 0);

    // Preso ao assento: a física suaviza o movimento do avião e o do personagem em separado, e ele iria se descolando.
    void LateUpdate()
    {
        if (isOnVehicle) transform.localPosition = SeatOffset;
    }

    public void EnterVehicle(Seat seat, IVehicle vehicle)
    {
        Seat = seat;
        if (isLocal) TargetManager.Instance.SetTarget(vehicle.Transform);
        PlayerRB.isKinematic = true;
        PlayerRB.interpolation = RigidbodyInterpolation.None;
        currentVehicle = vehicle;
        CapsuleCollider.enabled = false;

        transform.SetParent(seat.transform);

        transform.localPosition = SeatOffset;
        if (isLocal) ResetCamera();

    }

    /// <summary>Volta para a câmera de onde ele está: a do assento ou a de quem anda.</summary>
    public void ResetCamera()
    {
        CameraSet cameras = isOnVehicle ? currentVehicle.Transform.GetComponent<CameraSet>() : null;
        cameraManeger.UpdateCameraSet(cameras ? Seat.GetCameras(cameras.CameraPoints) : null);
    }

    /// <summary>Levanta do assento. Quem sabe onde ficar de pé é o veículo: para sair, use IVehicle.Leave.</summary>
    /// <param name="feet">Onde ficam os pés.</param>
    public void ExitVehicle(Vector3 feet, Vector3 InheritedVelocity)
    {
        if (isLocal) TargetManager.Instance.SetTarget(transform);
        PlayerRB.isKinematic = !isLocal;
        PlayerRB.interpolation = RigidbodyInterpolation.Interpolate;
        CapsuleCollider.enabled = true;
        currentVehicle = null;
        Seat = null;
        transform.SetParent(root.transform);
        if (!isLocal) return;
        PlayerMovement.Place(feet, InheritedVelocity);
        ResetCamera();
    }
}
