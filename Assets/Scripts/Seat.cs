using UnityEngine;

/// <summary>
/// Um lugar para sentar dentro de um avião. Para criar outro, ponha este componente em um GameObject vazio dentro do avião:
/// a posição dele é a do assento (na altura do PilotSeat) e o eixo azul aponta para a frente de quem senta.
/// Quem decide se dá para sentar é o AircraftController.
/// </summary>
public class Seat : MonoBehaviour
{
    public enum Role { Pilot, Copilot, Passenger }

    [SerializeField] Role role = Role.Passenger;
    [Tooltip("Onde ficam os olhos, a partir do assento. Não vale para o piloto, que usa as câmeras do avião.")]
    [SerializeField] Vector3 eyes = new Vector3(0f, 1.53f, -0.17f);
    [Tooltip("Onde fica de pé ao levantar. Vazio: no corredor, ao lado do assento (na cabine de comando, no ExitPoint do avião).")]
    [SerializeField] Transform exit;

    public Role Kind => role;
    public bool IsPilot => role == Role.Pilot;
    public Transform Exit => exit;
    /// <summary>Para onde olhar para escolher este assento: o encosto.</summary>
    public Vector3 AimPoint => transform.TransformPoint(Vector3.up);

    CameraPoint view;

    /// <summary>Faz de um objeto qualquer um assento.</summary>
    public static Seat Make(GameObject item, Role role)
    {
        if (!item.TryGetComponent(out Seat seat)) seat = item.AddComponent<Seat>();
        seat.role = role;
        return seat;
    }

    /// <summary>As câmeras de quem senta aqui: as do avião, com a visão da cabine trocada pela deste assento.</summary>
    public CameraPoint[] GetCameras(CameraPoint[] aircraft)
    {
        if (IsPilot || aircraft == null) return aircraft;
        if (!view) view = CreateView();
        var cameras = new System.Collections.Generic.List<CameraPoint> { view };
        foreach (CameraPoint point in aircraft)
            if (point && point.mode != CameraMode.Cockpit) cameras.Add(point);
        return cameras.ToArray();
    }

    CameraPoint CreateView()
    {
        var point = new GameObject("Olhos").AddComponent<CameraPoint>();
        point.transform.SetParent(transform, false);
        point.transform.localPosition = eyes;
        point.mode = CameraMode.Cockpit;
        return point;
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = IsPilot ? Color.green : role == Role.Copilot ? Color.yellow : Color.cyan;
        Gizmos.DrawWireCube(new Vector3(0f, 0.75f, 0f), new Vector3(0.5f, 0.1f, 0.5f));
        Gizmos.DrawWireCube(new Vector3(0f, 1.1f, -0.25f), new Vector3(0.5f, 0.7f, 0.05f));
        Gizmos.DrawSphere(eyes, 0.06f);
        Gizmos.DrawRay(eyes, Vector3.forward * 0.4f);
    }
}
