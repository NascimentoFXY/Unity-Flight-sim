using UnityEngine;

/// <summary>
/// Controla o sol e a luz do céu ao longo do dia. Fica no mesmo GameObject da luz do sol.
///
/// COMO FUNCIONA, a cada quadro:
///   1. O relógio anda e gira o sol.
///   2. A altura do sol diz quanto é dia, pôr do sol ou noite.
///   3. As cores e intensidades abaixo são misturadas nessa proporção.
///
/// ONDE MEXER:
///   Cores e força da luz ........ neste componente, no Inspector.
///   Escurecer com nuvens ........ "Overcast Sun" e "Overcast Scatter" no CloudSettings.
///   Cor das nuvens .............. CloudLight.cs (números comentados no topo).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Light))]
public class SkyGeneral : MonoBehaviour
{
    [Header("Relógio")]
    [Tooltip("Hora do dia. 6 = nascer do sol, 12 = meio-dia, 18 = pôr do sol.")]
    [Range(0, 24)] public float timeOfDay = 12f;
    [Tooltip("Quantos minutos reais dura um dia inteiro do jogo.")]
    [Min(0.1f)] public float dayDuration = 1f;
    [Tooltip("Ligado: o relógio também anda no editor, sem dar Play.")]
    public bool enableInEditor = true;
    [SerializeField] private string clock;

    [Header("Dia")]
    [Tooltip("Cor da luz do sol.")]
    public Color dayColor = Color.white;
    [Tooltip("Força da luz do sol.")]
    public float dayIntensity = 2f;
    [Tooltip("Luz que vem de cima e clareia as sombras.")]
    public Color SkyDay;
    [Tooltip("Luz que vem dos lados.")]
    public Color HorizonDay;

    [Header("Nascer e pôr do sol")]
    public Color sunsetColor = new Color(1f, 0.55f, 0.25f);
    public float sunsetIntensity = 3f;
    public Color SkySunset;
    public Color HorizonSunset;
    [Tooltip("Duração do pôr do sol. Aumente o Y para durar mais. Deixe o X em 0.")]
    public Vector2 sunsetRange = new Vector2(0f, 0.12f);

    [Header("Noite")]
    public float nightIntensity = 0f;
    public Color SkyNight;
    public Color HorizonNight;

    [Header("Referência")]
    [SerializeField] private Light sun;

    // Alturas do sol em que cada mudança termina. 1 = a pino, 0 = no horizonte, -1 = meia-noite.
    const float FullDayLight = 0.35f;   // o sol chega à força do dia
    const float FullNightLight = -0.25f; // o sol se apaga
    const float FullDaySky = 0.1f;      // o céu chega à cor do dia
    const float FullNightSky = -0.3f;   // o céu chega à cor da noite

    const float ReflectionInterval = 1f; // segundos entre as atualizações dos reflexos, que são pesadas
    float reflectionTimer;

    void OnEnable()
    {
        if (!sun) sun = GetComponent<Light>();
    }

    void Update()
    {
        if (Application.isPlaying || enableInEditor) MoveClock();

        float sunHeight = Vector3.Dot(transform.forward, Vector3.down);
        float sunset = Mathf.InverseLerp(sunsetRange.y, sunsetRange.x, Mathf.Abs(sunHeight)); // 1 = sol no horizonte

        UpdateSun(sunHeight, sunset);
        UpdateSky(sunHeight, sunset);
        UpdateReflections();
    }

    // Passo 1: anda o relógio e gira o sol.
    void MoveClock()
    {
        float hoursPerSecond = 24f / (dayDuration * 60f);
        timeOfDay = (timeOfDay + Time.deltaTime * hoursPerSecond) % 24f;

        int hours = Mathf.FloorToInt(timeOfDay);
        int minutes = Mathf.FloorToInt((timeOfDay - hours) * 60f);
        clock = $"{hours:00}:{minutes:00}";

        float angle = timeOfDay / 24f * 360f - 90f;
        transform.rotation = Quaternion.Euler(angle, 0f, 0f);
    }

    // Passo 2: cor e força da luz do sol.
    void UpdateSun(float sunHeight, float sunset)
    {
        // Quanto mais alto o sol, mais clara a cor do dia.
        Color day = dayColor * Mathf.InverseLerp(-1f, 1f, sunHeight);
        sun.color = Color.Lerp(day, sunsetColor, sunset);

        // Do horizonte para cima vai até a força do dia; para baixo, até a da noite.
        if (sunHeight > 0f)
            sun.intensity = Mathf.Lerp(sunsetIntensity, dayIntensity, Mathf.InverseLerp(0f, FullDayLight, sunHeight));
        else
            sun.intensity = Mathf.Lerp(sunsetIntensity, nightIntensity, Mathf.InverseLerp(0f, FullNightLight, sunHeight));
    }

    // Passo 3: luz ambiente, a que clareia as sombras.
    void UpdateSky(float sunHeight, float sunset)
    {
        float day = Mathf.InverseLerp(FullNightSky, FullDaySky, sunHeight); // 0 = noite, 1 = dia

        Color sky = Mix(SkyNight, SkyDay, SkySunset, day, sunset);
        Color horizon = Mix(HorizonNight, HorizonDay, HorizonSunset, day, sunset);

        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = horizon;
        RenderSettings.fogColor = sky;
    }

    static Color Mix(Color night, Color day, Color sunsetTone, float dayAmount, float sunsetAmount)
    {
        Color color = Color.Lerp(night, day, dayAmount);
        return Color.Lerp(color, sunsetTone, sunsetAmount);
    }

    // Reflexos acompanham o céu, mas só de tempos em tempos.
    void UpdateReflections()
    {
        if (!Application.isPlaying) return;

        reflectionTimer += Time.deltaTime;
        if (reflectionTimer < ReflectionInterval) return;
        reflectionTimer = 0f;
        DynamicGI.UpdateEnvironment();
    }
}
