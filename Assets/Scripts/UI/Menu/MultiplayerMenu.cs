using TMPro;
using UnityEngine;

/// <summary>Página de jogar com outras pessoas: cria uma partida na rede local ou entra na de alguém.</summary>
public class MultiplayerMenu : MonoBehaviour
{
    const string LastAddressKey = "FSIM.UltimoEndereco";

    [Tooltip("Criar, endereço e entrar. Some durante uma partida.")]
    [SerializeField] GameObject offline;
    [Tooltip("Jogar e sair da partida. Só aparece durante uma partida.")]
    [SerializeField] GameObject online;
    [SerializeField] TMP_InputField address;
    [SerializeField] TMP_Text status;

    static NetworkGame Game => NetworkGame.Instance;

    bool joining;

    void Awake() => address.text = PlayerPrefs.GetString(LastAddressKey, NetworkPrefix());

    void OnEnable() => joining = false;

    // No mesmo Wi-Fi só muda o último número: os outros já vêm escritos.
    static string NetworkPrefix()
    {
        string own = NetworkGame.LocalAddress();
        return own.Substring(0, own.LastIndexOf('.') + 1);
    }

    public void Host() => Game.Host();

    public void Join()
    {
        PlayerPrefs.SetString(LastAddressKey, address.text);
        Game.Join(address.text);
        joining = Game.IsConnecting;
    }

    public void Leave() => Game.Leave();

    void Update()
    {
        if (!Game) return;
        offline.SetActive(!Game.IsOnline);
        online.SetActive(Game.IsOnline && !Game.IsConnecting);
        string text = Game.Status;
        if (Game.IsOnline && Game.PlayerCount > 0) text += $"\nJogadores: {Game.PlayerCount} de {Game.MaxPlayers}";
        if (status.text != text) status.text = text;

        // Quem entra vai direto para o jogo. Quem cria fica aqui, para poder passar o endereço.
        if (!joining || Game.IsConnecting) return;
        joining = false;
        if (Game.IsOnline) MainMenu.Instance.Resume();
    }
}
