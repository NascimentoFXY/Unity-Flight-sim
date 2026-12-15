using UnityEngine;

/// <summary>
/// Luz de dia nublado: sol fraco e ambiente cinza, só para quem está abaixo da camada de nuvens.
/// Muda a luz apenas enquanto a câmera desenha e devolve em seguida. Assim não briga com o script do céu,
/// não fica salvo na cena e cada câmera recebe a luz da própria altitude.
/// </summary>
public class OvercastLighting
{
    Light sun;
    bool active;
    float sunIntensity, shadowStrength;
    Color sky, equator, ground, fog;

    /// <summary>Cor e direção do sol antes de qualquer alteração.</summary>
    public void ReadSun(out Color color, out Vector3 direction)
    {
        Restore();
        if (!sun || !sun.isActiveAndEnabled) sun = FindSun();
        color = sun ? sun.color.linear * sun.intensity : Color.black;
        direction = sun ? -sun.transform.forward : Vector3.up;
    }

    /// <param name="amount">0 = dia normal, 1 = totalmente encoberto.</param>
    public void Apply(float amount, CloudSettings settings)
    {
        Restore();
        if (amount <= 0.001f) return;
        if (!sun || !sun.isActiveAndEnabled) sun = FindSun();

        sky = RenderSettings.ambientSkyColor;
        equator = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        fog = RenderSettings.fogColor;
        active = true;

        // Parte da luz tirada do sol volta espalhada por igual, como a camada faz de verdade.
        float scattered = 0f;
        if (sun)
        {
            sunIntensity = sun.intensity;
            shadowStrength = sun.shadowStrength;
            scattered = sun.color.linear.grayscale * sunIntensity * settings.overcastScatter;
            sun.intensity = sunIntensity * Mathf.Lerp(1f, settings.overcastSun, amount);
            sun.shadowStrength = shadowStrength * (1f - amount);
        }

        RenderSettings.ambientSkyColor = ToGray(sky, scattered, amount);
        RenderSettings.ambientEquatorColor = ToGray(equator, scattered * 0.8f, amount);
        RenderSettings.ambientGroundColor = ToGray(ground, scattered * 0.3f, amount);
        RenderSettings.fogColor = ToGray(fog, scattered, amount);
    }

    public void Restore()
    {
        if (!active) return;
        active = false;
        if (sun)
        {
            sun.intensity = sunIntensity;
            sun.shadowStrength = shadowStrength;
        }
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        RenderSettings.fogColor = fog;
    }

    static Color ToGray(Color color, float scattered, float amount)
    {
        float level = color.grayscale * 0.75f + scattered;
        return Color.Lerp(color, new Color(level * 0.97f, level, level * 1.05f, color.a), amount);
    }

    static Light FindSun()
    {
        if (RenderSettings.sun) return RenderSettings.sun;
        Light best = null;
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional && (!best || light.intensity > best.intensity)) best = light;
        return best;
    }
}
