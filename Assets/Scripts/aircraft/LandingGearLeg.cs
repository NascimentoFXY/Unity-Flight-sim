using UnityEngine;

/// <summary>
/// A imagem de uma perna do trem: amortecedor, direção e giro das rodas copiam o WheelCollider deste objeto, que nunca é animado.
/// No avião de outro jogador a física das rodas fica desligada, e a altura do chão é medida com um raio.
/// Só mexe nas peças com o trem baixado e travado: no resto do tempo elas são da animação (ver LandingGearRetraction).
/// </summary>
[RequireComponent(typeof(WheelCollider))]
public class LandingGearLeg : MonoBehaviour
{
    [Tooltip("Peças que sobem e descem com a suspensão. Só as de cima: as que são filhas delas já vão junto.")]
    [SerializeField] Transform[] strut;
    [Tooltip("Peças que giram no eixo, com a origem no centro dele. A primeira marca o centro da roda.")]
    [SerializeField] Transform[] wheels;
    [Tooltip("Raio da roda do modelo, em metros. Pode ser diferente do raio do WheelCollider.")]
    [SerializeField] float wheelRadius = 0.5f;
    [Tooltip("Vira com os pedais (trem da frente).")]
    [SerializeField] bool steers;

    const float SuspensionSmoothing = 20f; // por segundo; a física anda a 50 passos por segundo e a tela não
    const float AirSpinLoss = 0.3f; // por segundo
    const float MaxStep = 10f; // metros por passo; mais que isto é o salto da origem flutuante

    struct Part
    {
        public Transform transform;
        public Vector3 position, hub, up; // no espaço do pai
        public Quaternion rotation;
    }

    /// <summary>Com falso, o amortecedor estica e as peças ficam livres para a animação.</summary>
    public bool Locked { get; set; } = true;

    WheelCollider wheel;
    LandingGearController controller;
    AircraftController aircraft;
    Transform body;
    Renderer visible;
    Part[] parts;
    Quaternion[] wheelRest;
    Vector3[] axles; // em que direção fica o eixo, no espaço de cada roda
    Vector3 lastPosition;
    float restHeight, targetHeight, height, steer, spinSpeed, spin;
    int groundMask;

    void Awake()
    {
        wheel = GetComponent<WheelCollider>();
        controller = GetComponentInParent<LandingGearController>(true);
        aircraft = GetComponentInParent<AircraftController>(true);
        body = aircraft.transform;
        visible = wheels[0].GetComponentInChildren<Renderer>(true);
        groundMask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer | 1 << PlayerController.Layer);

        Vector3 hub = wheels[0].position;
        restHeight = body.InverseTransformPoint(hub).y - wheelRadius;
        parts = System.Array.ConvertAll(strut, item => new Part
        {
            transform = item,
            position = item.localPosition,
            rotation = item.localRotation,
            hub = item.parent.InverseTransformPoint(hub),
            up = item.parent.InverseTransformVector(body.up),
        });
        wheelRest = System.Array.ConvertAll(wheels, item => item.localRotation);
        axles = System.Array.ConvertAll(wheels, item => item.InverseTransformDirection(body.right));
    }

    void FixedUpdate()
    {
        Vector3 position = transform.position, step = position - lastPosition;
        lastPosition = position;
        if (!Locked)
        {
            targetHeight = 0f;
            return;
        }

        if (!visible.isVisible && !wheel.enabled) return; // longe da câmera, nem mede o chão

        float speed = step.sqrMagnitude < MaxStep * MaxStep ? Vector3.Dot(step, body.forward) / Time.fixedDeltaTime : spinSpeed * wheelRadius;
        bool grounded;
        Vector3 center = transform.TransformPoint(wheel.center);
        if (wheel.enabled)
        {
            grounded = wheel.isGrounded;
            wheel.GetWorldPose(out center, out _);
        }
        else
        {
            float distance = wheel.suspensionDistance + wheel.radius;
            grounded = Physics.Raycast(center, -body.up, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore);
            if (grounded) distance = hit.distance;
            center -= body.up * (distance - wheel.radius);
        }

        targetHeight = body.InverseTransformPoint(center).y - wheel.radius - restHeight;
        steer = steers ? controller.SteerAngle(aircraft.Controls.yawInput, speed) : 0f;
        // Pela velocidade do avião, e não pela rotação do WheelCollider, que patina e no avião dos outros não existe.
        spinSpeed = grounded ? speed / wheelRadius : Mathf.MoveTowards(spinSpeed, 0f, Mathf.Abs(spinSpeed) * AirSpinLoss * Time.fixedDeltaTime);
    }

    void LateUpdate()
    {
        bool resting = !Locked && Mathf.Abs(height) < 0.001f;
        if (resting || !visible.isVisible) return;

        height = Mathf.Lerp(height, targetHeight, 1f - Mathf.Exp(-SuspensionSmoothing * Time.deltaTime));
        if (!Locked)
        {
            steer = Mathf.MoveTowards(steer, 0f, 90f * Time.deltaTime);
            if (Mathf.Abs(height) < 0.001f) height = 0f;
        }
        spin = Mathf.Repeat(spin + spinSpeed * Mathf.Rad2Deg * Time.deltaTime, 360f);

        for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = wheelRest[i];
        foreach (Part part in parts)
        {
            Quaternion turn = Quaternion.AngleAxis(steer, part.up);
            part.transform.localPosition = part.hub + turn * (part.position - part.hub) + part.up * height;
            part.transform.localRotation = turn * part.rotation;
        }
        for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation *= Quaternion.AngleAxis(spin, axles[i]);
    }
}
