using UnityEngine;

public class CameraPoint : MonoBehaviour
{

    [Tooltip("Field Of view of the camera")]
    public int FOV = 60;

    [Tooltip("Select camera mode")]
    public CameraMode mode;
    
    [Tooltip("Used for orbit camera mode")]
    public Transform target;

    public Vector3 postion => transform.position;
    public Quaternion Rotation => transform.rotation;
    
}
