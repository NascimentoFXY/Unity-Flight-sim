using System.Collections.Generic;
using UnityEngine;

/// <summary>Uma nuvem modelada: a forma é fixa, quem decide onde ela aparece é o CloudPlacement.</summary>
public struct CloudShape
{
    public Vector2 slot;      // posição dentro da área, antes da variação
    public float area;        // lado do trecho de céu que se repete, com outro sorteio, em volta da câmera
    public bool isBackdrop;   // nuvem grande do fundo (ver CloudBackdrop)
    public Vector2 baseAltitude;
    public float minCoverage;
    public float darkness;
    public float solidFraction;
    public float radius;
    public float height;
    public float baseFade;    // espessura, em metros, em que a base plana se dissolve
    public float boundingRadius;
    public int firstPuff;
    public int puffCount;
}

/// <summary>Modela as nuvens a partir da seed. Não conhece câmera, rede nem renderização.</summary>
public class CloudLayout
{
    public const int MaxClouds = 256, MaxBackdrop = 192;
    public const int MaxTotal = MaxClouds + MaxBackdrop; // igual a MAX_CLOUDS no CloudPuff.shader

    public readonly CloudShape[] clouds;
    public readonly CloudPuff[] puffs;

    CloudLayout(CloudShape[] clouds, CloudPuff[] puffs)
    {
        this.clouds = clouds;
        this.puffs = puffs;
    }

    public static CloudLayout Generate(CloudSettings s)
    {
        // System.Random (e não UnityEngine.Random) para não depender nem alterar o estado global do jogo.
        var rng = new System.Random(s.seed);
        var clouds = new List<CloudShape>();
        var puffs = new List<CloudPuff>();

        float totalWeight = 0f;
        foreach (CloudType type in s.types)
            if (type) totalWeight += type.weight;

        for (int i = 0; i < s.cloudCount && totalWeight > 0f; i++)
        {
            // Dividir a fila pelos pesos (em vez de sortear) garante a proporção pedida, mesmo para tipos raros.
            CloudType type = PickType(s.types, (i + 0.5f) / s.cloudCount * totalWeight);
            float size = CloudType.Range(rng, 0f, 1f);
            float radius = Mathf.Lerp(type.radius.x, type.radius.y, size * size); // poucas grandes, muitas pequenas
            float height = radius * CloudType.Range(rng, type.heightRatio.x, type.heightRatio.y);

            var cloud = new CloudShape
            {
                slot = PickSlot(rng, clouds, radius, s.areaSize),
                area = s.areaSize,
                baseAltitude = type.baseAltitude,
                minCoverage = type.minCoverage,
                darkness = type.darkness,
                solidFraction = type.SolidFraction,
                radius = radius,
                height = height,
                baseFade = Mathf.Min(height * 0.18f, radius * 0.135f),
                firstPuff = puffs.Count
            };
            type.AddPuffs(new System.Random(rng.Next()), size, radius, height, puffs);
            Close(ref cloud, puffs);
            clouds.Add(cloud);
        }
        CloudBackdrop.AddClouds(s, clouds, puffs);

        return new CloudLayout(clouds.ToArray(), puffs.ToArray());
    }

    /// <summary>Chamar depois de adicionar o último tufo da nuvem.</summary>
    public static void Close(ref CloudShape cloud, List<CloudPuff> puffs)
    {
        cloud.puffCount = puffs.Count - cloud.firstPuff;
        for (int p = cloud.firstPuff; p < puffs.Count; p++)
            cloud.boundingRadius = Mathf.Max(cloud.boundingRadius, puffs[p].offset.magnitude + puffs[p].radius);
    }

    static CloudType PickType(CloudType[] types, float target)
    {
        CloudType last = null;
        foreach (CloudType type in types)
        {
            if (!type || type.weight <= 0f) continue;
            last = type;
            if ((target -= type.weight) < 0f) break;
        }
        return last;
    }

    // Fica com a mais folgada entre poucas posições sorteadas: evita nuvens empilhadas sem virar um espaçamento regular.
    public static Vector2 PickSlot(System.Random rng, List<CloudShape> placed, float radius, float area)
    {
        Vector2 best = default;
        float bestGap = float.NegativeInfinity;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            var candidate = new Vector2(CloudType.Range(rng, 0f, area), CloudType.Range(rng, 0f, area));
            float gap = float.MaxValue;
            foreach (CloudShape other in placed)
            {
                Vector2 d = candidate - other.slot;
                d.x -= area * Mathf.Round(d.x / area);
                d.y -= area * Mathf.Round(d.y / area);
                gap = Mathf.Min(gap, d.magnitude - radius - other.radius);
            }
            if (gap <= bestGap) continue;
            bestGap = gap;
            best = candidate;
        }
        return best;
    }
}
