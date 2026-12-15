using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Calcula uma única vez, no editor, a luz dentro de tufos volumétricos e grava em textura.
/// O jogo só lê o resultado: nada de ray marching no celular.
/// Atlas: R/G = diferença de luz direita-esquerda / cima-baixo, B = luz média, A = opacidade.
/// </summary>
public static class CloudTextureBaker
{
    const string Folder = "Assets/Shaders/Clouds";
    const int Grid = 128;       // resolução do volume
    const int TileSize = 256;   // 4 tufos em um atlas 512x512
    const int DetailSize = 128;
    const int VolumeSize = 64;
    const float Fill = 0.85f;   // aproxima o tufo da borda do quad: cada pixel vazio custa o mesmo que um cheio
    const float Extinction = 9f;

    [MenuItem("FSIM/Nuvens/Gerar texturas")]
    public static void Bake()
    {
        int atlasSize = TileSize * 2;
        var atlas = new Color[atlasSize * atlasSize];
        for (int variant = 0; variant < 4; variant++)
            BakePuff(variant, atlas, atlasSize);

        Save("CloudPuffAtlas.png", atlas, atlasSize, TextureWrapMode.Clamp, true);
        Save("CloudDetail.png", BakeDetail(), DetailSize, TextureWrapMode.Repeat, false);
    }

