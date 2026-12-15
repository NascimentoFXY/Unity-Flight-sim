using TMPro;
using UnityEngine;

public class AutoPilotUi : MonoBehaviour
{
    public AircraftController controller;

    // O botão vale para o avião em que o jogador está, e não sempre para o mesmo.
    AircraftController Aircraft => PlayerController.Local && PlayerController.Local.currentVehicle is AircraftController current ? current : controller;

    public TMP_InputField altitudeInput;
    public void ToggleAP()
    {
        if (Aircraft && Aircraft.Autopilot) Aircraft.Autopilot.Toggle();
    }
    public void setAltitude()
    {
        if (Aircraft && Aircraft.Autopilot && float.TryParse(altitudeInput.text, out float altitude)) Aircraft.Autopilot.TargetAltitude = altitude;
    }
}
