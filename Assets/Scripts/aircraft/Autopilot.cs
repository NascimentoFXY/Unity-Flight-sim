using UnityEngine;

/// <summary>
/// Piloto automático. Segura a altitude escolhida mexendo no profundor e deixa as asas niveladas. Com uma rota, vai de ponto
/// em ponto fazendo curvas, e cada ponto diz a altitude e a velocidade; a velocidade ele segura mexendo na potência.
/// Mexer bastante no manche (para frente ou para trás) desliga; virar para o lado não: ele deixa você inclinar e volta a
/// mandar quando o manche volta ao centro. Continua voando mesmo com o piloto fora da cadeira (andando na cabine).
/// Só roda no aparelho que calcula o voo: os comandos que ele dá vão pela rede como os do piloto.
/// </summary>
[RequireComponent(typeof(AircraftController))]
public class Autopilot : MonoBehaviour
{
    [Tooltip("Subida ou descida mais rápida que ele usa para chegar à altitude, em m/s (5 m/s ≈ 1000 pés por minuto).")]
    [SerializeField] float maxVerticalSpeed = 8f;
    [Tooltip("Limites do nariz, em graus.")]
    [SerializeField] float maxNoseUp = 15f, maxNoseDown = 10f;
    [Tooltip("Inclinação máxima nas curvas da rota, em graus. Aviões de passageiros usam 25.")]
    [SerializeField] float maxBank = 25f;
    [Tooltip("Velocidade em que os ganhos foram acertados, em m/s. Mais rápido, o profundor pesa mais e ele mexe menos.")]
    [SerializeField] float referenceSpeed = 130f;

    const float AltitudeGain = 0.1f; // m/s de subida por metro que falta
    const float NoseGain = 1.2f, NoseTrimRate = 0.3f; // graus de nariz por m/s de erro na subida, e por segundo
    const float PitchGain = 0.05f, PitchTrimRate = 0.03f, PitchDamping = 0.04f; // manche por grau de erro no nariz, por grau/s
    const float BankGain = 0.03f, RollDamping = 0.02f; // manche por grau de inclinação, por grau/s
    const float TurnGain = 1f; // graus de inclinação por grau que falta para apontar para o ponto
    const float ThrottleGain = 0.08f, ThrottleTrimRate = 0.02f; // potência por m/s de erro, e por segundo
    const float PilotOverride = 0.5f, PilotRoll = 0.05f;

    /// <summary>Ligado e segurando a altitude.</summary>
    public bool Engaged { get; private set; }
    /// <summary>Em metros acima do nível do mar, como o altímetro.</summary>
    public float TargetAltitude { get; set; }
    /// <summary>Mexendo na potência para segurar a TargetSpeed.</summary>
    public bool SpeedHold { get; set; }
    /// <summary>Velocidade no ar, em m/s.</summary>
    public float TargetSpeed { get; set; }

    /// <summary>Os pontos a seguir. Pode mudar a qualquer hora, até seguindo.</summary>
    public FlightRoute Route { get; } = new FlightRoute();
    /// <summary>Indo de ponto em ponto. Depois do último, continua reto na altitude e velocidade dele.</summary>
    public bool FollowingRoute { get; private set; }
    /// <summary>O ponto para onde está indo agora.</summary>
    public int NextWaypoint { get; private set; }

    AircraftController aircraft;
    AircraftData data;
    Rigidbody rb;
    float nose, pitchTrim, throttleTrim; // as partes que se ajustam sozinhas com o tempo
    int fedFrame = -1;

    void Awake()
    {
        aircraft = GetComponent<AircraftController>();
        data = GetComponent<AircraftData>();
        rb = aircraft.rb;
    }

    /// <summary>Liga segurando a altitude de agora. Começa de onde o manche está, sem tranco.</summary>
    public void Engage()
    {
        if (!Engaged)
        {
            nose = Nose;
            pitchTrim = -aircraft.Controls.pitchInput;
        }
        Engaged = true;
        TargetAltitude = Mathf.Round(data.Altitude / 10f) * 10f;
    }

    public void Disengage()
    {
        Engaged = false;
        FollowingRoute = false;
        SpeedHold = false;
    }

    public void Toggle()
    {
        if (Engaged) Disengage();
        else Engage();
    }

    /// <summary>Liga e vai para o primeiro ponto da rota.</summary>
    public void FollowRoute()
    {
        if (Route.Count == 0) return;
        Engage();
        FollowingRoute = true;
        NextWaypoint = 0;
        StartSpeedHold();
    }

