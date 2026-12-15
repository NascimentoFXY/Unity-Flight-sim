using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// As nuvens grandes do fundo, que desenham a silhueta do horizonte: faixas baixas, morros e tempestades com o topo em bigorna.
/// São vistas a mais de cem quilômetros e continuam no lugar quando o avião chega perto. Ajustes em "Nuvens do fundo", no CloudSettings.
/// </summary>
public static class CloudBackdrop
{
    // Medidas em metros: a menor e a maior. "backgroundSize" multiplica todas.
    static readonly Vector2 RowLength = new Vector2(5000f, 12000f), RowHeight = new Vector2(1600f, 3200f);
    static readonly Vector2 HillWidth = new Vector2(4500f, 9000f), HillHeight = new Vector2(3200f, 6500f);
    static readonly Vector2 StormWidth = new Vector2(9000f, 15000f), StormHeight = new Vector2(8500f, 11500f);

    const float RowShare = 0.5f;      // das que não são tempestade, quantas são faixas baixas; o resto são morros
    const float VisibleArea = 0.44f;  // parte da área em que a nuvem é vista (ver CloudPlacement.FadeEnd)

    public static void AddClouds(CloudSettings s, List<CloudShape> clouds, List<CloudPuff> puffs)
    {
        // Sorteio próprio: mudar as nuvens do fundo não muda as outras.
        var rng = new System.Random(s.seed + 7919);
        var placed = new List<CloudShape>();
        int storms = Mathf.RoundToInt(s.backgroundCount * s.backgroundStorms);
        int rows = Mathf.RoundToInt((s.backgroundCount - storms) * RowShare);

        // As maiores primeiro: escolhem lugar com o céu ainda vazio.
        for (int i = 0; i < s.backgroundCount; i++)
        {
            if (i < storms) Add(StormWidth, StormHeight, 0.45f, 0.3f, 0.35f, AddStorm);
            else if (i < s.backgroundCount - rows) Add(HillWidth, HillHeight, 0.7f, 0.15f, 0.15f, AddHill);
            else Add(RowLength, RowHeight, 0.35f, 0.1f, 0.1f, AddRow);
        }
        clouds.AddRange(placed);

        void Add(Vector2 width, Vector2 tall, float solid, float darkness, float minCoverage, Shape shape)
        {
            float size = CloudType.Range(rng, 0f, 1f);
            float radius = Mathf.Lerp(width.x, width.y, size * size) * s.backgroundSize; // poucas bem grandes
            float height = Mathf.Lerp(tall.x, tall.y, CloudType.Range(rng, 0f, 1f)) * s.backgroundSize;
            float area = s.backgroundReach / VisibleArea;
            float altitude = s.deckAltitude + s.deckThickness * 0.35f; // a base fica escondida na camada
            var cloud = new CloudShape
            {
                slot = CloudLayout.PickSlot(rng, placed, radius, area),
                area = area,
                isBackdrop = true,
                radius = radius,
                height = height,
                baseAltitude = new Vector2(altitude, altitude + 150f),
                minCoverage = minCoverage,
                darkness = darkness,
                solidFraction = solid,
                baseFade = Mathf.Min(height * 0.12f, 500f),
                firstPuff = puffs.Count
            };
            shape(rng, radius, height, puffs);
            CloudLayout.Close(ref cloud, puffs);
            placed.Add(cloud);
        }
    }

    delegate void Shape(System.Random rng, float radius, float height, List<CloudPuff> puffs);

    // Uma fila comprida de montinhos encostados, com altos e baixos.
    static void AddRow(System.Random rng, float radius, float height, List<CloudPuff> puffs)
    {
        const int Count = 7;
        float wave = CloudType.Range(rng, 0f, 6.28f), bends = CloudType.Range(rng, 4f, 7f);
        for (int i = 0; i < Count; i++)
        {
            float along = (i + CloudType.Range(rng, 0.2f, 0.8f)) / Count * 2f - 1f;
            float rise = 0.6f + 0.4f * Mathf.Sin(wave + along * bends);
            float tall = height * rise * Mathf.Lerp(1f, 0.45f, along * along) * CloudType.Range(rng, 0.8f, 1.15f);
            var foot = new Vector3(along, 0f, 0.15f * Mathf.Sin(wave + along * 2.5f)) * (radius * 0.85f);
            AddHeap(rng, foot, Mathf.Max(tall * 0.6f, radius * 0.2f), tall, puffs);
        }
    }

