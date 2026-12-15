using UnityEngine;

/// <summary>De onde uma imagem das nuvens foi calculada: os eixos da câmera, já multiplicados pela abertura.</summary>
public struct CloudView
{
    public Vector3 right, up, forward;

    /// <param name="margin">Quanto enxergar além da tela, para sobrar imagem quando a câmera gira.</param>
    public CloudView(Camera cam, float margin)
    {
        Transform view = cam.transform;
        float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * margin;
        right = view.right * (tan * cam.aspect);
        up = view.up * tan;
        forward = view.forward;
    }
}

/// <summary>
/// Divide o cálculo das nuvens volumétricas em vários quadros: cada um calcula uma faixa da imagem, e a imagem anterior
/// continua na tela, girada junto com a câmera, até a nova ficar pronta. As nuvens estão longe, então só o giro se nota.
/// </summary>
public class CloudHistory
{
    const float Margin = 1.08f;
    const float MaxTurn = 0.94f; // cosseno. Girou mais que isso (20 graus) desde a imagem: calcula tudo de novo
    const double MaxMove = 150.0; // metros entre dois quadros: mais que isso é troca de lugar, não voo

    public RenderTexture RawColor { get; private set; }
    public RenderTexture RawDepth { get; private set; }
    public RenderTexture Color => colors[shown];
    public RenderTexture Depth => depths[shown];
    public RenderTexture NextColor => colors[1 - shown];
    public RenderTexture NextDepth => depths[1 - shown];

    /// <summary>De onde a imagem que está na tela foi calculada.</summary>
    public CloudView Shown { get; private set; }
    /// <summary>De onde a imagem que está sendo feita é calculada.</summary>
    public CloudView Next { get; private set; }

    readonly RenderTexture[] colors = new RenderTexture[2], depths = new RenderTexture[2];
    int shown, part, parts, frame = -10;
    Camera camera;
    float fieldOfView;
    double lastX, lastY, lastZ;

    /// <summary>Decide o que calcular neste quadro.</summary>
    /// <param name="x">Câmera no espaço do céu, onde o salto da origem flutuante não existe.</param>
    /// <returns>Pedaço da largura da imagem, de 0 a 1 (início e fim).</returns>
    public Vector2 Begin(Camera cam, int width, int height, RenderTextureFormat depthFormat, int wantedParts, double x, double y, double z)
    {
        bool restart = Prepare(width, height, depthFormat);
        double dx = x - lastX, dy = y - lastY, dz = z - lastZ;
        restart |= cam != camera || parts != wantedParts || Time.frameCount - frame > 1;
        restart |= dx * dx + dy * dy + dz * dz > MaxMove * MaxMove;
        restart |= Mathf.Abs(cam.fieldOfView - fieldOfView) > 0.01f;
        restart |= Vector3.Dot(cam.transform.forward, Shown.forward) < MaxTurn;
        (camera, parts, frame, fieldOfView, lastX, lastY, lastZ) = (cam, wantedParts, Time.frameCount, cam.fieldOfView, x, y, z);

        if (restart) part = 0;
        if (part == 0) Next = new CloudView(cam, Margin);
        float start = (float)part / parts;
        part = restart ? parts : part + 1;
        return new Vector2(start, (float)part / parts);
    }

    /// <summary>A última faixa já foi calculada neste quadro.</summary>
    public bool Finished => part == parts;

    /// <summary>Põe a imagem pronta na tela. Chamar depois de desenhar em NextColor e NextDepth.</summary>
    public void Swap()
    {
        shown = 1 - shown;
        Shown = Next;
        part = 0;
    }

    public void Release()
    {
        foreach (RenderTexture texture in new[] { RawColor, RawDepth, colors[0], colors[1], depths[0], depths[1] })
        {
            if (!texture) continue;
            texture.Release();
            Object.DestroyImmediate(texture);
        }
        RawColor = null; // obriga a criar de novo
        camera = null;
    }

    // Devolve true quando as texturas são novas e ainda não têm nada dentro.
    bool Prepare(int width, int height, RenderTextureFormat depthFormat)
    {
        // O celular pode perder as texturas quando o jogo vai para segundo plano.
        if (RawColor && RawColor.width == width && RawColor.height == height && RawColor.IsCreated() && Color.IsCreated()) return false;
        Release();
        RawColor = Create(width, height, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RawDepth = Create(width, height, depthFormat, RenderTextureReadWrite.Linear);
        for (int i = 0; i < 2; i++)
        {
            colors[i] = Create(width, height, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            depths[i] = Create(width, height, depthFormat, RenderTextureReadWrite.Linear);
        }
        return true;
    }

    static RenderTexture Create(int width, int height, RenderTextureFormat format, RenderTextureReadWrite readWrite)
    {
        var texture = new RenderTexture(width, height, 0, format, readWrite) { name = "CloudHistory", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        texture.Create();
        return texture;
    }
}
