using UnityEditor;
using UnityEngine;

public static class CloudFieldMenu
{
    const string Folder = "Assets/Shaders/Clouds";

    /// <summary>Cria o céu já configurado, como filho do WorldRoot quando a cena usa origem flutuante.</summary>
    [MenuItem("GameObject/FSIM/Nuvens", false, 10)]
    public static void Create()
    {
        var go = new GameObject("Clouds", typeof(CloudField));
        var field = new SerializedObject(go.GetComponent<CloudField>());
        field.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CloudSettings>($"{Folder}/CloudSettings.asset");
        field.FindProperty("puffMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/CloudPuff.mat");
        field.FindProperty("fogMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/CloudFog.mat");
        field.ApplyModifiedPropertiesWithoutUndo();

        var origin = Object.FindFirstObjectByType<FloatingOrigin>();
        if (origin && origin.WorldRoot) go.transform.SetParent(origin.WorldRoot.transform, false);

        Undo.RegisterCreatedObjectUndo(go, "Criar nuvens");
        go.GetComponent<CloudField>().Rebuild();
        Selection.activeGameObject = go;
    }

    /// <summary>Cria uma luz de cidade no meio da janela Scene. Depois é só arrastar até a cidade.</summary>
    [MenuItem("GameObject/FSIM/Luz de cidade nas nuvens", false, 11)]
    public static void CreateCity()
    {
        var go = new GameObject("Luz de cidade", typeof(CloudCityLight));
        var origin = Object.FindFirstObjectByType<FloatingOrigin>();
        if (origin && origin.WorldRoot) go.transform.SetParent(origin.WorldRoot.transform, false);
        if (SceneView.lastActiveSceneView) go.transform.position = SceneView.lastActiveSceneView.pivot;

        Undo.RegisterCreatedObjectUndo(go, "Criar luz de cidade");
        Selection.activeGameObject = go;
    }
}
