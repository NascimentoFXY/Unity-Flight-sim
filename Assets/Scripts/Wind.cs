using UnityEngine;

/// <summary>O vento do mundo, igual para todos os aviões. Quem muda os valores é o WindPanel (e, no multiplayer, o servidor).</summary>
public class Wind : MonoBehaviour
{
    public float WindSpeed = 0f;

    [Range(0, 150)]
    public float GustIntensity = 0f;

    [Range(0, 5)]
    public float GustFrequency = 0f;
    [SerializeField] private float gust;
    [Range(0, 360)]
    public float WindDirection = 0;

    public Vector3 WindVector { get; private set; }


    // Update is called once per frame
    void FixedUpdate()
    {
        float rad = WindDirection * Mathf.Deg2Rad;

        float time = (float)WorldClock.Now * GustFrequency;

        float gustPerlin = Mathf.PerlinNoise(time, time + 100f) * 2f - 1f;

        float gustDirection = gustPerlin * GustIntensity * Mathf.Deg2Rad;

        float speedNoise = Mathf.PerlinNoise(time + 100f, 0f);

        float finalSpeed = WindSpeed + (speedNoise - 0.5f) * 2f * GustIntensity;

        gust = gustDirection;

        Vector3 direction = new Vector3(
            Mathf.Sin(rad + gustDirection),
            0,
            Mathf.Cos(rad + gustDirection)
        );

        WindVector = direction * finalSpeed;


    }
}
