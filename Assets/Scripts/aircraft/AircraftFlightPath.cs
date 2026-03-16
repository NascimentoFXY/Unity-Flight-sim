using UnityEngine;

public class AircraftFlightPath : MonoBehaviour
{
    [SerializeField] private LayerMask groundLayer;
    public RectTransform FPM;

    public void ShowFlightPath(Rigidbody rb)
    {
        Vector3 flightPath = rb.linearVelocity.normalized;
        Debug.DrawRay(transform.position, flightPath * 5, Color.green);
        float maxDistance = 100f;
        RaycastHit hit;

        Vector3 TargetPos;
        if (Physics.Raycast(transform.position, flightPath, out hit, maxDistance, groundLayer))
        {
            TargetPos = hit.point;

        }
        else
        {
            TargetPos = transform.position + flightPath * maxDistance;
        }
        Vector3 screenPos = Camera.main.WorldToScreenPoint(TargetPos);

        if (rb.linearVelocity.magnitude < 30f) FPM.gameObject.SetActive(false);
        else FPM.gameObject.SetActive(true);

        FPM.position = screenPos;
    }
}