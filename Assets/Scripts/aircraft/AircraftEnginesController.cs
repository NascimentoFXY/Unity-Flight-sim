using System.Collections.Generic;
using UnityEngine;

public class AircraftEngineController : MonoBehaviour
{
    private Rigidbody rb;
    private AircraftGeneralData data;
    public List<AircraftEngine> Engines;

    void Start()
    {
        data = GetComponentInParent<AircraftGeneralData>();
        rb = GetComponentInParent<Rigidbody>();
    }

    void Update()
    {
        float absThrottle = Mathf.Abs(data.Input.throttleInput);
        float increaseFactor = absThrottle > 0 ? data.Input.throttleInput * Time.deltaTime : 0;

        bool remote = data.Controller.IsRemote; // a alavanca já vem pronta de quem pilota
        bool reverseEnabled = remote ? data.Input.Throttle < 0f : rb.linearVelocity.magnitude > 10 * 1.94f && data.aircraftData.isGrounded;

        if (!remote)
        {
            data.Input.SetMinThrottle(reverseEnabled ? -0.5f : 0f);
            data.Input.SetThrottle(data.Input.Throttle + increaseFactor);
            if (absThrottle < 1 && data.Input.Throttle < 0f) data.Input.SetThrottle(0f);
        }

        foreach (AircraftEngine engine in Engines)
        {
            engine.UpdateEngine(
                data.Controller.FuelWeight,
                data.Input.Throttle,
                data.aircraftData.AirDensity,
                reverseEnabled);

            data.Controller.ConsumeFuel(engine.fuelFlowRate * Time.deltaTime);
        }
    }

}