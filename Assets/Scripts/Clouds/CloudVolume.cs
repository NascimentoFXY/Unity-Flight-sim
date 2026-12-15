using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Camada de nuvens volumétricas que fecha o céu. Antes de cada câmera desenhar, percorre o volume em uma textura
/// pequena; depois a malha da camada só mostra o resultado. Não exige Renderer Feature nem Depth Texture.
/// </summary>
public class CloudVolume
{
    static readonly int ResultId = Shader.PropertyToID("_VolumeResult");
    static readonly int TexelId = Shader.PropertyToID("_VolumeTexel");
    static readonly int ShapeSpaceId = Shader.PropertyToID("_ShapeSpace");
    static readonly int SecondSpaceId = Shader.PropertyToID("_SecondSpace");
    static readonly int SecondTileId = Shader.PropertyToID("_SecondTile");
    static readonly int DetailSpaceId = Shader.PropertyToID("_DetailSpace");
    static readonly int SlabId = Shader.PropertyToID("_Slab");
    static readonly int RayRightId = Shader.PropertyToID("_RayRight");
    static readonly int RayUpId = Shader.PropertyToID("_RayUp");
    static readonly int RayForwardId = Shader.PropertyToID("_RayForward");
    static readonly int SunDirId = Shader.PropertyToID("_VolumeSunDir");
    static readonly int SunColorId = Shader.PropertyToID("_VolumeSunColor");
    static readonly int AmbientId = Shader.PropertyToID("_VolumeAmbient");
    static readonly int BelowId = Shader.PropertyToID("_VolumeBelow");
    static readonly int HeightId = Shader.PropertyToID("_DeckHeight");
    static readonly int WeatherId = Shader.PropertyToID("_Weather");
    static readonly int WeatherSpaceId = Shader.PropertyToID("_WeatherSpace");
    static readonly int AmountId = Shader.PropertyToID("_DeckAmount");
    static readonly int DepthId = Shader.PropertyToID("_VolumeDepth");
    static readonly int SlicesId = Shader.PropertyToID("_DeckSlices");
    static readonly int InsideId = Shader.PropertyToID("_DeckInside");
    static readonly int NoiseTileId = Shader.PropertyToID("_NoiseTile");
    static readonly int DetailTileId = Shader.PropertyToID("_DetailTile");

    const float SliceDistance = 1200f; // mais longe que isso da camada, uma fatia basta
    const int MarchPass = 1, BlurPass = 2, MapPass = 3;

    static readonly int FarMapId = Shader.PropertyToID("_FarMap");
    static readonly int FarStartId = Shader.PropertyToID("_FarStart");

    // Um giro diferente para cada ruído. Inclinados, os cortes da camada nunca caem no mesmo lugar do bloco que se repete.
    static readonly Quaternion ShapeTurn = Quaternion.Euler(31.7f, 17.3f, 22.9f);
    static readonly Quaternion SecondTurn = Quaternion.Euler(-24.1f, 71.9f, 38.3f);
    static readonly Quaternion DetailTurn = Quaternion.Euler(43.3f, -38.7f, -19.1f);

    /// <summary>0 = não existe, 1 = céu fechado.</summary>
    public float Amount { get; private set; }
    /// <summary>Quanto, em média, ela esconde o que está do outro lado.</summary>
    public float Opacity { get; private set; }
    /// <summary>Quanto a câmera está na sombra da camada.</summary>
    public float Underneath { get; private set; }
    /// <summary>Altura da câmera em relação à face mais próxima: negativa embaixo, positiva em cima, zero dentro.</summary>
    public float FromSurface { get; private set; }
    public bool Inside { get; private set; }
    /// <summary>Quanto a câmera está mergulhada na camada (0 a 1).</summary>
    public float Immersion { get; private set; }
    /// <summary>Força da neblina do horizonte. Ela existe para esconder o fim da camada: sem camada, fica em 0.</summary>
    public float HorizonHaze { get; private set; }

    readonly CloudSettings settings;
    readonly CommandBuffer commands = new CommandBuffer { name = "Cloud Volume" };
    // Dois mapas: Scene e Game abertas ao mesmo tempo, em lugares distantes, não disputam o mesmo.
    readonly CloudWeather[] weathers = new CloudWeather[2];
    readonly CloudFarMap[] farMaps = { new CloudFarMap(), new CloudFarMap() };
    int lastWeather;
    double skyX, skyY, skyZ;
    readonly RenderTargetIdentifier[] outputs = new RenderTargetIdentifier[2];
    readonly List<RenderTexture> textures = new List<RenderTexture>();
    readonly CloudResolution resolution = new CloudResolution();
    readonly CloudHistory history = new CloudHistory();

