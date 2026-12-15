using System.Collections.Generic;
using UnityEngine;

public class CameraManager : MonoBehaviour
{
    public Camera playerCamera;
    public DynamicCameraController DynamicCameraController;
    public CameraPoint[] CameraPoints;



    private int CameraIndex = 0;

    // Modelos 3D podem trazer uma câmera junto. Ela desenharia a cena de novo, por cima da câmera do jogador.
    void Awake()
    {
        Camera dynamicCamera = DynamicCameraController.GetComponent<Camera>();
        foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (cam != playerCamera && cam != dynamicCamera && cam.targetTexture == null) cam.enabled = false;
    }

    public void UpdateCameraSet(CameraPoint[] points)
    {
        CameraPoints = points;
        CameraIndex = 0;
        if (CameraPoints != null && CameraPoints.Length != 0)
        {
            DynamicCameraController.gameObject.SetActive(true);
            playerCamera.gameObject.SetActive(false);
            DynamicCameraController.SetPoint(CameraPoints[0]);

        }
        else
        {
            DynamicCameraController.gameObject.SetActive(false);
            playerCamera.gameObject.SetActive(true);
        }
    }

    void Update()
    {

        if (GameInput.NextCameraPressed && CameraPoints != null && CameraPoints.Length > 0)
        {
            CameraIndex = (CameraIndex + 1) % CameraPoints.Length;
            CameraPoint current = CameraPoints[CameraIndex];

            DynamicCameraController.SetPoint(current);
        }

    }
}
