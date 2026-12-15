using System;
using UnityEngine;

/// <summary>
/// O brilho de todas as cidades em volta da câmera, visto de cima, em uma textura pequena. As nuvens só consultam esta textura,
/// então a quantidade de cidades não pesa no desenho. Ela é refeita quando uma cidade muda ou quando a câmera anda bastante.
/// </summary>
public class CloudCityMap
{
    const int Size = 256;
    const double Span = 320000.0;    // lado do mapa, em metros
    const double Step = 20000.0;     // o mapa acompanha a câmera em saltos deste tamanho
    const float Texel = (float)(Span / Size);
    const float FadeStart = 0.8f;    // parte do mapa em que as cidades começam a sumir, para não surgirem de repente
    const float Brightness = 0.35f;  // quanto vale "intensity" = 1

    // Altura do sol em que as cidades apagam e acendem: 0 = no horizonte, 1 = a pino.
    const float FullDay = 0.12f, FullNight = -0.08f;

    static readonly int MapId = Shader.PropertyToID("_CityLights");
    static readonly int SpaceId = Shader.PropertyToID("_CitySpace");

    // Duas texturas: Scene e Game abertas ao mesmo tempo, em lugares distantes, não disputam a mesma.
    class Slot
    {
        public Texture2D texture;
        public long cellX, cellZ;
        public int content;
    }

    readonly Slot[] slots = { new Slot(), new Slot() };
    readonly Color[] sums = new Color[Size * Size];
    readonly ushort[] pixels = new ushort[Size * Size * 4];
    int last;

    public void Release()
    {
        foreach (Slot slot in slots)
        {
            if (slot.texture) UnityEngine.Object.DestroyImmediate(slot.texture);
            slot.texture = null;
        }
    }

    /// <param name="camera">Posição da câmera no mundo.</param>
    /// <param name="origin">Origem do céu no mundo. Anda junto com as cidades quando a origem flutuante salta.</param>
    public void Update(Vector3 camera, Vector3 origin, Color sunColor, Vector3 sunDirection, MaterialPropertyBlock block)
    {
        float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FullNight, FullDay, sunDirection.y)) * Mathf.Clamp01(sunColor.maxColorComponent * 4f);
        float night = 1f - day;
        if (CloudCityLight.Active.Count == 0 || night <= 0.002f)
        {
            block.SetTexture(MapId, Texture2D.blackTexture);
            block.SetVector(SpaceId, Vector4.zero);
            return;
        }

        double x = (double)camera.x - origin.x, z = (double)camera.z - origin.z;
        long cellX = (long)Math.Round(x / Step), cellZ = (long)Math.Round(z / Step);
        int content = Fingerprint(origin);

        if (!IsReady(slots[last], cellX, cellZ, content)) last = 1 - last;
        Slot slot = slots[last];
        if (!IsReady(slot, cellX, cellZ, content))
        {
            (slot.cellX, slot.cellZ, slot.content) = (cellX, cellZ, content);
            Paint(slot, origin);
        }

        block.SetTexture(MapId, slot.texture);
        block.SetVector(SpaceId, new Vector4(0.5f + (float)((x - cellX * Step) / Span), 0.5f + (float)((z - cellZ * Step) / Span), (float)(1.0 / Span), night));
    }

    static bool IsReady(Slot slot, long cellX, long cellZ, int content) =>
        slot.texture && slot.cellX == cellX && slot.cellZ == cellZ && slot.content == content;

    // Muda quando alguma cidade é movida ou ajustada. A posição é arredondada: o salto da origem flutuante traz erros de centímetros.
    static int Fingerprint(Vector3 origin)
    {
        var hash = new HashCode();
        foreach (CloudCityLight city in CloudCityLight.Active)
        {
            Vector3 place = city.transform.position - origin;
            hash.Add(Mathf.RoundToInt(place.x / 50f));
            hash.Add(Mathf.RoundToInt(place.z / 50f));
            hash.Add(city.radius);
            hash.Add(city.intensity);
            hash.Add(city.variation);
            hash.Add(city.color);
        }
        return hash.ToHashCode();
    }

    void Paint(Slot slot, Vector3 origin)
    {
        Array.Clear(sums, 0, sums.Length);
        double cornerX = slot.cellX * Step - Span * 0.5, cornerZ = slot.cellZ * Step - Span * 0.5;
        foreach (CloudCityLight city in CloudCityLight.Active)
        {
            Vector3 place = city.transform.position - origin;
            AddCity(city, (float)(place.x - cornerX), (float)(place.z - cornerZ));
        }

        for (int i = 0; i < sums.Length; i++)
        {
            pixels[i * 4] = Mathf.FloatToHalf(sums[i].r);
            pixels[i * 4 + 1] = Mathf.FloatToHalf(sums[i].g);
            pixels[i * 4 + 2] = Mathf.FloatToHalf(sums[i].b);
        }
        if (!slot.texture)
            slot.texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true)
            {
                name = "CloudCityMap", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
        slot.texture.SetPixelData(pixels, 0);
        slot.texture.Apply(false);
    }

    // x e z: centro da cidade, em metros, a partir do canto do mapa.
    void AddCity(CloudCityLight city, float x, float z)
    {
        float radius = Mathf.Max(city.radius, Texel * 1.5f); // menor que isto, cairia entre os pontos do mapa
        Color color = city.color.linear * (city.intensity * Brightness);
        int firstX = Mathf.Max(1, Mathf.CeilToInt((x - radius) / Texel)), lastX = Mathf.Min(Size - 2, Mathf.FloorToInt((x + radius) / Texel));
        int firstZ = Mathf.Max(1, Mathf.CeilToInt((z - radius) / Texel)), lastZ = Mathf.Min(Size - 2, Mathf.FloorToInt((z + radius) / Texel));

        for (int pz = firstZ; pz <= lastZ; pz++)
            for (int px = firstX; px <= lastX; px++)
            {
                float dx = ((px + 0.5f) * Texel - x) / radius, dz = ((pz + 0.5f) * Texel - z) / radius;
                float edge = 1f - (dx * dx + dz * dz);
                if (edge <= 0f) continue;

                float districts = Mathf.PerlinNoise(100f + dx * 3.5f, 100f + dz * 3.5f);
                float light = edge * edge * Mathf.Lerp(1f, districts * 1.6f, city.variation);
                sums[pz * Size + px] += color * (light * MapFade(px, pz));
            }
    }

    static float MapFade(int x, int z)
    {
        float fromCenter = new Vector2(x - Size * 0.5f, z - Size * 0.5f).magnitude / (Size * 0.5f);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, 0.98f, fromCenter));
    }
}
