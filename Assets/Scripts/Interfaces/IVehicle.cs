using System.Collections.Generic;
using UnityEngine;

public interface IVehicle
{
   Transform Transform { get; }
   Quaternion Rotation { get; }
   
   Rigidbody GetRigidbody();
   AircraftData GetAircraftData();

   void ReciveInput(InputData inputdata);
   /// <summary>O personagem levanta e fica de pé em um lugar seguro do veículo.</summary>
   void Leave(PlayerController player);
}
