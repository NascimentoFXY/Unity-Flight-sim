using UnityEngine;

/// <summary>
/// Recolhe e baixa o trem tocando a animação feita no Blender (do trem baixado ao recolhido; para baixar, ela toca ao contrário).
/// Enquanto o trem não está baixado e travado, desliga a física das rodas e solta as peças para a animação.
/// Sem uma animação, o trem fica sempre baixado e o comando não faz nada.
/// </summary>
public class LandingGearRetraction : MonoBehaviour
{
    [Tooltip("Animação do trem, de baixado a recolhido: portas, pernas e braços. Vem dentro do arquivo do modelo.")]
    [SerializeField] AnimationClip clip;
    [Tooltip("O modelo de onde a animação veio (a raiz do FBX).")]
    [SerializeField] GameObject model;
    [Tooltip("Segundos para recolher ou baixar.")]
    [SerializeField] float duration = 10f;

    const float ReleaseTime = 0.5f; // segundos para o amortecedor esticar antes de a animação começar

    const float TimeInAir = 1f; // segundos; parado na pista, a suspensão esticada deixa de tocar o chão por instantes

    public bool CanRetract => clip && model;
    /// <summary>Alguma roda tocou o chão há pouco.</summary>
    public bool OnGround => Time.time < lastContact + TimeInAir;

    AircraftController aircraft;
    WheelCollider[] wheels;
    LandingGearLeg[] legs;
    float position; // 0 = baixado, 1 = recolhido
    float released, lastContact;

    void Awake()
    {
        aircraft = GetComponentInParent<AircraftController>(true);
        wheels = GetComponentsInChildren<WheelCollider>(true);
        legs = GetComponentsInChildren<LandingGearLeg>(true);
        // Fora do Editor, a Unity só aplica uma animação a um objeto com Animator. Sem Controller, ele não mexe em nada sozinho.
        if (CanRetract && !clip.legacy && !model.GetComponent<Animator>()) model.AddComponent<Animator>();
    }

    void Update()
    {
        if (!CanRetract) return;

        float target = aircraft.Controls.GearDown ? 0f : 1f;
        bool locked = position == 0f && target == 0f;
        foreach (LandingGearLeg leg in legs) leg.Locked = locked;
        // No avião de outro jogador, elas já ficam desligadas (AircraftController.SetRemote).
        foreach (WheelCollider wheel in wheels) wheel.enabled = locked && !aircraft.IsRemote;

        foreach (WheelCollider wheel in wheels) if (wheel.isGrounded) lastContact = Time.time;

        released = locked ? 0f : released + Time.deltaTime;
        if (position == target || released < ReleaseTime) return;
        position = Mathf.MoveTowards(position, target, Time.deltaTime / duration);
        clip.SampleAnimation(model, position * clip.length);
    }
}
