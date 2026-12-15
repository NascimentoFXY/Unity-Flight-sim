using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// As nuvens volumétricas "achatadas" em uma textura vista de cima, usada no lugar do volume ao longe (CloudSettings.farDistance).
/// Guarda o mesmo ruído das nuvens de perto em quatro alturas; cobertura e luz são aplicadas na hora, então o desenho e as cores
/// coincidem e nada precisa ser refeito quando o sol anda. Ocupa o mesmo trecho do mundo que o mapa do tempo, e quando a câmera
/// anda só as faixas novas são desenhadas.
/// </summary>
public class CloudFarMap
{
    static readonly int RectId = Shader.PropertyToID("_MapRect");
    static readonly int WindowId = Shader.PropertyToID("_MapWindow");

    const int Size = 2048; // 75 m por pixel
    const int Cells = CloudWeather.Size;

    public RenderTexture Texture { get; private set; }

    long firstX, firstZ;
    int materialState;
    bool empty = true;

    public void Release()
    {
        if (Texture) UnityEngine.Object.DestroyImmediate(Texture);
        Texture = null;
    }

    /// <param name="x">Câmera no espaço do céu.</param>
    public void Update(CommandBuffer commands, Material material, int pass, CloudWeather weather, double x, double z, MaterialPropertyBlock block)
    {
        if (!Texture)
        {
            Texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "CloudFarMap", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = false
            };
        }
        if (!Texture.IsCreated()) // nova, ou perdida quando o app foi para segundo plano
        {
            Texture.Create();
            empty = true;
        }
#if UNITY_EDITOR
        int state = material.ComputeCRC(); // editar o material no Inspector refaz o mapa
        if (state != materialState) empty = true;
        materialState = state;
#endif
        long newX = weather.FirstX, newZ = weather.FirstZ;
        long moveX = newX - firstX, moveZ = newZ - firstZ;
        if (!empty && moveX == 0 && moveZ == 0) return;

        block.SetVector(WindowId, new Vector4((float)(newX * CloudWeather.Texel - x), (float)(newZ * CloudWeather.Texel - z), Wrap(newX) / (float)Cells, Wrap(newZ) / (float)Cells));
        commands.SetRenderTarget(Texture);
        if (empty || Math.Abs(moveX) >= Cells - 1 || Math.Abs(moveZ) >= Cells - 1) Draw(0, 0, Cells, Cells);
        else
        {
            // Uma célula a mais: a da borda antiga foi desenhada sem conhecer a vizinha.
            if (moveX != 0) Strip(moveX > 0 ? firstX + Cells - 1 : newX, (int)Math.Abs(moveX) + 1, true);
            if (moveZ != 0) Strip(moveZ > 0 ? firstZ + Cells - 1 : newZ, (int)Math.Abs(moveZ) + 1, false);
        }
        commands.GenerateMips(Texture);
        (firstX, firstZ, empty) = (newX, newZ, false);

        void Strip(long first, int count, bool vertical)
        {
            // O mapa dá a volta: uma faixa pode cair metade em cada ponta.
            int start = Wrap(first), head = Mathf.Min(count, Cells - start);
            for (int part = 0; part < 2; part++)
            {
                int from = part == 0 ? start : 0, length = part == 0 ? head : count - head;
                if (length <= 0) continue;
                if (vertical) Draw(from, 0, length, Cells);
                else Draw(0, from, Cells, length);
            }
        }

        void Draw(int cellX, int cellZ, int width, int height)
        {
            block.SetVector(RectId, new Vector4(cellX, cellZ, width, height) / Cells);
            commands.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 6, 1, block);
        }
    }

    static int Wrap(long cell) => (int)((cell % Cells + Cells) % Cells);
}
