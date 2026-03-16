using System.Collections.Generic;
using UnityEngine;

public class AirportNode
{
    public static int globalcount;
    public int id;
    public Vector3 position;
    public List<AirportNode> connections = new List<AirportNode>();
    public NodeType nodeType;
    public float width;

    public enum NodeType { Runway, Taxiway, Gate }

    public AirportNode (Vector3 pos, NodeType type, float width)
    {
        globalcount++;
        id = globalcount;
        position = pos;
        nodeType = type;
        this.width = width;

    }

}
