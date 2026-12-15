using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// <summary>
/// Menu FSIM > Água > Atualizar o mapa da costa. Olha o terreno de cima e guarda, em uma imagem, a distância de cada ponto até a praia.
/// O shader do mar usa essa imagem para a água clara e a espuma. Refazer quando o terreno mudar.
/// </summary>
public static class ShoreMapBaker
{
    const string MapPath = "Assets/Textures/Water/MapaDaCosta.png", MaterialPath = "Assets/Resources/Agua.mat";
    const int Size = 2048;
    const float Range = 640f, Land = 128f; // metros guardados no mar e em terra. Iguais ao Water.shader
    const float Nothing = -10000f;

    static readonly (int x, int y)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    [MenuItem("FSIM/Água/Atualizar o mapa da costa")]
    public static void Bake()
    {
        var config = Object.FindFirstObjectByType<MaterialsConfig>();
        var water = Object.FindFirstObjectByType<WaterSurface>();
        Transform sea = water ? water.transform : SceneLinks.SeaLevel;
        Renderer[] ground = new Renderer[0];
        if (config && sea)
            ground = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial == config.terrainMaterial && r.bounds.max.y > sea.position.y).ToArray();
        if (ground.Length == 0)
        {
            Debug.LogWarning("Mapa da costa: não achei o terreno. Abra a cena do jogo, com o MaterialsConfig e o terreno ligados.");
            return;
        }

        // Uma folga em volta, para a água clara não ser cortada na borda do mapa.
        Bounds area = ground[0].bounds;
        foreach (Renderer item in ground) area.Encapsulate(item.bounds);
        float side = Mathf.Max(area.size.x, area.size.z) + Range * 2f;
        var corner = new Vector2(area.center.x - side * 0.5f, area.center.z - side * 0.5f);

        float level = sea.position.y + (water ? 0f : 0.5f);
        float[] distance = ToShore(ReadHeights(ground, corner, side, area), level, side / Size);
        Texture2D map = Save(distance);

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        material.SetTexture("_ShoreMap", map);
        material.SetVector("_ShoreArea", new Vector4(corner.x - sea.position.x, corner.y - sea.position.z, side, 0f));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log($"Mapa da costa pronto: {ground.Length} blocos de terreno, {side / Size:F1} m por ponto.");
    }

    // Desenha o terreno visto de cima em uma textura que guarda a altura no lugar da cor.
    static float[] ReadHeights(Renderer[] ground, Vector2 corner, float side, Bounds area)
    {
        var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
        var material = new Material(Shader.Find("Hidden/FSIM/Height"));
        var commands = new CommandBuffer();

        var eye = new Vector3(corner.x + side * 0.5f, area.max.y + 10f, corner.y + side * 0.5f);
        Matrix4x4 view = Matrix4x4.TRS(eye, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(1f, 1f, -1f)).inverse;
        Matrix4x4 projection = Matrix4x4.Ortho(-side * 0.5f, side * 0.5f, -side * 0.5f, side * 0.5f, 0f, area.size.y + 20f);
        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(true, true, new Color(Nothing, 0f, 0f, 0f));
        commands.SetViewProjectionMatrices(view, projection);
        foreach (Renderer item in ground)
            commands.DrawMesh(item.GetComponent<MeshFilter>().sharedMesh, item.localToWorldMatrix, material);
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

    // Distância até a praia: positiva no mar, negativa em terra.
    static float[] ToShore(float[] heights, float sea, float step)
    {
        var distance = new float[heights.Length];

        // Ao lado da praia, a altura dos dois vizinhos diz em que ponto entre eles a água começa.
        for (int i = 0; i < heights.Length; i++)
        {
            int x = i % Size, y = i / Size;
            float here = heights[i] - sea;
            distance[i] = 1e6f;
            foreach ((int ox, int oy) in Sides)
            {
                if (!Inside(x + ox, y + oy)) continue;
                float there = heights[(y + oy) * Size + x + ox] - sea;
                if (here > 0f != there > 0f) distance[i] = Mathf.Min(distance[i], step * here / (here - there));
            }
        }

        // O resto recebe a distância do vizinho mais o passo até ele: uma passada para cada lado.
        for (int pass = 0; pass < 2; pass++)
        {
            int back = pass == 0 ? -1 : 1;
            (int x, int y, float length)[] before = { (back, 0, step), (0, back, step), (back, back, step * 1.4142f), (-back, back, step * 1.4142f) };
            for (int n = 0; n < distance.Length; n++)
            {
                int i = pass == 0 ? n : distance.Length - 1 - n, x = i % Size, y = i / Size;
                foreach ((int ox, int oy, float length) in before)
                    if (Inside(x + ox, y + oy)) distance[i] = Mathf.Min(distance[i], distance[(y + oy) * Size + x + ox] + length);
            }
        }

        for (int i = 0; i < distance.Length; i++) if (heights[i] > sea) distance[i] = -distance[i];
        return distance;
    }

    static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

    static Texture2D Save(float[] distance)
    {
        byte[] pixels = distance.Select(d => (byte)(Mathf.Clamp01((d + Land) / (Range + Land)) * 255f + 0.5f)).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(MapPath));
        File.WriteAllBytes(MapPath, ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8_UNorm, Size, Size));
        AssetDatabase.ImportAsset(MapPath);

        var importer = (TextureImporter)AssetImporter.GetAtPath(MapPath);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.textureType = TextureImporterType.SingleChannel;
        settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        settings.sRGBTexture = false;
        settings.mipmapEnabled = true;
        settings.wrapMode = TextureWrapMode.Clamp;
        settings.filterMode = FilterMode.Trilinear;
        importer.SetTextureSettings(settings);
        importer.maxTextureSize = Size;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
    }
}
