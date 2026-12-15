using UnityEngine;

/// <summary>
/// Os ruídos do Shader Graph prontos em texturas que se repetem: ler é muito mais barato do que calcular em cada pixel.
/// Perto da origem do mundo as manchas caem no mesmo lugar dos materiais originais.
/// </summary>
public static class SimpleNoise
{
    const int Cells = 128; // quadrados até repetir. Igual ao NOISE_CELLS do SimpleSurface.hlsl
    const int PixelsPerCell = 4;
    const int Size = Cells * PixelsPerCell;
    const float SlopeRange = 2.5f; // maior inclinação guardada. Igual ao SLOPE_RANGE do SimpleSurface.hlsl

    /// <summary>O nó "Simple Noise".</summary>
    public static Texture2D CreateValue()
    {
        var values = new float[Size * Size];
        for (int octave = 0; octave < 3; octave++) AddOctave(values, Cells >> octave, 0.125f * (1 << octave));

        var pixels = new byte[values.Length];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = ToByte(values[i]);
        return ToTexture(pixels, TextureFormat.R8);
    }

    /// <summary>O nó "Gradient Noise". Vermelho e verde: inclinação em x e y. Azul: altura.</summary>
    public static Texture2D CreateGradient()
    {
        var directions = new Vector2[Cells * Cells];
        for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
            {
                float hash = Hash(Centered(x, Cells), Centered(y, Cells));
                directions[y * Cells + x] = new Vector2(hash - Mathf.Floor(hash + 0.5f), Mathf.Abs(hash) - 0.5f).normalized;
            }

        var pixels = new byte[Size * Size * 4];
        for (int y = 0, i = 0; y < Size; y++)
        {
            int row = y / PixelsPerCell * Cells, nextRow = (y / PixelsPerCell + 1) % Cells * Cells;
            float fy = (y % PixelsPerCell + 0.5f) / PixelsPerCell;
            float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f), dv = 30f * fy * fy * (fy - 1f) * (fy - 1f);
            for (int x = 0; x < Size; x++, i += 4)
            {
                int column = x / PixelsPerCell, next = (column + 1) % Cells;
                float fx = (x % PixelsPerCell + 0.5f) / PixelsPerCell;
                float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), du = 30f * fx * fx * (fx - 1f) * (fx - 1f);

                Vector2 a = directions[row + column], b = directions[row + next], c = directions[nextRow + column], d = directions[nextRow + next];
                float ha = a.x * fx + a.y * fy, hb = b.x * (fx - 1f) + b.y * fy;
                float hc = c.x * fx + c.y * (fy - 1f), hd = d.x * (fx - 1f) + d.y * (fy - 1f);
                float k = ha - hb - hc + hd;
                Vector2 slope = a + (b - a) * u + (c - a) * v + (a - b - c + d) * (u * v);
                slope.x += du * (hb - ha + k * v);
                slope.y += dv * (hc - ha + k * u);

                pixels[i] = ToByte(slope.x / SlopeRange * 0.5f + 0.5f);
                pixels[i + 1] = ToByte(slope.y / SlopeRange * 0.5f + 0.5f);
                pixels[i + 2] = ToByte(ha + u * (hb - ha) + v * (hc - ha) + u * v * k + 0.5f);
            }
        }
        return ToTexture(pixels, TextureFormat.RGBA32);
    }

    static void AddOctave(float[] values, int cells, float strength)
    {
        var corners = new float[cells * cells];
        for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
                corners[y * cells + x] = Hash(Centered(x, cells), Centered(y, cells)) * strength;

        int step = Size / cells;
        for (int y = 0; y < Size; y++)
        {
            int row = y / step * cells, nextRow = (y / step + 1) % cells * cells;
            float v = Smooth((y % step + 0.5f) / step);
            for (int x = 0; x < Size; x++)
            {
                int column = x / step, next = (column + 1) % cells;
                float u = Smooth((x % step + 0.5f) / step);
                values[y * Size + x] += Mathf.Lerp(Mathf.Lerp(corners[row + column], corners[row + next], u),
                                                   Mathf.Lerp(corners[nextRow + column], corners[nextRow + next], u), v);
            }
        }
    }

    static Texture2D ToTexture(byte[] pixels, TextureFormat format)
    {
        var texture = new Texture2D(Size, Size, format, true, true) { name = "SimpleNoise", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        texture.SetPixelData(pixels, 0);
        texture.Apply(true, true);
        return texture;
    }

    static byte ToByte(float value) => (byte)(Mathf.Clamp01(value) * 255f + 0.5f);

    // Metade dos quadrados fica do lado negativo, para coincidir com o original em volta da origem.
    static int Centered(int i, int cells) => i < cells / 2 ? i : i - cells;

    static float Smooth(float t) => t * t * (3f - 2f * t);

    // Hash_Tchou_2_1 da Unity, a mesma conta do Shader Graph.
    static float Hash(int x, int y)
    {
        unchecked
        {
            uint a = (uint)x, b = (uint)y;
            b ^= 1103515245u;
            a += b;
            a *= b;
            a ^= a >> 5;
            a *= 0x27d4eb2du;
            return (a >> 8) / (float)0x00ffffff;
        }
    }
}
