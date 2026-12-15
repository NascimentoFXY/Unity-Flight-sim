using UnityEngine;

/// <summary>
/// Gira uma peça móvel do avião conforme o comando, e a desliza se for preciso (flaps). É só a imagem: quem calcula a força é o Airfoil.
/// Ponha no objeto que fica na linha da dobradiça, com o eixo vermelho (X) ao longo dela. Ângulo positivo sobe a parte de trás.
/// Funciona também no avião de outro jogador, porque os comandos dele chegam pelo AircraftInput.
/// </summary>
public class ControlSurface : MonoBehaviour
{
    public enum Control { Roll, Pitch, Yaw, Flaps } // novos comandos entram no fim: a prefab guarda o número

    [SerializeField] Control control = Control.Roll;
    [Tooltip("Giro com o comando todo para um lado, em graus. Nos flaps, negativo (descem) e igual ao da última posição no AirfoilController.")]
    [SerializeField] float maxAngle = 25f;
    [Tooltip("Velocidade do giro, em graus por segundo.")]
    [SerializeField] float speed = 80f;
    [Tooltip("Quanto a peça também desliza com o comando todo, em metros, nos eixos do avião. Nos flaps: Z negativo (para trás) e Y negativo (para baixo).")]
    [SerializeField] Vector3 slide;
    [Tooltip("Gira somente pra um lado, de 0 a 1. Para spoilers: cada asa sobe os seus só quando o avião rola para o lado dela.")]
    [SerializeField] bool singleDeflection = false;
    [Tooltip("Responde ao comando contrário. Marque nas peças da asa direita que usam Roll. Se a peça entra na asa, deixe o Max Angle negativo.")]
    [SerializeField] bool invert;

    AircraftInput input;
    AirfoilController airfoils;
    Quaternion rest; // como a peça está no modelo, sem comando
    Vector3 restPosition, localSlide;
    float angle;

    void Awake()
    {
        input = GetComponentInParent<AircraftInput>(true);
        airfoils = input.GetComponent<AirfoilController>();
        rest = transform.localRotation;
        restPosition = transform.localPosition;
        localSlide = transform.parent.InverseTransformVector(input.transform.TransformVector(slide));
    }

    void Update()
    {
        float command = invert ? -Command : Command;
        if (singleDeflection) command = Mathf.Clamp01(command); // depois do invert, que escolhe a metade do comando que vale

        float target = command * maxAngle;

        if (angle == target) return;
        angle = Mathf.MoveTowards(angle, target, speed * Time.deltaTime);
        transform.localRotation = rest * Quaternion.AngleAxis(angle, Vector3.right);

        // Como no flap de verdade: no começo ele mais desliza do que gira.
        if (slide != Vector3.zero) transform.localPosition = restPosition + localSlide * Mathf.Sqrt(Mathf.Abs(angle / maxAngle));
    }

    float Command => control switch
    {
        Control.Roll => input.rollInput,
        Control.Pitch => input.pitchInput,
        Control.Yaw => input.yawInput,
        _ => airfoils.FlapsAmount(input.Flaps),
    };
}
