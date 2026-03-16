using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class AircraftEngine : MonoBehaviour
{

  public Slider ThrottleSlider;
  private AircraftInput AircraftInput;
  public float maxThrust = 10000f;
  public float EngineThrust;
  public float targetThrottle;
  float increaseFactor = 0f;

  void Start()
  {
    AircraftInput = GetComponent<AircraftInput>();
  }
  
  void Update()
  {
    float absThrottle = Mathf.Abs(AircraftInput.throttleInput);

    increaseFactor = absThrottle > 0 ? AircraftInput.throttleInput * Time.deltaTime : 0;
    ThrottleSlider.value += increaseFactor;

    if (absThrottle < 1 && ThrottleSlider.value < 0f) ThrottleSlider.value = 0;
    targetThrottle = ThrottleSlider.value;
  }
  void FixedUpdate()
  {
    EngineThrust = targetThrottle * maxThrust;

  }
}
