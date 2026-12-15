using UnityEngine;

/// <summary>
/// Faixa branca na linha do horizonte, que esconde o fim das nuvens e do terreno. Só existe rente ao horizonte e com a camada de nuvens
/// formada: no céu limpo não há neblina, e olhando para baixo, o chão aparece limpo de qualquer altitude.
/// </summary>
public class CloudHaze
{
    static readonly int ColorId = Shader.PropertyToID("_HazeColor");
    static readonly int SunId = Shader.PropertyToID("_HazeSun");
    static readonly int SunDirId = Shader.PropertyToID("_HazeSunDir");
    static readonly int ShellsId = Shader.PropertyToID("_HazeShells");
    static readonly int StrengthId = Shader.PropertyToID("_HazeStrength");
    static readonly int HeightsId = Shader.PropertyToID("_HazeHeights");

    const float Start = 0.6f; // o terreno só clareia no trecho final antes de sumir
    const float Full = 2.2f;   // em quantos comprimentos a neblina fecha (ver CloudHazeDepth no shader)

    readonly CloudSettings settings;

    public CloudHaze(CloudSettings settings) => this.settings = settings;

    /// <param name="y">Altitude da câmera no espaço do céu.</param>
    public void Update(Camera cam, float y, CloudVolume volume, CloudLight light, MaterialPropertyBlock block)
    {
        Color tint = settings.hazeTint.linear;
        Color color = light.Horizon * tint;
        Color sun = light.Sun * tint * (1f - volume.Underneath);
        float slope = Mathf.Tan(settings.hazeHeight * Mathf.Deg2Rad);

        block.SetVector(ColorId, new Vector4(color.r, color.g, color.b, settings.hazeMaterial ? 1f / settings.hazeDistance : 0f));
        block.SetVector(SunId, new Vector4(sun.r, sun.g, sun.b, 1f / slope));
        block.SetVector(SunDirId, light.SunDirection);
        block.SetFloat(StrengthId, volume.HorizonHaze);

        // O terreno some no far clip; perto da linha do horizonte, ele se funde à faixa logo antes.
        float end = Mathf.Min(settings.hazeDistance, cam.farClipPlane * 0.97f);
        float start = end * Start;
        block.SetVector(ShellsId, new Vector4(start, Mathf.Lerp(start, end, 0.3f), Mathf.Lerp(start, end, 0.6f), Mathf.Lerp(start, end, 0.9f)));
        block.SetVector(HeightsId, new Vector4(Mathf.Max(5f, y - settings.seaLevel), slope, Full / (end - start)));
    }
}
