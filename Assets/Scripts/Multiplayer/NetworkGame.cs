using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>
/// Cria uma partida, entra nela e sai. Fica no prefab Resources/Multiplayer, junto do NetworkManager, e aparece sozinho em
/// qualquer cena que tenha um jogador. O que cada jogador envia está no NetworkPlayer; hora, nuvens e vento, no NetworkWorld.
/// </summary>
[RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
public class NetworkGame : MonoBehaviour
{
    [Serializable]
    public struct ParkingSpot
    {
        [Tooltip("Metros a partir de onde o avião começa na cena: x = direita, z = frente.")]
        public Vector3 offset;
        [Tooltip("Giro em graus.")]
        public float yaw;
    }

    [Tooltip("Onde estacionam os jogadores que entram, por ordem de chegada. Quem cria a partida fica onde está.")]
    [SerializeField] ParkingSpot[] parking = new ParkingSpot[0];
    [SerializeField] ushort port = 7777;
    [SerializeField] NetworkAircraft aircraftPrefab;
    [Tooltip("Acima disto, os aviões sem ninguém sentado começam a sair.")]
    [SerializeField] int maxAircraft = 16;

    public static NetworkGame Instance { get; private set; }

    /// <summary>Uma frase sobre a conexão, para mostrar ao jogador.</summary>
    public string Status { get; private set; } = "";

    public bool IsOnline => manager.IsListening;
    public bool IsHost => manager.IsHost;
    /// <summary>A partida está acabando neste aparelho: porque o jogador saiu ou porque a conexão caiu.</summary>
    public bool IsClosing => manager.ShutdownInProgress;
    public bool IsConnecting => connecting;
    public int PlayerCount => NetworkPlayer.All.Count;
    public int MaxPlayers => parking.Length + 1;

    NetworkManager manager;
    UnityTransport transport;
    bool leaving, connecting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var prefab = Resources.Load<NetworkGame>("Multiplayer");
        if (prefab && PlayerController.Local) Instantiate(prefab);
    }

    void Awake()
    {
        Instance = this;
        manager = GetComponent<NetworkManager>();
        transport = GetComponent<UnityTransport>();
        manager.ConnectionApprovalCallback = Approve;
        manager.OnClientConnectedCallback += OnConnected;
        manager.OnClientStopped += OnStopped;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Host()
    {
        if (IsOnline) return;
        string address = LocalAddress();
        transport.SetConnectionData(address, port, "0.0.0.0");
        Status = manager.StartHost()
            ? $"Partida criada. Quem for entrar digita:\n{address}"
            : "Não deu para criar a partida. Feche outra cópia do jogo e tente de novo.";
    }

    public void Join(string address)
    {
        if (IsOnline) return;
        if (address.Split('.').Length != 4 || !IPAddress.TryParse(address.Trim(), out IPAddress ip))
        {
            Status = "Endereço incompleto. Digite os quatro números que aparecem no outro aparelho.";
            return;
        }
        transport.SetConnectionData(ip.ToString(), port);
        connecting = manager.StartClient();
        Status = connecting ? "Conectando..." : "Não deu para conectar.";
    }

    public void Leave()
    {
        if (!IsOnline) return;
        leaving = true;
        manager.Shutdown();
    }

    /// <summary>Leva um lugar da pista ao lugar do pátio de um jogador (de 1 em diante).</summary>
    public void OffsetToParking(int number, ref Vector3 position, ref Quaternion rotation)
    {
        ParkingSpot spot = parking[(number - 1) % parking.Length];
        position += rotation * spot.offset;
        rotation = Quaternion.Euler(0f, spot.yaw, 0f) * rotation;
    }

    /// <summary>Só no servidor: põe um avião na partida, calculado no aparelho de "owner".</summary>
    /// <param name="existing">O avião, se já está na cena do servidor. Nulo: quem apresenta é o dono.</param>
    public void PublishAircraft(int model, ulong owner, AircraftController existing)
    {
        if (NetworkAircraft.All.Count >= maxAircraft)
        {
            NetworkAircraft unused = NetworkAircraft.All.Find(aircraft => !aircraft.HasPilot && !aircraft.HasPassengers);
            if (unused) unused.NetworkObject.Despawn();
        }
        Instantiate(aircraftPrefab).Publish(model, owner, existing);
    }

    void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.Approved = manager.ConnectedClientsIds.Count < MaxPlayers;
        response.CreatePlayerObject = response.Approved;
        if (!response.Approved) response.Reason = "A partida está cheia.";
    }

    void OnConnected(ulong client)
    {
        if (manager.IsServer || client != manager.LocalClientId) return;
        connecting = false;
        Status = "Conectado.";
    }

    void OnStopped(bool wasHost)
    {
        if (leaving) Status = "Você saiu da partida.";
        else if (connecting) Status = "Não deu para entrar. Confira o endereço, se os dois estão no mesmo Wi-Fi e se a partida não está cheia.";
        else Status = "A conexão caiu. Você continua voando sozinho.";
        leaving = connecting = false;
        if (AircraftSpawner.Instance) AircraftSpawner.Instance.EnsureAircraft();
    }

    /// <summary>O endereço deste aparelho na rede local.</summary>
    public static string LocalAddress()
    {
        string route = RouteAddress();
        if (IsHomeNetwork(route)) return route;
        try
        {
            // Com o celular roteando a internet, a rota principal é a da operadora, e não a do Wi-Fi que ele criou.
            foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
                foreach (UnicastIPAddressInformation info in network.GetIPProperties().UnicastAddresses)
                    if (IsHomeNetwork(info.Address.ToString())) return info.Address.ToString();
        }
        catch (Exception) { } // alguns aparelhos não deixam listar as redes
        return route;
    }

    static bool IsHomeNetwork(string address) => address.StartsWith("192.168.");

    // Conectar um socket UDP não envia nada: só pergunta ao sistema por qual endereço ele sairia.
    static string RouteAddress()
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect("192.0.2.1", 9);
            return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
        }
        catch (SocketException) { return "127.0.0.1"; }
    }
}
