using System.Collections.Generic;
using UnityEngine;

/// <summary>Um ponto da rota: onde fica, a que altitude passar e com que velocidade.</summary>
[System.Serializable]
public class Waypoint
{
    [Tooltip("Metros, vistos de cima (x = leste, y = norte), contados a partir do nível do mar. Não muda com a origem flutuante.")]
    public Vector2 position;
    [Tooltip("Metros acima do nível do mar.")]
    public float altitude = 1500f;
    [Tooltip("Velocidade no ar, em m/s.")]
    public float speed = 125f;

    /// <summary>Onde o ponto fica na cena deste aparelho, agora, na altitude dele.</summary>
    public Vector3 ScenePosition => FlightRoute.ToScene(position) + Vector3.up * altitude;
}

/// <summary>A lista de pontos que o piloto automático segue, em ordem.</summary>
[System.Serializable]
public class FlightRoute
{
    public List<Waypoint> points = new List<Waypoint>();

    public int Count => points.Count;
    public Waypoint this[int index] => points[index];

    /// <summary>Converte um ponto do mapa (visto de cima, a partir do nível do mar) para a cena. A altura fica a do mar.</summary>
    public static Vector3 ToScene(Vector2 map) => SceneLinks.SeaLevel.position + new Vector3(map.x, 0f, map.y);
    /// <summary>O contrário de ToScene: onde uma posição da cena fica no mapa.</summary>
    public static Vector2 ToMap(Vector3 scene)
    {
        Vector3 offset = scene - SceneLinks.SeaLevel.position;
        return new Vector2(offset.x, offset.z);
    }
}
