using Unity.VisualScripting;
using UnityEngine;

public class Airfoil : MonoBehaviour
{

    public enum AirfoilType
    {
        Wing,
        Aileron,
        Elevator,
        Rudder,
        Flaps,
    }
    
    public AirfoilController airfoilController;
    public AirfoilType airfoilType;
    public AnimationCurve LiftCurve;
    public AnimationCurve DragCurve;

    public Vector3 Position => transform.position;
    public Quaternion Rotation => transform.rotation;

    [Header("Params")]
    public float AirfoilArea = 10f;
    public float maxDeflectionAngle = 25f;
    public float DeflectionSpeed = 80f;
    public float deflection;
    public float ReactionDrag = 0.02f;
    [Range(0f, 1f)] public float rotationalAirflowFactor = 0.25f;
    public bool invertInput = false;
    [Header("Calcules")]
    Vector3 pointVelocity;
    [Header("Debug")]
    public float AoA;
    public Vector3 dragDir;
    public float liftForce;
    public float DragForce;
    public float SideForce;


    private int InvertFactor => invertInput ? -1 : 1;
    private Vector3 liftDir;
    Quaternion aerodynamicRotation;

    void Update()
    {
        Debug.DrawRay(Position, 0.0001f * liftForce * liftDir, Color.darkGreen);
        Debug.DrawRay(Position, 0.001f * DragForce * dragDir, Color.darkRed);
    }
    public void UpdateAirfoil(Rigidbody rb, Wind wind, float input, float airDensity)
    {
        setDeflection(input);

        Vector3 rotationalVelocity = rb.GetPointVelocity(transform.position) - rb.linearVelocity;
        pointVelocity = rb.linearVelocity + rotationalVelocity * rotationalAirflowFactor - wind.WindVector;

        aerodynamicRotation = Rotation * Quaternion.AngleAxis(deflection, Vector3.right);
        Vector3 localVelocity = Quaternion.Inverse(aerodynamicRotation) * pointVelocity;

        // Vale o vento inteiro no perfil: a perda com o ângulo já está na LiftCurve. Só o vento ao longo da asa (x) não conta.
        float sqrVelocity = localVelocity.z > 0f ? localVelocity.y * localVelocity.y + localVelocity.z * localVelocity.z : 0f;

        AoA = -Mathf.Atan2(localVelocity.y, localVelocity.z) * Mathf.Rad2Deg;
        liftForce = LiftCurve.Evaluate(AoA) * sqrVelocity * AirfoilArea * airDensity * 0.5f;

        //mantém o lift force perpendicular a velocidade
        Vector3 liftDirection = Vector3.ProjectOnPlane(aerodynamicRotation * Vector3.up, pointVelocity.normalized).normalized;
        liftDir = liftDirection;

        UpdateDrag(rb, airDensity);
        rb.AddForceAtPosition(liftDirection * liftForce, Position);


    }
    void UpdateDrag(Rigidbody rb, float airDensity)
    {
        Vector3 dragDirection = -pointVelocity.normalized;
        dragDir = dragDirection;
        float dragCoeff = DragCurve.Evaluate(Mathf.Abs(AoA)) * ReactionDrag;

        float dragForce = 0.5f * dragCoeff * AirfoilArea * pointVelocity.sqrMagnitude * airDensity;
        DragForce = dragForce;
        rb.AddForceAtPosition(dragDir * dragForce, Position);



    }

    void setDeflection(float input)
    {
        if (airfoilType == AirfoilType.Flaps)
        {
            deflection = Mathf.MoveTowards(deflection, -maxDeflectionAngle, DeflectionSpeed * Time.fixedDeltaTime);
            return;
        }
        deflection = Mathf.MoveTowards(deflection,input * maxDeflectionAngle * InvertFactor, DeflectionSpeed * Time.fixedDeltaTime);
    }
    public void setFlapsDeflection(int flapsIndex)
    {

        maxDeflectionAngle = airfoilController.Flaps[flapsIndex].FlapAngle;

    }
    void OnDrawGizmos()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(Position, transform.forward);

        Gizmos.color = Color.red;
        Gizmos.DrawRay(Position, transform.right);

        Gizmos.color = Color.green;
        Gizmos.DrawRay(Position, transform.up);
    }
}
