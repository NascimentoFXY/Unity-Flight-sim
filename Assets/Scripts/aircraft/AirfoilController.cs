using UnityEngine;

public class AirfoilController : MonoBehaviour
{
    public AirfoilList airfoilList;
    public float currentFlapAngle = 0f;
    public float flapsInput;
    private AircraftInput aircraftInput;
    public FlapsAirfoilAngle[] Flaps;
    void Start()
    {
        aircraftInput = GetComponent<AircraftInput>();
        aircraftInput.UpdateFlapsLength(Flaps.Length);
        foreach (Airfoil airfoil in airfoilList.airfoils)
        {
            airfoil.airfoilController = this;
        }
    }

    public void UpdateAirfoils(Rigidbody rb, Wind wind, float rollInput, float yawInput, float pitchInput,  float airDensity)
    {


        flapsInput = aircraftInput.Flaps;
        foreach (Airfoil airfoil in airfoilList.airfoils)
        {   
            float input = GetAirfoilInput(airfoil, pitchInput, yawInput, rollInput);
            if(airfoil.airfoilType == Airfoil.AirfoilType.Flaps)
            {
                int flapsIndex = aircraftInput.Flaps;
                airfoil.setFlapsDeflection(flapsIndex);
            }
            airfoil.UpdateAirfoil(rb, wind, input, airDensity);
        }
    }

    /// <summary>Quanto os flaps abrem nesta posição da alavanca: 0 = recolhidos, 1 = última posição.</summary>
    public float FlapsAmount(int index)
    {
        if (Flaps.Length == 0) return 0f;
        float full = Flaps[Flaps.Length - 1].FlapAngle;
        return full > 0f ? Flaps[Mathf.Clamp(index, 0, Flaps.Length - 1)].FlapAngle / full : 0f;
    }

    private float GetAirfoilInput(
        Airfoil airfoil,
        float pitchInput,
        float yawInput,
        float rollInput)
    {

        switch (airfoil.airfoilType)
        {
            case Airfoil.AirfoilType.Aileron:
                return rollInput;

            case Airfoil.AirfoilType.Elevator:
                return pitchInput;

            case Airfoil.AirfoilType.Rudder:
                return yawInput;
       
            default:
                return 0f;
        }
    }
}