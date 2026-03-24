using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

public class UI : MonoBehaviour
{
    [SerializeField] private IVehicle Vehicle;
    [SerializeField] private AircraftData aircraftData;
    [SerializeField] private TextMeshProUGUI velocityText;
    [SerializeField] private TextMeshProUGUI AltitudeTextFT;
    [SerializeField] private TextMeshProUGUI AltitudeText;
    [SerializeField] private TextMeshProUGUI AoAtext;
    [SerializeField] Transform ElementsParent;
    [SerializeField] Transform[] childrens;


    public PlayerController player;
    void Start()
    {
        childrens = ElementsParent.GetComponentsInChildren<Transform>();
    }
    // Update is called once per frame
    void Update()
    {
        bool playerIsOnAircraft = player.currentVehicle != null;

        foreach (Transform children in childrens)
        {
            children.gameObject.SetActive(playerIsOnAircraft);
        }

        if (playerIsOnAircraft)
            aircraftData = player.currentVehicle?.GetAircraftData();
        else return;
        velocityText.text = (aircraftData.LocalVelocity.magnitude * 1.944f).ToString("F2");
        AltitudeText.text = aircraftData.Altitude.ToString("F2") + "m";
        float feetsAltitude = aircraftData.Altitude * 3.28f;
        AltitudeTextFT.text = feetsAltitude.ToString("F2") + " ft";
        AoAtext.text = "AoA: " + aircraftData.AoA.ToString("F2");
    }
}
