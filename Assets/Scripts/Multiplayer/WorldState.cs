using Unity.Netcode;

/// <summary>O que precisa ser igual para todos no mundo: relógio, hora do dia, nuvens e vento.</summary>
public struct WorldState : INetworkSerializable
{
    public double clock; // WorldClock
    public float timeOfDay, dayDuration, cloudCoverage;
    public float windDirection, windSpeed, gustIntensity, gustFrequency;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clock);
        serializer.SerializeValue(ref timeOfDay);
        serializer.SerializeValue(ref dayDuration);
        serializer.SerializeValue(ref cloudCoverage);
        serializer.SerializeValue(ref windDirection);
        serializer.SerializeValue(ref windSpeed);
        serializer.SerializeValue(ref gustIntensity);
        serializer.SerializeValue(ref gustFrequency);
    }
}
