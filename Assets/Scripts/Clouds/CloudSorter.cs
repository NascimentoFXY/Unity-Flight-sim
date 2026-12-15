using System;

/// <summary>
/// Põe os tufos em ordem, do mais distante para o mais próximo. Em vez de comparar um com o outro, distribui todos em 256 "gavetas"
/// de distância, duas vezes (radix sort): o tempo cresce só com a quantidade de tufos.
/// </summary>
public class CloudSorter
{
    const int Drawers = 256;

    /// <summary>Os tufos na ordem certa, depois do Sort. Pode trocar de vetor a cada Sort: leia sempre daqui.</summary>
    public int[] Puffs { get; private set; }
    public int Count { get; private set; }

    readonly int[] starts = new int[Drawers];
    ushort[] keys, otherKeys;
    int[] otherPuffs;

    public CloudSorter(int capacity)
    {
        keys = new ushort[capacity];
        otherKeys = new ushort[capacity];
        Puffs = new int[capacity];
        otherPuffs = new int[capacity];
    }

    public void Clear() => Count = 0;

    public void Add(int puff, float sqrDistance)
    {
        // Os bits de um número positivo crescem junto com ele. 16 bastam: a diferença entre gavetas é de 0,05% da distância.
        int nearness = (BitConverter.SingleToInt32Bits(Math.Max(sqrDistance, 1f)) - BitConverter.SingleToInt32Bits(1f)) >> 13;
        keys[Count] = (ushort)(ushort.MaxValue - Math.Min(nearness, ushort.MaxValue));
        Puffs[Count++] = puff;
    }

    public void Sort()
    {
        Distribute(0);
        Distribute(8);
    }

    void Distribute(int shift)
    {
        Array.Clear(starts, 0, Drawers);
        for (int i = 0; i < Count; i++) starts[(keys[i] >> shift) & 255]++;
        for (int d = 0, next = 0; d < Drawers; d++) (starts[d], next) = (next, next + starts[d]);
        for (int i = 0; i < Count; i++)
        {
            int place = starts[(keys[i] >> shift) & 255]++;
            otherKeys[place] = keys[i];
            otherPuffs[place] = Puffs[i];
        }
        (keys, otherKeys) = (otherKeys, keys);
        (Puffs, otherPuffs) = (otherPuffs, Puffs);
    }
}
