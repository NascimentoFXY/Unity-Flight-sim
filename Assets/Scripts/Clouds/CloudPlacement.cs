using System;
using UnityEngine;

/// <summary>Onde e como uma nuvem está agora, em relação à câmera.</summary>
public struct CloudState
{
    public Vector3 toCloud;
    public float cos, sin;   // rotação em torno do eixo vertical
    public float scale;
    public float opacity;    // 0 = não desenhar

    public Vector3 ToPuff(in CloudPuff puff) => toCloud + scale * new Vector3(
        puff.offset.x * cos - puff.offset.z * sin,
        puff.offset.y,
        puff.offset.x * sin + puff.offset.z * cos);
}

/// <summary>
/// Espalha as nuvens por um mundo infinito. Quando a câmera se afasta, cada nuvem reaparece do outro lado da área,
/// mas em um novo "endereço": com outra posição, rotação, altitude, tamanho e chance de existir. Por isso o céu não se repete.
/// Tudo depende só da seed e do endereço, então todos os clientes chegam ao mesmo resultado.
/// </summary>
public class CloudPlacement
{
    const float CoverageSoftness = 0.15f; // faixa de cobertura em que uma nuvem nasce aos poucos

    const float TrueDistance = 0.4f;      // parte do alcance em que as nuvens estão na distância verdadeira (ver Stretch)

    struct Resident
    {
        public bool valid;
        public long cellX, cellZ;
        public double x, z;
        public float altitude, cos, sin, scale, threshold;
        public float presence, currentScale; // dependem da cobertura
        public float solidRadius, top, volume;
        public float swallowed;              // 1 = está dentro de uma nuvem maior
    }

    public readonly CloudState[] states;
    /// <summary>Verdadeiro se, no último Update, alguma nuvem apareceu, sumiu ou mudou de endereço.</summary>
    public bool VisibilityChanged { get; private set; }

    readonly CloudSettings settings;
    readonly CloudLayout layout;
    readonly Resident[] residents;
    float lastCoverage = -1f;

    public CloudPlacement(CloudSettings settings, CloudLayout layout)
    {
        this.settings = settings;
        this.layout = layout;
        residents = new Resident[layout.clouds.Length];
        states = new CloudState[layout.clouds.Length];
    }

    static float Jitter(float area) => area * 0.06f;
    /// <summary>Distância em que as nuvens já sumiram. Precisa ser menor que a distância mínima em que trocam de lado.</summary>
    static float FadeEnd(float area) => area * 0.5f - Jitter(area);

    /// <summary>
    /// Quantas vezes mais longe desenhar a nuvem. Perto, 1: ela está onde parece estar. Dali até o fim da área a distância estica até quase
    /// o infinito, então a nuvem nasce como um ponto na linha do horizonte e cresce com a aproximação, em vez de surgir pronta no céu.
    /// </summary>
    static float Stretch(float distance, float fadeEnd)
    {
        float start = fadeEnd * TrueDistance;
        if (distance <= start) return 1f;
        float t = Mathf.Min((distance - start) / (fadeEnd - start), 0.97f);
        return (start + (fadeEnd - start) * t / (1f - t)) / distance;
    }

