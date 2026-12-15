using System.Collections.Generic;
using UnityEngine;

/// <summary>Monte arredondado de base plana. Com pouca altura e tufos achatados vira estratocúmulo.</summary>
[CreateAssetMenu(menuName = "FSIM/Clouds/Cumulus")]
public class CumulusType : CloudType
{
    [Header("Forma")]
    [Range(4, 32)] public int maxPuffs = 14;
    [Tooltip("1 = tufos redondos. Valores menores achatam a nuvem.")]
    [Range(0.2f, 1f)] public float puffFlatness = 1f;

    public override void AddPuffs(System.Random rng, float size, float cloudRadius, float cloudHeight, List<CloudPuff> puffs)
    {
        int count = Mathf.RoundToInt(Mathf.Lerp(maxPuffs * 0.55f, maxPuffs, size));
        int coreCount = Mathf.Max(3, count / 3);
        float stretch = Range(rng, 0.55f, 0.9f);

        for (int i = 0; i < count; i++)
        {
            bool core = i < coreCount;
            // Ângulo áureo espalha os tufos sem deixar buracos.
            float angle = i * 2.39996f + Range(rng, -0.4f, 0.4f);
            float spread = core ? 0.5f * Mathf.Sqrt(i / (float)coreCount) : Range(rng, 0.3f, 0.72f);
            float radius = cloudRadius * (core ? Range(rng, 0.38f, 0.48f) : Range(rng, 0.18f, 0.32f));
            float halfHeight = radius * puffFlatness;

            // Largo na base, estreito no topo.
            float dome = Mathf.Sqrt(Mathf.Max(0f, 1f - spread * spread));
            float top = Mathf.Max(0f, cloudHeight * dome - halfHeight * 0.5f);
            float y = halfHeight * 0.42f + top * (core ? Range(rng, 0.1f, 0.7f) : Range(rng, 0f, 1f) * (1f - spread * 0.5f));

            var offset = new Vector3(Mathf.Cos(angle) * spread * cloudRadius, y, Mathf.Sin(angle) * spread * cloudRadius * stretch);
            puffs.Add(CreatePuff(rng, offset, radius, puffFlatness, core));
        }
    }
}
