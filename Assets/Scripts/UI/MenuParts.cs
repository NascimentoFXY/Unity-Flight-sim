using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Uma barra do menu: título à esquerda, valor à direita e o controle embaixo.</summary>
public class MenuSlider
{
    /// <summary>Avisa só quando o jogador mexe, não quando o valor muda sozinho.</summary>
    public event Action<float> Changed;

    readonly Slider slider;
    readonly Text valueLabel;

    public bool Visible { set => slider.transform.parent.gameObject.SetActive(value); }

    public MenuSlider(Slider slider, Text valueLabel)
    {
        this.slider = slider;
        this.valueLabel = valueLabel;
        slider.onValueChanged.AddListener(value => Changed?.Invoke(value));
    }

    public void Show(float value, string text)
    {
        slider.SetValueWithoutNotify(value);
        if (valueLabel.text != text) valueLabel.text = text;
    }
}

/// <summary>
/// Peças simples para montar menus por código: tela, painel, botão e barra. Tamanhos em unidades de uma tela de 1080 de altura,
/// grandes o bastante para o dedo. Posições contadas a partir do canto de cima, à esquerda.
/// </summary>
public static class MenuParts
{
    static readonly Color PanelColor = new Color(0.05f, 0.09f, 0.14f, 0.82f);
    static readonly Color BarColor = new Color(1f, 1f, 1f, 0.25f);
    static readonly Color FillColor = new Color(0.45f, 0.78f, 1f, 1f);

    const float Padding = 32f, RowHeight = 104f, BarThickness = 12f, HandleSize = 46f;
    static readonly Vector2 TopLeft = new Vector2(0f, 1f);

    static Sprite round;

    /// <summary>Prepara a tela e devolve a área livre de recortes, onde o menu deve ser montado.</summary>
    public static Transform CreateCanvas(GameObject root, int order)
    {
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        root.AddComponent<GraphicRaycaster>();

        if (!UnityEngine.Object.FindFirstObjectByType<EventSystem>())
            UnityEngine.Object.DontDestroyOnLoad(new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)));

        Transform area = New<SafeArea>("AreaSegura", root.transform).transform;
        Stretch((RectTransform)area);
        return area;
    }

    public static GameObject CreatePanel(Transform parent, Vector2 position, Vector2 size)
    {
        Image image = CreateImage("Painel", parent, PanelColor);
        Place(image.rectTransform, position, size);
        // Recebe o toque, para arrastar dentro do painel não girar a câmera.
        image.gameObject.AddComponent<Selectable>().transition = Selectable.Transition.None;
        return image.gameObject;
    }

    public static Button CreateButton(Transform parent, Vector2 position, Vector2 size, out Text label)
    {
        Image image = CreateImage("Botao", parent, PanelColor);
        Place(image.rectTransform, position, size);
        label = CreateLabel("Texto", image.transform, 28, TextAnchor.MiddleCenter);
        Stretch(label.rectTransform);
        return image.gameObject.AddComponent<Button>();
    }

    /// <summary>Campo para digitar. No celular, abre o teclado de números.</summary>
    public static InputField CreateInput(Transform parent, Vector2 position, Vector2 size)
    {
        Image image = CreateImage("Campo", parent, new Color(1f, 1f, 1f, 0.16f));
        Place(image.rectTransform, position, size);
        Text text = CreateLabel("Texto", image.transform, 34, TextAnchor.MiddleLeft);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(24f, 0f);
        text.supportRichText = false;
        var field = image.gameObject.AddComponent<InputField>();
        field.textComponent = text;
        field.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
        return field;
    }

    /// <param name="row">Linha do painel, a partir de 0.</param>
    public static MenuSlider CreateSlider(Transform panel, int row, string title, float min, float max, bool wholeNumbers)
    {
        var line = New<RectTransform>(title, panel);
        line.anchorMin = TopLeft;
        line.anchorMax = Vector2.one;
        line.pivot = TopLeft;
        line.offsetMin = new Vector2(Padding, -(Padding * 0.75f + (row + 1) * RowHeight));
        line.offsetMax = new Vector2(-Padding, -(Padding * 0.75f + row * RowHeight));

        Text titleLabel = CreateLabel("Titulo", line, 32, TextAnchor.UpperLeft);
        Stretch(titleLabel.rectTransform);
        titleLabel.text = title;
        Text valueLabel = CreateLabel("Valor", line, 32, TextAnchor.UpperRight);
        Stretch(valueLabel.rectTransform);

        // A imagem transparente aumenta a área de toque: a barra é fina demais para o dedo.
        Image touchArea = CreateImage("Barra", line, Color.clear);
        RectTransform area = touchArea.rectTransform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = new Vector2(1f, 0f);
        area.offsetMin = new Vector2(0f, 6f);
        area.offsetMax = new Vector2(0f, 6f + HandleSize * 1.4f);

        CreateBar("Fundo", area, BarColor);
        RectTransform fill = CreateBar("Preenchimento", CreateTrack("AreaPreenchimento", area, BarThickness), FillColor);
        // O Slider estica o preenchimento dentro do trecho; a folga à esquerda o leva até a ponta da barra.
        fill.offsetMin = new Vector2(-HandleSize * 0.5f, 0f);
        fill.offsetMax = Vector2.zero;
        Image handle = CreateImage("Alavanca", CreateTrack("AreaAlavanca", area, HandleSize), Color.white);
        handle.rectTransform.sizeDelta = new Vector2(HandleSize, 0f);

        var slider = area.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = wholeNumbers;
        return new MenuSlider(slider, valueLabel);
    }

    // A alavanca anda dentro deste trecho, para não passar das pontas da barra.
    static RectTransform CreateTrack(string name, Transform parent, float height)
    {
        var track = New<RectTransform>(name, parent);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(-HandleSize, height);
        return track;
    }

    static RectTransform CreateBar(string name, Transform parent, Color color)
    {
        Image bar = CreateImage(name, parent, color);
        bar.raycastTarget = false;
        bar.pixelsPerUnitMultiplier = 4f; // cantos menores, para caber na barra fina
        RectTransform rect = bar.rectTransform;
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(0f, BarThickness);
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    public static Image CreateImage(string name, Transform parent, Color color)
    {
        var image = New<Image>(name, parent);
        image.sprite = Round;
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    public static Text CreateLabel(string name, Transform parent, int size, TextAnchor alignment)
    {
        var label = New<Text>(name, parent);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    static T New<T>(string name, Transform parent) where T : Component
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        return item.TryGetComponent(out T existing) ? existing : item.AddComponent<T>();
    }

    public static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = TopLeft;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // Um círculo desenhado por código. Esticado pelo meio, vira um retângulo de cantos arredondados.
    static Sprite Round
    {
        get
        {
            if (round) return round;
            const int Size = 48;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "MenuRound", hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = i % Size + 0.5f - Size * 0.5f, y = i / Size + 0.5f - Size * 0.5f;
                float inside = Mathf.Clamp01(Size * 0.5f - Mathf.Sqrt(x * x + y * y));
                pixels[i] = new Color32(255, 255, 255, (byte)(inside * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float half = Size * 0.5f - 0.5f;
            round = Sprite.Create(texture, new Rect(0, 0, Size, Size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * half);
            round.hideFlags = HideFlags.HideAndDontSave;
            return round;
        }
    }
}