    // Um pico fora do centro, que desce em encostas irregulares até a borda.
    static void AddHill(System.Random rng, float radius, float height, List<CloudPuff> puffs)
    {
        const int Count = 9;
        float turn = CloudType.Range(rng, 0f, 6.28f);
        Vector3 peak = Around(CloudType.Range(rng, 0f, 6.28f), radius * 0.22f);
        for (int i = 0; i < Count; i++)
        {
            float away = Mathf.Sqrt(i / (Count - 1f));
            float tall = height * Mathf.Lerp(1f, 0.2f, Mathf.SmoothStep(0f, 1f, away)) * (i == 0 ? 1f : CloudType.Range(rng, 0.7f, 1.15f));
            Vector3 foot = peak * (1f - away) + Around(turn + i * 2.39996f, radius * 0.68f * away);
            AddHeap(rng, foot, radius * Mathf.Lerp(0.42f, 0.27f, away), tall, puffs);
        }
    }

    // Tronco largo e torto, que se abre aos poucos em um topo chato e comprido, com morros baixos no pé.
    static void AddStorm(System.Random rng, float radius, float height, List<CloudPuff> puffs)
    {
        const int Levels = 5, AroundLevel = 3, AnvilPuffs = 14;
        Vector3 lean = Around(CloudType.Range(rng, 0f, 6.28f), radius * 0.2f);
        for (int level = 0; level < Levels; level++)
        {
            float up = level / (Levels - 1f);
            // Larga no pé, mais fina no meio e de novo larga embaixo da bigorna.
            float trunk = radius * (0.34f + 0.16f * (1f - up) * (1f - up) + 0.2f * up * up * up) * CloudType.Range(rng, 0.88f, 1.12f);
            for (int i = 0; i < AroundLevel; i++)
            {
                float size = radius * CloudType.Range(rng, 0.28f, 0.36f);
                float flatness = Mathf.Lerp(0.95f, 0.6f, up * up);
                Vector3 place = lean * up + Around(level * 0.8f + i * 2.0944f + CloudType.Range(rng, -0.4f, 0.4f), trunk * CloudType.Range(rng, 0.45f, 0.75f));
                place.y = Mathf.Lerp(size * 0.4f, height * 0.94f - size * flatness * 0.8f, up) + CloudType.Range(rng, -0.12f, 0.12f) * size * (1f - up);
                puffs.Add(CloudType.CreatePuff(rng, place, size, flatness, true));
            }
        }

        // Todos encostam na mesma altura: é o que deixa o topo reto. A borda é mais fina.
        for (int i = 0; i < AnvilPuffs; i++)
        {
            float outward = Mathf.Sqrt((i + 0.5f) / AnvilPuffs);
            float size = radius * Mathf.Lerp(0.52f, 0.38f, outward) * CloudType.Range(rng, 0.9f, 1.1f);
            float flatness = Mathf.Lerp(0.34f, 0.2f, outward);
            Vector3 place = lean * (1f + outward) + Around(i * 2.39996f, radius * 0.78f * outward);
            place.y = height - size * flatness * 0.75f;
            puffs.Add(CloudType.CreatePuff(rng, place, size, flatness, true));
        }

        for (int i = 0; i < 4; i++)
        {
            float away = CloudType.Range(rng, 0.4f, 0.85f);
            AddHeap(rng, Around(i * 1.5708f + CloudType.Range(rng, -0.4f, 0.4f), radius * away), radius * CloudType.Range(rng, 0.14f, 0.2f),
                    height * Mathf.Lerp(0.38f, 0.12f, away), puffs);
        }
    }

    // Um monte: tufos empilhados sem falha da base plana até o topo, e dois gomos menores que só existem de perto.
    static void AddHeap(System.Random rng, Vector3 foot, float size, float top, List<CloudPuff> puffs)
    {
        size = Mathf.Min(Mathf.Max(size, top * 0.3f), top * 0.8f);
        float highest = top - size * 0.75f, lowest = Mathf.Min(size * 0.3f, highest);
        int levels = 1 + Mathf.CeilToInt((highest - lowest) / (size * 0.95f));
        for (int i = 0; i < levels; i++)
        {
            float up = levels == 1 ? 1f : i / (levels - 1f);
            Vector3 sway = Around(CloudType.Range(rng, 0f, 6.28f), size * 0.2f);
            puffs.Add(CloudType.CreatePuff(rng, foot + sway + Vector3.up * Mathf.Lerp(lowest, highest, up), size * Mathf.Lerp(1.2f, 1f, up), 0.9f, true));
        }

        float turn = CloudType.Range(rng, 0f, 6.28f);
        for (int i = 0; i < 2; i++)
        {
            Vector3 side = Around(turn + i * CloudType.Range(rng, 2f, 4f), size * 0.5f);
            side.y = highest + size * CloudType.Range(rng, -0.1f, 0.35f);
            puffs.Add(CloudType.CreatePuff(rng, foot + side, size * CloudType.Range(rng, 0.4f, 0.6f), 0.9f, false));
        }
    }

    static Vector3 Around(float angle, float distance) => new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
}
