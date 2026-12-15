using System.Collections.Generic;
using UnityEngine;

public class LandingGearController : MonoBehaviour
{
    public List<WheelCollider> WheelColliders;
   
    private AircraftGeneralData AircraftGeneralData;
    private AircraftEngineController engines;
    Rigidbody rb;

    // Parado e com motorTorque 0, o WheelCollider trava no lugar, por mais força que se aplique no avião.
    // Um torque qualquer solta a roda; este é pequeno demais para empurrar o avião.
    const float FreeRollTorque = 0.1f;
    const float MinThrustToRoll = 0.005f; // fração do empuxo máximo

    // Roda leve demais sob um avião pesado gira descontrolada: precisa de massa proporcional e de mais passos de cálculo.
    const float MinWheelMassRatio = 0.01f;
    const int PhysicsSubsteps = 20;

    const float MinSpeedToSteerWithBrakes = 1f; // m/s; parado, o freio diferencial só travaria a roda

    [Tooltip("Quanto o avião desacelera com o freio todo apertado, em m/s². O torque nas rodas é calculado pelo peso.")]
    [SerializeField] private float BrakeDeceleration = 4f;
    [SerializeField] private float DiferentialBrakeTorque = 5f;
    [SerializeField] private float TurningAngle = 70f;

    float brakeInput;
    void Start()
    {
        rb = GetComponentInParent<Rigidbody>();
        AircraftGeneralData = GetComponentInParent<AircraftGeneralData>();
        engines = rb.GetComponentInChildren<AircraftEngineController>();

        AircraftController controller = GetComponentInParent<AircraftController>();
        float minWheelMass = (controller.emptyWeight + controller.FuelWeight) * MinWheelMassRatio;
        foreach (WheelCollider wheel in WheelColliders)
        {
            // A roda apoiaria o peso todo do avião no personagem, que sairia voando.
            wheel.excludeLayers |= 1 << PlayerController.Layer;
            wheel.mass = Mathf.Max(wheel.mass, minWheelMass);
            wheel.ConfigureVehicleSubsteps(5f, PhysicsSubsteps, PhysicsSubsteps);
        }
    }

    // Update is called once per frame
    void Update()
    {
        brakeInput = AircraftGeneralData.Input.brakeInput;
        WheelCollider frontWheel = WheelColliders[0];
        frontWheel.steerAngle = SteerAngle(AircraftGeneralData.Input.yawInput, rb.linearVelocity.magnitude);

        AplyBrake();
        AircraftGeneralData.aircraftData.setIsGrounded(WheelColliders[1].isGrounded);

        float freeRoll = FreeRollTorque * ThrustDirection();
        foreach (WheelCollider wheel in WheelColliders)
            wheel.motorTorque = freeRoll;
    }

    /// <summary>Quanto a roda da frente vira com os pedais: menos quanto mais rápido. Em graus.</summary>
    public float SteerAngle(float yaw, float speed)
    {
        float angle = Mathf.Lerp(TurningAngle, 10f, Mathf.Clamp01(Mathf.Abs(speed) / 40f)) * yaw;
        return Mathf.Abs(angle) < 0.1f ? 0f : angle;
    }

    /// <summary>1 se os motores empurram para a frente, -1 no reverso e 0 sem empuxo (as rodas seguram o avião parado).</summary>
    float ThrustDirection()
    {
        float thrust = 0f, maxThrust = 0f;
        foreach (AircraftEngine engine in engines.Engines)
        {
            thrust += engine.EngineThrust;
            maxThrust += engine.maxThrust;
        }
        return Mathf.Abs(thrust) > maxThrust * MinThrustToRoll ? Mathf.Sign(thrust) : 0f;
    }
    public void AplyBrake()
    {
        float forcePerWheel = rb.mass * BrakeDeceleration / WheelColliders.Count;
        foreach (WheelCollider wheel in WheelColliders)
            wheel.brakeTorque = brakeInput * forcePerWheel * wheel.radius;

        if (rb.linearVelocity.magnitude < MinSpeedToSteerWithBrakes) return;

        float yaw = AircraftGeneralData.Input.yawInput;
        WheelColliders[2].brakeTorque += Mathf.Clamp01(-yaw) * DiferentialBrakeTorque;
        WheelColliders[1].brakeTorque += Mathf.Clamp01(yaw) * DiferentialBrakeTorque;
    }
}
