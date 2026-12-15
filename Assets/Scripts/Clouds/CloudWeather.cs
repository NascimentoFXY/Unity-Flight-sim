using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Mapa do tempo em volta da câmera: onde as nuvens volumétricas se juntam, onde há clareiras e quanto entortar o ruído 3D.
/// É calculado a partir de um mundo infinito, sem bloco que se repita; por isso as formações também não se repetem.
/// Quando a câmera anda, só as linhas novas são calculadas. Depende só da seed: igual em todos os clientes.
/// </summary>
public class CloudWeather
{
    public const int Size = 256;
    public const double Texel = 600.0; // metros
    public const double Span = Size * Texel;

    public Texture2D Texture { get; }
    /// <summary>Canto do trecho do mundo que está no mapa, em células.</summary>
    public long FirstX => firstX;
    public long FirstZ => firstZ;

    readonly int seed;
    readonly float zoneSize;
    long firstX, firstZ;
    bool empty = true;

    public CloudWeather(CloudSettings settings)
    {
        seed = settings.seed;
        zoneSize = settings.clearingSize;
        Texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true)
        {
            name = "CloudWeather", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
        };
    }

    public void Release()
    {
        if (Texture) UnityEngine.Object.DestroyImmediate(Texture);
    }

    /// <summary>O mapa já está pronto para este lugar, ou quase.</summary>
    public bool IsNear(double x, double z)
    {
        const long near = 20;
        return !empty && Math.Abs(First(x) - firstX) < near && Math.Abs(First(z) - firstZ) < near;
    }

    /// <param name="x">Câmera no espaço do céu.</param>
    public void Update(double x, double z)
    {
        long newX = First(x), newZ = First(z);
        if (!empty && newX == firstX && newZ == firstZ) return;

        new Fill
        {
            pixels = Texture.GetRawTextureData<half4>(),
            seed = seed, zoneSize = zoneSize, all = empty,
            firstX = newX, firstZ = newZ, oldX = firstX, oldZ = firstZ
        }.Schedule(Size, 8).Complete();

        (firstX, firstZ, empty) = (newX, newZ, false);
        Texture.Apply(false, false);
    }

    static long First(double position) => (long)Math.Floor(position / Texel) - Size / 2;

    // Uma linha do mapa por vez, em vários núcleos. Pula o que já estava calculado.
    [BurstCompile]
    struct Fill : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<half4> pixels;
        public int seed;
        public float zoneSize;
        public bool all;
        public long firstX, firstZ, oldX, oldZ;

        public void Execute(int i)
        {
            long cellZ = firstZ + i;
            bool rowReady = !all && cellZ >= oldZ && cellZ < oldZ + Size;
            int row = Wrap(cellZ) * Size;
            for (long cellX = firstX; cellX < firstX + Size; cellX++)
            {
                if (rowReady && cellX >= oldX && cellX < oldX + Size) continue;
                pixels[row + Wrap(cellX)] = Sample((cellX + 0.5) * Texel, (cellZ + 0.5) * Texel);
            }
        }

        half4 Sample(double x, double z)
        {
            // Deslocamento do ruído 3D, em metros. Na vertical é maior: troca a "fatia" do ruído, e com ela o desenho inteiro.
            float warpX = Noise(x, z, 34000, 1) * 6000f + Noise(x, z, 12000, 2) * 1500f + Noise(x, z, 3900, 10) * 800f;
            float warpY = Noise(x, z, 31000, 3) * 14000f + Noise(x, z, 13000, 4) * 3000f + Noise(x, z, 4300, 11) * 1200f;
            float warpZ = Noise(x, z, 37000, 5) * 6000f + Noise(x, z, 11000, 6) * 1500f + Noise(x, z, 3600, 12) * 800f;

            // Zonas cheias e clareiras, de -1 (vazio) a 1 (cheio), em três tamanhos.
            float zone = Noise(x, z, zoneSize, 7) * 0.55f + Noise(x, z, zoneSize * 0.39, 8) * 0.35f + Noise(x, z, zoneSize * 0.17, 9) * 0.25f;
            zone = math.smoothstep(-0.6f, 0.6f, zone) * 2f - 1f;

            return new half4(new float4(warpX, warpY, warpZ, zone));
        }

        // Ruído suave de -1 a 1 sobre uma grade infinita, com valores e inclinações sorteados em cada ponto.
        float Noise(double x, double z, double size, int channel)
        {
            // Cada canal olha a grade em outro ângulo: as direções da grade nunca se somam.
            math.sincos(channel * 0.7 + 0.35, out double sin, out double cos);
            double u = (x * cos - z * sin) / size, v = (x * sin + z * cos) / size;
            long iu = (long)math.floor(u), iv = (long)math.floor(v);
            float fu = (float)(u - iu), fv = (float)(v - iv);
            float su = fu * fu * fu * (fu * (fu * 6f - 15f) + 10f), sv = fv * fv * fv * (fv * (fv * 6f - 15f) + 10f);
            return math.lerp(
                math.lerp(Corner(iu, iv, fu, fv, channel), Corner(iu + 1, iv, fu - 1f, fv, channel), su),
                math.lerp(Corner(iu, iv + 1, fu, fv - 1f, channel), Corner(iu + 1, iv + 1, fu - 1f, fv - 1f, channel), su), sv);
        }

        float Corner(long iu, long iv, float du, float dv, int channel)
        {
            unchecked
            {
                uint h = (uint)iu * 374761393u + (uint)iv * 668265263u + (uint)(seed * 31 + channel) * 2246822519u;
                h = (h ^ h >> 15) * 1274126177u;
                h = (h ^ h >> 13) * 3266489917u;
                h ^= h >> 16;
                float value = (h & 1023) / 511.5f - 1f, slopeU = (h >> 10 & 1023) / 511.5f - 1f, slopeV = (h >> 20 & 1023) / 511.5f - 1f;
                return math.clamp(value * 0.75f + (du * slopeU + dv * slopeV) * 0.9f, -1f, 1f);
            }
        }

        static int Wrap(long cell) => (int)((cell % Size + Size) % Size);
    }
}
