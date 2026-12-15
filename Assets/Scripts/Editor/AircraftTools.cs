using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu FSIM > Aviões: ajuda a pôr aviões na lista do jogo (Resources/AircraftCatalog).
/// Para um avião novo: monte-o na cena, selecione-o, salve como prefab, adicione uma linha na lista e tire a foto.
/// </summary>
public static class AircraftTools
{
    const string PrefabFolder = "Assets/Prefabs/Aircraft", PhotoFolder = "Assets/Textures/Aircraft";
    const int Width = 1024, Height = 448;

    [MenuItem("FSIM/Aviões/Salvar o avião selecionado como prefab")]
    static void SaveSelected()
    {
        GameObject selected = Selection.activeGameObject;
        AircraftController aircraft = selected ? selected.GetComponentInParent<AircraftController>() : null;
        if (!aircraft)
        {
            EditorUtility.DisplayDialog("Nenhum avião selecionado", "Clique em um avião na cena (na Hierarchy) e tente de novo.", "OK");
            return;
        }
        string path = $"{PrefabFolder}/{aircraft.name.Trim('=', ' ')}.prefab";
        if (File.Exists(path) && !EditorUtility.DisplayDialog("O prefab já existe", $"Trocar {path} pelo avião da cena?", "Trocar", "Cancelar")) return;

        // O personagem é um só e fica na cena; dentro do prefab, cada avião viria com um.
        foreach (PlayerController player in aircraft.GetComponentsInChildren<PlayerController>(true))
            Undo.SetTransformParent(player.transform, aircraft.transform.parent, "Tirar o personagem do avião");
        Directory.CreateDirectory(PrefabFolder);
        EditorGUIUtility.PingObject(PrefabUtility.SaveAsPrefabAssetAndConnect(aircraft.gameObject, path, InteractionMode.UserAction));
    }

    [MenuItem("FSIM/Aviões/Tirar a foto dos aviões da lista")]
    public static void PhotographAll()
    {
        var catalog = new SerializedObject(AircraftCatalog.Instance);
        SerializedProperty list = catalog.FindProperty("aircraft");
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            var prefab = (AircraftController)entry.FindPropertyRelative("prefab").objectReferenceValue;
            if (prefab) entry.FindPropertyRelative("photo").objectReferenceValue = Photograph(prefab);
        }
        catalog.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    // De lado, com o nariz para a esquerda, e o fundo transparente.
    static Sprite Photograph(AircraftController prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            var aircraft = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, scene);
            aircraft.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (BillboardFlare flare in aircraft.GetComponentsInChildren<BillboardFlare>(true)) flare.gameObject.SetActive(false);
            foreach (Light lamp in aircraft.GetComponentsInChildren<Light>(true)) lamp.enabled = false;
            foreach (Camera other in aircraft.GetComponentsInChildren<Camera>(true)) other.enabled = false;

            Bounds bounds = default;
            foreach (MeshRenderer part in aircraft.GetComponentsInChildren<MeshRenderer>())
                if (bounds.size == Vector3.zero) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);

            AddLight(scene, new Vector3(45f, 60f, 0f), 1.6f);
            AddLight(scene, new Vector3(10f, 120f, 0f), 0.6f);

            var cam = New<Camera>(scene, "Foto");
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.targetTexture = target;
            cam.fieldOfView = 12f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 2000f;
            cam.transform.rotation = Quaternion.Euler(8f, 62f, 0f);
            float half = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float distance = Mathf.Max(bounds.size.z * 0.56f / (Mathf.Tan(half) * Width / Height), bounds.size.y * 0.8f / Mathf.Tan(half));
            cam.transform.position = bounds.center - cam.transform.forward * (distance + bounds.extents.x);
            cam.Render();

            return Save(target, prefab.name);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    static Sprite Save(RenderTexture target, string name)
    {
        // Desenhada no dobro do tamanho e reduzida: sem serrilhado.
        var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(target, small);
        RenderTexture.active = small;
        var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(small);

        Directory.CreateDirectory(PhotoFolder);
        string path = $"{PhotoFolder}/{name}.png";
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void AddLight(UnityEngine.SceneManagement.Scene scene, Vector3 angles, float intensity)
    {
        var light = New<Light>(scene, "Luz");
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.transform.eulerAngles = angles;
    }

    static T New<T>(UnityEngine.SceneManagement.Scene scene, string name) where T : Component
    {
        var item = new GameObject(name, typeof(T));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(item, scene);
        return item.GetComponent<T>();
    }
}
