using System.Collections.Generic;
using UnityEditor.Callbacks;
using UnityEngine;

public class CameraGeneral : MonoBehaviour
{
    public static bool isInEditorMode = false;
    [Header("Configurações Gerais")]
    public Transform target;
    public float sensitivity = 3f;
    public float minY = -89f; // Quase vertical
    public float maxY = 89f;

    [Header("Modo Órbita")]
    public float distance = 10f;
    public float zoomSpeed = 5f;
    public float minDistance = 2f;
    public float maxDistance = 50f;

    [Header("Modo Editor (Voo Livre)")]
    public float editorVelocity = 15f;
    public float boostMultiplier = 3f; // Para voar rápido com Shift

    private float yaw;
    private float pitch;
    public enum CameraMode { Orbit, Editor }
    public static CameraMode currentCamMode;
    Vector3 position;
    void Start()
    {
        currentCamMode = isInEditorMode ? CameraMode.Editor : CameraMode.Orbit;

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;

    
  
    }
    void LateUpdate()
    {
        // SwitchCamera();
        bool isRotating = Input.GetMouseButton(1);
        // isInEditorMode = currentCamMode == CameraMode.Editor;
        if (isRotating)
        {
            // Cursor.lockState = CursorLockMode.Locked;
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch -= Input.GetAxis("Mouse Y") * sensitivity;
            pitch = Mathf.Clamp(pitch, minY, maxY);
        }
        if (currentCamMode == CameraMode.Orbit)
            OrbitMode(isRotating);
        else
            EditorMode(isRotating);
    }



    void OrbitMode(bool isRotating)
    {
        if (target == null) return;

        // Zoom com o scroll do mouse
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);

        Vector3 laspos = position;
        position = target.position - (rotation * Vector3.forward * distance);

        position = Vector3.Lerp(laspos, position, 0.95f);
        if (isRotating)
        {
            transform.rotation = rotation;
        }
        transform.position = position;
    }

    void EditorMode(bool isRotating)
    {

        // Multiplicador de velocidade (Shift)
        float currentSpeed = editorVelocity * Mathf.Max(1f, transform.position.y / 10f); // Aumenta a velocidade com a altitude
        if (Input.GetKey(KeyCode.LeftShift)) currentSpeed *= boostMultiplier;

        // Movimentação WASD + Q/E (Subir e Descer)
        float moveForward = Input.GetAxis("Vertical");
        float moveSide = Input.GetAxis("Horizontal");
        float moveUpDown = Input.GetAxis("Yaw");

        Vector3 moveDir = (transform.forward * moveForward) + (transform.right * moveSide) + (Vector3.up * moveUpDown);
        transform.position += moveDir * currentSpeed * Time.deltaTime;

        if (isRotating)
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }
    }
}