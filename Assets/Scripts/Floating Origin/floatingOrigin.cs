using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;

public class FloatingOrigin : MonoBehaviour
{
    public static FloatingOrigin Instance { get; private set; }
    public GameObject WorldRoot;

    public GameObject DynamicRoot;

    public float Threshold = 1000f;
    public Vector3 Offset;

    public Rigidbody[] allRigidbodies;

    Dictionary<Rigidbody, Vector3> linearVelocities = new Dictionary<Rigidbody, Vector3>();
    Dictionary<Rigidbody, Vector3> angularVelocities = new Dictionary<Rigidbody, Vector3>();

    Double3 origin; // posição real do ponto 0,0,0 da cena
    Vector3 placedAt; // onde o WorldRoot estava quando "origin" foi calculado

    void Awake()
    {
        Instance = this;
    }

    /// <summary>
    /// Posição real no mundo, que não muda quando a origem anda. É a que se envia a outros jogadores e se usa em missões:
    /// a posição na cena é diferente em cada aparelho.
    /// </summary>
    public static Double3 ToWorld(Vector3 scenePosition) => Instance ? Instance.Origin + new Double3(scenePosition) : new Double3(scenePosition);

    /// <summary>Onde uma posição real fica na cena deste aparelho, agora.</summary>
    public static Vector3 ToScene(Double3 worldPosition) => Instance ? (worldPosition - Instance.Origin).ToVector3() : worldPosition.ToVector3();

    Double3 Origin
    {
        get
        {
            // Outro script pode colocar o mundo no lugar (worldRepositioning).
            Vector3 position = WorldRoot.transform.position;
            if (position != placedAt) (origin, placedAt) = (new Double3(-position), position);
            return origin;
        }
    }

    // Anda a partir da posição real, em double: somar sempre no WorldRoot acumularia erro em voos longos.
    void MoveWorld()
    {
        origin = Origin + new Double3(Offset);
        WorldRoot.transform.position = new Double3(-origin.x, -origin.y, -origin.z).ToVector3();
        placedAt = WorldRoot.transform.position;
    }

    // Aviões de outros jogadores não têm física própria aqui, mas também precisam acompanhar.
    void MoveKinematic(Transform target)
    {
        foreach (Rigidbody rb in allRigidbodies)
        {
            if (!rb.isKinematic || rb.transform == target) continue;
            if (rb.transform.parent && rb.transform.parent.GetComponentInParent<Rigidbody>()) continue; // vai junto com o veículo
            rb.transform.position -= Offset;
        }
    }

    void Start()
    {
        enabled = false;
        allRigidbodies = DynamicRoot.GetComponentsInChildren<Rigidbody>();
        foreach (Rigidbody rb in allRigidbodies)
        {
            linearVelocities[rb] = Vector3.zero;
            angularVelocities[rb] = Vector3.zero;
            rb.Sleep();
            rb.WakeUp();
        }
        StartCoroutine(DelayedStart());
    }

    IEnumerator DelayedStart()
    {
        // Espera o worldRepositioning, que põe o mundo no lugar um quadro depois do começo. Em aparelho lento cabem vários passos
        // de física no primeiro quadro: se a origem andasse antes, o mundo voltaria sem o jogador, que nasceria em cima do mar.
        yield return null;
        yield return null;
        yield return new WaitForFixedUpdate();
        enabled = true;
    }
    void FixedUpdate()
    {
        if (!enabled) return;

        Transform target = TargetManager.Instance.CurrentTarget;


        if (target.position.sqrMagnitude > Threshold * Threshold)
        {

            Offset = target.position;
            // offset.y = 0f;
            MoveWorld();
            allRigidbodies = DynamicRoot.GetComponentsInChildren<Rigidbody>(); // aviões podem entrar e sair durante o jogo
            MoveKinematic(target);

            target.position = Vector3.zero;

            linearVelocities.Clear();
            angularVelocities.Clear();

            foreach (Rigidbody rb in allRigidbodies)
            {

                if (rb.isKinematic) continue;

                linearVelocities[rb] = rb.linearVelocity;
                angularVelocities[rb] = rb.angularVelocity;

                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            foreach (Rigidbody rb in allRigidbodies)
            {

                if (rb.isKinematic) continue;

                rb.MovePosition(rb.position - Offset);
            }

            foreach (Rigidbody rb in allRigidbodies)
            {
                if (rb.isKinematic) continue;

                rb.linearVelocity = linearVelocities[rb];
                rb.angularVelocity = angularVelocities[rb];

            }

            Physics.SyncTransforms();
            UpdateMaterials();
        }
    }

    void UpdateMaterials()
    {
        MaterialsConfig.instance.terrainMaterial.SetVector("_WorldOffset", WorldRoot.transform.position);
        MaterialsConfig.instance.waterMaterial.SetVector("_WorldOffset", WorldRoot.transform.position);
    }
}
