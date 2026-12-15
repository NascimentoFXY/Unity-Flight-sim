using UnityEngine;

/// <summary>
/// O desenho do mapa visto de cima, usado na página de rotas. Feito pelo menu FSIM > Mapa > Atualizar o mapa das rotas;
/// refazer quando o terreno mudar. Fica em Resources/MapaDasRotas.
/// </summary>
public class RouteMap : ScriptableObject
{
    public Texture2D image;
    [Tooltip("Canto de baixo à esquerda (sudoeste) do desenho, em metros a partir do nível do mar (x = leste, y = norte).")]
    public Vector2 corner;
    [Tooltip("Lado do desenho, em metros. Ele é quadrado.")]
    public float size = 10000f;

    static RouteMap instance;
    public static RouteMap Instance => instance ? instance : instance = Resources.Load<RouteMap>("MapaDasRotas");

    /// <summary>De metros no mapa para 0..1 no desenho.</summary>
    public Vector2 ToImage(Vector2 map) => (map - corner) / size;
    public Vector2 FromImage(Vector2 uv) => corner + uv * size;
}
