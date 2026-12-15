using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Mostra no próprio GameObject os ajustes que ficam nos assets (céu, tipos de nuvem e materiais).</summary>
[CustomEditor(typeof(CloudField))]
public class CloudFieldEditor : Editor
{
    readonly Dictionary<Object, Editor> editors = new Dictionary<Object, Editor>();

    void OnDisable()
    {
        foreach (Editor editor in editors.Values) DestroyImmediate(editor);
        editors.Clear();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty settings = serializedObject.FindProperty("settings");
        SerializedProperty puffMaterial = serializedObject.FindProperty("puffMaterial");
        SerializedProperty fogMaterial = serializedObject.FindProperty("fogMaterial");

        EditorGUILayout.HelpBox("Estes ajustes ficam salvos nos arquivos abaixo: valem para todas as cenas que os usam e não se perdem ao sair do Play Mode.", MessageType.Info);

        if (Section("Céu", "sky", true)) DrawAsset(settings.objectReferenceValue);

        var cloudSettings = settings.objectReferenceValue as CloudSettings;
        if (cloudSettings && cloudSettings.types != null)
            foreach (CloudType type in cloudSettings.types)
                if (type && Section("Tipo: " + type.name, "type." + type.name, false)) DrawAsset(type);

        if (Section("Luz e material das nuvens", "puff", false)) DrawMaterial(puffMaterial.objectReferenceValue as Material);
        if (Section("Névoa dentro da nuvem", "fog", false)) DrawMaterial(fogMaterial.objectReferenceValue as Material);

        if (cloudSettings && cloudSettings.deckMaterial && Section("Nuvens volumétricas (céu encoberto)", "deck", false)) DrawMaterial(cloudSettings.deckMaterial);

        if (Section("Arquivos usados", "files", false))
        {
            EditorGUILayout.PropertyField(settings);
            EditorGUILayout.PropertyField(puffMaterial);
            EditorGUILayout.PropertyField(fogMaterial);
        }
        serializedObject.ApplyModifiedProperties();
    }

    // Lembra se a seção estava aberta enquanto o editor estiver aberto.
    static bool Section(string title, string key, bool openByDefault)
    {
        key = "FSIM.Clouds." + key;
        EditorGUILayout.Space(2f);
        bool open = SessionState.GetBool(key, openByDefault);
        bool now = EditorGUILayout.BeginFoldoutHeaderGroup(open, title);
        EditorGUILayout.EndFoldoutHeaderGroup();
        if (now != open) SessionState.SetBool(key, now);
        return now;
    }

    void DrawAsset(Object asset)
    {
        if (!asset)
        {
            EditorGUILayout.HelpBox("Nenhum arquivo definido. Veja \"Arquivos usados\".", MessageType.Warning);
            return;
        }
        SerializedObject data = EditorFor(asset).serializedObject;
        data.Update();
        EditorGUI.indentLevel++;
        DrawPropertiesExcluding(data, "m_Script");
        EditorGUI.indentLevel--;
        data.ApplyModifiedProperties();
    }

    void DrawMaterial(Material material)
    {
        if (!material) return;
        var editor = (MaterialEditor)EditorFor(material);
        EditorGUI.BeginChangeCheck();
        editor.PropertiesDefaultGUI(MaterialEditor.GetMaterialProperties(new Object[] { material }));
        if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(material);
    }

    Editor EditorFor(Object asset)
    {
        if (!editors.TryGetValue(asset, out Editor editor) || !editor)
            editors[asset] = editor = CreateEditor(asset);
        return editor;
    }
}
