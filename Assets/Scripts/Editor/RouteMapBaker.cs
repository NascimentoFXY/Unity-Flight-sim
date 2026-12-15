using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menu FSIM > Mapa > Atualizar o mapa das rotas. Desenha o terreno visto de cima, com cores pela altura, relevo sombreado,
/// mar e as construções (pistas, prédios) em cinza. Refazer quando o terreno mudar.
/// </summary>
public static class RouteMapBaker
{
    const string ImagePath = "Assets/Textures/Menu/MapaDasRotas.png", AssetPath = "Assets/Resources/MapaDasRotas.asset";
    const int Size = 2048;
    const float Margin = 1500f; // metros de mar em volta
    const float Nothing = -10000f;

    [MenuItem("FSIM/Mapa/Atualizar o mapa das rotas")]
    public static void Bake()
    {
        var config = Object.FindFirstObjectByType<MaterialsConfig>();
        Transform sea = SceneLinks.SeaLevel;
        if (!config || !sea)
        {
            Debug.LogWarning("Mapa das rotas: abra a cena do jogo, com o MaterialsConfig, o InstrumentReference e o terreno ligados.");
            return;
        }
        MeshRenderer[] all = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh).ToArray();
        // Fora o plano de mar gigante, que às vezes usa o mesmo material.
        MeshRenderer[] ground = all.Where(r => r.sharedMaterial == config.terrainMaterial && r.bounds.size.x < 100000f && r.bounds.size.z < 100000f).ToArray();
        if (ground.Length == 0)
        {
            Debug.LogWarning("Mapa das rotas: não achei o terreno.");
            return;
        }
        // Construções: o que está parado no mundo, perto do chão. Fora: aviões, água, nuvens e o próprio terreno.
        MeshRenderer[] buildings = all.Where(r => !ground.Contains(r) && !r.GetComponentInParent<Rigidbody>() && !r.GetComponentInParent<WaterSurface>()
            && r.bounds.size.x < 100000f && r.bounds.size.y < 120f && r.bounds.min.y < sea.position.y + 400f && !r.name.ToLower().Contains("cloud")).ToArray();

        Bounds area = ground[0].bounds;
        foreach (Renderer item in ground) area.Encapsulate(item.bounds);
        float side = Mathf.Max(area.size.x, area.size.z) + Margin * 2f;
        var corner = new Vector2(area.center.x - side * 0.5f, area.center.z - side * 0.5f);

        float[] height = Heights(ground, corner, side, area);
        float[] built = Heights(buildings, corner, side, area);
        float level = sea.position.y, cell = side / Size;

        var colors = new Color32[Size * Size];
        Color water = new Color(0.17f, 0.36f, 0.55f), shallow = new Color(0.30f, 0.55f, 0.70f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float h = height[i] - level;
                Color c;
                if (height[i] <= Nothing + 1f || h <= 0.3f) c = Color.Lerp(shallow, water, Mathf.Clamp01(-h / 30f));
                else
                {
                    c = Ramp(h);
                    // Luz vinda do noroeste, para o relevo aparecer.
                    float dx = Sample(height, x + 1, y) - Sample(height, x - 1, y), dy = Sample(height, x, y + 1) - Sample(height, x, y - 1);
                    float light = Mathf.Clamp(1f + (-dx + dy) / (2f * cell) * 0.6f, 0.6f, 1.25f);
                    c *= light;
                    if (Mathf.Repeat(h, 100f) < cell * Slope(dx, dy, cell) * 1.2f) c *= 0.85f; // curvas de nível a cada 100 m
                }
                if (built[i] > Nothing + 1f && built[i] >= height[i] - 1f) c = new Color(0.33f, 0.34f, 0.36f);
                c.a = 1f;
                colors[i] = c;
            }

        Directory.CreateDirectory(Path.GetDirectoryName(ImagePath));
        var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        image.SetPixels32(colors);
        File.WriteAllBytes(ImagePath, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(ImagePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(ImagePath);
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();

        var map = AssetDatabase.LoadAssetAtPath<RouteMap>(AssetPath);
        if (!map)
        {
            map = ScriptableObject.CreateInstance<RouteMap>();
            AssetDatabase.CreateAsset(map, AssetPath);
        }
        map.image = AssetDatabase.LoadAssetAtPath<Texture2D>(ImagePath);
        map.corner = corner - new Vector2(sea.position.x, sea.position.z);
        map.size = side;
        EditorUtility.SetDirty(map);
        AssetDatabase.SaveAssets();
        Debug.Log($"Mapa das rotas pronto: {side / 1000f:F1} km de lado, {ground.Length} blocos de terreno e {buildings.Length} construções.");
    }

    static Color Ramp(float h)
    {
        Color[] stops = { new Color(0.85f, 0.80f, 0.60f), new Color(0.42f, 0.62f, 0.33f), new Color(0.30f, 0.50f, 0.27f), new Color(0.55f, 0.50f, 0.36f), new Color(0.62f, 0.58f, 0.54f), new Color(0.95f, 0.95f, 0.95f) };
        float[] at = { 0f, 6f, 150f, 500f, 900f, 1400f };
        for (int i = 1; i < at.Length; i++)
            if (h < at[i]) return Color.Lerp(stops[i - 1], stops[i], (h - at[i - 1]) / (at[i] - at[i - 1]));
        return stops[stops.Length - 1];
    }

    static float Slope(float dx, float dy, float cell) => Mathf.Clamp(Mathf.Sqrt(dx * dx + dy * dy) / (2f * cell), 0.05f, 4f);
    static float Sample(float[] h, int x, int y) => h[Mathf.Clamp(y, 0, Size - 1) * Size + Mathf.Clamp(x, 0, Size - 1)];

    // Desenha de cima, guardando a altura de cada ponto no lugar da cor (o mesmo jeito do mapa da costa).
    static float[] Heights(MeshRenderer[] items, Vector2 corner, float side, Bounds area)
    {
        var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
        var material = new Material(Shader.Find("Hidden/FSIM/Height"));
        var commands = new CommandBuffer();
        float top = area.max.y + 500f;
        var eye = new Vector3(corner.x + side * 0.5f, top, corner.y + side * 0.5f);
        Matrix4x4 view = Matrix4x4.TRS(eye, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(1f, 1f, -1f)).inverse;
        Matrix4x4 projection = Matrix4x4.Ortho(-side * 0.5f, side * 0.5f, -side * 0.5f, side * 0.5f, 0f, top - area.min.y + 1000f);
        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(true, true, new Color(Nothing, 0f, 0f, 0f));
        commands.SetViewProjectionMatrices(view, projection);
        foreach (MeshRenderer item in items)
        {
            Mesh mesh = item.GetComponent<MeshFilter>().sharedMesh;
            for (int s = 0; s < mesh.subMeshCount; s++) commands.DrawMesh(mesh, item.localToWorldMatrix, material, s);
        }
        Graphics.ExecuteCommandBuffer(commands);

        var read = new Texture2D(Size, Size, TextureFormat.RFloat, false, true);
        RenderTexture.active = target;
        read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        float[] heights = read.GetPixelData<float>(0).ToArray();
        commands.Release();
        Object.DestroyImmediate(material);
        Object.DestroyImmediate(read);
        RenderTexture.ReleaseTemporary(target);
        return heights;
    }
}
