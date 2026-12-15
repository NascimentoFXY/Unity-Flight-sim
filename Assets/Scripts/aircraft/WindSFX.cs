using UnityEngine;

public class WindSFX : MonoBehaviour
{
    public AudioSource wind;
    public float maxObjectVelocity = 200f;
    public float minPitch = 0.8f;
    public float maxPitch = 1.1f;

    public Rigidbody objRB;
    void Start()
    {
        wind.loop = true;
    }

    // Update is called once per frame
    void Update()
    {
        float soundMask = Mathf.InverseLerp(0, maxObjectVelocity, objRB.linearVelocity.magnitude);

        wind.volume = soundMask;
        wind.pitch = Mathf.Lerp(minPitch, maxPitch, soundMask);
    }
}
