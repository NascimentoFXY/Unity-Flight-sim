using UnityEngine;
using System.Collections.Generic;
using NUnit.Framework;
// [ExecuteAlways]
public class AirportVisual : MonoBehaviour
{
    [Header("Referências")]
    public AirportEditor editor;

    [Header("Configurações de Geometria")]
    private int curveStrengh;
    private int lineResolution;
    Mesh mesh;
    List<Vector3> SideVertex = new List<Vector3>();
    List<Vector3> midPoints = new List<Vector3>();
    private HashSet<string> drawnConnections = new HashSet<string>();

    public float CurveStrength = 0.5f;
    void Start()
    {
        mesh = new Mesh();
        GetComponent<MeshFilter>().mesh = mesh;

    }
    void Update()
    {   
        float prevCS = CurveStrength;
        curveStrengh = editor.curveStrengh;
        lineResolution = editor.lineResolution;
        if (CurveStrength != prevCS)
        {
            RefreshVisuals();
            Debug.Log("Atualizou");
        }

    }
    public void RefreshVisuals()
    {

        DrawStraightSegment();

    }

    private void DrawStraightSegment()
    {
        List<AirportNode> allNodes = editor.allNodes;


        if (allNodes.Count < 2) return;
        List<Vector3> Vertices = new List<Vector3>();
        List<int> Triangles = new List<int>();
        /*
                for (int i = 0; i < allNodes.Count; i++)
                {
                    Vector3 point = editor.allNodes[i].position + Vector3.up * 0.01f;
                    Vector3 forward;
                    //0---------1------------2
                    if (i == 0)
                        forward = (editor.allNodes[i + 1].position - point).normalized;
                    else if (i < allNodes.Count - 1)
                        forward = (editor.allNodes[i + 1].position - editor.allNodes[i - 1].position).normalized;
                    else
                        forward = (point - editor.allNodes[i - 1].position).normalized;


                    Vector3 right = Vector3.Cross(forward, Vector3.up);

                    Vector3 leftVertex = point - right * (width / 2f);
                    Vector3 rightVertex = point + right * (width / 2f);

                    Vertices.Add(rightVertex);
                    Vertices.Add(leftVertex);

                    SideVertex.Add(leftVertex);
                    SideVertex.Add(rightVertex);
                }
        */
        for (int i = 0; i < allNodes.Count - 1; i++)
        {
            Vector3 start = allNodes[i].position;
            Vector3 end = allNodes[i + 1].position;
            


            for (int j = 0; j < lineResolution; j++)
            {
                float t = j / (float)lineResolution;
                Vector3 LinearPoint = Vector3.Lerp(start, end, t);

                Vector3 catPoints = CatmullRom(
                    allNodes[Mathf.Max(i - 1, 0)].position,
                    allNodes[i].position,
                    allNodes[i + 1].position,
                    allNodes[Mathf.Min(i + 2, allNodes.Count - 2)].position,
                    t
                );
                Vector3 finalPoint = Vector3.Lerp(LinearPoint, catPoints, CurveStrength) + Vector3.up * 0.01f;
                midPoints.Add(finalPoint);


                Vector3 forward = (end - start).normalized;

                Vector3 right = Vector3.Cross(forward, Vector3.up).normalized;
                Vector3 leftVertex, rightVertex;

                leftVertex = finalPoint - right * (allNodes[i].width / 2f);
                rightVertex = finalPoint + right * (allNodes[i].width / 2f);

                Vertices.Add(transform.InverseTransformPoint(rightVertex));
                Vertices.Add(transform.InverseTransformPoint(leftVertex));

                SideVertex.Add(rightVertex);
                SideVertex.Add(leftVertex);

            }
        }


        for (int i = 0; i < Vertices.Count - 2; i += 2)
        {

            Triangles.Add(i);
            Triangles.Add(i + 2);
            Triangles.Add(i + 1);

            Triangles.Add(i + 1);
            Triangles.Add(i + 2);
            Triangles.Add(i + 3);

        }
        ;

        mesh.Clear();

        mesh.vertices = Vertices.ToArray();
        mesh.triangles = Triangles.ToArray();
        mesh.RecalculateNormals();
    }

    private Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
          (2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
          (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }
    void OnDrawGizmos()
    {
        if (!editor.EnableGizmos) return;
        Gizmos.color = Color.red;
        foreach (Vector3 pos in SideVertex)
        {
            Gizmos.DrawSphere(pos, 0.2f);

        }
        foreach (Vector3 pos in midPoints)
        {
            Gizmos.DrawSphere(pos, 0.2f);
        }

    }

}