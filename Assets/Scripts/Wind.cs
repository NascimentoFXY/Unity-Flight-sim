using UnityEngine;

public class Wind : MonoBehaviour
{
    public float WindSpeed = 0f;
    [Range(0, 359)]
    public float WindDirection = 0;

    public Vector3 WindVector {get; private set;}
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        float rad = WindDirection * Mathf.Deg2Rad;

        Vector3 direction = new Vector3(
            Mathf.Sin(rad),
            0,
            Mathf.Cos(rad)
        );
        WindVector = direction * WindSpeed;
    }
}
