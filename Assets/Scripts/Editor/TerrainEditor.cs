using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TerrainGenerator))]
public class TerrainGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TerrainGenerator generator = (TerrainGenerator)target;

        GUILayout.Space(10);

        if (GUILayout.Button("Generate Terrain"))
        {
            generator.Generate();
        }
    }
}