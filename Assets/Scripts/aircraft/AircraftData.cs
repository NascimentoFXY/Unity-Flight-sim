using UnityEngine;
using UnityEngine.Rendering;

public class AircraftData : MonoBehaviour
{
    public Transform InstrumentReferencePoint;
    public bool isGrounded {get; private set;}
    public float Altitude {get; private set;}
    public float AirDensity;
    public Vector3 LocalVelocity {get; private set;}
    public Vector3 Velocity {get; private set;}
    public float AoA {get; private set;}
    Rigidbody rb;
    public Wind wind;
    void Awake()
    {
        if (!wind) wind = SceneLinks.Wind;
        if (!InstrumentReferencePoint) InstrumentReferencePoint = SceneLinks.SeaLevel;
        rb = GetComponent<Rigidbody>();
    }
    void FixedUpdate()
    {
        Altitude = transform.position.y -InstrumentReferencePoint.position.y;
        LocalVelocity = rb.linearVelocity - wind.WindVector;
        Velocity = rb.linearVelocity;
       
    }
    public void SetAngleOfAttack(float AoA)
    {
        this.AoA = AoA;
    }

    public void setIsGrounded(bool value)
    {
        isGrounded = value;
    }
}