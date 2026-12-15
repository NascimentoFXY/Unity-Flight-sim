using Unity.Netcode;
using UnityEngine;

/// <summary>Um retrato de um avião, para enviar aos outros aparelhos. Pequeno: menos de 100 bytes.</summary>
public struct AircraftState : INetworkSerializable
{
    public double time; // relógio do aparelho que enviou
    public Double3 position; // real, e não a da cena: a origem flutuante é diferente em cada aparelho
    public Quaternion rotation;
    public Vector3 velocity;

    public float pitch, roll, yaw, brake, throttle, trim, fuel;
    public byte flaps;
    public bool gearDown;
    public byte engines; // um bit por motor: 1 = ligado

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref time);
        position.Serialize(serializer);
        serializer.SerializeValue(ref rotation);
        serializer.SerializeValue(ref velocity);
        serializer.SerializeValue(ref pitch);
        serializer.SerializeValue(ref roll);
        serializer.SerializeValue(ref yaw);
        serializer.SerializeValue(ref brake);
        serializer.SerializeValue(ref throttle);
        serializer.SerializeValue(ref trim);
        serializer.SerializeValue(ref fuel);
        serializer.SerializeValue(ref flaps);
        serializer.SerializeValue(ref engines);
        serializer.SerializeValue(ref gearDown);
    }
}
