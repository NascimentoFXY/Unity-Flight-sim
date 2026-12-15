using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controles de toque. O prefab Resources/TouchControls aparece sozinho no celular (e no Device Simulator do editor);
/// nenhuma cena precisa ser alterada. Para mudar o desenho ou a posição dos botões, edite o prefab.
/// </summary>
public class TouchControls : MonoBehaviour
{
    [Header("Grupos")]
    [SerializeField] GameObject flight;
    [SerializeField] GameObject walking;

    [Header("Voo")]
    [SerializeField] VirtualJoystick flightStick;
    [SerializeField] VirtualJoystick rudder;
    [SerializeField] TouchButton brake;
    [SerializeField] TouchButton engines;
    [SerializeField] TouchButton flaps;
    [SerializeField] TouchButton nextCamera;
    [SerializeField] TouchButton exit;

    [Header("A pé")]
    [SerializeField] VirtualJoystick walkStick;
    [SerializeField] TouchButton sprint;
    [SerializeField] TouchButton jump;
    [SerializeField] TouchButton interact;

    [Header("Câmera")]
    [SerializeField] TouchLookArea lookArea;
    [Tooltip("Giro ao arrastar por toda a altura da tela. É multiplicado pela sensibilidade de cada câmera.")]
    [SerializeField] float flightLookSpeed = 120f;
    [SerializeField] float walkingLookSpeed = 30f;

    public Vector2 Stick => flightStick.Value + walkStick.Value; // só um deles está visível
    public float Rudder => rudder.Value.x;
    public bool BrakeHeld => brake.Held;
    public bool SprintHeld => sprint.Held;
    public bool EnginesPressed => engines.Pressed;
    public bool FlapsPressed => flaps.Pressed;
    public bool CameraPressed => nextCamera.Pressed;
    public bool InteractPressed => exit.Pressed || interact.Pressed;
    public bool JumpPressed => jump.Pressed;
    public Vector2 Look => lookArea.Look;
    public float Zoom => lookArea.Zoom;

    const float SliderTouchMargin = 22f; // as barras da interface são finas demais para um dedo

    // No computador, "-touch" na linha de comando também mostra os controles.
    static bool IsTouchDevice => UnityEngine.Device.Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameInput.Touch = null;
        if (!IsTouchDevice) return;

        Application.targetFrameRate = 60; // o padrão no celular é 30
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Input.simulateMouseWithTouches = false; // senão dois dedos na tela viram o botão direito do mouse

        var prefab = Resources.Load<TouchControls>("TouchControls");
        if (prefab) DontDestroyOnLoad(Instantiate(prefab).gameObject);
    }

    void OnEnable()
    {
        GameInput.Touch = this;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        Prepare();
    }

    void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        if (GameInput.Touch == this) GameInput.Touch = null;
    }

    void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Prepare();

    void Prepare()
    {
        ShowGroups();

        foreach (Graphic graphic in FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (graphic.transform.IsChildOf(transform)) continue;

            // Textos e enfeites não podem roubar o dedo que gira a câmera.
            if (graphic.GetComponentInParent<IEventSystemHandler>(true) == null) graphic.raycastTarget = false;
            else if (graphic.GetComponentInParent<Slider>(true)) graphic.raycastPadding = Vector4.one * -SliderTouchMargin;
        }
    }

    void Update() => ShowGroups();

    void ShowGroups()
    {
        PlayerController player = PlayerController.Local;
        bool flying = player && player.isOnVehicle;
        lookArea.LookSpeed = flying ? flightLookSpeed : walkingLookSpeed;
        if (flight.activeSelf != flying) flight.SetActive(flying);
        if (walking.activeSelf == flying) walking.SetActive(!flying);

        // Passageiro só olha, troca de câmera e levanta.
        bool piloting = player && player.Piloted;
        foreach (Component control in new Component[] { flightStick, rudder, brake, engines, flaps })
            if (control.gameObject.activeSelf != piloting) control.gameObject.SetActive(piloting);
    }
}
