using System;
using Unity.Netcode;

/// <summary>O lugar de um passageiro: qual avião da rede e qual assento dele. O piloto é à parte (NetworkAircraft), porque também calcula o voo.</summary>
public struct SeatTicket : INetworkSerializeByMemcpy, IEquatable<SeatTicket>
{
    public ulong aircraft;
    public int seat;

    public static readonly SeatTicket None = new SeatTicket { aircraft = ulong.MaxValue, seat = -1 };
    public bool IsNone => seat < 0;

    public bool Equals(SeatTicket other) => aircraft == other.aircraft && seat == other.seat;
}
