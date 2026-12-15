using UnityEngine;

public class AircraftFlightPath : MonoBehaviour
{
    [SerializeField] private LayerMask groundLayer;
    public RectTransform FPM;

    public void ShowFlightPath(Rigidbody rb)
    {
        if (!FPM) FPM = SceneLinks.FlightPathMarker;
        if (!FPM || !Camera.main) return;
        Vector3 flightPath = rb.linearVelocity.normalized;



        Vector3 screenPos = Camera.main.WorldToScreenPoint(Camera.main.transform.position + flightPath);

        if (rb.linearVelocity.magnitude < 30f) FPM.gameObject.SetActive(false);
        else FPM.gameObject.SetActive(true);

        FPM.position = screenPos;
    }
}