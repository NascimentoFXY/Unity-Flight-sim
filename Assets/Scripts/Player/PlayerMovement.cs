using System;
using Unity.Mathematics;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public Camera cam;
    public LayerMask playerLayer;
    public LayerMask parentLayer;

    public Rigidbody rb;
    CapsuleCollider CapsuleCollider;

    public float camSensitivity = 1f;
    public float inGroundAceleration = 80f;
    public float inGroundMaxSpeed = 10f;
    public float inAirAceleration = 10f;
    public float inAirMaxSpeed = 2f;
    public float jumpForce = 400f;

    bool isGrounded;
    bool canJump;

    Rigidbody CurrentVehicle;
    Vector3 relativeVelocity;

    float pitch;
    float yaw;

    float initialHeight;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;

        // Cursor.lockState = CursorLockMode.Locked;

        rb = GetComponent<Rigidbody>();
        CapsuleCollider = GetComponent<CapsuleCollider>();

        initialHeight = CapsuleCollider.height;
    }
    void Update()
    {

        if (Input.GetKeyDown(KeyCode.Space) && isGrounded && canJump)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
        }
    }
    void FixedUpdate()
    {
        HitboxControll();
        CameraControl();
    }

    public void HandlerMovement(InputData input)
    {
        RaycastHit hit;
        // isGrounded = Physics.Raycast(transform.position, Vector3.down, out hit, 1.5f);
        isGrounded = Physics.SphereCast(transform.position, 0.5f, Vector3.down, out hit, 1.3f);
        float maxSpeed = isGrounded ? inGroundMaxSpeed : inAirMaxSpeed;
        float acceleration = isGrounded ? inGroundAceleration : inAirAceleration;

     
        Vector3 baseDir = (transform.forward * input.Pitch + transform.right * input.Roll).normalized;
        Vector3 inputDir = isGrounded ? Vector3.ProjectOnPlane(baseDir, hit.normal).normalized : baseDir;
        InsideVehicleController(inputDir);

        Vector3 currentVelocity = relativeVelocity;
        Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
        if (isGrounded)
        {
            Vector3 targetVelociy = inputDir * maxSpeed;
            Vector3 VelocityChange = targetVelociy - horizontalVelocity;
            VelocityChange.y = 0f;
            VelocityChange = Vector3.ProjectOnPlane(VelocityChange, hit.normal);
            rb.AddForce(VelocityChange, ForceMode.VelocityChange);
        }
        else
        {
            float currentVelInDirection = Vector3.Dot(horizontalVelocity, inputDir);
            if (currentVelInDirection < maxSpeed)
                rb.AddForce(inputDir * (acceleration * Time.fixedDeltaTime), ForceMode.VelocityChange);
        }

    }

    void InsideVehicleController(Vector3 inputDir)
    {

        RaycastHit hit;
        float maxSpeed = isGrounded ? inGroundMaxSpeed : inAirMaxSpeed;
        bool getVehicle = Physics.SphereCast(transform.position, 0.6f, Vector3.down, out hit, 2f, parentLayer);
        if (getVehicle)
        {

            Rigidbody vehicleRb = hit.rigidbody;
            CurrentVehicle = vehicleRb;

            Vector3 vehicleVelocity = CurrentVehicle.GetPointVelocity(rb.position);
            vehicleVelocity.y = 0f;

            Vector3 PlayerHorizontalVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);

            relativeVelocity = PlayerHorizontalVelocity - vehicleVelocity;
            relativeVelocity.y = 0f;

            Vector3 velocityChange = (inputDir * maxSpeed) - relativeVelocity;

            velocityChange = Vector3.ClampMagnitude(velocityChange, 80f * Time.fixedDeltaTime);
            velocityChange.y = 0f;

            rb.AddForce(velocityChange, ForceMode.VelocityChange);

        }
        else
        {
            CurrentVehicle = null;
            relativeVelocity = rb.linearVelocity;
            relativeVelocity.y = 0f;
        }
    }


    void CameraControl()
    {
        bool isRotating = Input.GetMouseButton(1);
        if (isRotating)
        {
            pitch -= Input.GetAxis("Mouse Y") * camSensitivity;
            pitch = Mathf.Clamp(pitch, -89f, 89f);
            yaw += Input.GetAxis("Mouse X") * camSensitivity;
        }

        transform.rotation = Quaternion.Euler(0, yaw, 0);
        Vector3 camAngle = cam.transform.eulerAngles;
        camAngle.x = pitch;
        cam.transform.rotation = Quaternion.Euler(camAngle);
    }

    void HitboxControll()
    {
        RaycastHit headHit;
        bool headRay = Physics.Raycast(transform.position, Vector3.up, out headHit, 1.1f);
        Debug.DrawRay(transform.position, Vector3.up * 1.1f, headRay ? Color.red : Color.blue);

        CapsuleCollider prevCollider = CapsuleCollider;
        if (headRay)
        {
            canJump = false;
            cam.transform.localPosition = transform.up * (headHit.point.y / 2f - 0.1f);
            CapsuleCollider.height = Mathf.MoveTowards(CapsuleCollider.height, Mathf.Max(0.1f, headHit.distance * 2f - 0.1f), 0.1f);
        }
        else
        {
            canJump = true;
            Vector3 camPos = cam.transform.localPosition;
            camPos.y = 1f;
            cam.transform.localPosition = camPos;

        }
        CapsuleCollider.height = Mathf.MoveTowards(prevCollider.height, 2f, 0.05f);
    }
}