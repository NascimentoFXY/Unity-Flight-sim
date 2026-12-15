using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mostra um avião pilotado em outro aparelho. Recebe retratos (AircraftState) algumas vezes por segundo e preenche o
/// caminho entre eles. Quem recebe os dados da rede e liga e desliga este componente é o NetworkAircraft.
/// </summary>
[DefaultExecutionOrder(100)] // depois da origem flutuante, senão o avião iria para onde a cena estava antes do salto
[RequireComponent(typeof(AircraftController))]
public class AircraftReplica : MonoBehaviour
{
    [Tooltip("Atraso com que o avião é mostrado, em segundos. Precisa ser maior que o intervalo entre dois envios.")]
    [SerializeField] float delay = 0.2f;

    const float MaxPrediction = 1f; // segundos seguindo em frente quando os dados param de chegar

    const double MaxClockError = 0.5; // segundos; acima disto o jogo foi pausado em um dos lados, e a conta recomeça
    const int OffsetSamples = 50;

    readonly List<AircraftState> states = new List<AircraftState>();
    AircraftController aircraft;
    Rigidbody rb;
    bool applied; // os comandos já foram copiados uma vez

    // Quando outro aparelho assume o voo, ele continua de onde ELE via o avião, um pouco atrás. A diferença some aos poucos:
    // um salto derrubaria quem está de pé lá dentro.
    const float CorrectionTime = 1f; // segundos
    const float MaxCorrection = 300f; // metros; acima disto, vai direto
    bool joining = true;
    Vector3 correction, velocity;
    Quaternion turnCorrection = Quaternion.identity;
    float waiting; // há quanto tempo não chega nada
    double clockOffset; // do relógio de quem enviou para o deste aparelho, já com o atraso médio da internet
    int received;

    void Awake()
    {
        aircraft = GetComponent<AircraftController>();
        rb = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        if (!rb.isKinematic) velocity = rb.linearVelocity;
        aircraft.SetRemote(true);
    }

    // Deixou de ser cópia (o jogador deste aparelho sentou para pilotar): continua daqui, na velocidade em que estava.
    void OnDisable()
    {
        aircraft.SetRemote(false);
        rb.linearVelocity = velocity;
        Restart();
    }

    /// <summary>Esquece o que recebeu. Necessário quando outro aparelho assume o voo: o relógio dele é outro.</summary>
    public void Restart()
    {
        states.Clear();
        received = 0;
        joining = true;
        waiting = 0f;
    }

    public void Receive(in AircraftState state)
    {
        // A internet pode entregar fora de ordem.
        if (states.Count > 0 && state.time <= states[states.Count - 1].time) return;

        // Os envios chegam ora antes, ora depois: a média evita que o avião ande aos trancos.
        double offset = Time.timeAsDouble - state.time;
        if (received == 0 || System.Math.Abs(offset - clockOffset) > MaxClockError)
        {
            states.Clear();
            (clockOffset, received) = (offset, 0);
        }
        received++;
        clockOffset += (offset - clockOffset) / Mathf.Min(received, OffsetSamples);
        states.Add(state);
    }

    void FixedUpdate()
    {
        Vector3 expected = rb.position + velocity * Time.fixedDeltaTime;
        if (states.Count == 0)
        {
            waiting += Time.fixedDeltaTime;
            if (waiting < MaxPrediction) rb.MovePosition(expected);
            return;
        }
        double now = Time.timeAsDouble - clockOffset - delay;
        while (states.Count > 1 && states[1].time <= now) states.RemoveAt(0);

        AircraftState from = states[0];
        Double3 position;
        Quaternion rotation = from.rotation;
        if (states.Count > 1 && now > from.time)
        {
            AircraftState to = states[1];
            float span = (float)(to.time - from.time), t = (float)(now - from.time) / span;
            position = from.position + new Double3(Curve(from.velocity * span, to.velocity * span, (to.position - from.position).ToVector3(), t));
            rotation = Quaternion.Slerp(from.rotation, to.rotation, t);
            velocity = Vector3.Lerp(from.velocity, to.velocity, t);
        }
        else
        {
            velocity = from.velocity;
            position = from.position + new Double3(from.velocity * Mathf.Clamp((float)(now - from.time), 0f, MaxPrediction));
        }

        Vector3 target = FloatingOrigin.ToScene(position);
        if (joining)
        {
            joining = false;
            correction = expected - target;
            turnCorrection = rb.rotation * Quaternion.Inverse(rotation);
            if (correction.sqrMagnitude > MaxCorrection * MaxCorrection) (correction, turnCorrection) = (Vector3.zero, Quaternion.identity);
        }
        float fade = Mathf.Exp(-Time.fixedDeltaTime / CorrectionTime);
        correction *= fade;
        turnCorrection = Quaternion.Slerp(Quaternion.identity, turnCorrection, fade);

        // MovePosition, e não transform: quem anda dentro do avião sente o movimento.
        rb.MovePosition(target + correction);
        rb.MoveRotation(turnCorrection * rotation);

        aircraft.ApplyControls(from, !applied);
        applied = true;
    }

    // Curva que passa pelos dois pontos respeitando a velocidade em cada um: sem isso, curvas do avião teriam quinas.
    static Vector3 Curve(Vector3 startVelocity, Vector3 endVelocity, Vector3 move, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return startVelocity * (t3 - 2f * t2 + t) + move * (3f * t2 - 2f * t3) + endVelocity * (t3 - t2);
    }
}
