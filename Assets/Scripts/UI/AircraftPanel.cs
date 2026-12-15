using UnityEngine;

/// <summary>
/// Liga a interface (potência, trim, flaps, N1) e as teclas de motor e flap ao avião que o jogador deste aparelho pilota.
/// É o único lugar em que avião e interface se encontram. O UiManager cria este componente sozinho.
/// </summary>
[DefaultExecutionOrder(-50)] // antes dos aviões, para o comando valer no mesmo quadro
public class AircraftPanel : MonoBehaviour
{
    UiManager ui;
    const float AutopilotStep = 100f; // metros por toque
    GUIStyle autopilotStyle;

    static AircraftController Aircraft => PlayerController.Local ? PlayerController.Local.Piloted : null;

    void Start()
    {
        ui = GetComponent<UiManager>();
        ui.ThrottleSlider.onValueChanged.AddListener(value => Send(controls => controls.SetThrottle(value)));
        ui.TrimSlider.onValueChanged.AddListener(value => Send(controls => controls.SetTrim(value)));
        ui.FlapsSlider.onValueChanged.AddListener(value => Send(controls => controls.SetFlaps((int)value)));
    }

    static void Send(System.Action<AircraftInput> change)
    {
        AircraftController aircraft = Aircraft;
        if (aircraft) change(aircraft.Controls);
    }

    void Update()
    {
        AircraftController aircraft = Aircraft;
        if (!aircraft) return;

        foreach (AircraftEngine engine in aircraft.Engines)
            if (GameInput.EnginePressed(engine.StartKey)) engine.Toggle();
        if (GameInput.NextFlapPressed) aircraft.Controls.NextFlaps();
        if (GameInput.GearPressed) aircraft.ToggleGear();

        Autopilot autopilot = aircraft.Autopilot;
        if (!autopilot) return;
        if (GameInput.AutopilotPressed) autopilot.Toggle();
        autopilot.TargetAltitude += GameInput.AutopilotAltitudeStep * AutopilotStep;
    }

    // Provisório, até ter um lugar no painel: um aviso no alto da tela.
    void OnGUI()
    {
        AircraftController aircraft = Aircraft;
        if (!aircraft || !aircraft.Autopilot || !aircraft.Autopilot.Engaged) return;
        autopilotStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = Screen.height / 30, normal = { textColor = Color.green } };
        Autopilot ap = aircraft.Autopilot;
        string text = ap.FollowingRoute ? $"ROTA: indo ao ponto {ap.NextWaypoint + 1} de {ap.Route.Count}   ALT {ap.TargetAltitude:F0} m   VEL {ap.TargetSpeed * 3.6f:F0} km/h   (P desliga)"
                    : $"PILOTO AUTOMÁTICO  ALT {ap.TargetAltitude:F0} m{(ap.SpeedHold ? $"   VEL {ap.TargetSpeed * 3.6f:F0} km/h" : "")}   (P desliga, + e - mudam)";
        GUI.Label(new Rect(0, Screen.height * 0.02f, Screen.width, Screen.height * 0.1f), text, autopilotStyle);
    }

    // Mostra o estado do avião, e não o contrário: ao trocar de avião, as barras passam a ser as dele.
    void LateUpdate()
    {
        AircraftController aircraft = Aircraft;
        if (!aircraft) return;

        AircraftInput controls = aircraft.Controls;
        float throttle = controls.Throttle; // mudar os limites da barra avisa os ouvintes com o valor antigo
        float flaps = controls.Flaps;
        ui.ThrottleSlider.minValue = controls.MinThrottle;
        ui.FlapsSlider.maxValue = Mathf.Max(1, controls.FlapsLength - 1);
        controls.SetThrottle(throttle);
        controls.SetFlaps((int)flaps);
        ui.ThrottleSlider.SetValueWithoutNotify(throttle);
        ui.FlapsSlider.SetValueWithoutNotify(flaps);
        ui.TrimSlider.SetValueWithoutNotify(controls.Trim);

        foreach (AircraftEngine engine in aircraft.Engines)
        {
            if (engine.EngineIndex >= ui.EngineN1Sliders.Count) continue;
            ui.EngineN1Sliders[engine.EngineIndex].maxValue = engine.maxN2;
            ui.EngineN1Sliders[engine.EngineIndex].value = Mathf.Abs(engine.n1);
        }
    }
}
