using Unity.VisualScripting;
using UnityEngine;
[ExecuteAlways]
public class sunMovement : MonoBehaviour
{
    public bool enableInEditor = false;
    public Light sun;
    public Color dayColor = Color.white;
    public Color sunsetColor;
    public float height;
    float sunsetFactor;
    float horizonMask;

    public Color ambientDay;
    public Color ambientSunset;
    public Color ambientNight;

    public float dayLightIntensity = 2f;
    public float sunsetLightIntensity = 3f;
    public float nightLightIntensity = 0f;
    public float DayDuration = 1f; //minutes
    float currentTime;
    public float timeOfDay;
    public string clock;

    public Vector2 ambientColorFactor;

    void Start()
    {
        sun = GetComponent<Light>();
    }

    // Update is called once per frame
    void Update()
    {
        DynamicGI.UpdateEnvironment();
        height = Vector3.Dot(transform.forward, Vector3.down);
        float height01 = Mathf.InverseLerp(-1f, 1f, height);
        horizonMask = Mathf.Abs(height);

        if (Application.isPlaying || !Application.isPlaying && enableInEditor)
        {
            float DayDurationInSec = DayDuration * 60f;
            currentTime = timeOfDay / 24f;
            currentTime += Time.deltaTime / DayDurationInSec;
            currentTime %= 1f;
            timeOfDay = currentTime * 24;
            int hours = Mathf.FloorToInt(timeOfDay);
            int minutes = Mathf.FloorToInt((timeOfDay - hours) * 60f);




            clock = $"{hours:00}:{minutes:00}";
            transform.rotation = Quaternion.Euler(currentTime * 360f - 90f, 0f, 0f);
        }


        sunsetFactor = Mathf.InverseLerp(0.1f, 0f, horizonMask);

        Color DayCyle = Color.Lerp(dayColor, sunsetColor, sunsetFactor);
        Color NightCycle = Color.Lerp(Color.black, sunsetColor, sunsetFactor);

        Color Cycle = Color.Lerp(NightCycle, DayCyle, height01);

        float dayIntensity = Mathf.Lerp(sunsetLightIntensity, dayLightIntensity, Mathf.InverseLerp(0.2f, 0.35f, height));
        Debug.Log("Day: "+dayIntensity);
        float NightIntensity = Mathf.Lerp(nightLightIntensity, sunsetLightIntensity, Mathf.InverseLerp(-0.2f, 0f, height));
        Debug.Log("Night: "+NightIntensity);


        float defaultIntensity = Mathf.Lerp(NightIntensity, dayIntensity, sunsetFactor);
        Debug.Log("Intensity: "+defaultIntensity);



        sun.color = Cycle;
        sun.intensity = defaultIntensity;

        float _ambientColorFactor = Mathf.InverseLerp(ambientColorFactor.x, ambientColorFactor.y, horizonMask);

        Color _ambientBase = Color.Lerp(ambientNight, ambientDay, Mathf.InverseLerp(-0.3f, 0.1f, height));
        Color _ambientColor = Color.Lerp(_ambientBase, ambientSunset, _ambientColorFactor);


        RenderSettings.ambientLight = _ambientColor;
        RenderSettings.fogColor = _ambientColor;



    }

}
