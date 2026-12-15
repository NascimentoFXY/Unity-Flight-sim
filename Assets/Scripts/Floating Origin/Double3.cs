using UnityEngine;

[System.Serializable]
public struct Double3
{
    public double x, y, z;

    public Double3(double x, double y, double z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    public Double3(Vector3 v) : this(v.x, v.y, v.z) { }

    public static Double3 operator +(Double3 a, Double3 b)
    {
        return new Double3(a.x + b.x, a.y + b.y, a.z + b.z);
    }

    public static Double3 operator -(Double3 a, Double3 b)
    {
        return new Double3(a.x - b.x, a.y - b.y, a.z - b.z);
    }

    public void Serialize<T>(Unity.Netcode.BufferSerializer<T> serializer) where T : Unity.Netcode.IReaderWriter
    {
        serializer.SerializeValue(ref x);
        serializer.SerializeValue(ref y);
        serializer.SerializeValue(ref z);
    }

    public Vector3 ToVector3()
    {
        return new Vector3((float)x, (float)y, (float)z);
    }
}