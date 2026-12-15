using System.Collections.Generic;
using UnityEngine;

public struct CloudPuff
{
    public Vector3 offset;   // relativo ao centro da base da nuvem
    public float radius;
    public float flatness;   // altura em relação à largura: 1 = redondo, 0.3 = achatado
    public float rotation;
    public float variant;    // 0..3, qual tufo do atlas
    public bool isCore;      // tufos principais nunca somem com a distância
}

/// <summary>
/// Um tipo de nuvem: com que frequência aparece, onde fica e que forma tem.
/// Para criar um formato novo, herde desta classe; nada mais no sistema precisa mudar.
/// </summary>
public abstract class CloudType : ScriptableObject
{
    [Header("Presença no céu")]
    [Tooltip("Proporção em relação aos outros tipos da lista.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Só começa a aparecer a partir desta cobertura.")]
    [Range(0f, 1f)] public float minCoverage;
    [Tooltip("Altitude da base, em metros.")]
    public Vector2 baseAltitude = new Vector2(1300f, 1500f);

    [Header("Aparência")]
    [Tooltip("Raio horizontal mínimo e máximo, em metros.")]
    public Vector2 radius = new Vector2(400f, 1300f);
    [Tooltip("Altura em relação ao raio.")]
    public Vector2 heightRatio = new Vector2(0.4f, 0.75f);
    [Tooltip("Quanto a parte de baixo escurece, como em nuvem de chuva.")]
    [Range(0f, 1f)] public float darkness;

    /// <summary>Fração do raio em que a nuvem é maciça: outras nuvens não são desenhadas dentro dela.</summary>
    public virtual float SolidFraction => 0.8f;

    /// <param name="size">0 a 1: posição entre o menor e o maior raio deste tipo.</param>
    public abstract void AddPuffs(System.Random rng, float size, float cloudRadius, float cloudHeight, List<CloudPuff> puffs);

    public static CloudPuff CreatePuff(System.Random rng, Vector3 offset, float radius, float flatness, bool isCore) => new CloudPuff
    {
        offset = offset,
        radius = radius,
        flatness = flatness,
        rotation = Range(rng, 0f, Mathf.PI * 2f),
        variant = rng.Next(4),
        isCore = isCore
    };

    public static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    // Avisa as cenas abertas quando algo muda no Inspector.
    protected virtual void OnValidate() => CloudSettings.NotifyChanged();
}
