using UnityEngine;

/// <summary>Mostra o personagem de alguém que está em outro aparelho. É só a imagem: não tem física nem colisão.</summary>
[DefaultExecutionOrder(100)] // depois que o avião onde ele está já andou
public class WalkerReplica : MonoBehaviour
{
    const float Smoothing = 12f; // quanto maior, mais rápido alcança a posição recebida
    const float SnapDistance = 30f; // metros; mais longe que isto, aparece direto no lugar

    WalkerState target;
    Double3 position; // no avião ou no mundo, como em WalkerState
    float yaw;
    bool started;

    NetworkPlayer person;

    /// <summary>O avião em que ele está, ou nulo.</summary>
    public AircraftController Vehicle { get; private set; }
    public string DisplayName => person.DisplayName;
    public bool IsPiloting { get; private set; }

    public static WalkerReplica Create(PlayerController model, NetworkPlayer person)
    {
        var replica = new GameObject("Jogador de outro aparelho").AddComponent<WalkerReplica>();
        replica.person = person;
        NameTag.Create(replica);
        foreach (MeshRenderer source in model.GetComponentsInChildren<MeshRenderer>())
        {
            var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            part.transform.SetParent(replica.transform, false);
            part.transform.localPosition = model.transform.InverseTransformPoint(source.transform.position);
            part.transform.localRotation = Quaternion.Inverse(model.transform.rotation) * source.transform.rotation;
            part.transform.localScale = source.transform.lossyScale;
        }
        return replica;
    }

    public void Receive(in WalkerState state)
    {
        bool moved = started && state.vehicle == target.vehicle && (state.position - position).ToVector3().sqrMagnitude < SnapDistance * SnapDistance;
        target = state;
        if (!moved) (position, yaw) = (state.position, state.yaw);
        started = true;
    }

    void LateUpdate()
    {
        float t = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
        position += new Double3((target.position - position).ToVector3() * t);
        yaw = Mathf.LerpAngle(yaw, target.yaw, t);
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

        NetworkAircraft aircraft = target.InVehicle ? NetworkAircraft.All.Find(item => item.NetworkObjectId == target.vehicle) : null;
        Vehicle = aircraft ? aircraft.Aircraft : null;
        IsPiloting = Vehicle && aircraft.IsPilotedBy(person.OwnerClientId);

        if (!target.InVehicle)
        {
            transform.SetPositionAndRotation(FloatingOrigin.ToScene(position), rotation);
            return;
        }
        if (!Vehicle) return; // o avião em que ele está ainda não chegou
        Transform vehicle = Vehicle.transform;
        transform.SetPositionAndRotation(vehicle.TransformPoint(position.ToVector3()), vehicle.rotation * rotation);
    }
}
