using UnityEngine;

public class CockpitBehaviour : CameraBehaviour
{
    public override CameraMode Mode => CameraMode.Cockpit;
    private CameraPoint cameraPoint;
    private Quaternion baseRotation;

    private float pitch;
    private float yaw;

    public bool InvertHorizontal;
    public bool InvertVertical;

    private int HorizontalInverted => InvertHorizontal ? -1 : 1;
    private int VerticalInverted => InvertVertical ? -1 : 1;
    public override void Enter(DynamicCameraController controller, CameraPoint point)
    {

        cameraPoint = point;

        yaw = 0f;
        pitch = 0f;
        controller.transform.rotation = baseRotation;
    }
    public override void Tick(DynamicCameraController controller, float Sensitivity)
    {
        baseRotation = cameraPoint.Rotation;
        Vector2 look = GameInput.Look;

        yaw += look.x * Sensitivity * HorizontalInverted;
        pitch += look.y * Sensitivity * VerticalInverted;

        pitch = Mathf.Clamp(pitch, -89f, 89f);
        
        controller.transform.position = cameraPoint.postion;
        controller.transform.rotation = baseRotation * Quaternion.Euler(
            pitch,
            yaw,
            0f
        );

    }
}
