using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System;
using Unity.Mathematics;

public class TerrenoParaMesh : EditorWindow
{
    // Adiciona uma opção no menu superior da Unity
    [MenuItem("Ferramentas Simulador/Terrain To Mesh")]
    public static void ShowWindow()
    {
        GetWindow<TerrenoParaMesh>("Gerador de LOD");
    }

    // Variáveis que vão aparecer na janelinha
    private GameObject TerrainGroup;
    private Terrain Terreno;
    private Transform Parent;
    private Material DefaultMaterial; // Material padrão para os objetos gerados
    private int QuantidadeLODs = 2;
    private float minDistance = 4000f;
    private Transform target;
    private Vector3 size;
    private string nomePasta = "Assets/Terrain";

    void OnGUI()
    {
        GUILayout.Label("Transformar Terreno em Mesh Leve", EditorStyles.boldLabel);

        // Campo para arrastar o terreno
        TerrainGroup = (GameObject)EditorGUILayout.ObjectField("Grupo de Terrenos:", TerrainGroup, typeof(GameObject), true);


        // Campo para arrastar o pai dos objetos gerados
        Parent = (Transform)EditorGUILayout.ObjectField("Pai dos Objetos Gerados:", Parent, typeof(Transform), true);
        target = (Transform)EditorGUILayout.ObjectField("Target Padrão: ", target, typeof(Transform), true);

        // Slider para escolher o nível de otimização
        QuantidadeLODs = EditorGUILayout.IntSlider("Nível de Otimização:", QuantidadeLODs, 2, 32);
        minDistance = EditorGUILayout.FloatField("Distancia minima LOD0", minDistance);

        DefaultMaterial = (Material)EditorGUILayout.ObjectField("Material Padrão:", DefaultMaterial, typeof(Material), false);

        nomePasta = EditorGUILayout.TextField("Nome do diretório: ", nomePasta);
        if (GUILayout.Button("Gerar LOD"))
        {
            int index = 0;
            if (TerrainGroup != null)
            {
                foreach (Transform children in TerrainGroup.transform)
                {
                    Terrain childrenTerrain = children.GetComponent<Terrain>();
                    size = childrenTerrain.terrainData.size;
                    LODLevel[] Lods = new LODLevel[QuantidadeLODs];
                    for (int i = 0; i < QuantidadeLODs; i++)
                    {
                        Lods[i] = new LODLevel();
                        Lods[i].steps = 1 + i * 4;
                        Lods[i].maxDistance = Mathf.Max(minDistance, minDistance * i * 2);
                        Lods[i].mesh = GenerateMesh(Lods[i].steps, childrenTerrain, i);
                    }
                    CreateGameobjectWithMesh(Lods, childrenTerrain.transform.position, index);
                    index++;
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Erro", "Por favor, arraste um terreno antes!", "Ok");
            }
        }
    }

    Mesh GenerateMesh(int steps, Terrain terrain, int index)
    {
        Mesh novaMesh = new Mesh();

        TerrainData dadosTerreno = terrain.terrainData;

        // 1. Pegamos o tamanho real do terreno no mundo
        Vector3 tamanhoTerreno = dadosTerreno.size;
        int hmLargura = dadosTerreno.heightmapResolution;
        int hmAltura = dadosTerreno.heightmapResolution;

        // 2. Lendo as alturas do terreno original
        float[,] alturas = dadosTerreno.GetHeights(0, 0, hmLargura, hmAltura);

        // 3. Definindo o tamanho da nova Mesh baseada na otimização escolhida
        int novaLargura = (hmLargura - 1) / steps + 1;
        int novaAltura = (hmAltura - 1) / steps + 1;

        Vector3[] vertices = new Vector3[novaLargura * novaAltura];
        Vector2[] uvs = new Vector2[vertices.Length]; // Mapeamento da textura
        int[] triangulos = new int[(novaLargura - 1) * (novaAltura - 1) * 6];

        // 4. Gerando os pontos (Vértices) da nova malha leve
        int verticeIndex = 0;
        for (int z = 0; z < novaAltura; z++)
        {
            for (int x = 0; x < novaLargura; x++)
            {
                int originalX = Mathf.RoundToInt(
                    (float)x / (novaLargura - 1) * (hmLargura - 1));

                int originalZ = Mathf.RoundToInt(
                    (float)z / (novaAltura - 1) * (hmAltura - 1));

                // Calculamos a posição do ponto no mundo 3D
                float posX = ((float)originalX / (hmLargura - 1)) * tamanhoTerreno.x;
                float posZ = ((float)originalZ / (hmAltura - 1)) * tamanhoTerreno.z;
                float posY = alturas[originalZ, originalX] * tamanhoTerreno.y;

                vertices[verticeIndex] = new Vector3(posX, posY, posZ);

                // Configura a textura para esticar certinho sobre a malha
                uvs[verticeIndex] = new Vector2((float)originalX / hmLargura, (float)originalZ / hmAltura);

                verticeIndex++;
            }
        }

        // 5. Conectando os pontos para formar os triângulos 3D
        int tIndex = 0;
        for (int z = 0; z < novaAltura - 1; z++)
        {
            for (int x = 0; x < novaLargura - 1; x++)
            {
                int atual = z * novaLargura + x;
                int proximoX = atual + 1;
                int proximaLinha = atual + novaLargura;
                int proximaLinhaProximoX = proximaLinha + 1;

                // Primeiro triângulo do quadrado
                triangulos[tIndex++] = atual;
                triangulos[tIndex++] = proximaLinha;
                triangulos[tIndex++] = proximoX;

                // Segundo triângulo do quadrado
                triangulos[tIndex++] = proximoX;
                triangulos[tIndex++] = proximaLinha;
                triangulos[tIndex++] = proximaLinhaProximoX;
            }
        }

        // 6. Criando o objeto Mesh final na Unity
        novaMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // Permite malhas grandes
        novaMesh.vertices = vertices;
        novaMesh.triangles = triangulos;
        novaMesh.uv = uvs;
        novaMesh.RecalculateNormals(); // Calcula a iluminação do terreno





        return novaMesh;

    }

    void CreateGameobjectWithMesh(LODLevel[] lods, Vector3 Position, int index)
    {
        GameObject gameobj = new GameObject("LOD_MESH_" + index);
        gameobj.transform.SetParent(Parent);
        gameobj.transform.position = Position;

        for (int i = 0; i < lods.Length; i++)
        {
            string pastaSalvar = nomePasta + "_LOD" + i;
            if (!Directory.Exists(pastaSalvar)) Directory.CreateDirectory(pastaSalvar);

            AssetDatabase.CreateAsset(lods[i].mesh, $"{pastaSalvar}/{gameobj.name}" + "_LOD" + i + "_" + index + ".asset");
            AssetDatabase.SaveAssets();
        }

        MeshFilter meshFilter = gameobj.AddComponent<MeshFilter>();
        meshFilter.mesh = lods[0].mesh;

        MeshRenderer meshRenderer = gameobj.AddComponent<MeshRenderer>();
        LODSwitcher Lodswitcher = gameobj.AddComponent<LODSwitcher>();
        Lodswitcher.lods = lods;
        Lodswitcher.chunkSize = size;
        if (target != null)
            Lodswitcher.target = target;
        // Lodswitcher.mf = meshFilter;
        meshRenderer.material = DefaultMaterial ?? new Material(Shader.Find("Standard"));

    }
}