    void StartSpeedHold()
    {
        if (!SpeedHold) throttleTrim = Mathf.Max(aircraft.Controls.Throttle, 0f);
        SpeedHold = true;
    }

    /// <summary>Troca os comandos do piloto pelos do piloto automático, quando ligado.</summary>
    public InputData Fly(InputData pilot)
    {
        fedFrame = Time.frameCount;
        if (!Engaged) return pilot;
        if (Mathf.Abs(pilot.Pitch) > PilotOverride)
        {
            Disengage();
            return pilot;
        }

        float dt = Time.deltaTime;
        Vector3 spin = transform.InverseTransformDirection(rb.angularVelocity) * Mathf.Rad2Deg;
        float wantedBank = FollowingRoute ? Navigate() : 0f;

        // Altitude → quanto subir → onde pôr o nariz → manche. Cada etapa corrige o que a de cima pede.
        float climb = rb.linearVelocity.y;
        float wantedClimb = Mathf.Clamp((TargetAltitude - data.Altitude) * AltitudeGain, -maxVerticalSpeed, maxVerticalSpeed);
        nose = Mathf.Clamp(nose + (wantedClimb - climb) * NoseTrimRate * dt, -maxNoseDown, maxNoseUp);
        float wantedNose = Mathf.Clamp(nose + (wantedClimb - climb) * NoseGain, -maxNoseDown, maxNoseUp);

        // Com o dobro da velocidade, o profundor faz quatro vezes mais força.
        float speed = Mathf.Max(rb.linearVelocity.magnitude, 1f);
        float weight = Mathf.Clamp(referenceSpeed * referenceSpeed / (speed * speed), 0.5f, 2.5f);
        float error = wantedNose - Nose;
        float stick = -(error * PitchGain * weight + pitchTrim) - spin.x * PitchDamping * weight; // negativo = nariz para cima
        if (Mathf.Abs(stick) < 1f) pitchTrim += error * PitchTrimRate * dt; // parado no limite, não acumula

        pilot.Pitch = Mathf.Clamp(stick, -1f, 1f) - aircraft.Controls.Trim; // o AircraftInput soma o trim de volta
        if (Mathf.Abs(pilot.Roll) < PilotRoll) pilot.Roll = Mathf.Clamp((wantedBank - Bank) * BankGain - spin.z * RollDamping, -1f, 1f);

        if (SpeedHold)
        {
            float speedError = TargetSpeed - data.LocalVelocity.magnitude;
            float throttle = throttleTrim + speedError * ThrottleGain;
            if (throttle > 0f && throttle < 1f) throttleTrim = Mathf.Clamp01(throttleTrim + speedError * ThrottleTrimRate * dt);
            aircraft.Controls.SetThrottle(Mathf.Clamp01(throttle));
        }
        return pilot;
    }

    // Aponta para o próximo ponto e devolve a inclinação para fazer a curva (positiva = para a esquerda, como Bank).
    float Navigate()
    {
        Waypoint target = Route[NextWaypoint];
        TargetAltitude = target.altitude;
        TargetSpeed = target.speed;

        Vector3 toTarget = Vector3.ProjectOnPlane(target.ScenePosition - transform.position, Vector3.up);
        // Começa a próxima curva antes de chegar, para não passar do ponto: mais rápido, curva mais aberta.
        float speed = rb.linearVelocity.magnitude;
        float turnRadius = speed * speed / (Physics.gravity.magnitude * Mathf.Tan(maxBank * Mathf.Deg2Rad));
        if (toTarget.magnitude < Mathf.Max(turnRadius * 0.6f, 300f))
        {
            NextWaypoint++;
            if (NextWaypoint >= Route.Count)
            {
                FollowingRoute = false; // fim: continua reto, na altitude e velocidade do último ponto
                NextWaypoint = Route.Count - 1;
                return 0f;
            }
            return Navigate();
        }

        Vector3 heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        float turn = Vector3.SignedAngle(heading, toTarget, Vector3.up); // positivo = o ponto está à direita
        return -Mathf.Clamp(turn * TurnGain, -maxBank, maxBank);
    }

    // Sem piloto na cadeira, ninguém chama o Fly: ele mesmo manda os comandos.
    void LateUpdate()
    {
        if (!Engaged || aircraft.IsRemote || fedFrame >= Time.frameCount - 1) return;
        aircraft.Controls.UpdateInput(Fly(new InputData()));
    }

    float Nose => Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
    float Bank => Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.forward), transform.up, transform.forward);
}
