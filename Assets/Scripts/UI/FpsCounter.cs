using UnityEngine;
using UnityEngine.UI;

/// <summary>Contador de FPS no topo da tela. Cria a si mesmo em qualquer cena; para tirar, apague este arquivo.</summary>
public class FpsCounter : MonoBehaviour
{
    const float Interval = 0.5f;

    static readonly Color Good = new Color(0.4f, 1f, 0.4f);
    static readonly Color Medium = new Color(1f, 0.9f, 0.3f);
    static readonly Color Bad = new Color(1f, 0.4f, 0.35f);

    const string SaveKey = "FpsCounter";

    static FpsCounter instance;

    /// <summary>Fica salvo.</summary>
    public static bool Visible
    {
        get => PlayerPrefs.GetInt(SaveKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(SaveKey, value ? 1 : 0);
            if (instance) instance.label.enabled = value;
        }
    }

    Text label;
    float elapsed;
    int frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var root = new GameObject("FpsCounter", typeof(Canvas), typeof(CanvasScaler), typeof(FpsCounter));
        DontDestroyOnLoad(root);
    }

    void Awake()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var area = new GameObject("AreaSegura", typeof(RectTransform), typeof(SafeArea)).transform;
        area.SetParent(transform, false);

        label = new GameObject("Texto", typeof(Text), typeof(Outline)).GetComponent<Text>();
        label.transform.SetParent(area, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 34;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.UpperCenter;
        label.raycastTarget = false;

        RectTransform rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -12f);
        rect.sizeDelta = new Vector2(300f, 50f);

        instance = this;
        label.enabled = Visible;
    }

    void Update()
    {
        frames++;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < Interval) return;

        int fps = Mathf.RoundToInt(frames / elapsed);
        label.text = fps + " FPS";
        label.color = fps >= 50 ? Good : fps >= 28 ? Medium : Bad;
        frames = 0;
        elapsed = 0f;
    }
}
