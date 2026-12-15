using UnityEngine;

/// <summary>Faz uma cópia mais leve de uma malha de terreno em grade, usando um ponto a cada dois em cada direção.</summary>
public static class TerrainMeshReducer
{
    /// <returns>null quando a malha não pode ser lida ou não é uma grade quadrada.</returns>
    public static Mesh Half(Mesh source)
    {
        if (!source || !source.isReadable) return null;
        int side = Mathf.RoundToInt(Mathf.Sqrt(source.vertexCount));
        if (side * side != source.vertexCount || side < 5 || side % 2 == 0) return null; // ímpar: as bordas continuam no lugar

        Vector3[] vertices = source.vertices;
        int half = side / 2 + 1;
        var mesh = new Mesh { name = source.name + "_Leve", hideFlags = HideFlags.DontSave, vertices = Pick(vertices, side, half) };
        if (source.normals.Length == vertices.Length) mesh.normals = Pick(source.normals, side, half);
        if (source.tangents.Length == vertices.Length) mesh.tangents = Pick(source.tangents, side, half);
        if (source.uv.Length == vertices.Length) mesh.uv = Pick(source.uv, side, half);

        // A grade pode ter sido criada por linhas ou por colunas: os triângulos precisam ficar virados para cima.
        bool flip = Vector3.Cross(vertices[side] - vertices[0], vertices[1] - vertices[0]).y < 0f;
        var triangles = new int[(half - 1) * (half - 1) * 6];
        int t = 0;
        for (int row = 0; row < half - 1; row++)
            for (int column = 0; column < half - 1; column++)
            {
                int a = row * half + column, b = a + half;
                triangles[t++] = a;
                triangles[t++] = flip ? a + 1 : b;
                triangles[t++] = flip ? b : a + 1;
                triangles[t++] = a + 1;
                triangles[t++] = flip ? b + 1 : b;
                triangles[t++] = flip ? b : b + 1;
            }
        mesh.triangles = triangles;
        mesh.bounds = source.bounds;
        mesh.UploadMeshData(true); // libera a cópia na memória
        return mesh;
    }

    static T[] Pick<T>(T[] values, int side, int half)
    {
        var picked = new T[half * half];
        for (int row = 0; row < half; row++)
            for (int column = 0; column < half; column++) picked[row * half + column] = values[row * 2 * side + column * 2];
        return picked;
    }
}
