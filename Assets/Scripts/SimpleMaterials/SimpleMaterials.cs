using UnityEngine;

/// <summary>Os materiais que têm versão leve: o terreno do MaterialsConfig. A água não precisa: o Water.shader já fica leve sozinho.</summary>
public class SimpleMaterials
{
    readonly SimpleMaterial terrain = new SimpleMaterial("TerrainLitSimple", SimpleNoise.CreateValue);

    public void Connect()
    {
        MaterialsConfig config = MaterialsConfig.instance;
        Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        terrain.Connect(config ? config.terrainMaterial : null, renderers);
    }

    public void Apply(bool useSimple)
    {
        terrain.Apply(useSimple);
    }

    public void Follow()
    {
        terrain.Follow();
    }

    public void Dispose()
    {
        terrain.Dispose();
    }
}