    public CloudVolume(CloudSettings settings)
    {
        this.settings = settings;
        for (int i = 0; i < weathers.Length; i++) weathers[i] = new CloudWeather(settings);
    }

    public void Dispose()
    {
        Release();
        history.Release();
        foreach (CloudWeather weather in weathers) weather.Release();
        foreach (CloudFarMap map in farMaps) map.Release();
        commands.Release();
    }

    /// <param name="x">Câmera no espaço do céu, em double.</param>
    public void Update(double x, float y, double z, float worldY, float coverage, MaterialPropertyBlock block)
    {
        Material material = settings.deckMaterial;
        Amount = material ? Mathf.InverseLerp(settings.overcastStart, 1f, coverage) : 0f;
        HorizonHaze = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.75f, Amount));
        Opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, Amount));

        float thickness = settings.deckThickness;
        float height = y - settings.deckAltitude;
        Inside = Amount > 0f && height >= 0f && height <= thickness;
        FromSurface = height < 0f ? height : Mathf.Max(0f, height - thickness);
        float level = Mathf.Clamp01(height / thickness);
        Underneath = Opacity * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, level)));
        Immersion = Opacity * Mathf.Clamp01(level * 5f) * Mathf.Clamp01((1f - level) * 3f);

        block.SetFloat(AmountId, Amount);
        block.SetFloat(SlicesId, GameQuality.Current.softClouds && Mathf.Abs(FromSurface) < SliceDistance ? 3f : 1f);
        block.SetFloat(InsideId, Inside ? 1f : 0f);
        block.SetFloat(HeightId, worldY - FromSurface);
        if (Amount <= 0f) return;

        block.SetVector(SlabId, new Vector4(height, thickness, settings.volumeSteps));
        block.SetMatrix(ShapeSpaceId, NoiseSpace(ShapeTurn, material.GetFloat(NoiseTileId), x, height, z));

        if (!weathers[lastWeather].IsNear(x, z)) lastWeather = 1 - lastWeather;
        CloudWeather weather = weathers[lastWeather];
        weather.Update(x, z);
        (skyX, skyY, skyZ) = (x, y, z);
        // Com cobertura máxima as clareiras quase se fecham: é o dia totalmente nublado.
        float clearings = settings.clearings * 1.6f * Mathf.Lerp(1f, 0.25f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, Amount)));
        block.SetTexture(WeatherId, weather.Texture);
        block.SetVector(WeatherSpaceId, new Vector4(Fraction(x / CloudWeather.Span), Fraction(z / CloudWeather.Span), (float)(1.0 / CloudWeather.Span), clearings));
        block.SetMatrix(SecondSpaceId, NoiseSpace(SecondTurn, material.GetFloat(SecondTileId), x, height, z));
        block.SetMatrix(DetailSpaceId, NoiseSpace(DetailTurn, material.GetFloat(DetailTileId), x, height, z));
    }

    /// <summary>Desenha o volume na textura pequena. Chamar depois de ajustar a luz ambiente da câmera.</summary>
    public void March(ScriptableRenderContext context, Camera cam, CloudLight light, MaterialPropertyBlock block)
    {
        Release();
        if (Amount <= 0f || cam.orthographic)
        {
            block.SetFloat(AmountId, 0f);
            return;
        }

        Color below = light.Below;
        block.SetVector(SunDirId, light.SunDirection);
        block.SetVector(SunColorId, light.Sun);
        block.SetVector(AmbientId, light.Top);
        block.SetVector(BelowId, new Vector4(below.r, below.g, below.b, HorizonHaze));

        commands.Clear();
        Texture farMap = weathers[lastWeather].Texture;
        if (settings.farDistance > 0f)
        {
            farMaps[lastWeather].Update(commands, settings.deckMaterial, MapPass, weathers[lastWeather], skyX, skyZ, block);
            farMap = farMaps[lastWeather].Texture;
        }
        block.SetTexture(FarMapId, farMap);
        block.SetFloat(FarStartId, settings.farDistance > 0f ? settings.farDistance : 1e9f);

        // Da resolução mais baixa à mais alta que o gráfico usa. A mais baixa cobre a tela toda; as outras, só o seu trecho.
        resolution.Update(settings.resolution, GameQuality.Current.cloudResolution, block);
        int frames = GameQuality.Current.cloudFrames;
        if (frames > 1 && resolution.Highest == resolution.Lowest) DrawPart(frames, cam, block);
        else
        {
            SetView(new CloudView(cam, 1f), block);
            for (int level = resolution.Lowest; level >= resolution.Highest; level--) DrawLevel(level, cam, block);
        }
        resolution.Bind(block);
        context.ExecuteCommandBuffer(commands);
    }

    void DrawLevel(int level, Camera cam, MaterialPropertyBlock block)
    {
        int width = resolution.Pixels(cam.pixelWidth, level), height = resolution.Pixels(cam.pixelHeight, level);
        RenderTexture raw = GetTexture(width, height, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture color = GetTexture(width, height, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        // Com 8 bits a distância de uma nuvem a 50 km erra alguns quilômetros, e ela some atrás do mar ou de uma montanha.
        RenderTexture rawDepth = GetTexture(width, height, DepthFormat, RenderTextureReadWrite.Linear);
        RenderTexture depth = GetTexture(width, height, DepthFormat, RenderTextureReadWrite.Linear);

        block.SetVector(TexelId, new Vector4(1f / width, 1f / height));
        resolution.Select(level, color, depth, block);
        Draw(raw, rawDepth, MarchPass, block);
        block.SetTexture(ResultId, raw);
        block.SetTexture(DepthId, rawDepth);
        Draw(color, depth, BlurPass, block);
    }

    // Calcula só uma faixa da imagem. O que vai para a tela é a última que ficou pronta, vista de onde ela foi calculada.
    void DrawPart(int frames, Camera cam, MaterialPropertyBlock block)
    {
        int level = resolution.Highest;
        int width = resolution.Pixels(cam.pixelWidth, level), height = resolution.Pixels(cam.pixelHeight, level);
        Vector2 strip = history.Begin(cam, width, height, DepthFormat, frames, skyX, skyY, skyZ);
        block.SetVector(TexelId, new Vector4(1f / width, 1f / height));
        resolution.Select(level, history.NextColor, history.NextDepth, block);

        SetView(history.Next, block);
        int start = Mathf.RoundToInt(strip.x * width), end = Mathf.RoundToInt(strip.y * width);
        Draw(history.RawColor, history.RawDepth, MarchPass, block, new Rect(start, 0, end - start, height));
        if (history.Finished)
        {
            block.SetTexture(ResultId, history.RawColor);
            block.SetTexture(DepthId, history.RawDepth);
            Draw(history.NextColor, history.NextDepth, BlurPass, block);
            history.Swap();
        }
        resolution.Select(level, history.Color, history.Depth, block);
        SetView(history.Shown, block);
    }

    static void SetView(CloudView view, MaterialPropertyBlock block)
    {
        block.SetVector(RayRightId, view.right);
        block.SetVector(RayUpId, view.up);
        block.SetVector(RayForwardId, view.forward);
    }

    /// <summary>Devolve as texturas. Chamar quando a câmera terminar.</summary>
    public void Release()
    {
        foreach (RenderTexture texture in textures) RenderTexture.ReleaseTemporary(texture);
        textures.Clear();
    }

    void Draw(RenderTexture color, RenderTexture depth, int pass, MaterialPropertyBlock block, Rect? area = null)
    {
        outputs[0] = color;
        outputs[1] = depth;
        commands.SetRenderTarget(outputs, color);
        if (area.HasValue) commands.EnableScissorRect(area.Value);
        commands.DrawProcedural(Matrix4x4.identity, settings.deckMaterial, pass, MeshTopology.Triangles, 3, 1, block);
        if (area.HasValue) commands.DisableScissorRect();
    }

    static RenderTextureFormat DepthFormat => SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf) ? RenderTextureFormat.RGHalf : RenderTextureFormat.RG16;

    RenderTexture GetTexture(int width, int height, RenderTextureFormat format, RenderTextureReadWrite readWrite)
    {
        RenderTexture texture = RenderTexture.GetTemporary(width, height, 0, format, readWrite);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        textures.Add(texture);
        return texture;
    }

    // Leva metros medidos a partir da câmera ao espaço do ruído. Só a parte fracionária do deslocamento importa,
    // e ela é calculada em double para as nuvens não tremerem longe da origem.
    static Matrix4x4 NoiseSpace(Quaternion turn, float tile, double x, double y, double z)
    {
        Matrix4x4 space = Matrix4x4.Rotate(turn);
        for (int row = 0; row < 3; row++)
        {
            double offset = (space[row, 0] * x + space[row, 1] * y + space[row, 2] * z) / tile;
            space.SetRow(row, new Vector4(space[row, 0] / tile, space[row, 1] / tile, space[row, 2] / tile, Fraction(offset)));
        }
        return space;
    }

    static float Fraction(double v) => (float)(v - Math.Floor(v));
}
