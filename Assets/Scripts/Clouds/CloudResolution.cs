using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Leva ao shader o gráfico "Resolution" do CloudSettings. As nuvens são calculadas em até quatro tamanhos de textura:
/// 100%, 50%, 25% e 12,5% da tela. Cada distância usa o tamanho que o gráfico pede, e valores intermediários misturam
/// os dois mais próximos. Tamanhos que o gráfico não usa não são calculados.
/// </summary>
public class CloudResolution
{
    public const float MaxDistance = 100000f; // metros. Igual ao CloudDeck.shader
    const int Levels = 4, Samples = 32;

    static readonly int CurveId = Shader.PropertyToID("_ResolutionCurve");
    static readonly int LevelId = Shader.PropertyToID("_ResolutionLevel");
    static readonly int SingleId = Shader.PropertyToID("_SingleLevel");
    static readonly int TexelsId = Shader.PropertyToID("_LevelTexels");
    static readonly int ResultId = Shader.PropertyToID("_VolumeResult");
    static readonly int DepthId = Shader.PropertyToID("_VolumeDepth");
    static readonly int TexelId = Shader.PropertyToID("_VolumeTexel");
    static readonly int[] ResultIds = { Shader.PropertyToID("_Result0"), Shader.PropertyToID("_Result1"), Shader.PropertyToID("_Result2"), Shader.PropertyToID("_Result3") };
    static readonly int[] DepthIds = { Shader.PropertyToID("_Depth0"), Shader.PropertyToID("_Depth1"), Shader.PropertyToID("_Depth2"), Shader.PropertyToID("_Depth3") };

    readonly float[] curve = new float[Samples];
    readonly Vector4[] texels = new Vector4[Levels];
    readonly RenderTexture[] colors = new RenderTexture[Levels], depths = new RenderTexture[Levels];

    float scale = 1f; // parte da tela que vale como 100%

    /// <summary>Tamanho mais nítido em uso. 0 = 100% da tela, 1 = 50%, 2 = 25%, 3 = 12,5%.</summary>
    public int Highest { get; private set; }
    /// <summary>Tamanho mais leve em uso.</summary>
    public int Lowest { get; private set; }

    /// <param name="single">Um tamanho só para todas as distâncias, em parte da tela, no lugar do gráfico. 0 = usa o gráfico.</param>
    public void Update(AnimationCurve graph, float single, MaterialPropertyBlock block)
    {
        if (single > 0f)
        {
            scale = single;
            Highest = Lowest = 0;
            System.Array.Clear(curve, 0, Samples);
            block.SetFloatArray(CurveId, curve);
            return;
        }

        // Não adianta calcular mais pontos do que o jogo desenha.
        scale = Mathf.Min(1f, UniversalRenderPipeline.asset ? UniversalRenderPipeline.asset.renderScale : 1f);
        float sharpest = Levels - 1, softest = 0f;
        for (int i = 0; i < Samples; i++)
        {
            float u = i / (Samples - 1f); // mais amostras perto da câmera
            float percent = graph != null && graph.length > 0 ? graph.Evaluate(u * u * MaxDistance / 1000f) : 50f;
            float level = Mathf.Clamp(-Mathf.Log(Mathf.Max(percent, 1f) / 100f, 2f), 0f, Levels - 1);
            // Quase em cima de um tamanho: usa só ele, em vez de calcular dois para uma diferença que não se vê.
            if (Mathf.Abs(level - Mathf.Round(level)) < 0.04f) level = Mathf.Round(level);
            curve[i] = level;
            sharpest = Mathf.Min(sharpest, level);
            softest = Mathf.Max(softest, level);
        }
        Highest = Mathf.FloorToInt(sharpest);
        Lowest = Mathf.CeilToInt(softest);
        block.SetFloatArray(CurveId, curve);
    }

    /// <summary>Largura ou altura da textura de um tamanho.</summary>
    public int Pixels(int screen, int level) => Mathf.Max(16, Mathf.RoundToInt(screen * scale) >> level);

    /// <summary>Chamar antes de desenhar cada tamanho.</summary>
    public void Select(int level, RenderTexture color, RenderTexture depth, MaterialPropertyBlock block)
    {
        colors[level] = color;
        depths[level] = depth;
        texels[level] = new Vector4(1f / color.width, 1f / color.height);
        block.SetVector(LevelId, new Vector4(level, level == Lowest ? 1f : 0f)); // y = cobre a tela toda
    }

    /// <summary>Entrega o resultado à malha da camada e aos tufos.</summary>
    public void Bind(MaterialPropertyBlock block)
    {
        for (int i = 0; i < Levels; i++)
        {
            int level = Mathf.Clamp(i, Highest, Lowest); // os que não existem nunca são lidos, mas precisam de uma textura
            block.SetTexture(ResultIds[i], colors[level]);
            block.SetTexture(DepthIds[i], depths[level]);
        }
        block.SetVectorArray(TexelsId, texels);
        block.SetFloat(SingleId, Highest == Lowest ? 1f : 0f);

        // Os tufos só precisam saber o que está na frente: basta o tamanho que cobre a tela toda.
        block.SetTexture(ResultId, colors[Lowest]);
        block.SetTexture(DepthId, depths[Lowest]);
        block.SetVector(TexelId, texels[Lowest]);
    }
}
