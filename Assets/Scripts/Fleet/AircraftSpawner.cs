using System.Collections;
using UnityEngine;

/// <summary>
/// Coloca aviões no mundo. O jogador não é dono de nenhum: ele começa com um, e pode entrar em qualquer outro que esteja livre.
/// Também guarda o ponto inicial e traz o jogador de volta para ele. Aparece sozinho em qualquer cena com jogador e avião.
/// </summary>
[DefaultExecutionOrder(-100)]
public class AircraftSpawner : MonoBehaviour
{
    const string ModelKey = "FSIM.Aviao";
    const float SpotRadius = 22f; // metros; com outro avião mais perto que isto, o lugar está ocupado

    public static AircraftSpawner Instance { get; private set; }

    /// <summary>O avião com que este jogador começou. É o que volta ao início junto com ele.</summary>
    public AircraftController Mine { get; private set; }

    /// <summary>O avião escolhido no menu: posição na lista do AircraftCatalog.</summary>
    public int Model { get; private set; }

    static PlayerController Player => PlayerController.Local;

    GameObject shelf; // desligado: o que é montado aqui dentro só acorda quando sai
    AircraftController original; // cópia intacta do avião da cena, com os ajustes feitos nela
    Double3 ground; // ponto do chão sob o avião, no começo
    Quaternion heading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (Player && FindFirstObjectByType<AircraftController>()) new GameObject("AircraftSpawner", typeof(AircraftSpawner));
    }

    void Awake()
    {
        Instance = this;
        Mine = FindFirstObjectByType<AircraftController>();
        // Na cena o personagem fica dentro do avião. Aqui ele é separado, para um poder existir sem o outro.
        Player.transform.SetParent(Player.root.transform);

        shelf = new GameObject("Estoque de aviões");
        shelf.SetActive(false);
        original = Instantiate(Mine, shelf.transform);
        original.player = null;

        int saved = PlayerPrefs.GetInt(ModelKey, 0);
        Model = AircraftCatalog.Instance && AircraftCatalog.Instance.IsValid(saved) ? saved : 0;
    }

    IEnumerator Start()
    {
        RememberStart();
        if (Model != Mine.Model) Restart();
        else Mine.StandInside(Player);

        // O lugar só vale depois que o mundo foi posicionado e o avião assentou no chão.
        yield return null;
        yield return null;
        while (Mine && !(Mine.GetAircraftData().isGrounded && Mine.rb.linearVelocity.sqrMagnitude < 0.01f))
        {
            RememberStart();
            yield return new WaitForFixedUpdate();
        }
        if (Mine) RememberStart();
    }

    void RememberStart()
    {
        ground = FloatingOrigin.ToWorld(Mine.transform.position - Vector3.up * Mine.GroundClearance);
        heading = Quaternion.Euler(0f, Mine.transform.eulerAngles.y, 0f);
    }

    /// <summary>Troca o avião do jogador. Ele volta ao ponto inicial com o novo.</summary>
    public void Choose(int model)
    {
        Model = model;
        PlayerPrefs.SetInt(ModelKey, model);
        if (Mine.Model != model) Restart();
    }

    /// <summary>Volta ao ponto inicial, com um avião novo. Se outra pessoa estiver usando o antigo, ele continua com ela.</summary>
    public void Restart()
    {
        if (Mine && !IsTaken(Mine)) Remove(Mine);
        Mine = null; // se ficou com alguém, o lugar em que ele está conta como ocupado

        FindSpot(out Vector3 spot, out Quaternion rotation);
        Mine = Build(Model, spot, rotation);
        Mine.transform.position += Vector3.up * Mine.GroundClearance;
        Mine.StandInside(Player);

        if (NetworkPlayer.Local) NetworkPlayer.Local.AnnounceAircraft();
    }

    /// <summary>Leva o avião do jogador, parado, para um dos lugares do pátio.</summary>
    public void Park()
    {
        FindSpot(out Vector3 spot, out Quaternion rotation);
        Mine.Place(spot + Vector3.up * Mine.GroundClearance, rotation);
        if (!Player.isOnVehicle) Mine.StandInside(Player);
    }

    static bool IsTaken(AircraftController aircraft) => aircraft.IsRemote || aircraft.CarriesOthers;

    /// <summary>Monta um avião da lista e o põe no mundo.</summary>
    public AircraftController Build(int model, Vector3 position, Quaternion rotation)
    {
        AircraftCatalog catalog = AircraftCatalog.Instance;
        AircraftCatalog.Entry entry = catalog && catalog.Count > 0 ? catalog[model] : null;
        AircraftController source = entry == null || !entry.prefab || model == original.Model ? original : entry.prefab;

        AircraftController aircraft = Instantiate(source, shelf.transform);
        aircraft.name = entry != null ? entry.name : original.name;
        aircraft.Model = model;
        // O modelo 3D pode trazer uma câmera junto, que desenharia a cena de novo.
        foreach (Camera cam in aircraft.GetComponentsInChildren<Camera>(true)) cam.gameObject.SetActive(false);
        aircraft.transform.SetPositionAndRotation(position, rotation);
        aircraft.transform.SetParent(Player.root.transform, true);
        GameQuality.Include(aircraft.gameObject);
        return aircraft;
    }

    public void Remove(AircraftController aircraft)
    {
        if (!aircraft) return;
        if (ReferenceEquals(Player.currentVehicle, aircraft)) aircraft.StandInside(Player); // senão o personagem seria apagado junto
        aircraft.gameObject.SetActive(false); // o Destroy só acontece no fim do quadro
        Destroy(aircraft.gameObject);
        if (aircraft == Mine) Mine = null;
    }

    // O avião em que o jogador está, sentado ou de pé.
    static AircraftController Current
    {
        get
        {
            if (Player.isOnVehicle) return Player.currentVehicle as AircraftController;
            Rigidbody floor = Player.PlayerMovement.StandingOn;
            return floor ? floor.GetComponent<AircraftController>() : null;
        }
    }

    /// <summary>
    /// O que fica neste aparelho quando a partida acaba: para quem a criou, os aviões que ninguém está pilotando;
    /// para os outros, só o que o jogador está usando ou, se ele está a pé, o que ele trouxe.
    /// </summary>
    public bool ShouldKeep(AircraftController aircraft, bool isServer)
    {
        if (IsTaken(aircraft)) return false;
        AircraftController current = Current;
        return isServer || (current ? current == aircraft : Mine == aircraft);
    }

    /// <summary>Depois da partida: garante que o jogador tenha um avião. Sem nenhum, ele volta ao início com um novo.</summary>
    public void EnsureAircraft()
    {
        if (!Mine) Mine = Current;
        if (!Mine) Restart();
    }

    // O primeiro lugar livre, a partir do número do jogador. O 0 é a pista, onde o avião está na cena.
    void FindSpot(out Vector3 position, out Quaternion rotation)
    {
        NetworkGame game = NetworkGame.Instance;
        int first = NetworkPlayer.Local ? NetworkPlayer.Local.Number : 0;
        int count = game ? game.MaxPlayers : 1;
        for (int i = 0; i < count; i++)
        {
            GetSpot((first + i) % count, out position, out rotation);
            if (IsFree(position)) return;
        }
        GetSpot(first, out position, out rotation);
    }

    void GetSpot(int number, out Vector3 position, out Quaternion rotation)
    {
        (position, rotation) = (FloatingOrigin.ToScene(ground), heading);
        if (number > 0) NetworkGame.Instance.OffsetToParking(number, ref position, ref rotation);
    }

    bool IsFree(Vector3 spot)
    {
        foreach (AircraftController other in FindObjectsByType<AircraftController>(FindObjectsSortMode.None))
            if (other != Mine && (other.transform.position - spot).sqrMagnitude < SpotRadius * SpotRadius) return false;
        return true;
    }
}
