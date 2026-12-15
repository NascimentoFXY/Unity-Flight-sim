using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Botão na tela que funciona como uma tecla: sabe se está apertado e se foi apertado agora.</summary>
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] Graphic background;
    [SerializeField] Color pressedColor = new Color(1f, 1f, 1f, 0.75f);

    public bool Held { get; private set; }
    public bool Pressed => pressedFrame == Time.frameCount;

    Color normalColor;
    int pressedFrame = -1;

    void Awake()
    {
        if (background) normalColor = background.color;
    }

    public void OnPointerDown(PointerEventData data)
    {
        pressedFrame = Time.frameCount;
        SetHeld(true);
    }

    public void OnPointerUp(PointerEventData data) => SetHeld(false);

    void OnDisable() => SetHeld(false);

    void SetHeld(bool held)
    {
        if (Held == held) return;
        Held = held;
        if (background) background.color = held ? pressedColor : normalColor;
    }
}
