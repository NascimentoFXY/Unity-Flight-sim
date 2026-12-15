using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>O que muda de uma qualidade para outra. Para ajustar uma qualidade, edite os números em GameQuality.Presets.</summary>
public class QualityPreset
{
    public string name;
    /// <summary>Resolução do jogo, em parte da tela. A interface não muda. 0 = a que está no projeto.</summary>
    public float renderScale;
    /// <summary>Resolução das nuvens volumétricas, em parte da tela. 0 = o gráfico "Resolution" do CloudSettings.</summary>
    public float cloudResolution;
    /// <summary>Em quantos quadros dividir o cálculo das nuvens volumétricas. Só vale com cloudResolution maior que 0.</summary>
    public int cloudFrames = 1;
    /// <summary>Nuvens próximas se misturam aos poucos com as montanhas. Pinta a camada até três vezes.</summary>
    public bool softClouds;
    /// <summary>Até que distância um bloco do terreno usa a malha mais detalhada, em metros. 0 = a que está na cena.</summary>
    public float terrainDetailDistance;
    /// <summary>Usa a malha detalhada com um quarto dos triângulos.</summary>
    public bool lightTerrain;
    /// <summary>Terreno e água com materiais que pesam menos por pixel (pasta SimpleMaterials).</summary>
    public bool simpleMaterials;
    /// <summary>Bloom, vinheta e cores.</summary>
    public bool postProcessing;
    /// <summary>Luzes que não são o sol também de dia, quando quase não aparecem.</summary>
    public bool lightsByDay;
}

/// <summary>
/// Qualidade gráfica. Na primeira vez escolhe sozinha pelo aparelho; depois vale a que o jogador escolher no menu.
/// "Alta" é exatamente o que está configurado no projeto. Cria a si mesmo em qualquer cena.
/// </summary>
public class GameQuality : MonoBehaviour
{
    public static readonly QualityPreset[] Presets =
    {
        new QualityPreset { name = "Leve", renderScale = 0.6f, cloudResolution = 0.25f, cloudFrames = 2, terrainDetailDistance = 4000f, lightTerrain = true, simpleMaterials = true },
        new QualityPreset { name = "Média", renderScale = 0.7f, cloudResolution = 0.35f, cloudFrames = 2, terrainDetailDistance = 8000f, lightTerrain = true, simpleMaterials = true },
        new QualityPreset { name = "Alta", softClouds = true, postProcessing = true, lightsByDay = true },
    };

    const string SaveKey = "GameQuality", ResolutionKey = "GameQuality.Resolucao", LimitKey = "GameQuality.Limite30";
    const int WeakMemory = 4500; // MB. Celulares com até 4 GB começam na "Leve"
    const float NightSun = 0.05f; // altura do sol em que as outras luzes acendem. 0 = no horizonte, 1 = a pino

    static int level = -1;

