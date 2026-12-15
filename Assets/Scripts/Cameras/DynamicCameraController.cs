using System.Collections.Generic;
using UnityEngine;
public class DynamicCameraController : MonoBehaviour
{
    public CameraPoint currentPoint;

    [SerializeField]
    private float Sensitivity = 1f;
    public Dictionary<CameraMode, CameraBehaviour> behaviours = new Dictionary<CameraMode, CameraBehaviour>();
    private Camera DynamicCam;
    public void Awake()
    {
        DynamicCam = GetComponent<Camera>();
        CameraBehaviour[] cameraBehaviours = GetComponents<CameraBehaviour>();
        foreach (CameraBehaviour cameraBehaviour in cameraBehaviours)
        {
            behaviours.Add(cameraBehaviour.Mode, cameraBehaviour);
        }
    }

    public void SetPoint(CameraPoint point)
    {
        if (point == null)
            return;

        currentPoint = point;
        behaviours[currentPoint.mode].Enter(this, point);
        DynamicCam.fieldOfView = currentPoint.FOV;
    }

    void LateUpdate()
    {
        if (currentPoint == null)
            return;

        behaviours[currentPoint.mode].Tick(this, Sensitivity);

    }
}