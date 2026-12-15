using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

public class UI : MonoBehaviour
{
    [Header("AircraftUI")]
    [SerializeField] GameObject aircraftUI;
    [SerializeField] private IVehicle Vehicle;
    [SerializeField] private AircraftData aircraftData;
    [SerializeField] private TextMeshProUGUI velocityText;
    [SerializeField] private TextMeshProUGUI AltitudeTextFT;
    [SerializeField] private TextMeshProUGUI AltitudeText;
    [SerializeField] private TextMeshProUGUI AoAtext;

    [SerializeField] GameObject playerUI;



    public PlayerController player;
    void Start()
    {

    }
    // Update is called once per frame
    void Update()
    {
        if (PlayerController.Local) player = PlayerController.Local;
        AircraftController piloted = player.Piloted; // passageiro não vê os comandos


        aircraftUI.gameObject.SetActive(piloted);
        playerUI.gameObject.SetActive(!player.isOnVehicle);



        if (!piloted) return;
        aircraftData = piloted.GetAircraftData();
        
        float machSpeed = aircraftData.Velocity.magnitude / 340.29f;
        float knotsSpeed = aircraftData.Velocity.magnitude * 1.944f;
        velocityText.text = knotsSpeed > 400 ?  $"Mach: {machSpeed.ToString("F2")}" : $"SPD: {knotsSpeed.ToString("F2")}";
        // velocityText.text = (aircraftData.LocalVelocity.magnitude * 1.944f).ToString("F2");
        AltitudeText.text = aircraftData.Altitude.ToString("F2") + "m";
        float feetsAltitude = aircraftData.Altitude * 3.28f;
        AltitudeTextFT.text = feetsAltitude.ToString("F2") + " ft";
        AoAtext.text = "AoA: " + aircraftData.AoA.ToString("F2");
    }
}
