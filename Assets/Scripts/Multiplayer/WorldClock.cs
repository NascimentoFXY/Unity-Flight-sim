using System;
using UnityEngine;

/// <summary>
/// O relógio do mundo, em segundos. Vento e nuvens usam este tempo, então com o mesmo relógio todos veem o mesmo céu.
/// Sozinho é o tempo do jogo; no multiplayer, aponte Source para o tempo do servidor.
/// </summary>
public static class WorldClock
{
    public static Func<double> Source = LocalTime;

    public static double Now => Source();

    public static double LocalTime() => Time.timeAsDouble;

    // Sem isto, uma sessão do editor sem recarregar os scripts herdaria o relógio da anterior.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState() => Source = LocalTime;
}
