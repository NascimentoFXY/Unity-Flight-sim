using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;

public class AircraftEngine : MonoBehaviour
{
  [Tooltip("Used to match the engine N1 UI to this current engine.")]
  public int EngineIndex = 0;
  public KeyCode StartKey = KeyCode.F;
  [Range(0f, 1f)]
  [Tooltip("How much the engine power is lost for air density. 1 means linear loss, 0.5 means the engine loses half of its power at sea level, 0 means no loss at all.")]
  public float ThrustLossN = 0.8f;
  
  [Header("references")]
  public Transform FanPosition;
  public EngineSFX SFX;
  Rigidbody rb;
  AircraftGeneralData data;
  [Header("animation")]
  [Tooltip("Invert the fan rotation axis")]
  public bool inverseRotation;
  private int inverseFactor => inverseRotation? -1 : 1;
  [Header("Thrust")]
  public float maxThrust = 10000f;
  public float EngineThrust;
  
  float SLthrust;
  public float engineResponse;

  [Header("Fuel Consumption")]
  public float debugMultiplyer = 5f;
  public float maxfuelFlowRate = 0.5f; // Fuel flow rate at maximum thrust (units per second)
  public float minFuelFlowRate = 0.05f; // Fuel flow rate at idle (units per second)
  public float fuelFlowRate; // Current fuel flow rate based on throttle
  public float targetThrottle;
  enum EngineState
  {
    Off,
    Starting,
    Running,
    Shutdown
  }

  [Header("Data")]
  [SerializeField] EngineState currentState = EngineState.Off;
  float AirDensity;
  public float N1rpm = 10600f;
  public float n2 = 0f; // Simula a rotação do motor, de 0 a 100%
  public float n1 = 0f;
  public float ignitionN2 = 25f;
  public float idleN2 = 60f;
  public float maxN2 = 100f;
  float targetN1;
  public bool ignition = false;
  public bool isReverseEnabled;

  void Start()
  {
    rb = GetComponentInParent<Rigidbody>();
    data = GetComponentInParent<AircraftGeneralData>();
  }

  /// <summary>Ligado ou dando partida.</summary>
  public bool IsOn => currentState == EngineState.Starting || currentState == EngineState.Running;

  /// <summary>Aperta o botão de ligar e desligar. Não faz nada enquanto o motor ainda está parando.</summary>
  public void Toggle()
  {
    if (currentState == EngineState.Off)
      currentState = EngineState.Starting;
    else if (currentState == EngineState.Running)
      currentState = EngineState.Shutdown;
  }

  /// <summary>Deixa o motor como está no aparelho de quem pilota.</summary>
  /// <param name="immediately">Sem esperar a partida: para quem entra na partida com o avião já ligado.</param>
  public void SetOn(bool on, bool immediately)
  {
    if (on == IsOn && !immediately) return;
    if (!on) currentState = EngineState.Shutdown;
    else if (immediately) (currentState, n2) = (EngineState.Running, idleN2);
    else currentState = EngineState.Starting;
  }

  public void UpdateEngine(float FuelWeight, float targetThrottle, float AirDensity, bool reverseEnabled)
  {
    SFX.UpdateSFX(this);
    this.AirDensity = AirDensity;
    isReverseEnabled = reverseEnabled;
    float dt = Time.deltaTime;
    float absTargetThrottle = Mathf.Abs(targetThrottle);


    switch (currentState)
    {
      case EngineState.Off:
        n2 = 0f;
        targetN1 = 0f;
        n1 = 0.0002f;
        ignition = false;
        break;

      case EngineState.Starting:

        if (FuelWeight <= 0f)
        {
          currentState = EngineState.Shutdown;
          break;
        }

        // Starter gira até ignição
        if (n2 >= ignitionN2)
        {
          ignition = true;

        }

        // Após ignição, acelera sozinho até idle

        if (ignition) n2 = Mathf.MoveTowards(n2, idleN2, Mathf.Min(idleN2/(n2+10f), 1.5f) * dt);
        
        else n2 = Mathf.MoveTowards(n2, ignitionN2, dt);


        if (n2 >= idleN2 - 1f)
        {
          currentState = EngineState.Running;

        }
        break;

      case EngineState.Running:

        if (FuelWeight <= 0f)
        {
          currentState = EngineState.Shutdown;
          break;
        }
        float targetN2 = Mathf.Lerp(idleN2, maxN2, absTargetThrottle);

        n2 = Mathf.MoveTowards(n2, targetN2, dt * engineResponse);

        break;

      case EngineState.Shutdown:


        n2 = Mathf.MoveTowards(n2, 0f, dt * 10f * Mathf.Max(n2 / maxN2, 0.1f));
        targetN1 = Mathf.MoveTowards(targetN1, 0f, dt * Mathf.Pow(n2 / maxN2, 3f));

        if (n2 < 2f)
        {
          currentState = EngineState.Off;
        }

        break;
    }


    if (currentState != EngineState.Off)
    {
      targetN1 = Mathf.Lerp(0f, 100f, Mathf.Pow(n2 / maxN2, 3f));
      n1 = Mathf.Lerp(n1, targetN1, dt * engineResponse);
    }

    if (currentState == EngineState.Running)
    {
      this.targetThrottle = targetThrottle;
    }


  }
  void FixedUpdate()
  {
    float visualRotation = Mathf.Lerp(0f, N1rpm, n1 / 100f);
    Quaternion Rotation = quaternion.Euler(0, visualRotation * Time.fixedDeltaTime * inverseFactor, 0);
    FanPosition.rotation *= Rotation;

    fuelFlowRate = Mathf.Lerp(minFuelFlowRate, maxfuelFlowRate, n2 / 100f) * debugMultiplyer;
    //sea level thrust
    SLthrust = Mathf.SmoothStep(SLthrust, Mathf.Abs(targetThrottle) * maxThrust * (n1 / 100f), Time.deltaTime * engineResponse);
    float reverseFactor = targetThrottle < 0 ? -1f : 1f;
    EngineThrust = SLthrust * Mathf.Pow(AirDensity / 1.225f, ThrustLossN) * reverseFactor;



    rb.AddForceAtPosition(transform.forward * EngineThrust, transform.position);

  }
}
