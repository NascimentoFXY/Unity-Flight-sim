using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Uma parte do jogo que o teste sabe desligar e religar.</summary>
public class PerformancePart
{
    public readonly string name, detail;

    /// <summary>true = desliga esta parte; false = devolve exatamente como estava.</summary>
    public readonly Action<bool> turnOff;

    public PerformancePart(string name, string detail, Action<bool> turnOff)
    {
        this.name = name;
        this.detail = detail;
        this.turnOff = turnOff;
    }
}

/// <summary>Procura na cena tudo o que vale medir. Para separar mais um grupo de objetos, adicione uma linha em ShaderGroups.</summary>
public static class PerformanceParts
{
    // Objetos separados pelo shader que usam. O que não está aqui vira "Aviões" (tem Rigidbody) ou "Prédios e cenário".
    static readonly (string shader, string name)[] ShaderGroups =
    {
        ("TerrainLit", "Terreno"),
        ("runwayLights", "Luzes da pista"),
        ("Flare", "Brilhos das luzes"),
        ("Water", "Água"),
    };

    // A partir desta quantidade na cena, um script que roda em cada objeto ganha uma medição própria.
    const int ManyScripts = 20;

    /// <param name="ownCanvas">Tela do próprio teste, que não pode sumir.</param>
    public static List<PerformancePart> Find(Canvas ownCanvas)
    {
        var parts = new List<PerformancePart>();
        AddRenderers(parts);
        AddClouds(parts);
        AddScripts(parts);
        AddEffects(parts);
        AddInterface(parts, ownCanvas);
        return parts;
    }

    static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);

    static void AddRenderers(List<PerformancePart> parts)
    {
        IEnumerable<Renderer> renderers = All<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && !r.GetComponentInParent<CloudField>());
        foreach (IGrouping<string, Renderer> group in renderers.GroupBy(GroupName))
        {
            Renderer[] items = group.ToArray();
            parts.Add(new PerformancePart(group.Key, Describe(items), off =>
            {
                foreach (Renderer item in items) if (item) item.forceRenderingOff = off;
            }));
        }
    }

    static string GroupName(Renderer renderer)
    {
        Material material = renderer.sharedMaterial;
        if (material)
            foreach ((string shader, string name) in ShaderGroups)
                if (material.shader.name.Contains(shader)) return name;
        return renderer.GetComponentInParent<Rigidbody>() ? "Aviões" : "Prédios e cenário";
    }

    static string Describe(Renderer[] renderers)
    {
        int visible = 0;
        long triangles = 0;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.isVisible) continue;
            visible++;
            if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
            for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) triangles += filter.sharedMesh.GetIndexCount(i) / 3;
        }
        string amount = triangles >= 1000000 ? $"{triangles / 1000000f:0.0} mi" : triangles >= 1000 ? $"{triangles / 1000f:0} mil" : triangles.ToString();
        return $"{visible} objetos na tela, {amount} triângulos";
    }

    static void AddClouds(List<PerformancePart> parts)
    {
        foreach (CloudField clouds in All<CloudField>())
        {
            parts.Add(new PerformancePart("Nuvens", $"tudo, com cobertura de {clouds.Coverage * 100f:0}%", off => clouds.enabled = !off));
            if (clouds.TryGetComponent(out MeshRenderer puffs))
                parts.Add(new PerformancePart("Nuvens: só os tufos", "já contado em Nuvens", off => puffs.forceRenderingOff = off));
        }
    }

    static void AddScripts(List<PerformancePart> parts)
    {
        IEnumerable<MonoBehaviour> scripts = All<MonoBehaviour>().Where(s => s.isActiveAndEnabled && s.GetType().Assembly == typeof(PerformanceParts).Assembly);
        foreach (IGrouping<Type, MonoBehaviour> group in scripts.GroupBy(s => s.GetType()))
        {
            MonoBehaviour[] items = group.ToArray();
            if (items.Length < ManyScripts) continue;
            parts.Add(new PerformancePart("Script " + group.Key.Name, $"roda em {items.Length} objetos", off =>
            {
                foreach (MonoBehaviour item in items) if (item) item.enabled = !off;
            }));
        }
    }

    static void AddEffects(List<PerformancePart> parts)
    {
        Light[] lights = All<Light>().Where(l => l.isActiveAndEnabled).ToArray();

        (Light light, LightShadows shadows)[] casters = lights.Where(l => l.shadows != LightShadows.None).Select(l => (l, l.shadows)).ToArray();
        if (casters.Length > 0)
            parts.Add(new PerformancePart("Sombras", "", off =>
            {
                foreach ((Light light, LightShadows shadows) in casters) light.shadows = off ? LightShadows.None : shadows;
            }));

        Light[] extras = lights.Where(l => l.type != LightType.Directional).ToArray();
        if (extras.Length > 0)
            parts.Add(new PerformancePart("Luzes extras", $"{extras.Length} luzes além do sol", off =>
            {
                foreach (Light light in extras) light.enabled = !off;
            }));

        Camera camera = Camera.main;
        if (!camera) return;

        if (camera.clearFlags == CameraClearFlags.Skybox && RenderSettings.skybox)
            parts.Add(new PerformancePart("Céu", "", off => camera.clearFlags = off ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox));

        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        if (data.renderPostProcessing)
            parts.Add(new PerformancePart("Efeitos de imagem", "bloom, vinheta e cores", off => data.renderPostProcessing = !off));
        if (camera.allowHDR)
            parts.Add(new PerformancePart("HDR", "cores de alta precisão", off => camera.allowHDR = !off));
    }

    static void AddInterface(List<PerformancePart> parts, Canvas ownCanvas)
    {
        Canvas[] canvases = All<Canvas>().Where(c => c.isRootCanvas && c.enabled && c != ownCanvas).ToArray();
        if (canvases.Length == 0) return;
        parts.Add(new PerformancePart("Interface", "botões, textos e barras", off =>
        {
            foreach (Canvas canvas in canvases) if (canvas) canvas.enabled = !off;
        }));
    }
}
