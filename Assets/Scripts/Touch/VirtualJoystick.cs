using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Alavanca na tela. Volta ao centro ao soltar. Cada dedo controla uma só.</summary>
public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] RectTransform knob;
    [Tooltip("Quanto a alavanca anda, em unidades da tela.")]
    [SerializeField] float range = 110f;
    [Tooltip("Só para os lados (leme).")]
    [SerializeField] bool horizontalOnly;
    [Tooltip("Parte central sem efeito.")]
    [SerializeField, Range(0f, 0.3f)] float deadZone = 0.06f;
    [Tooltip("1 = linear. Maior = mais suave perto do centro.")]
    [SerializeField, Range(1f, 3f)] float curve = 1.5f;

    /// <summary>De -1 a 1 em cada eixo.</summary>
    public Vector2 Value { get; private set; }

    const int None = int.MinValue;
    int finger = None;

    public void OnPointerDown(PointerEventData data)
    {
        if (finger != None) return;
        finger = data.pointerId;
        Move(data);
    }

    public void OnDrag(PointerEventData data)
    {
        if (data.pointerId == finger) Move(data);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId == finger) Center();
    }

    // Se o controle sumir com o dedo em cima, ele não pode ficar travado.
    void OnDisable() => Center();

    void Center()
    {
        finger = None;
        Value = Vector2.zero;
        if (knob) knob.anchoredPosition = Vector2.zero;
    }

    void Move(PointerEventData data)
    {
        var area = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.position, data.pressEventCamera, out Vector2 point)) return;

        point -= area.rect.center;
        if (horizontalOnly) point.y = 0f;
        Vector2 offset = Vector2.ClampMagnitude(point / range, 1f);
        knob.anchoredPosition = offset * range;

        float amount = Mathf.InverseLerp(deadZone, 1f, offset.magnitude);
        Value = offset.normalized * Mathf.Pow(amount, curve);
    }
}
