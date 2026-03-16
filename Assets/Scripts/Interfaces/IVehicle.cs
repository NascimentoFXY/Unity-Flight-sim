using System.Collections.Generic;
using UnityEngine;

public interface IVehicle
{
  
   void ReciveInput(InputData inputdata);
   Rigidbody GetRigidbody();
   AircraftData GetAircraftData();
}
