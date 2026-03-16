using System;
using System.Collections.Generic;

using Unity.VisualScripting;
using UnityEngine;

public class AircraftController : MonoBehaviour, IVehicle, IInteractable
{
    public Rigidbody rb;
    public float Velocity;
    public PlayerController player;
    public Transform Seat;




    [Header("Unitys")]
    [SerializeField] private Transform CenterOfMass;
    [SerializeField] private Transform CenterOfLift;
    public WheelCollider frontWheel;

    [Header("System")]
    private AircraftEngine ThrottleSystem;
    private AircraftInput AircraftInput;
    private AircraftAerodynamics Aerodynamics;
    private AircraftFlightPath FlightPath;
    private AircraftData AircraftData;




    void Start()
    {
        rb = GetComponent<Rigidbody>();
        AircraftInput = GetComponent<AircraftInput>();
        Aerodynamics = GetComponent<AircraftAerodynamics>();
        FlightPath = GetComponent<AircraftFlightPath>();
        AircraftData = GetComponent<AircraftData>();
        ThrottleSystem = GetComponentInChildren<AircraftEngine>();
        if (CenterOfMass != null)
            rb.centerOfMass = CenterOfMass.localPosition;
    }

    void Update()
    {

        if (Input.GetKeyDown(KeyCode.T))
            transform.position += transform.up * 5f;

    }
    void FixedUpdate()
    {
        FlightPath.ShowFlightPath(rb);
        Aerodynamics.CalculateAerodynamics(
            transform.position.y,
            AircraftInput.pitchInput,
            AircraftInput.yawInput,
            AircraftInput.rollInput,
            ThrottleSystem.EngineThrust,
            CenterOfMass,
            CenterOfLift
         );

        float maxTurningSpeed = Mathf.Clamp01(rb.linearVelocity.magnitude / 40f);
        frontWheel.steerAngle = Mathf.Lerp(70f, 5f, Mathf.Clamp01(maxTurningSpeed * maxTurningSpeed)) * AircraftInput.yawInput;
        frontWheel.steerAngle = Mathf.Abs(frontWheel.steerAngle) < 0.1 ? 0 : frontWheel.steerAngle;

    }
    public void OnInteract(PlayerController player)
    {
        ToogleVehicle(player);
    }
    public void ToogleVehicle(PlayerController player)
    {
        if (this.player == player)
        {
            player.ExitVehicle(GetRigidbody().linearVelocity);
            this.player = null;
        }
        else
        {
            player.EnterVehicle(Seat, this);
            this.player = player;
        }

    }

    public void ReciveInput(InputData input)
    {
        AircraftInput.UpdateInput(input);
    }
    public Rigidbody GetRigidbody()
    {
        return GetComponent<Rigidbody>();
    }
    public AircraftData GetAircraftData()
    {
        return AircraftData;
    }



    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.forward);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.right);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up);
    }



}