    /// <param name="x">Câmera no espaço do céu. Em double, para não tremer longe da origem.</param>
    public void Update(double x, float y, double z, float coverage)
    {
        VisibilityChanged = false;
        bool rearranged = coverage != lastCoverage;

        for (int i = 0; i < residents.Length; i++)
        {
            ref Resident r = ref residents[i];
            Vector2 slot = layout.clouds[i].slot;
            double area = layout.clouds[i].area;
            long cellX = (long)Math.Round((x - slot.x) / area), cellZ = (long)Math.Round((z - slot.y) / area);
            if (r.valid && r.cellX == cellX && r.cellZ == cellZ) continue;
            r = Settle(i, cellX, cellZ);
            rearranged = true;
        }

        if (rearranged)
        {
            Arrange(coverage);
            lastCoverage = coverage;
            VisibilityChanged = true;
        }

        for (int i = 0; i < states.Length; i++)
        {
            ref Resident r = ref residents[i];
            var state = new CloudState { toCloud = new Vector3((float)(r.x - x), r.altitude - y, (float)(r.z - z)), cos = r.cos, sin = r.sin };
            if (r.presence > 0f && r.swallowed < 1f)
            {
                float distance = Mathf.Sqrt(state.toCloud.x * state.toCloud.x + state.toCloud.z * state.toCloud.z);
                state.scale = r.currentScale;
                float fadeEnd = FadeEnd(layout.clouds[i].area);
                state.opacity = Mathf.Clamp01(r.presence * 2f) * (1f - r.swallowed) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeEnd * 0.94f, fadeEnd, distance)));
                float stretch = Stretch(distance, fadeEnd);
                state.toCloud.x *= stretch;
                state.toCloud.z *= stretch;
            }

            bool visible = state.opacity > 0f;
            VisibilityChanged |= visible != states[i].opacity > 0f;
            states[i] = state;
        }
    }

    // Só roda quando a cobertura muda ou alguma nuvem troca de endereço.
    void Arrange(float coverage)
    {
        float growth = Mathf.Lerp(1f, settings.overcastGrowth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, coverage)));
        for (int i = 0; i < residents.Length; i++)
        {
            ref Resident r = ref residents[i];
            r.presence = Mathf.Clamp01((coverage * (1f + CoverageSoftness) - r.threshold) / CoverageSoftness);
            r.currentScale = r.scale * (layout.clouds[i].isBackdrop ? 1f : growth) * Mathf.Lerp(0.6f, 1f, r.presence);
            r.swallowed = 0f;
            CloudShape cloud = layout.clouds[i];
            r.solidRadius = cloud.radius * cloud.solidFraction * r.currentScale;
            r.top = r.altitude + cloud.height * r.currentScale;
            r.volume = r.solidRadius * r.solidRadius * (r.top - r.altitude);
        }

        for (int a = 0; a < residents.Length; a++)
        {
            if (residents[a].presence <= 0f) continue;
            for (int b = a + 1; b < residents.Length; b++)
            {
                if (residents[b].presence <= 0f) continue;
                if (residents[a].volume >= residents[b].volume) Swallow(ref residents[a], ref residents[b]);
                else Swallow(ref residents[b], ref residents[a]);
            }
        }
    }

    // Uma nuvem com o centro dentro de outra maior apareceria como um pedaço solto por cima dela.
    static void Swallow(ref Resident host, ref Resident guest)
    {
        double dx = host.x - guest.x, dz = host.z - guest.z, reach = host.solidRadius * 1.1f;
        if (dx * dx + dz * dz >= reach * reach) return; // longe: é o caso de quase todos os pares

        float guestMiddle = (guest.altitude + guest.top) * 0.5f;
        if (guestMiddle < host.altitude || guestMiddle > host.top) return;

        float distance = (float)Math.Sqrt(dx * dx + dz * dz);
        float depth = Mathf.InverseLerp(1.1f, 0.8f, distance / host.solidRadius) * Mathf.Clamp01(host.presence * 2f);
        guest.swallowed = Mathf.Max(guest.swallowed, depth);
    }

    Resident Settle(int index, long cellX, long cellZ)
    {
        CloudShape cloud = layout.clouds[index];
        uint h = Hash(Hash(Hash((uint)settings.seed, (uint)index), (uint)cellX), (uint)cellZ);

        var r = new Resident { valid = true, cellX = cellX, cellZ = cellZ };
        r.x = cloud.slot.x + cellX * (double)cloud.area + (Next(ref h) * 2f - 1f) * Jitter(cloud.area);
        r.z = cloud.slot.y + cellZ * (double)cloud.area + (Next(ref h) * 2f - 1f) * Jitter(cloud.area);
        r.altitude = Mathf.Lerp(cloud.baseAltitude.x, cloud.baseAltitude.y, Next(ref h));
        float yaw = Next(ref h) * Mathf.PI * 2f;
        r.cos = Mathf.Cos(yaw);
        r.sin = Mathf.Sin(yaw);

        // O ruído é lido na posição final, então grupos e clareiras atravessam as bordas da área sem emenda.
        float cluster = ClusterNoise(r.x, r.z);
        r.scale = Mathf.Lerp(0.8f, 1.2f, Next(ref h)) * Mathf.Lerp(1f, Mathf.Lerp(0.75f, 1.2f, cluster), settings.clustering);
        float rarity = Mathf.Lerp(Next(ref h), 1f - cluster, settings.clustering);
        // A mistura se concentra no meio; esticar devolve uma resposta gradual ao controle de cobertura.
        rarity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, rarity));
        rarity = Mathf.Pow(rarity, 1.7f); // céu bem povoado já com cobertura média
        r.threshold = Mathf.Lerp(cloud.minCoverage, 1f, rarity);
        return r;
    }

    float ClusterNoise(double x, double z)
    {
        // O Perlin da Unity se espelha em zero e repete a cada 256: o módulo mantém a leitura dentro do trecho válido.
        float offset = (settings.seed & 255) * 0.731f;
        double f = 1.0 / settings.clusterSize;
        float large = Mathf.PerlinNoise(Repeat(x * f + offset), Repeat(z * f + offset * 1.7f));
        float small = Mathf.PerlinNoise(Repeat(x * f * 2.7 + offset * 2.3f), Repeat(z * f * 2.7 + offset * 0.4f));
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.78f, large * 0.7f + small * 0.3f));
    }

    static float Repeat(double v) => (float)(v - Math.Floor(v / 256.0) * 256.0);

    static uint Hash(uint a, uint b)
    {
        unchecked
        {
            uint h = (a ^ b * 2654435769u) * 2246822519u;
            h = (h ^ h >> 13) * 3266489917u;
            return h ^ h >> 16;
        }
    }

    static float Next(ref uint state)
    {
        state = Hash(state, 0x9E3779B9u);
        return (state & 0xFFFFFF) / 16777216f;
    }
}
