using UnityEngine;
using System.Collections;

public class worldRepositioning : MonoBehaviour
{
    [SerializeField] private Vector3 position;

    IEnumerator Start()
    {

        yield return null; // espera 1 frame
        transform.position = position;

        Terrain[] terrains = GetComponentsInChildren<Terrain>();

        foreach (var t in terrains)
        {
            Physics.SyncTransforms();
            t.Flush();
            TerrainData data = t.terrainData;
            t.SetNeighbors(null, null, null, null);
            t.groupingID = 0;
        }
        Terrain.SetConnectivityDirty();

    }
}