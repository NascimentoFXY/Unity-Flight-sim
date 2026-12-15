using System.Collections;
using Unity.Mathematics;
using UnityEngine;

public class EngineSFX : MonoBehaviour
{
    [Range(0f, 1f)]
    public float GeneralVolume = 1f;
    [Header("Ambient SFX")]
    public AudioSource airflow;
    public AircraftData aircraftData;
    [Header("Engine SFX")]
    public AudioSource engineStart;
    public AudioSource engineLOW;
    public AudioSource engineMID;
    public AudioSource engineHIGH;

    public float EngineLOWminPitch = 0.75f;
    public float EngineLOWmaxPitch = 1.5f;

    public float EngineMIDminPitch = 0.75f;
    public float EngineMIDmaxPitch = 1.5f;




    void Start()
    {
        aircraftData = GetComponentInParent<AircraftGeneralData>().aircraftData;
        engineHIGH.loop = true;
        engineMID.loop = true;
        engineLOW.loop = true;
        engineStart.loop = true;
        airflow.loop = true;

    }

    // Update is called once per frame
    public void UpdateSFX(AircraftEngine engine)
    {
        float t = Mathf.InverseLerp(0, 100f, engine.n1);

        float idleN1 = Mathf.InverseLerp(0f, 20f, engine.n1);
        
        float engineLowMask = Mathf.InverseLerp(0f, 0.8f, t);
        float engineMidMask = Mathf.InverseLerp(0f, 0.6f, t);
        float engineHighMask = Mathf.InverseLerp(0.8f, 1f, t);

        float startSoundPitchFactor = Mathf.InverseLerp(0.2f, 0.6f, idleN1);
        float startSoundPitch = Mathf.Lerp(0.4f, 0.75f, startSoundPitchFactor);

        airflow.volume = GeneralVolume * Mathf.InverseLerp(0f, 1f, engine.n1);
        airflow.pitch = Mathf.Lerp(0.4f, 1.1f,Mathf.InverseLerp(0f, 100f, engine.n1) ) ;

        engineStart.pitch = Mathf.Lerp(startSoundPitch, 1.5f, Mathf.InverseLerp(0.2f, 0.5f, t));
        engineStart.volume = Mathf.InverseLerp(0f, 0.1f, idleN1) * GeneralVolume;

        float startupPitch = Mathf.Lerp(EngineMIDminPitch * 0.75f, EngineMIDminPitch, idleN1);
        engineLOW.pitch = Mathf.Lerp(startupPitch, EngineMIDmaxPitch, t);

        float volumeFactor = Mathf.InverseLerp(0.1f, 1f, idleN1);

        engineLOW.volume = (volumeFactor - engineHighMask* 0.3f ) * GeneralVolume ;

        // engineMID.volume = engineMidMask - engineHighMask*0.7f;
        // engineMID.pitch = Mathf.Lerp(0.75f, 1f, t);

        engineHIGH.volume = engineHighMask * GeneralVolume;
        engineHIGH.pitch = Mathf.Lerp(1f, 1.2f, t);
    }
}
