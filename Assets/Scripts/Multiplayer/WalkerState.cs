using Unity.Netcode;

/// <summary>Onde está um personagem. Dentro de um avião, a posição é contada a partir dele: assim ninguém escorrega lá dentro.</summary>
public struct WalkerState : INetworkSerializable
{
    public const ulong NoVehicle = ulong.MaxValue;

    public ulong vehicle; // número do avião na rede (NetworkAircraft), ou NoVehicle
    public Double3 position; // no avião, ou real no mundo
    public float yaw;

    public bool InVehicle => vehicle != NoVehicle;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref vehicle);
        position.Serialize(serializer);
        serializer.SerializeValue(ref yaw);
    }
}
