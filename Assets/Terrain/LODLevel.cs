using UnityEngine;
[System.Serializable]
public class LODLevel
{
    public int steps = 1;
    public float maxDistance = 100f;

    [HideInInspector]
    public Mesh mesh;
}
