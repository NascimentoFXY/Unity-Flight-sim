using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// O nome em cima de um jogador. De longe, quem está dentro de um avião aparece em cima dele, um nome por linha. O desenho (letra, cor, tamanho) está no
/// prefab Resources/NomeDoJogador.
/// </summary>
[DefaultExecutionOrder(200)] // depois do personagem e da câmera
public class NameTag : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [Tooltip("Metros acima da cabeça.")]
    [SerializeField] float height = 0.55f;
    [Tooltip("Até esta distância o nome tem o tamanho real. Depois ele cresce junto, para continuar legível.")]
    [SerializeField] float growFrom = 8f;
    [Tooltip("Mais longe que isto, em metros, o nome some.")]
    [SerializeField] float maxDistance = 6000f;
    [Tooltip("A partir desta distância, o nome de quem está dentro passa para cima do avião: a fuselagem taparia.")]
    [SerializeField] float aboveAircraftFrom = 35f;

    static readonly List<NameTag> all = new List<NameTag>();

    WalkerReplica person;
    AircraftController measured;
    float aircraftTop;

    public static void Create(WalkerReplica person)
    {
        var prefab = Resources.Load<NameTag>("NomeDoJogador");
        if (prefab) Instantiate(prefab, person.transform).person = person;
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (!cam) return;
        Transform view = cam.transform;

        Vector3 position = person.transform.position + Vector3.up * (PersonTop + height);
        float distance = Vector3.Distance(view.position, position);
        float scale = Mathf.Max(1f, distance / growFrom);
        if (person.Vehicle && distance > aboveAircraftFrom)
            position = person.Vehicle.transform.position + Vector3.up * (Top(person.Vehicle) + Line() * LineHeight * scale);

        label.enabled = distance < maxDistance;
        if (label.text != person.DisplayName) label.text = person.DisplayName;
        transform.SetPositionAndRotation(position, view.rotation);
        transform.localScale = Vector3.one * scale;
    }

    const float LineHeight = 0.4f; // metros, no tamanho real

    // Quantos nomes do mesmo avião ficam embaixo deste.
    int Line()
    {
        int line = 0;
        foreach (NameTag other in all)
        {
            if (other == this) break;
            if (other.person && other.person.Vehicle == person.Vehicle) line++;
        }
        return line;
    }

    const float PersonTop = 1f; // metros, do centro do personagem até a cabeça

    float Top(AircraftController aircraft)
    {
        if (measured == aircraft) return aircraftTop;
        measured = aircraft;
        float top = 0f;
        foreach (MeshRenderer part in aircraft.GetComponentsInChildren<MeshRenderer>())
            if (!part.GetComponent<BillboardFlare>()) top = Mathf.Max(top, part.bounds.max.y - aircraft.transform.position.y);
        return aircraftTop = top + 2f;
    }
}
