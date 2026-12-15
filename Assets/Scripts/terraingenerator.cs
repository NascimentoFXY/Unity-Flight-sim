using UnityEngine;

public class TerrainGenerator : MonoBehaviour
{
    public Transform parent;
    public int tilesX = 10;
    public int tilesZ = 10;
    public int tileSize = 5000;
    public int heightmapResolution = 513;
    public float heightMultiplier = 3000f;

    public void Generate()
    {
        Clear(); // limpa antes de gerar

        for (int x = 0; x < tilesX; x++)
        {
            for (int z = 0; z < tilesZ; z++)
            {
                CreateTerrainTile(x, z);
            }
        }
    }

    public void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
#if UNITY_EDITOR
            DestroyImmediate(transform.GetChild(i).gameObject);
#else
            Destroy(transform.GetChild(i).gameObject);
#endif
        }
    }

    void CreateTerrainTile(int tileX, int tileZ)
    {
        TerrainData data = new TerrainData();

        data.heightmapResolution = heightmapResolution;
        data.size = new Vector3(tileSize, heightMultiplier, tileSize);

        float[,] heights = new float[heightmapResolution, heightmapResolution];

        for (int x = 0; x < heightmapResolution; x++)
        {
            for (int z = 0; z < heightmapResolution; z++)
            {
                heights[z, x] = 0f; // altura zero (plano)
            }
        }

        data.SetHeights(0, 0, heights);
        data.baseMapResolution = 1024;
        
        GameObject terrainObj = Terrain.CreateTerrainGameObject(data);
       
        // Define como filho
        terrainObj.transform.parent = parent;

        terrainObj.transform.position = new Vector3(
            tileX * tileSize,
            0,
            tileZ * tileSize
        );
    }
}