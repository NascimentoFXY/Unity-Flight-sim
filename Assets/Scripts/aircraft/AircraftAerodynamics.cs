using UnityEngine;

public class AircraftAerodynamics : MonoBehaviour
{
  AircraftData AircraftData;
  [Header("Airfoil")]
  [SerializeField] private float WingArea = 5f;
  [SerializeField] private float RudderArea = 5f;

  [Header("Aerodynamics")]
  [SerializeField] private float DragCoeff = 0.01f;
  [SerializeField] private float airDensity = 1.225f;
  private Vector3 AirVelocity;
  [SerializeField] private float SideArea = 100;
  [SerializeField] private float FrontalArea = 10;
  [SerializeField] private float UpDownArea = 150;

  [SerializeField] private AnimationCurve liftCurve;
  [SerializeField] private AnimationCurve liftCurveYaw;
  [SerializeField] private AnimationCurve pitchTrajectory;

  [SerializeField] private Wind wind;

  private Rigidbody rb;

  public float AoA { get; private set; }
  public float AoS { get; private set; }
  void Awake()
  {

    rb = GetComponent<Rigidbody>();
    AircraftData = GetComponent<AircraftData>();
  }

  public void CalculateAerodynamics(float altitude, float pitchInput,
        float yawInput,
        float rollInput,
        float engineThrust,
        Transform centerOfMass,
        Transform centerOfLift)
  {
    CalculateAtmosphere(altitude);
    CalculateDrag();
    ApplyAerodynamics(pitchInput, yawInput, rollInput, engineThrust, centerOfMass, centerOfLift);
    AircraftData.SetAngleOfAttack(AoA);
  }
  public void CalculateAtmosphere(float altitude)
  {

    airDensity = 1.225f * Mathf.Exp(-altitude / 8500f);

  }
  public void CalculateDrag()
  {
    Vector3 localVelocity = transform.InverseTransformDirection(AirVelocity);

    float rho = airDensity;

    float dragX = 0.5f * rho * localVelocity.x * localVelocity.x * DragCoeff * SideArea;
    float dragY = 0.5f * rho * localVelocity.y * localVelocity.y * DragCoeff * UpDownArea;
    float dragZ = 0.5f * rho * localVelocity.z * localVelocity.z * DragCoeff * FrontalArea;

    Vector3 localDrag = new Vector3(
        -Mathf.Sign(localVelocity.x) * dragX,
        -Mathf.Sign(localVelocity.y) * dragY,
        -Mathf.Sign(localVelocity.z) * dragZ
    );

    Vector3 worldDrag = transform.TransformDirection(localDrag);

    rb.AddForce(worldDrag);
  }

  public void ApplyAerodynamics(float pitchInput,
                                float yawInput,
                                float rollInput,
                                float engineThrust,
                                Transform centerOfMass,
                                Transform centerOfLift)
  {
    float velocity = rb.linearVelocity.magnitude;
    Vector3 relativeVel = rb.linearVelocity - wind.WindVector;
    AirVelocity = relativeVel;
    float sqrVelocity = (relativeVel.magnitude * relativeVel.magnitude);

    Vector3 localVelocity = transform.InverseTransformDirection(relativeVel);
    localVelocity.x = 0;

    Vector3 projectedVelocity = transform.TransformDirection(localVelocity);

    AoA = Vector3.SignedAngle(transform.forward, projectedVelocity, transform.right);
    AoS = Vector3.SignedAngle(transform.right, relativeVel.normalized, transform.up) + 90f;

    float liftForce = liftCurve.Evaluate(AoA) * sqrVelocity * WingArea * 0.5f * airDensity;

    float maxAngSpeed = 90f * Mathf.Deg2Rad;
    Vector3 targetAngularSpeed = new Vector3(pitchInput, yawInput, rollInput) * maxAngSpeed;

    Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);
    Vector3 speedDiff = targetAngularSpeed - localAngularVelocity;

    Vector3 torque = speedDiff * sqrVelocity * airDensity;

    rb.AddRelativeTorque(torque);

    rb.AddTorque(transform.up * liftCurveYaw.Evaluate(AoS) * sqrVelocity * airDensity * RudderArea * 0.5f);
    rb.AddTorque(transform.right * pitchTrajectory.Evaluate(AoA) * sqrVelocity * airDensity * WingArea * 0.5f);

    rb.AddForceAtPosition(transform.forward * engineThrust * airDensity, centerOfMass.position);
    rb.AddForceAtPosition(transform.up * liftForce, centerOfLift.position);
  }
}

