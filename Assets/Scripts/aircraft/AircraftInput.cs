using UnityEngine;

/// <summary>
/// Os comandos de um avião: manche, potência, flaps, trim, freio e trem. Cada avião tem os seus, e eles ficam como estão quando
/// o piloto sai. Não sabe de onde vêm: piloto deste aparelho (PlayerController e AircraftPanel) ou de outro (AircraftReplica).
/// </summary>
public class AircraftInput : MonoBehaviour
{
    public float pitchInput { get; private set; }
    public float rollInput { get; private set; }
    public float yawInput { get; private set; }
    public float throttleInput { get; private set; }
    public float brakeInput { get; private set; }

    /// <summary>Posição da alavanca de potência. Negativa = reverso.</summary>
    public float Throttle { get; private set; }
    public float MinThrottle { get; private set; }
    /// <summary>Somado ao manche.</summary>
    public float Trim { get; private set; }
    public int Flaps { get; private set; }
    public int FlapsLength { get; private set; }
    public bool GearDown { get; private set; } = true;

    public void SetThrottle(float value) => Throttle = Mathf.Clamp(value, MinThrottle, 1f);
    public void SetTrim(float value) => Trim = value;
    public void SetFlaps(int value) => Flaps = Mathf.Clamp(value, 0, Mathf.Max(0, FlapsLength - 1));
    public void SetGear(bool down) => GearDown = down;
    /// <summary>Abre mais uma posição. Para na última.</summary>
    public void NextFlaps() => SetFlaps(Flaps + 1);

    public void SetMinThrottle(float value)
    {
        MinThrottle = value;
        SetThrottle(Throttle);
    }

    public void UpdateFlapsLength(int length)
    {
        FlapsLength = length;
    }

    public void UpdateInput(InputData data)
    {
        pitchInput = Mathf.Clamp(data.Pitch + Trim, -1, 1f);
        rollInput = data.Roll;
        yawInput = data.Yaw;
        throttleInput = data.Throttle;
        brakeInput = Throttle <= 0f ? data.Brake : 0f;
    }

    /// <summary>Copia os comandos de quem pilota em outro aparelho.</summary>
    public void Apply(in AircraftState state)
    {
        (pitchInput, rollInput, yawInput, brakeInput) = (state.pitch, state.roll, state.yaw, state.brake);
        throttleInput = 0f; // a alavanca já vem na posição certa
        MinThrottle = Mathf.Min(MinThrottle, state.throttle);
        SetThrottle(state.throttle);
        Trim = state.trim;
        SetFlaps(state.flaps);
        GearDown = state.gearDown;
    }
}
