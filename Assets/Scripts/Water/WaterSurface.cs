using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// O mar: uma malha de poucos triângulos que fica sempre em volta da câmera e chega até o horizonte. O objeto não anda; quem põe a malha
/// em volta da câmera é o shader (Water.shader), e as ondas ficam presas ao mundo. A aparência está no material Resources/Agua.
///
/// Cria a si mesmo ao dar Play, no lugar do plano que usa o "waterMaterial" do MaterialsConfig. Para ver também sem dar Play,
/// use GameObject > FSIM > Água e salve a cena.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterSurface : MonoBehaviour
{
    const string MaterialName = "Agua"; // em uma pasta Resources
    const string RichKeyword = "FSIM_WATER_RICH"; // mais uma onda e espuma nas cristas

    static readonly int NoiseId = Shader.PropertyToID("_WaterNoise");
    static readonly int HeightsId = Shader.PropertyToID("_SkyHeights");

    // Cor no shader do mar e de onde ela vem no material do céu.
    static readonly (int water, int sky)[] SkyColors =
    {
        (Shader.PropertyToID("_SkyDayLow"), Shader.PropertyToID("_DayHorizonColor")),
        (Shader.PropertyToID("_SkyDayHigh"), Shader.PropertyToID("_DayColor")),
        (Shader.PropertyToID("_SkyNightLow"), Shader.PropertyToID("_NightHorizonColor")),
        (Shader.PropertyToID("_SkyNightHigh"), Shader.PropertyToID("_NightColor")),
        (Shader.PropertyToID("_SkySunset"), Shader.PropertyToID("_SunsetColor")),
        (Shader.PropertyToID("_SkySunsetGlow"), Shader.PropertyToID("_SunsetHorizonColor")),
    };

    readonly List<Renderer> hidden = new List<Renderer>();
    Mesh mesh;
    Texture2D noise;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Create();

    /// <summary>Põe o mar na cena, na altura do plano que existe nela. Devolve null se a cena não tem mar ou se ele já foi criado.</summary>
    public static WaterSurface Create()
    {
        if (FindFirstObjectByType<WaterSurface>(FindObjectsInactive.Include)) return null;
        Renderer plane = FindPlane();
        if (!plane) return null;

        var item = new GameObject("Água", typeof(WaterSurface));
        Transform level = SceneLinks.SeaLevel; // fica no WorldRoot, então a origem flutuante também leva o mar
        item.transform.SetParent(level ? level.parent : plane.transform.parent, false);
        item.transform.localPosition = Vector3.up * (plane.transform.localPosition.y + plane.transform.localScale.y * 0.5f);

        var sea = item.GetComponent<WaterSurface>();
        sea.HideWhatIsBelow();
        return sea;
    }

    void OnEnable()
    {
        mesh = WaterMesh.Build();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        var sea = GetComponent<MeshRenderer>();
        if (!sea.sharedMaterial) sea.sharedMaterial = Resources.Load<Material>(MaterialName);
        sea.shadowCastingMode = ShadowCastingMode.Off;
        sea.receiveShadows = false;
        sea.lightProbeUsage = LightProbeUsage.Off;
        sea.reflectionProbeUsage = ReflectionProbeUsage.Off;
        sea.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        sea.allowOcclusionWhenDynamic = false;

        noise = SimpleNoise.CreateGradient();
        HideWhatIsBelow();
        UpdateShader();
    }

    void OnDisable()
    {
        foreach (Renderer item in hidden) if (item) item.forceRenderingOff = false;
        hidden.Clear();
        DestroyImmediate(mesh);
        DestroyImmediate(noise);
    }

    void LateUpdate() => UpdateShader();

    // O plano antigo e o chão que está todo embaixo do mar não aparecem, mas pesavam, e o chão quase encostado na água tremia de longe.
    void HideWhatIsBelow()
    {
        Renderer plane = FindPlane();
        if (plane) Hide(plane);

        Material ground = Config ? Config.terrainMaterial : null;
        if (!ground) return;
        foreach (MeshRenderer item in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (item.sharedMaterial == ground && item.bounds.max.y < transform.position.y) Hide(item);
    }

    void Hide(Renderer item)
    {
        if (item.forceRenderingOff) return;
        item.forceRenderingOff = true;
        hidden.Add(item);
    }

    void UpdateShader()
    {
        Shader.SetGlobalTexture(NoiseId, noise);
        if (GameQuality.Current.simpleMaterials) Shader.DisableKeyword(RichKeyword);
        else Shader.EnableKeyword(RichKeyword);

        Material sky = RenderSettings.skybox;
        bool known = sky && sky.HasProperty(SkyColors[0].sky);
        foreach ((int water, int source) in SkyColors)
            Shader.SetGlobalVector(water, known ? sky.GetColor(source).linear : RenderSettings.ambientSkyColor.linear);
        Shader.SetGlobalVector(HeightsId, known
            ? new Vector4(sky.GetFloat("_top"), sky.GetFloat("_bottom"), sky.GetFloat("_dayStart"), sky.GetFloat("_dayEnt"))
            : new Vector4(0f, 1f, -0.3f, 0f));
    }

    static MaterialsConfig Config => MaterialsConfig.instance ? MaterialsConfig.instance : FindFirstObjectByType<MaterialsConfig>();

    static Renderer FindPlane()
    {
        Material material = Config ? Config.waterMaterial : null;
        if (!material) return null;
        foreach (MeshRenderer item in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (item.sharedMaterial == material) return item;
        return null;
    }
}
