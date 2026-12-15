using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Página de opções gráficas. Tudo fica salvo no aparelho. O que cada qualidade muda está em GameQuality.Presets.</summary>
public class GraphicsMenu : MonoBehaviour
{
    [Tooltip("Um botão para cada qualidade, na ordem de GameQuality.Presets.")]
    [SerializeField] Button[] qualityButtons;
    [SerializeField] Slider resolution;
    [SerializeField] TMP_Text resolutionValue;
    [SerializeField] Toggle limitTo30, showFps;
    [SerializeField] Color normalColor = Color.gray, selectedColor = Color.white;

    void Awake()
    {
        resolution.minValue = Mathf.Round(GameQuality.MinResolution * 20f); // de 5 em 5%
        resolution.maxValue = 20f;
        resolution.wholeNumbers = true;
        resolution.onValueChanged.AddListener(value => { GameQuality.Resolution = value / 20f; Refresh(); });
        limitTo30.onValueChanged.AddListener(value => GameQuality.LimitTo30 = value);
        showFps.onValueChanged.AddListener(value => FpsCounter.Visible = value);
    }

    void OnEnable() => Refresh();

    /// <summary>Chamado pelos botões. 0 = leve, 1 = média, 2 = alta.</summary>
    public void SetQuality(int level)
    {
        GameQuality.Level = level;
        Refresh();
    }

    void Refresh()
    {
        for (int i = 0; i < qualityButtons.Length; i++) qualityButtons[i].targetGraphic.color = i == GameQuality.Level ? selectedColor : normalColor;
        resolution.SetValueWithoutNotify(GameQuality.Resolution * 20f);
        resolutionValue.text = Mathf.RoundToInt(GameQuality.Resolution * 100f) + "%";
        limitTo30.SetIsOnWithoutNotify(GameQuality.LimitTo30);
        showFps.SetIsOnWithoutNotify(FpsCounter.Visible);
    }
}
