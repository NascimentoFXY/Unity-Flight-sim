using UnityEngine;

/// <summary>
/// Malha do mar: um ponto embaixo da câmera e três anéis em volta. Cada vértice guarda só a direção (x e z) e o número do anel (y);
/// a distância de cada anel é calculada no Water.shader, porque depende da câmera.
/// </summary>
public static class WaterMesh
{
    const int Sides = 24, Rings = 3;

    public static Mesh Build()
    {
        var vertices = new Vector3[1 + Sides * Rings];
        var triangles = new int[Sides * 3 + Sides * 6 * (Rings - 1)];
        int t = 0;

        for (int ring = 0; ring < Rings; ring++)
            for (int side = 0; side < Sides; side++)
            {
                float angle = side * Mathf.PI * 2f / Sides;
                int here = 1 + ring * Sides + side, next = 1 + ring * Sides + (side + 1) % Sides;
                vertices[here] = new Vector3(Mathf.Cos(angle), ring + 1f, Mathf.Sin(angle));

                if (ring == 0)
                {
                    (triangles[t++], triangles[t++], triangles[t++]) = (0, next, here);
                    continue;
                }
                (triangles[t++], triangles[t++], triangles[t++]) = (here - Sides, next, here);
                (triangles[t++], triangles[t++], triangles[t++]) = (here - Sides, next - Sides, next);
            }

        return new Mesh
        {
            name = "Água",
            hideFlags = HideFlags.HideAndDontSave,
            vertices = vertices,
            triangles = triangles,
            bounds = new Bounds(Vector3.zero, Vector3.one * 1000000f) // o mar está sempre à vista: quem o põe no lugar é o shader
        };
    }
}
