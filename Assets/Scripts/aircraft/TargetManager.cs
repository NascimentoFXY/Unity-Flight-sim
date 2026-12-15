using UnityEngine;

public class TargetManager : MonoBehaviour
{

    public static TargetManager Instance;

    public Transform CurrentTarget;
    public Rigidbody TargetRigidBody;
    float timer;

    void Awake()
    {
        Instance = this;
    }
    public void SetTarget(Transform newTarget)
    {
        CurrentTarget = newTarget;
        TargetRigidBody = CurrentTarget.GetComponent<Rigidbody>();
    }
}