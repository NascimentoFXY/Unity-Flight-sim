using UnityEngine;

/// <summary>
/// Acha na cena o que um avião precisa e que não dá para guardar em um prefab: vento, nível do mar e marcador da interface.
/// </summary>
public static class SceneLinks
{
    static Wind wind;
    static Transform seaLevel;
    static RectTransform flightPathMarker;

    public static Wind Wind => wind ? wind : wind = Object.FindFirstObjectByType<Wind>();

    /// <summary>O objeto "InstrumentReference", dentro do WorldRoot.</summary>
    public static Transform SeaLevel => seaLevel ? seaLevel : seaLevel = Find<Transform>("InstrumentReference");

    /// <summary>Altura do mar na cena, agora. Muda quando a origem flutuante anda.</summary>
    public static float SeaHeight => SeaLevel ? SeaLevel.position.y : 0f;

    /// <summary>O objeto "FPM" da interface, que mostra para onde o avião está indo.</summary>
    public static RectTransform FlightPathMarker => flightPathMarker ? flightPathMarker : flightPathMarker = Find<RectTransform>("FPM");

    // Procura também entre os desligados, que o GameObject.Find não vê.
    static T Find<T>(string name) where T : Transform
    {
        foreach (T item in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (item.name == name) return item;
        return null;
    }
}
