using System.Collections.Generic;
using UnityEngine;

/// <summary>Célula de tempestade: base larga e escura, torre alta e bigorna achatada no topo.</summary>
[CreateAssetMenu(menuName = "FSIM/Clouds/Cumulonimbus")]
public class CumulonimbusType : CloudType
{
    [Header("Torre")]
    [Range(6, 32)] public int towerPuffs = 18;
    [Tooltip("Largura da torre em relação à bigorna.")]
    [Range(0.2f, 0.9f)] public float towerWidth = 0.62f;

    [Header("Bigorna")]
    [Range(0, 24)] public int anvilPuffs = 13;
    [Range(0.15f, 1f)] public float anvilFlatness = 0.42f;
    [Tooltip("Quanto o vento de altitude arrasta a bigorna para um lado.")]
    [Range(0f, 0.6f)] public float anvilDrift = 0.25f;

    [Header("Base")]
    [Range(0, 16)] public int basePuffs = 8;

    public override float SolidFraction => towerWidth * 1.15f; // a bigorna fica alta, embaixo dela pode haver nuvens

    public override void AddPuffs(System.Random rng, float size, float cloudRadius, float cloudHeight, List<CloudPuff> puffs)
    {
        float tower = cloudRadius * towerWidth;

        for (int i = 0; i < towerPuffs; i++)
        {
            float h = (i + Range(rng, 0.2f, 0.8f)) / towerPuffs;
            // Afina no meio e abre um pouco antes da bigorna.
            float width = tower * Mathf.Lerp(1f, 0.82f, Mathf.Sin(h * Mathf.PI * 0.8f));
            float radius = width * Range(rng, 0.5f, 0.75f);
            float angle = i * 2.39996f + Range(rng, -0.5f, 0.5f);
            float spread = width * Range(rng, 0.15f, 0.75f);
            float y = radius * 0.42f + h * Mathf.Max(0f, cloudHeight * 0.9f - radius);
            puffs.Add(CreatePuff(rng, Around(angle, spread, y), radius, 1f, true));
        }

        for (int i = 0; i < anvilPuffs; i++)
        {
            float t = (i + 0.5f) / anvilPuffs;
            float radius = cloudRadius * Mathf.Lerp(0.55f, 0.36f, t) * Range(rng, 0.9f, 1.1f);
            Vector3 offset = Around(i * 2.39996f, Mathf.Sqrt(t) * cloudRadius * 0.72f, cloudHeight * Range(rng, 0.84f, 0.9f));
            offset.x += cloudRadius * anvilDrift * t;
            puffs.Add(CreatePuff(rng, offset, radius, anvilFlatness, true));
        }

        for (int i = 0; i < basePuffs; i++)
        {
            float radius = tower * Range(rng, 0.35f, 0.55f);
            float angle = i * 2.39996f + Range(rng, -0.4f, 0.4f);
            puffs.Add(CreatePuff(rng, Around(angle, tower * Range(rng, 0.55f, 0.9f), radius * Range(rng, 0.4f, 0.9f)), radius, 0.8f, false));
        }
    }

    static Vector3 Around(float angle, float distance, float y) => new Vector3(Mathf.Cos(angle) * distance, y, Mathf.Sin(angle) * distance);
}
