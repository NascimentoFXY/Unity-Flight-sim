using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public Camera PlayerCamera;
    public PlayerMovement PlayerMovement;
    public IVehicle currentVehicle;
    public LayerMask layerMask;
    private Rigidbody PlayerRB;
    public bool isOnVehicle => currentVehicle != null;
    private CapsuleCollider CapsuleCollider;
    void Awake()
    {
        PlayerRB = GetComponent<Rigidbody>();

        CapsuleCollider = GetComponent<CapsuleCollider>();
        PlayerMovement = GetComponent<PlayerMovement>();

    }

    // Update is called once per frame
    void Update()
    {
        RaycastHit hit;

        if (Input.GetKeyDown(KeyCode.R))
        {
            if (Physics.Raycast(transform.position, transform.forward, out hit, 15f, layerMask))
            {
                IInteractable Interactable = hit.transform.GetComponentInParent<IInteractable>();
                Interactable.OnInteract(this);
            }
        }

        InputData input = new InputData
        {
            Pitch = Input.GetAxis("Vertical"),
            Roll = -Input.GetAxis("Horizontal"),
            Yaw = Input.GetAxis("Yaw"),
            Throttle = Input.GetKey(KeyCode.LeftShift) ? 1f
                     : Input.GetKey(KeyCode.LeftControl) ? -1f : 0
        };
        if (currentVehicle != null)
        {
            currentVehicle.ReciveInput(input);
        }

    }

    void FixedUpdate()
    {
        if (!isOnVehicle)
        {
            InputData input = new InputData
            {
                Pitch = Input.GetAxis("Vertical"),
                Roll = Input.GetAxis("Horizontal"),
                Yaw = Input.GetAxis("Yaw")
            };
            PlayerMovement.HandlerMovement(input);
        }
    }
    public void EnterVehicle(Transform Seat, IVehicle vehicle)
    {
        currentVehicle = vehicle;
        transform.position = Seat.position  ;
        PlayerRB.isKinematic = true;
        transform.SetParent(Seat);
        transform.localPosition = new Vector3(0, 1f, 0);
        CapsuleCollider.enabled = false;

    }
    public void ExitVehicle(Vector3 InheritedVelocity)
    {
        CapsuleCollider.enabled = true;
        currentVehicle = null;
        transform.SetParent(null);
        PlayerRB.isKinematic = false;
        PlayerRB.linearVelocity = InheritedVelocity;
    }
}