    /// <summary>Ruído 3D das nuvens volumétricas: bolhas de vários tamanhos que emendam em todas as direções.</summary>
    [MenuItem("FSIM/Nuvens/Gerar ruído volumétrico")]
    public static void BakeVolume()
    {
        var values = new float[VolumeSize * VolumeSize * VolumeSize];
        Parallel.For(0, VolumeSize, z =>
        {
            for (int y = 0; y < VolumeSize; y++)
                for (int x = 0; x < VolumeSize; x++)
                {
                    float u = (x + 0.5f) / VolumeSize, v = (y + 0.5f) / VolumeSize, w = (z + 0.5f) / VolumeSize;
                    // Entortar as coordenadas e variar a força das bolhas desfaz as células de tamanho igual.
                    float du = (Smooth(u, v, w, 4, 11) - 0.5f) * 0.22f, dv = (Smooth(u, v, w, 4, 23) - 0.5f) * 0.22f, dw = (Smooth(u, v, w, 4, 37) - 0.5f) * 0.22f;
                    float n = (Smooth(u, v, w, 3, 51) - 0.5f) * 0.9f + (Smooth(u, v, w, 6, 67) - 0.5f) * 0.45f, amplitude = 0.4f;
                    for (int period = 4; period <= 24; period = period * 2 - 1)
                    {
                        float d = Worley(Mathf.Repeat(u + du, 1f) * period, Mathf.Repeat(v + dv, 1f) * period, Mathf.Repeat(w + dw, 1f) * period, period);
                        n += (1f - d * d) * amplitude;
                        amplitude *= 0.55f;
                    }
                    values[x + (y + z * VolumeSize) * VolumeSize] = n;
                }
        });

        // Distribuição uniforme: o controle de cobertura responde por igual do começo ao fim.
        var order = new int[values.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        System.Array.Sort((float[])values.Clone(), order);
        var bytes = new byte[values.Length];
        for (int i = 0; i < order.Length; i++) bytes[order[i]] = (byte)(i * 255L / (order.Length - 1));

        var texture = new Texture3D(VolumeSize, VolumeSize, VolumeSize, TextureFormat.R8, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        texture.SetPixelData(bytes, 0);
        texture.Apply(true, true);

        string path = $"{Folder}/CloudVolumeNoise.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
        if (existing) EditorUtility.CopySerialized(texture, existing); // mantém a referência do material
        else AssetDatabase.CreateAsset(texture, path);
        AssetDatabase.SaveAssets();
    }

    static void BakePuff(int variant, Color[] atlas, int atlasSize)
    {
        var density = new float[Grid * Grid * Grid];
        Parallel.For(0, Grid, z =>
        {
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                    density[Index(x, y, z)] = Density(ToUnit(x), ToUnit(y), ToUnit(z), variant * 37.7f);
        });

        // Quanto de nuvem a luz atravessa até cada ponto, vinda de cada lado.
        float[] right = Accumulate(density, 0, true), left = Accumulate(density, 0, false);
        float[] top = Accumulate(density, 1, true), bottom = Accumulate(density, 1, false);
        float[] front = Accumulate(density, 2, true);

        int originX = variant % 2 * TileSize, originY = variant / 2 * TileSize;
        Parallel.For(0, TileSize, py =>
        {
            for (int px = 0; px < TileSize; px++)
            {
                float gx = (px + 0.5f) / TileSize * Grid - 0.5f, gy = (py + 0.5f) / TileSize * Grid - 0.5f;
                float transmittance = 1f, r = 0, l = 0, t = 0, b = 0, f = 0;
                for (int z = Grid - 1; z >= 0 && transmittance > 0.002f; z--)
                {
                    float d = Sample(density, gx, gy, z);
                    if (d <= 0f) continue;
                    float step = Mathf.Exp(-d * Extinction * 2f / Grid);
                    float w = transmittance * (1f - step);
                    r += w * Scatter(Sample(right, gx, gy, z));
                    l += w * Scatter(Sample(left, gx, gy, z));
                    t += w * Scatter(Sample(top, gx, gy, z));
                    b += w * Scatter(Sample(bottom, gx, gy, z));
                    f += w * Scatter(Sample(front, gx, gy, z));
                    transmittance *= step;
                }

                float alpha = 1f - transmittance;
                float ux = (px + 0.5f) / TileSize * 2f - 1f, uy = (py + 0.5f) / TileSize * 2f - 1f;
                // Fora do tufo usa uma esfera lisa, para os mips não puxarem cor errada para a borda.
                var pixel = new Color(0.5f + ux * 0.3f, 0.5f + uy * 0.3f, 0.75f, 0f);
                if (alpha > 0.004f)
                {
                    float inv = 1f / alpha;
                    var lit = new Color(0.5f + (r - l) * inv * 0.5f, 0.5f + (t - b) * inv * 0.5f,
                                        ((r + l + t + b) * 0.15f + f * 0.4f) * inv, alpha);
                    pixel = Color.Lerp(pixel, lit, Mathf.Clamp01(alpha * 8f));
                    pixel.a = alpha;
                }
                atlas[(originY + py) * atlasSize + originX + px] = pixel;
            }
        });
    }

    // Beer + um segundo termo mais fraco que imita os múltiplos rebotes da luz na nuvem.
    static float Scatter(float depth) => 0.65f * Mathf.Exp(-depth * Extinction * 0.55f) + 0.35f * Mathf.Exp(-depth * Extinction * 0.1f);

    static float Density(float x, float y, float z, float seed)
    {
        float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.98f, 0.9f, Mathf.Sqrt(x * x + y * y + z * z)));
        if (edge <= 0f) return 0f;
        x *= Fill; y *= Fill; z *= Fill;
        float radius = Mathf.Sqrt(x * x + y * y + z * z);

        // Bolhas invertidas (Worley) dão o aspecto de couve-flor.
        float billow = 0f, amplitude = 0.55f, frequency = 2.3f;
        for (int o = 0; o < 4; o++)
        {
            billow += (1f - Worley(x * frequency + seed, y * frequency + seed * 1.3f, z * frequency + seed * 0.7f, 0)) * amplitude;
            amplitude *= 0.5f;
            frequency *= 2.1f;
        }
        float shape = 1.12f - radius - (1f - billow) * 1.05f;
        return Mathf.Clamp01(shape * 4f) * edge;
    }

    static Color[] BakeDetail()
    {
        var pixels = new Color[DetailSize * DetailSize];
        for (int y = 0; y < DetailSize; y++)
            for (int x = 0; x < DetailSize; x++)
            {
                float u = (x + 0.5f) / DetailSize, v = (y + 0.5f) / DetailSize, n = 0f, amplitude = 0.55f;
                for (int period = 4; period <= 32; period *= 2)
                {
                    n += Worley(u * period, v * period, 0.5f, period) * amplitude;
                    amplitude *= 0.5f;
                }
                pixels[y * DetailSize + x] = new Color(n, n, n, 1f);
            }
        return pixels;
    }

