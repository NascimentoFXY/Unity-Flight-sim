using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

public class AircraftAerodynamics : MonoBehaviour
{

  public float AoA { get; private set; }
  AircraftController AircraftController;

  private Vector3 AirVelocity;
  [SerializeField] private AirfoilController airfoilController;
  AircraftData AircraftData;
  AircraftInput aircraftInput;

  [Header("Aerodynamics")]
  [SerializeField] private float DragCoeff = 0.01f;
  [SerializeField] private float airDensity = 1.225f;
  [SerializeField] private float SideArea = 100;
  [SerializeField] private float FrontalArea = 10;
  [SerializeField] private float UpDownArea = 150;
  [Header("Inputs")]
  float altitude;
  float pitchInput;
  float yawInput;
  float rollInput;
  float flaps;

  [SerializeField] private Wind wind;

  private Rigidbody rb;

  public float AoS { get; private set; }
  void Awake()
  {

    rb = GetComponent<Rigidbody>();
    if (!wind) wind = SceneLinks.Wind;
    AircraftData = GetComponent<AircraftData>();
    AircraftController = GetComponent<AircraftController>();
    aircraftInput = GetComponent<AircraftInput>();
  }

  public void CalculateAerodynamics(float altitude, float pitchInput,
      float yawInput,
      float rollInput)
  {
    this.altitude = altitude;
    this.pitchInput = pitchInput;
    this.yawInput = yawInput;
    this.rollInput = rollInput;

    CalculateAtmosphere(altitude);
    CalculateDrag();
    ApplyAerodynamics();
    AircraftData.SetAngleOfAttack(AoA);

  }
  public void CalculateAtmosphere(float altitude)
  {

    float temperature = 288.15f - 0.0065f * altitude;
    float pressure = 101325f * Mathf.Pow(temperature / 288.15f, 5.2561f);
    airDensity = pressure / (287.05f * temperature);
    AircraftData.AirDensity = airDensity;
  }
  public void CalculateDrag()
  {

    float machVelocity = AirVelocity.magnitude / 340.29f;
    float waveDragStart = 0.7f;
    float waveDragEnd = 0.95f;
    float waveDragFactor = Mathf.InverseLerp(waveDragStart, waveDragEnd, machVelocity);
    float waveDrag = waveDragFactor * 1f;

    float totalCd = DragCoeff + waveDrag;

    waveDragFactor *= waveDragFactor;
    // Debug.Log("wAVE DRAG: " + waveDragFactor);

    Vector3 localVelocity = transform.InverseTransformDirection(AirVelocity);

    float rho = airDensity;

    float dragX = 0.5f * rho * localVelocity.x * localVelocity.x * DragCoeff * SideArea;
    float dragY = 0.5f * rho * localVelocity.y * localVelocity.y * DragCoeff * UpDownArea + waveDragFactor;
    float dragZ = 0.5f * rho * localVelocity.z * localVelocity.z * totalCd * FrontalArea + waveDragFactor;

    Vector3 localDrag = new Vector3(
        -Mathf.Sign(localVelocity.x) * dragX,
        -Mathf.Sign(localVelocity.y) * dragY,
        -Mathf.Sign(localVelocity.z) * dragZ
    );

    Vector3 worldDrag = transform.TransformDirection(localDrag);

    rb.AddForce(worldDrag);
  }
  public void ApplyAerodynamics()
  {

    airfoilController.UpdateAirfoils(rb, wind, rollInput, yawInput, pitchInput, airDensity);
    Vector3 localVelocity = transform.InverseTransformDirection(AirVelocity);
    AoA = Vector3.SignedAngle(transform.forward, rb.linearVelocity, transform.right);
    AoS = Vector3.SignedAngle(transform.right, rb.linearVelocity, transform.up) +90f;
    

    // rb.AddTorque(transform.up * AoS * (rb.linearVelocity.magnitude* rb.linearVelocity.magnitude) * 50f);
    Vector3 relativeVel = rb.linearVelocity - wind.WindVector;
    AirVelocity = relativeVel;

    float speed = AirVelocity.magnitude;

    float bank = Vector3.SignedAngle(
        Vector3.up,
        transform.up,
        transform.forward
    );

    float theoreticalRadius =
        speed * speed /
        (Physics.gravity.magnitude *
         Mathf.Abs(Mathf.Tan(bank * Mathf.Deg2Rad)));

    // Debug.Log(
    //     $"Speed: {speed:F1} m/s | " +
    //     $"Bank: {bank:F1}° | " +
    //     $"Radius: {theoreticalRadius:F0} m"
    // );
    
    Debug.DrawRay(transform.position, AirVelocity.normalized * 10f, Color.yellow);
  }

}







