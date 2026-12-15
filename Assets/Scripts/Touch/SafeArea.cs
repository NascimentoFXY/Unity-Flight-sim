using UnityEngine;

/// <summary>Mantém os controles longe do recorte da câmera e dos cantos arredondados.</summary>
[RequireComponent(typeof(RectTransform))]
public class SafeArea : MonoBehaviour
{
    Rect applied;

    void Update()
    {
        Rect safe = Screen.safeArea;
        if (safe == applied || Screen.width <= 0 || Screen.height <= 0) return;
        applied = safe;

        var rect = (RectTransform)transform;
        rect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        rect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
