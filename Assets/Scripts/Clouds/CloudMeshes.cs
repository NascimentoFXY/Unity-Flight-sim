using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Malhas das nuvens. São montadas uma vez; os shaders cuidam de posicioná-las em volta da câmera.</summary>
public static class CloudMeshes
{
    const float HugeBounds = 1e6f; // o shader posiciona tudo em volta da câmera, então nunca pode ser cortado

    /// <summary>Um quad por tufo. Os vértices nunca mudam; a CPU só reordena os índices.</summary>
    public static Mesh BuildPuffs(CloudLayout layout)
    {
        int count = layout.puffs.Length;
        if (count * 4 > ushort.MaxValue) Debug.LogError("Tufos demais para índices de 16 bits. Reduza as nuvens ou os tufos por nuvem.");

        var offsets = new Vector3[count * 4];
        var corners = new Vector4[count * 4];
        var cloudData = new Vector4[count * 4];
        var extra = new Vector4[count * 4];

        for (int c = 0; c < layout.clouds.Length; c++)
        {
            CloudShape cloud = layout.clouds[c];
            for (int i = cloud.firstPuff; i < cloud.firstPuff + cloud.puffCount; i++)
            {
                CloudPuff puff = layout.puffs[i];
                for (int k = 0; k < 4; k++)
                {
                    int v = i * 4 + k;
                    offsets[v] = puff.offset;
                    corners[v] = new Vector4((k & 1) * 2 - 1, (k >> 1) * 2 - 1, puff.radius, puff.rotation);
                    cloudData[v] = new Vector4(c, cloud.radius, cloud.height, cloud.baseFade);
                    extra[v] = new Vector4(puff.variant, puff.isCore ? 1f : 0f, puff.flatness, cloud.darkness);
                }
            }
        }

        Mesh mesh = Create("CloudPuffs");
        mesh.MarkDynamic();
        mesh.SetVertices(offsets);
        mesh.SetUVs(0, corners);
        mesh.SetUVs(1, cloudData);
        mesh.SetUVs(2, extra);
        mesh.SetIndexBufferParams(count * 6, IndexFormat.UInt16);
        mesh.subMeshCount = 1;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * HugeBounds);
        return mesh;
    }

    /// <summary>Dois planos na frente da câmera (z escolhe qual). O que está mais perto que eles, como o próprio avião, continua visível.</summary>
    public static Mesh BuildFog()
    {
        Mesh mesh = Create("CloudFog");
        mesh.vertices = new[]
        {
            new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(-1, 1, 1), new Vector3(1, 1, 1),
            new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0)
        };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * HugeBounds);
        return mesh;
    }

    /// <summary>Disco até o horizonte. y = 1 nos anéis na altitude da camada; o último anel (y = 0) fica na altura da câmera e fecha o horizonte.</summary>
    public static Mesh BuildDeck()
    {
        const int Segments = 32, Slices = 3;
        float[] rings = { 600f, 2000f, 6000f, 18000f, 60000f, 200000f, 200000f };
        var vertices = new List<Vector3> { Vector3.up };
        var triangles = new List<int>();

        for (int r = 0; r < rings.Length; r++)
            for (int s = 0; s < Segments; s++)
            {
                float angle = s * Mathf.PI * 2f / Segments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * rings[r], r == rings.Length - 1 ? 0f : 1f, Mathf.Sin(angle) * rings[r]));

                int next = (s + 1) % Segments;
                int a = 1 + r * Segments + s, b = 1 + r * Segments + next;
                if (r == 0) triangles.AddRange(new[] { 0, a, b });
                else triangles.AddRange(new[] { a - Segments, a, b, a - Segments, b, b - Segments });
            }

        // Uma cópia por fatia de profundidade, da mais distante para a mais próxima (ver CloudDeck.shader).
        var sliced = new List<Vector3>();
        var slices = new List<Vector2>();
        var slicedTriangles = new List<int>();
        for (int slice = Slices - 1; slice >= 0; slice--)
        {
            foreach (int index in triangles) slicedTriangles.Add(index + sliced.Count);
            foreach (Vector3 vertex in vertices) slices.Add(new Vector2(slice, 0f));
            sliced.AddRange(vertices);
        }

        Mesh mesh = Create("CloudDeck");
        mesh.SetVertices(sliced);
        mesh.SetUVs(0, slices);
        mesh.SetTriangles(slicedTriangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * HugeBounds);
        return mesh;
    }

    /// <summary>Os quatro cilindros da neblina. Ver CloudHaze.shader.</summary>
    public static Mesh BuildHaze()
    {
        const int Segments = 24, Shells = 4;
        var vertices = new List<Vector3>();
        var shells = new List<Vector2>();
        var triangles = new List<int>();
        Mesh mesh = Create("CloudHaze");

        for (int shell = 0; shell < Shells; shell++)
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s * Mathf.PI * 2f / Segments;
                for (int y = -1; y <= 1; y += 2)
                {
                    vertices.Add(new Vector3(Mathf.Cos(angle), y, Mathf.Sin(angle)));
                    shells.Add(new Vector2(shell, 0f));
                }
            }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, shells);

        // Do mais longe para o mais perto, como pede a transparência.
        for (int shell = Shells - 1; shell >= 0; shell--) AddShell(shell);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * HugeBounds);
        return mesh;

        void AddShell(int shell)
        {
            int first = shell * (Segments + 1) * 2;
            for (int a = first; a < first + Segments * 2; a += 2) triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
        }
    }

    static Mesh Create(string name) => new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
}
