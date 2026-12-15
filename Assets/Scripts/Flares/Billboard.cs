using UnityEngine;
using UnityEngine.Rendering;

public class BillboardFlare : MonoBehaviour
{
    public Material Material;
    public Camera cam;

    public float screenSize = 0.02f;
    public float minScreenSize = 1f;
    public float maxScreenSize = 20f;
    

    void LateUpdate()
    {
        cam = Camera.main;
        if (cam == null) return;

        transform.rotation = cam.transform.rotation;

        Vector3 direction = transform.position - cam.transform.position;

        float distance = direction.sqrMagnitude;
        float size = distance * screenSize;
        size = Mathf.Clamp(size, minScreenSize, maxScreenSize);

        transform.localScale = size * Vector3.one;

    }
}
