using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Clarão de uma cidade nas nuvens, à noite. Coloque o GameObject sobre a cidade e ajuste a área.
/// Não é uma luz de verdade: só as nuvens o recebem, e o custo é quase o mesmo com uma ou com cem cidades (ver CloudCityMap).
/// Em cenas com origem flutuante, deixe dentro do WorldRoot, junto com o terreno.
/// </summary>
[ExecuteAlways]
[AddComponentMenu("FSIM/Luz de cidade nas nuvens")]
public class CloudCityLight : MonoBehaviour
{
    [Tooltip("Cor do clarão.")]
    [ColorUsage(false)] public Color color = new Color(1f, 0.66f, 0.34f);
    [Tooltip("Força do clarão.")]
    [Range(0f, 5f)] public float intensity = 1f;
    [Tooltip("Raio da área iluminada, em metros. É mais forte no centro e some na borda.")]
    [Min(1000f)] public float radius = 8000f;
    [Tooltip("0 = mancha lisa. 1 = cheia de falhas, como bairros claros e escuros.")]
    [Range(0f, 1f)] public float variation = 0.5f;

    /// <summary>Todas as cidades ligadas na cena.</summary>
    public static readonly List<CloudCityLight> Active = new List<CloudCityLight>();

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void OnDrawGizmos() => DrawArea(0.35f);
    void OnDrawGizmosSelected() => DrawArea(1f);

    void DrawArea(float alpha)
    {
        const int Segments = 64;
        Gizmos.color = new Color(color.r, color.g, color.b, alpha);
        Vector3 center = transform.position, previous = center + Vector3.right * radius;
        for (int i = 1; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
        Gizmos.DrawLine(center, center + Vector3.up * 1000f);
    }
}