    /// <summary>Posição em Presets.</summary>
    public static int Level
    {
        get
        {
            if (level < 0) level = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, Suggested), 0, Presets.Length - 1);
            return level;
        }
        set
        {
            value = Mathf.Clamp(value, 0, Presets.Length - 1);
            if (value == Level) return;
            level = value;
            PlayerPrefs.SetInt(SaveKey, level);
            PlayerPrefs.DeleteKey(ResolutionKey); // cada qualidade começa na resolução dela
            Changed?.Invoke();
        }
    }

    public const float MinResolution = 0.4f;

    /// <summary>Resolução do jogo, em parte da tela. Começa na da qualidade escolhida, e o jogador pode mudar.</summary>
    public static float Resolution
    {
        get
        {
            float scale = PlayerPrefs.GetFloat(ResolutionKey, Current.renderScale);
            return scale > 0f ? Mathf.Clamp(scale, MinResolution, 1f) : 1f;
        }
        set
        {
            PlayerPrefs.SetFloat(ResolutionKey, Mathf.Clamp(value, MinResolution, 1f));
            Changed?.Invoke();
        }
    }

    /// <summary>No máximo 30 quadros por segundo: esquenta menos e gasta menos bateria.</summary>
    public static bool LimitTo30
    {
        get => PlayerPrefs.GetInt(LimitKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(LimitKey, value ? 1 : 0);
            Changed?.Invoke();
        }
    }

    /// <summary>No editor, sem dar Play, é sempre a "Alta".</summary>
    public static QualityPreset Current => Application.isPlaying ? Presets[Level] : Presets[Presets.Length - 1];

    static event Action Changed;

    static int Suggested => !Application.isMobilePlatform ? 2 : SystemInfo.systemMemorySize <= WeakMemory ? 0 : 1;

    UniversalRenderPipelineAsset pipeline;
    float projectScale;
    Light sun;
    Light[] extraLights = Array.Empty<Light>();
    UniversalAdditionalCameraData[] cameras = Array.Empty<UniversalAdditionalCameraData>();
    bool lightsOff, ready;
    int normalFrameRate, normalVSync;
    static GameQuality instance;
    readonly SimpleMaterials materials = new SimpleMaterials();

    // Sem isto, uma sessão do editor sem recarregar os scripts herdaria o estado da anterior.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        level = -1;
        Changed = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("GameQuality", typeof(GameQuality)));

    void Awake()
    {
        instance = this;
        pipeline = UniversalRenderPipeline.asset;
        projectScale = pipeline.renderScale;
        SceneManager.sceneLoaded += OnSceneLoaded;
        RenderPipelineManager.beginContextRendering += BeforeRendering;
        Changed += Apply;
        Connect();
    }

    void Start()
    {
        (normalFrameRate, normalVSync) = (Application.targetFrameRate, QualitySettings.vSyncCount);
        ready = true;
        ApplyFrameLimit();
    }

    void ApplyFrameLimit()
    {
        if (!ready) return;
        QualitySettings.vSyncCount = LimitTo30 ? 0 : normalVSync;
        Application.targetFrameRate = LimitTo30 ? 30 : normalFrameRate;
    }

    /// <summary>Um objeto que entrou no jogo depois (um avião) também segue a qualidade.</summary>
    public static void Include(GameObject item)
    {
        if (!instance) return;
        Light[] lights = item.GetComponentsInChildren<Light>().Where(l => l.enabled && l.type != LightType.Directional).ToArray();
        instance.extraLights = instance.extraLights.Where(l => l).Concat(lights).ToArray();
        if (instance.lightsOff) foreach (Light light in lights) light.enabled = false;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RenderPipelineManager.beginContextRendering -= BeforeRendering;
        Changed -= Apply;
        materials.Dispose();
        if (pipeline) pipeline.renderScale = projectScale; // no editor, o valor ficaria salvo no projeto
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Connect();

    void BeforeRendering(ScriptableRenderContext context, List<Camera> rendered) => materials.Follow();

    // Guarda só o que estava ligado na cena: é o que a qualidade "Alta" devolve.
    void Connect()
    {
        sun = RenderSettings.sun;
        extraLights = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToArray();
        if (!sun) sun = FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        cameras = FindObjectsByType<UniversalAdditionalCameraData>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.renderPostProcessing).ToArray();
        lightsOff = false;
        materials.Connect();
        Apply();
    }

    void Apply()
    {
        QualityPreset preset = Current;
        pipeline.renderScale = Resolution < 1f ? Mathf.Min(Resolution, projectScale) : projectScale;
        ApplyFrameLimit();
        foreach (UniversalAdditionalCameraData data in cameras) if (data) data.renderPostProcessing = preset.postProcessing;
        materials.Apply(preset.simpleMaterials);
        UpdateLights();
    }

    void Update() => UpdateLights();

    void UpdateLights()
    {
        bool off = !Current.lightsByDay && sun && -sun.transform.forward.y > NightSun;
        if (off == lightsOff) return;
        lightsOff = off;
        foreach (Light light in extraLights) if (light) light.enabled = !off;
    }
}
