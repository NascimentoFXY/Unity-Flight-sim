using UnityEngine;

/// <summary>Troca a malha deste bloco do terreno conforme a distância até o alvo.</summary>
public class LODSwitcher : MonoBehaviour
{
    public LODLevel[] lods;


    public MeshFilter mf;
    public Mesh mesh;
    public Transform target;
    public float distance = 10f;
    public Vector3 chunkSize;
    public Vector3 center => transform.position + new Vector3(chunkSize.x *0.5f, 0f, chunkSize.z*0.5f);

    Mesh lightMesh; // lods[0] com um quarto dos triângulos, feita só quando uma qualidade mais leve precisa

    void Awake()
    {
        mf = GetComponent<MeshFilter>();
    }

    void OnDestroy()
    {
        if (lightMesh) Destroy(lightMesh);
    }

    void Update()
    {
        distance = Vector3.Distance(center, target.position);
        Mesh wanted = GetMesh();
        if (wanted == mesh && mf.sharedMesh == wanted) return;
        mesh = wanted;
        mf.sharedMesh = wanted;
    }

    Mesh GetMesh()
    {
        QualityPreset quality = GameQuality.Current;
        for (int i = 0; i < lods.Length - 1; i++)
        {
            float reach = lods[i].maxDistance;
            if (i == 0 && quality.terrainDetailDistance > 0f) reach = Mathf.Min(reach, quality.terrainDetailDistance);
            if (distance > reach) continue;
            return i == 0 && quality.lightTerrain ? LightMesh : lods[i].mesh;
        }
        return lods[lods.Length - 1].mesh;
    }

    Mesh LightMesh
    {
        get
        {
            if (!lightMesh) lightMesh = TerrainMeshReducer.Half(lods[0].mesh);
            return lightMesh ? lightMesh : lods[0].mesh;
        }
    }
}
