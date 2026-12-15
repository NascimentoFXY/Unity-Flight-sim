using UnityEditor;
using UnityEngine;

public static class WaterMenu
{
    /// <summary>Deixa o mar salvo na cena, para ele aparecer também sem dar Play. Sem isto, ele é criado ao dar Play.</summary>
    [MenuItem("GameObject/FSIM/Água", false, 12)]
    public static void Create()
    {
        WaterSurface sea = WaterSurface.Create();
        if (!sea)
        {
            EditorUtility.DisplayDialog("Água", "Ou a cena já tem a água nova, ou falta o plano com o material de água do MaterialsConfig.", "OK");
            return;
        }
        Undo.RegisterCreatedObjectUndo(sea.gameObject, "Criar água");
        Selection.activeGameObject = sea.gameObject;
    }
}