    // Ruído suave entre 0 e 1 que emenda nas bordas. u, v, w entre 0 e 1.
    static float Smooth(float u, float v, float w, int period, int seed)
    {
        float x = u * period, y = v * period, z = w * period;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
        float fx = Mathf.SmoothStep(0f, 1f, x - ix), fy = Mathf.SmoothStep(0f, 1f, y - iy), fz = Mathf.SmoothStep(0f, 1f, z - iz);
        float sum = 0f;
        for (int c = 0; c < 8; c++)
        {
            int dx = c & 1, dy = c >> 1 & 1, dz = c >> 2;
            uint h = Hash((ix + dx) % period + seed * 131, (iy + dy) % period + seed * 17, (iz + dz) % period + seed);
            sum += (h & 0xFFFF) / 65535f * (dx == 1 ? fx : 1f - fx) * (dy == 1 ? fy : 1f - fy) * (dz == 1 ? fz : 1f - fz);
        }
        return sum;
    }

    // Distância até o ponto aleatório mais próximo. period > 0 faz o padrão emendar.
    static float Worley(float x, float y, float z, int period)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
        float best = 1f;
        for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                    int hx = period > 0 ? (cx + period) % period : cx, hy = period > 0 ? (cy + period) % period : cy;
                    int hz = period > 0 ? (cz + period) % period : cz;
                    uint h = Hash(hx, hy, hz);
                    float ox = cx + (h & 1023) / 1023f - x;
                    float oy = cy + (h >> 10 & 1023) / 1023f - y;
                    float oz = cz + (h >> 20 & 1023) / 1023f - z;
                    best = Mathf.Min(best, ox * ox + oy * oy + oz * oz);
                }
        return Mathf.Sqrt(best);
    }

    static uint Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u;
            h = (h ^ h >> 13) * 1274126177u;
            h = (h ^ h >> 16) * 2246822519u;
            return h ^ h >> 15;
        }
    }

    static float[] Accumulate(float[] density, int axis, bool fromPositive)
    {
        var result = new float[density.Length];
        int stride = axis == 0 ? 1 : axis == 1 ? Grid : Grid * Grid;
        int strideA = axis == 0 ? Grid : 1, strideB = axis == 2 ? Grid : Grid * Grid;
        Parallel.For(0, Grid, b =>
        {
            for (int a = 0; a < Grid; a++)
            {
                float sum = 0f;
                for (int i = 0; i < Grid; i++)
                {
                    int index = a * strideA + b * strideB + (fromPositive ? Grid - 1 - i : i) * stride;
                    result[index] = sum;
                    sum += density[index] * 2f / Grid;
                }
            }
        });
        return result;
    }

    static int Index(int x, int y, int z) => x + (y + z * Grid) * Grid;
    static float ToUnit(int i) => (i + 0.5f) / Grid * 2f - 1f;

    static float Sample(float[] volume, float x, float y, int z)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, Grid - 2), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, Grid - 2);
        float fx = Mathf.Clamp01(x - x0), fy = Mathf.Clamp01(y - y0);
        int i = Index(x0, y0, z);
        return Mathf.Lerp(Mathf.Lerp(volume[i], volume[i + 1], fx), Mathf.Lerp(volume[i + Grid], volume[i + Grid + 1], fx), fy);
    }

    static void Save(string name, Color[] pixels, int size, TextureWrapMode wrap, bool alpha)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        texture.SetPixels(pixels);
        string path = $"{Folder}/{name}";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false; // são dados, não cor
        importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.alphaIsTransparency = false;
        importer.wrapMode = wrap;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.CompressedHQ; // blocos apareceriam de perto
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = size, format = alpha ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6
        });
        importer.SaveAndReimport();
    }
}
