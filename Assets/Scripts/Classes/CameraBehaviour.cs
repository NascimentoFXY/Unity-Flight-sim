using UnityEngine;

public abstract class CameraBehaviour : MonoBehaviour
{
    public abstract CameraMode Mode {get;}
    public abstract void Enter(DynamicCameraController controller, CameraPoint point);
    public abstract void Tick(DynamicCameraController controller, float Sensitivity);
}