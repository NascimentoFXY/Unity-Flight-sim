using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UiManager : MonoBehaviour
{
    public static UiManager instace;
    [Header("Wind Data")]
    public Slider DirectionSlider;
    public TMP_InputField WindSPeedInput;
    public TextMeshProUGUI WindDirectionText;
    public TextMeshProUGUI GustIntensityText;
    public Slider GustIntensitySlider;
    public TextMeshProUGUI GustFrequencyText;
    public Slider GustFrequencySlider;


    [Header("Aircraft Data")]
    public Slider ThrottleSlider;
    public List<Slider> EngineN1Sliders;
    public Slider TrimSlider;
    public Slider FlapsSlider;
    public Slider SpoilerSlider;


    void Awake()
    {
        instace = this;
        gameObject.AddComponent<AircraftPanel>();
        gameObject.AddComponent<WindPanel>();
    }
    public Slider getEngineSlider(int index)
    {
        return EngineN1Sliders[index];
    }
    void Update()
    {
       if(WindSPeedInput.text == null || WindSPeedInput.text == "") WindSPeedInput.text = "0";

    }
}