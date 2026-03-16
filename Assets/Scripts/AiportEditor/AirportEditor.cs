using System.Collections.Generic;
using UnityEngine;


public class AirportEditor : MonoBehaviour
{

    public bool EditorMode;
    public bool EnableGizmos;
    public AirportVisual visualSystem;
    public EditorHandler uiHandler;

    public enum EditMode { Taxiways, Runways }

    [Header("configurações")]
    public float snapDistance = 0.2f;
    public int lineResolution = 5;

    [Range(0,1f)]
    public int curveStrengh = 1;
    public float width = 10f;

    public LayerMask groundlayer;
    public EditMode currentEditMode = EditMode.Taxiways;
    [Header("Dados Aeroporto")]

    public List<AirportNode> allNodes = new List<AirportNode>();


    public AirportNode lastNode = null;
    private Vector3 ghostPosition;



    void Update()
    {
        
        EditorMode = CameraGeneral.isInEditorMode;
        if (!EditorMode) return;
        UpdateGhostPosition();

        if (Input.GetMouseButtonDown(0))
        {
            HandlePlacement();
        }
        if (Input.GetKey(KeyCode.Escape))
        {
            lastNode = null;
        }

    }
    void UpdateGhostPosition()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition); // Cria um raio a partir da posição do mouse
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, groundlayer)) // Verifica se o raio colidiu com o chão
        {
            ghostPosition = hit.point; // Atualiza a posição do fantasma para o ponto de colisão
        }

    }
    void HandlePlacement()
    {
        AirportNode snappedNode = GetNodeNear(ghostPosition);
        if (snappedNode != null)
        {
            if (lastNode != null && lastNode != snappedNode)
            {
                ConnectNodes(lastNode, snappedNode);
            }
            lastNode = snappedNode;
        }
        else
        {

            AirportNode newNode = new AirportNode(ghostPosition, AirportNode.NodeType.Taxiway, width);
            allNodes.Add(newNode);
            if (lastNode != null) ConnectNodes(lastNode, newNode);
            lastNode = newNode;
        }
        if (!visualSystem) return;
        visualSystem.RefreshVisuals();
        if (!uiHandler) return;
        uiHandler.UpdateHierarchyUI();
    }
    void ConnectNodes(AirportNode a, AirportNode b)
    {
        //se x não tiver y na lista "connections", o adicione.
        if (!a.connections.Contains(b)) a.connections.Add(b);
        if (!b.connections.Contains(a)) b.connections.Add(a);
    }

    AirportNode GetNodeNear(Vector3 pos)
    {
        // verifica qual o node mais perto do mouse e retorna ele pra ser conectado com outro
        foreach (var node in allNodes)
        {
            if (Vector3.Distance(node.position, pos) < snapDistance)
            {
                return node;
            }

        }
        return null;
    }

    private void OnDrawGizmos()
    {
        if (!EditorMode) return;
        Gizmos.color = Color.green;
        Gizmos.DrawSphere(ghostPosition, 0.2f);
        if (lastNode != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(lastNode.position, ghostPosition);
        }

        if (!EnableGizmos) return;
        foreach (var node in allNodes)
        {
            if (node == lastNode)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawSphere(node.position, 0.2f);
            }
            else
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawSphere(node.position, 0.2f);
            }
            foreach (var connected in node.connections)
            {
                Gizmos.DrawLine(node.position, connected.position);
            }

        }

    }
}
