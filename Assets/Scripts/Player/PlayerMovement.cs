using System;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float playerHeight = 1.7f;
    public float SphereCastRadius = 0.5f;
    public float RayDistance = 2.1f;
    public Transform CamRoot;
    public LayerMask playerLayer;
    public LayerMask parentLayer;

    [Header("References")]
    public Rigidbody rb;
    PlayerController controller;
    CapsuleCollider CapsuleCollider;

    [SerializeField] Transform CameraX;
    Quaternion previousCameraX;

    [SerializeField] Transform CameraZ;
    Quaternion previousCameraZ;

    public float camSensitivity = 1f;
    public float camSmoothFactor = 10f;
    public float inGroundAceleration = 80f;
    public float inGroundMaxSpeed = 10f;
    public float sprintMultiplier = 10f;
    public float inAirAceleration = 10f;
    public float inAirMaxSpeed = 2f;
    public float jumpForce = 400f;

    bool isGrounded;
    bool canJump;
    bool hitControllEnabled;
    Rigidbody CurrentVehicle;
    /// <summary>O veículo em que o personagem está pisando, ou nulo.</summary>
    public Rigidbody StandingOn => CurrentVehicle;
    float lastSpeed;

    const float ProbeRadius = 0.2f, GroundReach = 0.35f, VehicleReach = 2f; // metros
    const float MaxSlope = 50f; // graus
    const float MaxImpact = 10f; // m/s que uma batida pode somar
    const float MaxPushOut = 3f; // m/s para sair de dentro de outro objeto

    float pitch;
    float yaw;

    Quaternion targetRotation;
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        CapsuleCollider = GetComponent<CapsuleCollider>();
        rb.maxDepenetrationVelocity = MaxPushOut;
    }

    void Start()
    {
        controller = GetComponent<PlayerController>();
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;
        CamRoot.transform.localPosition = new Vector3(0, 1, 0);
        CamRoot.transform.localRotation = Quaternion.Euler(Vector3.zero);
        // Cursor.lockState = CursorLockMode.Locked;

    }
    void Update()
    {
        hitControllEnabled = !controller.isOnVehicle;

        if (GameInput.JumpPressed && isGrounded && canJump)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
            isGrounded = false;
        }

        Vector2 look = GameInput.Look;
        pitch -= look.y * camSensitivity;
        pitch = Mathf.Clamp(pitch, -89f, 89f);
        yaw += look.x * camSensitivity;


    }

    void FixedUpdate()
    {
        HitboxControll();
    }

    public void HandlerMovement(InputData input)
    {
        LimitImpact();
        FindGround(out Vector3 groundNormal);

        Vector3 groundVelocity = CurrentVehicle ? CurrentVehicle.GetPointVelocity(Feet) : Vector3.zero;
        Vector3 velocity = rb.linearVelocity - groundVelocity;
        Vector3 direction = (transform.forward * input.Pitch + transform.right * input.Roll).normalized;

        if (isGrounded)
        {
            float speed = inGroundMaxSpeed * (1f + sprintMultiplier * input.Sprint);
            Vector3 wanted = Vector3.ProjectOnPlane(direction, groundNormal).normalized * speed;
            // Só ao longo do chão: o que está para cima ou para baixo é do pulo e da gravidade.
            rb.AddForce(Vector3.ProjectOnPlane(wanted - velocity, groundNormal), ForceMode.VelocityChange);
        }
        else if (Vector3.Dot(velocity, direction) < inAirMaxSpeed)
            rb.AddForce(direction * (inAirAceleration * Time.fixedDeltaTime), ForceMode.VelocityChange);
    }

    /// <summary>Põe o personagem de pé em um lugar, já com a velocidade de onde ele vai pisar.</summary>
    public void Place(Vector3 feet, Vector3 velocity)
    {
        transform.position = feet - FeetOffset;
        rb.position = transform.position;
        rb.linearVelocity = velocity;
        rb.angularVelocity = Vector3.zero;
        lastSpeed = velocity.magnitude;
    }

    public void Face(float yaw)
    {
        this.yaw = yaw;
        pitch = 0f;
    }

    Vector3 FeetOffset => Vector3.up * (CapsuleCollider.center.y - CapsuleCollider.height * 0.5f);
    Vector3 Feet => transform.position + FeetOffset;

    // Uma batida (do avião, por exemplo) empurra, mas não pode lançar o personagem longe.
    void LimitImpact()
    {
        float limit = lastSpeed + MaxImpact;
        if (rb.linearVelocity.sqrMagnitude > limit * limit) rb.linearVelocity = rb.linearVelocity.normalized * limit;
        lastSpeed = rb.linearVelocity.magnitude;
    }

    // O veículo continua valendo a até 2 m dos pés: quem pula dentro do avião anda junto com ele.
    void FindGround(out Vector3 normal)
    {
        Vector3 start = transform.position;
        float toFeet = start.y - Feet.y - ProbeRadius;
        bool found = Physics.SphereCast(start, ProbeRadius, Vector3.down, out RaycastHit hit, toFeet + VehicleReach, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);

        normal = found ? hit.normal : Vector3.up;
        // Em rampa íngreme demais ele escorrega, em vez de "andar" para cima.
        isGrounded = found && hit.distance < toFeet + GroundReach && Vector3.Angle(normal, Vector3.up) < MaxSlope;
        CurrentVehicle = found && hit.rigidbody && (parentLayer & 1 << hit.rigidbody.gameObject.layer) != 0 ? hit.rigidbody : null;
    }

    public void CameraControl(Quaternion InheritRotation)
    {   
        Quaternion HorizontalRotation = Quaternion.Euler(0, yaw, 0);
        if (controller.isOnVehicle)
            targetRotation = InheritRotation;
        else
            targetRotation = InheritRotation * HorizontalRotation;

    }

    void LateUpdate()
    {

        float roll = controller.currentVehicle != null ? controller.currentVehicle.Transform.eulerAngles.z : 0f;
        if (roll > 180f) roll -= 360f;
        float deadZone = 5;
        float maxAngle = 60;
        float absRoll = MathF.Abs(roll);
        float t = Mathf.InverseLerp(deadZone, maxAngle, absRoll);

        float cameraRoll = Mathf.SmoothStep(roll, 0, t);


        if (controller.isOnVehicle)
        {

            CameraX.localRotation = Quaternion.Euler(pitch, yaw, 0);
            transform.rotation = targetRotation;
        }
        else
        {
            CameraX.localRotation = Quaternion.Euler(pitch, 0, 0);
            rb.MoveRotation(targetRotation);
        }

        CameraX.localRotation = Quaternion.Slerp(previousCameraX, CameraX.localRotation, Time.deltaTime * camSmoothFactor);
        previousCameraX = CameraX.localRotation;

        CameraZ.localRotation = Quaternion.Euler(0, 0, -cameraRoll);

        CameraZ.localRotation = Quaternion.Slerp(previousCameraZ, CameraZ.localRotation, Time.deltaTime * camSmoothFactor);
        previousCameraZ = CameraZ.localRotation;
    }


    void HitboxControll()
    {
        if (!hitControllEnabled)
        {
            CamRoot.localPosition = Vector3.zero + Vector3.up * (playerHeight - 1f);
            return;
        }
        RaycastHit headHit;
        bool headRay = Physics.Raycast(transform.position, transform.up, out headHit, RayDistance);
        Debug.DrawRay(transform.position - transform.up, Vector3.up * RayDistance, headRay ? Color.red : Color.blue);

        CapsuleCollider prevCollider = CapsuleCollider;
        if (headRay)
        {
            canJump = false;
            CamRoot.localPosition = transform.up * (headHit.distance / 2f * (playerHeight - 1f));
            // CapsuleCollider.height = Mathf.MoveTowards(CapsuleCollider.height, Mathf.Max(0.1f, headHit.distance * 2f - 0.1f), 0.1f);
            // CapsuleCollider.height = Mathf.Max(0.1f, headHit.distance * 2f - 0.1f);
        }
        else
        {
            canJump = true;
            CamRoot.localPosition = Vector3.zero + Vector3.up * (playerHeight - 1f);
            // CapsuleCollider.height = 2f;

        }
        // CapsuleCollider.height = Mathf.MoveTowards(prevCollider.height, 2f, 0.05f);
    }
}