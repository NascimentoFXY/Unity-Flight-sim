using UnityEngine;

/// <summary>
/// Escolhe a cor da luz que as nuvens recebem. Vale para tufos, volumétricas e névoa.
/// De dia as nuvens são puxadas para o branco e têm uma claridade mínima; no pôr do sol pegam o tom do sol;
/// à noite nada é clareado.
///
/// Para mudar a cor das nuvens, mexa nos números abaixo. O quanto eles valem é o "Whiteness" do CloudSettings.
/// </summary>
public class CloudLight
{
    // Claridade mínima durante o dia: 0 = preto, 1 = branco.
    // Vale igual para a camada volumétrica e para os tufos: a base fica na sombra da própria nuvem e o topo recebe o sol, então a base é sempre a mais escura.
    const float LayerTop = 0.95f;         // claridade mínima do topo. Aumente para clarear as nuvens vistas de cima
    const float LayerBase = 0.36f;        // claridade mínima da base
    const float LayerBaseMaximum = 0.4f;  // claridade máxima da base. Diminua para escurecer as nuvens vistas de baixo

    // Neblina do horizonte: com o céu aberto e para quem está embaixo do céu fechado.
    const float HorizonOpen = 0.85f, HorizonOvercast = 0.72f;

    const float SunsetTint = 0.6f;  // quanto o tom do pôr do sol pinta a base das nuvens e o horizonte
    const float MinimumSun = 1.5f;  // força mínima do sol sobre as nuvens, durante o dia
    const float MaximumBoost = 3f;  // no máximo, quantas vezes o sol é reforçado para chegar lá
    const float RemoveBlue = 0.95f; // quanto da cor do céu é retirada para a nuvem ficar branca

    static readonly int SunId = Shader.PropertyToID("_CloudSun");
    static readonly int SkyId = Shader.PropertyToID("_CloudSky");
    static readonly int GroundId = Shader.PropertyToID("_CloudGround");

    static readonly Vector3[] Directions = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
    static readonly Color[] Ambient = new Color[Directions.Length];

    /// <summary>Sol acima das nuvens.</summary>
    public Color Sun { get; private set; }
    public Vector3 SunDirection { get; private set; }
    /// <summary>Claridade do topo das nuvens.</summary>
    public Color Top { get; private set; }
    /// <summary>Claridade da base das nuvens.</summary>
    public Color Below { get; private set; }
    public Color Horizon { get; private set; }

    float white; // "Whiteness" do CloudSettings
    float day;   // 0 = noite, 1 = dia

    /// <summary>Chamar depois de ajustar a luz ambiente da câmera.</summary>
    public void Update(Color sunColor, Vector3 sunDirection, CloudVolume volume, CloudSettings settings, MaterialPropertyBlock block)
    {
        float overcast = volume.Underneath; // 1 = câmera embaixo do céu fechado
        float sunLevel = Brightness(sunColor);
        white = settings.whiteness;
        day = white * Mathf.SmoothStep(0f, 1f, sunLevel * 2f);

        // Sol
        SunDirection = sunDirection;
        sunColor = CleanSunColor(sunColor, sunLevel);
        float boost = Mathf.Clamp(MinimumSun / Mathf.Max(sunLevel, 0.01f), 1f, MaximumBoost);
        Sun = sunColor * Mathf.Lerp(1f, boost, day);

        // Tom do sol, sem a intensidade. Debaixo do céu fechado ele se perde.
        Color sunTone = sunColor / Mathf.Max(sunColor.maxColorComponent, 0.01f);
        Color tint = Color.Lerp(Color.white, sunTone, SunsetTint * (1f - overcast));

        // Luz do ambiente em cada parte da nuvem
        RenderSettings.ambientProbe.Evaluate(Directions, Ambient);
        Color fromAbove = Ambient[0];
        Color fromSides = (Ambient[2] + Ambient[3] + Ambient[4] + Ambient[5]) * 0.25f;

        Top = Whiten(fromAbove, LayerTop) * tint;
        Below = Whiten(fromAbove, LayerBase);
        Below *= Mathf.Min(1f, LayerBaseMaximum / Mathf.Max(Brightness(Below), 0.01f));
        Below *= tint;
        Horizon = Whiten(fromSides, Mathf.Lerp(HorizonOpen, HorizonOvercast, overcast)) * tint;

        block.SetVector(SunId, Sun * Mathf.Lerp(1f, settings.overcastSun, overcast));
        block.SetVector(SkyId, Top);
        block.SetVector(GroundId, Below);
    }

    // Um leve tom esverdeado ou azulado no sol sujaria o branco; só cores fortes, como a do pôr do sol, passam.
    Color CleanSunColor(Color color, float level)
    {
        float strongest = Mathf.Max(color.maxColorComponent, 0.01f);
        float saturation = 1f - Mathf.Min(color.r, color.g, color.b) / strongest;
        float strongColor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.6f, saturation));
        return Color.Lerp(new Color(level, level, level), color, Mathf.Lerp(1f, strongColor, white));
    }

    // Puxa a cor para o branco e, de dia, não deixa ficar mais escura que o mínimo.
    Color Whiten(Color color, float minimum)
    {
        float level = Brightness(color);
        color = Color.Lerp(color, new Color(level * 0.98f, level, level * 1.03f), white * RemoveBlue);
        float lift = Mathf.Max(1f, minimum / Mathf.Max(level, 0.01f));
        return color * Mathf.Lerp(1f, lift, day);
    }

    static float Brightness(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
}
