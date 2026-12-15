using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Desenha todas as nuvens com um draw call (mais um da névoa, só quando a câmera está dentro de uma nuvem).
/// Coloque como filho do WorldRoot: a posição do transform é a origem do céu, então a origem flutuante funciona sozinha.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CloudField : MonoBehaviour
{
    /// <summary>Relógio do vento. No multiplayer vem do servidor, pelo WorldClock.</summary>
    public static Func<double> Clock = () => Application.isPlaying ? WorldClock.Now : 0.0;

    [SerializeField] CloudSettings settings;
    [SerializeField] Material puffMaterial;
    [SerializeField] Material fogMaterial;

    /// <summary>Quanto a câmera do jogo está dentro de uma nuvem (0 a 1). Útil para som, turbulência e gotas no vidro.</summary>
    public float DensityAtCamera { get; private set; }

    /// <summary>Cobertura do céu (0 a 1). Pode mudar a qualquer momento: as nuvens nascem e somem aos poucos.</summary>
    public float Coverage
    {
        get => coverageOverride ?? (settings ? settings.coverage : 0f);
        set => coverageOverride = Mathf.Clamp01(value);
    }

    static readonly int PositionsId = Shader.PropertyToID("_CloudPositions");
    static readonly int TransformsId = Shader.PropertyToID("_CloudTransforms");
    static readonly int DetailDistanceId = Shader.PropertyToID("_DetailDistance");
    static readonly int SoftId = Shader.PropertyToID("_PuffSoft");
    static readonly int FogDensityId = Shader.PropertyToID("_FogDensity");
    static readonly int FogShadeId = Shader.PropertyToID("_FogShade");
    static readonly int CoverId = Shader.PropertyToID("_CloudCover"); // para o reflexo no mar

    const float DeckMargin = 900f; // metros além da camada fechada em que um tufo ainda pode aparecer
    const MeshUpdateFlags FastUpload = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
                                     | MeshUpdateFlags.DontResetBoneBounds;

    CloudLayout layout;
    CloudPlacement placement;
    readonly Vector4[] positions = new Vector4[CloudLayout.MaxTotal];
    readonly Vector4[] transforms = new Vector4[CloudLayout.MaxTotal];
    float? coverageOverride;
    readonly OvercastLighting lighting = new OvercastLighting();
    Mesh puffMesh, fogMesh, deckMesh, hazeMesh;
    MeshRenderer puffRenderer, fogRenderer, deckRenderer, hazeRenderer;
    CloudVolume volume;
    CloudHaze haze;
    readonly CloudLight cloudLight = new CloudLight();
    readonly CloudCityMap cities = new CloudCityMap();
    MaterialPropertyBlock block;
    ushort[] indices;
    CloudSorter sorter;
    double lastSortX, lastSortY, lastSortZ;
    bool needsSort;

    void OnEnable()
    {
        CloudSettings.Changed += RebuildLater;
        RenderPipelineManager.beginCameraRendering += PrepareFor;
        RenderPipelineManager.endCameraRendering += FinishFor;
        Rebuild();
    }

    void OnDisable()
    {
        CloudSettings.Changed -= RebuildLater;
        RenderPipelineManager.beginCameraRendering -= PrepareFor;
        RenderPipelineManager.endCameraRendering -= FinishFor;
        lighting.Restore();
        Release();
    }

    void Release()
    {
        Shader.SetGlobalVector(CoverId, Vector4.zero);
        if (puffRenderer) puffRenderer.enabled = false;
        if (puffMesh) DestroyImmediate(puffMesh);
        if (fogMesh) DestroyImmediate(fogMesh);
        if (deckMesh) DestroyImmediate(deckMesh);
        if (hazeMesh) DestroyImmediate(hazeMesh);
        if (hazeRenderer) DestroyImmediate(hazeRenderer.gameObject);
        if (fogRenderer) DestroyImmediate(fogRenderer.gameObject);
        if (deckRenderer) DestroyImmediate(deckRenderer.gameObject);
        cities.Release();
        volume?.Dispose();
        volume = null;
        layout = null;
    }

    [ContextMenu("Regerar nuvens")]
    public void Rebuild()
    {
        Release();
        if (!settings || !puffMaterial || !fogMaterial) return;

        block ??= new MaterialPropertyBlock();
        layout = CloudLayout.Generate(settings);
        if (layout.puffs.Length == 0)
        {
            layout = null;
            return;
        }
        placement = new CloudPlacement(settings, layout);
        volume = new CloudVolume(settings);
        haze = new CloudHaze(settings);

        puffMesh = CloudMeshes.BuildPuffs(layout);
        GetComponent<MeshFilter>().sharedMesh = puffMesh;
        puffRenderer = GetComponent<MeshRenderer>();
        Configure(puffRenderer, puffMaterial);

        fogMesh = CloudMeshes.BuildFog();
        fogRenderer = CreateChild(fogMesh, fogMaterial);
        if (settings.deckMaterial)
        {
            deckMesh = CloudMeshes.BuildDeck();
            deckRenderer = CreateChild(deckMesh, settings.deckMaterial);
        }
        if (settings.hazeMaterial)
        {
            hazeMesh = CloudMeshes.BuildHaze();
            hazeRenderer = CreateChild(hazeMesh, settings.hazeMaterial);
        }

        int count = layout.puffs.Length;
        indices = new ushort[count * 6];
        sorter = new CloudSorter(count);
        needsSort = true;
    }

    // Transparência só fica certa se os tufos estiverem em ordem para a câmera que está desenhando.
    // Por isso a ordenação acontece aqui, para cada câmera, e não uma vez por frame para a Camera.main.
    void PrepareFor(ScriptableRenderContext context, Camera cam)
    {
        bool isGame = cam.cameraType == CameraType.Game;
        if (layout == null || (!isGame && cam.cameraType != CameraType.SceneView)) return;
        if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;

        float density = Refresh(cam.transform.position);

        // O volume recebe o sol verdadeiro; o resto da cena, a luz já filtrada por ele.
        lighting.ReadSun(out Color sunColor, out Vector3 sunDirection);
        lighting.Apply(volume.Underneath, settings);
        cloudLight.Update(sunColor, sunDirection, volume, settings, block);
        cities.Update(cam.transform.position, transform.position, sunColor, sunDirection, block);
        haze.Update(cam, cam.transform.position.y - transform.position.y, volume, cloudLight, block);
        if (hazeRenderer) hazeRenderer.enabled = volume.HorizonHaze > 0f;
        Color below = cloudLight.Below;
        Shader.SetGlobalVector(CoverId, new Vector4(below.r, below.g, below.b, volume.Underneath));
        volume.March(context, cam, cloudLight, block);
        if (deckRenderer)
        {
            deckRenderer.enabled = volume.Amount > 0f && !cam.orthographic; // os raios são de perspectiva
        }
        Share(puffRenderer);
        Share(fogRenderer);
        Share(deckRenderer);
        Share(hazeRenderer);
        if (isGame) DensityAtCamera = density;
    }

    void Share(MeshRenderer target)
    {
        if (target) target.SetPropertyBlock(block);
    }

    void FinishFor(ScriptableRenderContext context, Camera cam)
    {
        lighting.Restore();
        volume?.Release();
    }

    float Refresh(Vector3 cameraPosition)
    {
        // Tudo é medido no espaço do céu, onde o salto da origem flutuante não existe.
        // Em double, para as nuvens não tremerem depois de horas de vento ou muito longe do início.
        double time = Clock();
        Vector3 origin = transform.position;
        double x = (double)cameraPosition.x - origin.x - settings.wind.x * time;
        double z = (double)cameraPosition.z - origin.z - settings.wind.y * time;
        float y = cameraPosition.y - origin.y;

        placement.Update(x, y, z, Coverage);
        volume.Update(x, y, z, cameraPosition.y, Coverage, block);
        float density = ComputeDensity(out float fogShade);

        // Dentro da nuvem a névoa cobre tudo: não vale pagar pelos tufos escondidos atrás dela.
        bool showPuffs = density < 0.995f;
        puffRenderer.enabled = showPuffs;
        fogRenderer.enabled = density > 0.004f;

        needsSort |= placement.VisibilityChanged;
        double dx = x - lastSortX, dy = y - lastSortY, dz = z - lastSortZ;
        if (showPuffs && (needsSort || dx * dx + dy * dy + dz * dz > settings.resortDistance * settings.resortDistance))
        {
            SortPuffs();
            (lastSortX, lastSortY, lastSortZ) = (x, y, z);
        }

        for (int i = 0; i < placement.states.Length; i++)
        {
            CloudState state = placement.states[i];
            Vector3 world = cameraPosition + state.toCloud;
            positions[i] = new Vector4(world.x, world.y, world.z, state.opacity);
            transforms[i] = new Vector4(state.cos, state.sin, state.scale, 0f);
        }

        block.SetVectorArray(PositionsId, positions);
        block.SetVectorArray(TransformsId, transforms);
        block.SetFloat(DetailDistanceId, DetailDistance);
        block.SetVector(SoftId, settings.puffSoftDistance > 0f ? new Vector4(1f / settings.puffSoftDistance, settings.puffSoftness) : Vector4.zero);
        block.SetFloat(FogDensityId, density);
        // Dentro da camada a luz vem de todos os lados.
        // As volumétricas já encobrem a câmera sozinhas; a névoa de tela cheia é só dos tufos.
        block.SetFloat(FogShadeId, fogShade);
        return 1f - (1f - density) * (1f - volume.Immersion);
    }

    float DetailDistance => settings.detailDistance * QualitySettings.lodBias;

    float ComputeDensity(out float shade)
    {
        float clear = 1f;
        shade = 1f;
        for (int c = 0; c < layout.clouds.Length; c++)
        {
            CloudShape cloud = layout.clouds[c];
            CloudState state = placement.states[c];
            float reach = cloud.boundingRadius * state.scale;
            if (state.opacity <= 0f || state.toCloud.sqrMagnitude > reach * reach) continue;

            float before = clear;
            float heightInCloud = -state.toCloud.y / state.scale;
            float baseFade = Mathf.Clamp01(heightInCloud / cloud.baseFade) * state.opacity; // base plana
            for (int i = cloud.firstPuff; i < cloud.firstPuff + cloud.puffCount; i++)
            {
                Vector3 toPuff = state.ToPuff(layout.puffs[i]);
                toPuff.y /= layout.puffs[i].flatness;
                float d = toPuff.magnitude / (layout.puffs[i].radius * state.scale);
                clear *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 0.35f, d)) * baseFade;
            }

            // Mesmo escurecimento que o shader aplica à parte de baixo da nuvem.
            float light = Mathf.Lerp(1f - cloud.darkness, 1f, Mathf.SmoothStep(0f, 1f, heightInCloud / (cloud.height * 0.6f)));
            shade = Mathf.Lerp(shade, light, 1f - clear / Mathf.Max(before, 1e-4f));
        }
        return 1f - clear;
    }

    void SortPuffs()
    {
        float detail = DetailDistance;
        bool deckHides = volume.Amount > 0.98f && !volume.Inside; // sem frestas: do outro lado ninguém vê
        float fromSurface = volume.FromSurface, resortDistance = settings.resortDistance;
        float side = fromSurface > 0f ? -1f : 1f;
        CloudPuff[] puffs = layout.puffs;
        sorter.Clear();

        for (int c = 0; c < layout.clouds.Length; c++)
        {
            CloudShape cloud = layout.clouds[c];
            CloudState state = placement.states[c];
            if (state.opacity <= 0f) continue;
            float cos = state.cos * state.scale, sin = state.sin * state.scale;

            for (int i = cloud.firstPuff; i < cloud.firstPuff + cloud.puffCount; i++)
            {
                ref readonly CloudPuff puff = ref puffs[i];
                // A mesma conta de CloudState.ToPuff, aberta: roda para milhares de tufos.
                float px = state.toCloud.x + puff.offset.x * cos - puff.offset.z * sin;
                float py = state.toCloud.y + puff.offset.y * state.scale;
                float pz = state.toCloud.z + puff.offset.x * sin + puff.offset.z * cos;
                float radius = puff.radius * state.scale;
                float sqr = px * px + py * py + pz * pz;
                float limit = radius * detail + resortDistance;
                if (!puff.isCore && sqr > limit * limit) continue;

                // Do outro lado da camada fechada: ninguém vê.
                float pastDeck = (py + fromSurface) * side - radius * puff.flatness;
                if (deckHides && pastDeck > DeckMargin) continue;

                sorter.Add(i, sqr);
            }
        }

        sorter.Sort();
        int visible = sorter.Count;
        int[] order = sorter.Puffs;

        for (int n = 0; n < visible; n++)
        {
            int v = order[n] * 4, o = n * 6;
            indices[o] = (ushort)v;
            indices[o + 1] = indices[o + 4] = (ushort)(v + 1);
            indices[o + 2] = indices[o + 3] = (ushort)(v + 2);
            indices[o + 5] = (ushort)(v + 3);
        }

        puffMesh.SetIndexBufferData(indices, 0, 0, visible * 6, FastUpload);
        puffMesh.SetSubMesh(0, new SubMeshDescriptor(0, visible * 6), FastUpload);
        needsSort = false;
    }

    MeshRenderer CreateChild(Mesh mesh, Material material)
    {
        // Mesma layer, para as câmeras que escondem as nuvens esconderem isto também.
        var child = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
        child.transform.SetParent(transform, false);
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        var childRenderer = child.GetComponent<MeshRenderer>();
        Configure(childRenderer, material);
        return childRenderer;
    }

    static void Configure(MeshRenderer r, Material material)
    {
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.allowOcclusionWhenDynamic = false;
    }

    void RebuildLater()
    {
#if UNITY_EDITOR
        // Não é permitido criar objetos dentro de OnValidate.
        UnityEditor.EditorApplication.delayCall -= RebuildNow;
        UnityEditor.EditorApplication.delayCall += RebuildNow;
#endif
    }

#if UNITY_EDITOR
    void OnValidate() => RebuildLater();

    void RebuildNow()
    {
        if (!this || !isActiveAndEnabled) return;
        Rebuild();
        UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
    }
#endif
}
