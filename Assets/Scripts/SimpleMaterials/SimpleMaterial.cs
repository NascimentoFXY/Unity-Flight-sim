using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Troca um material da cena por uma versão mais leve, com os mesmos valores, e sabe devolver o original.</summary>
public class SimpleMaterial
{
    static readonly int OffsetId = Shader.PropertyToID("_WorldOffset");
    static readonly int NoiseId = Shader.PropertyToID("_SimpleNoise");

    readonly string shaderName;
    readonly Func<Texture2D> createNoise;
    Material original, simple;
    Texture2D noise;
    Renderer[] users = Array.Empty<Renderer>();
    bool inUse;

    /// <param name="shaderName">Shader leve, dentro de uma pasta Resources.</param>
    public SimpleMaterial(string shaderName, Func<Texture2D> createNoise)
    {
        this.shaderName = shaderName;
        this.createNoise = createNoise;
    }

    /// <summary>Encontra quem usa o material. Chamar quando uma cena abre.</summary>
    public void Connect(Material material, Renderer[] renderers)
    {
        Apply(false);
        if (simple) Object.Destroy(simple);
        original = material;
        users = material ? renderers.Where(r => r.sharedMaterial == material).ToArray() : Array.Empty<Renderer>();
    }

    public void Apply(bool useSimple)
    {
        if (useSimple == inUse || users.Length == 0) return;
        if (useSimple && !simple && !Create()) return;
        inUse = useSimple;
        foreach (Renderer user in users) if (user) user.sharedMaterial = inUse ? simple : original;
    }

    /// <summary>A origem flutuante avisa só o material original. Chamar antes de desenhar cada quadro.</summary>
    public void Follow()
    {
        if (inUse) simple.SetVector(OffsetId, original.GetVector(OffsetId));
    }

    public void Dispose()
    {
        Apply(false);
        if (simple) Object.Destroy(simple);
        if (noise) Object.Destroy(noise);
    }

    bool Create()
    {
        var shader = Resources.Load<Shader>(shaderName);
        if (!shader || !shader.isSupported) return false; // continua com o original
        if (!noise) noise = createNoise();
        simple = new Material(original) { name = original.name + "_Leve", shader = shader, renderQueue = -1, hideFlags = HideFlags.DontSave };
        simple.SetTexture(NoiseId, noise);
        return true;
    }
}

