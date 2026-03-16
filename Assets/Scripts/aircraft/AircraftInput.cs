using UnityEngine;

public class AircraftInput : MonoBehaviour
{
    public float pitchInput { get; private set; }
    public float rollInput { get; private set; }
    public float yawInput { get; private set; }
    public float throttleInput { get; private set; }
    

    public void UpdateInput(InputData data)
    {
        pitchInput = data.Pitch;
        rollInput = data.Roll;
        yawInput = data.Yaw;
        throttleInput = data.Throttle;
    }
}
