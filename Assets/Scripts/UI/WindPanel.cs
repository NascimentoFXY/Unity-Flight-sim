using UnityEngine;

/// <summary>Leva o menu de vento ao vento do mundo. O UiManager cria este componente sozinho.</summary>
public class WindPanel : MonoBehaviour
{
    UiManager ui;
    Wind wind;

    void Start()
    {
        ui = GetComponent<UiManager>();
        wind = FindFirstObjectByType<Wind>();
        Send();
    }

    void Update() => Send();

    void Send()
    {
        if (!wind) return;
        wind.WindDirection = ui.DirectionSlider.value;
        wind.WindSpeed = float.TryParse(ui.WindSPeedInput.text, out float speed) ? speed : 0f;
        wind.GustFrequency = ui.GustFrequencySlider.value;
        wind.GustIntensity = ui.GustIntensitySlider.value;

        if (!ui.WindDirectionText.isActiveAndEnabled) return; // menu fechado
        ui.WindDirectionText.text = $"Wind Direction: {wind.WindDirection:F1}°";
        ui.GustIntensityText.text = $"{wind.GustIntensity:F1}";
        ui.GustFrequencyText.text = $"{wind.GustFrequency:F1}";
    }
}
