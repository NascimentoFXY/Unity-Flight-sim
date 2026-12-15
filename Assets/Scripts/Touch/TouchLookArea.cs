using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Área livre da tela: um dedo gira a câmera, dois dedos aproximam ou afastam.</summary>
public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    [Tooltip("Zoom ao abrir os dedos por toda a altura da tela.")]
    [SerializeField] float zoomSpeed = 2f;

    /// <summary>Giro ao arrastar por toda a altura da tela.</summary>
    public float LookSpeed { get; set; } = 100f;

    public Vector2 Look => frame == Time.frameCount ? look : Vector2.zero;
    public float Zoom => frame == Time.frameCount ? zoom : 0f;

    const int None = int.MinValue;
    int firstFinger = None, secondFinger = None;
    Vector2 first, second, look;
    float zoom;
    int frame = -1;

    public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

    public void OnPointerDown(PointerEventData data)
    {
        if (firstFinger == None) (firstFinger, first) = (data.pointerId, data.position);
        else if (secondFinger == None) (secondFinger, second) = (data.pointerId, data.position);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId == secondFinger) secondFinger = None;
        else if (data.pointerId == firstFinger)
        {
            // O dedo que sobrou continua girando a câmera.
            (firstFinger, first) = (secondFinger, second);
            secondFinger = None;
        }
    }

    public void OnDrag(PointerEventData data)
    {
        if (data.pointerId != firstFinger && data.pointerId != secondFinger) return;
        if (frame != Time.frameCount) (look, zoom, frame) = (Vector2.zero, 0f, Time.frameCount);

        float before = Vector2.Distance(first, second);
        Vector2 moved = data.position - (data.pointerId == firstFinger ? first : second);
        if (data.pointerId == firstFinger) first = data.position;
        else second = data.position;

        if (secondFinger == None) look += moved / Screen.height * LookSpeed;
        else zoom += (Vector2.Distance(first, second) - before) / Screen.height * zoomSpeed;
    }

    void OnDisable() => firstFinger = secondFinger = None;
}
