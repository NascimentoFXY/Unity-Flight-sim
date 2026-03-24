using UnityEditor.Callbacks;
using UnityEngine;

public class AircraftData : MonoBehaviour
{
    public float Altitude {get; private set;}
    public Vector3 LocalVelocity {get; private set;}
    public Vector3 Velocity {get; private set;}
    public float AoA {get; private set;}

    Rigidbody rb;
    public Wind wind;
    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }
    void FixedUpdate()
    {
        Altitude = transform.position.y;
        LocalVelocity = rb.linearVelocity - wind.WindVector;
        Velocity = rb.linearVelocity;
       
    }
    public void SetAngleOfAttack(float AoA)
    {
        this.AoA = AoA;
    }
}