using UnityEngine;
using System.Collections.Generic;
public class AircraftGeneralData : MonoBehaviour
{
    public AircraftData aircraftData;
    public AircraftAerodynamics Aerodynamics;
    public AircraftController Controller;
    
    public AircraftEngine Engine;
    public AircraftInput Input;

    public List<Camera> camerasList = new List<Camera>();
    void Start()
    {
        aircraftData = GetComponent<AircraftData>();
        Aerodynamics = GetComponent<AircraftAerodynamics>();
        Controller = GetComponent<AircraftController>();
        Input = GetComponent<AircraftInput>();
    }
}