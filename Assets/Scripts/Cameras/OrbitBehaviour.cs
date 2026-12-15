using UnityEngine;

public class OrbitBehaviour : CameraBehaviour
{
    public override CameraMode Mode => CameraMode.Orbit;

    /// <summary>Giro sozinho, em graus por segundo. Usado pelo menu.</summary>
    public float Spin { get; set; }

    private Transform target;

    private float yaw;
    private float pitch;
    private float Zoom;

    public float Distance = 10f;
    public override void Enter(DynamicCameraController controller, CameraPoint point)
    {
        target = point.target;
        yaw = 0f;
        pitch = 0f;
    }
    public override void Tick(DynamicCameraController controller, float Sensitivity)
    {
        if (target == null)
            return;

        Distance -= GameInput.Zoom * (Distance * 0.5f);

        Vector2 look = GameInput.Look;
        yaw += look.x * Sensitivity + Spin * Time.unscaledDeltaTime;
        pitch += look.y * Sensitivity;

        Quaternion rotation = Quaternion.Euler(
            pitch,
            yaw,
            0f
        );

        controller.transform.position = target.position - (rotation * Vector3.forward * Distance);

        controller.transform.rotation = rotation;
    }
}
