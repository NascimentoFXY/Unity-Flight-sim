using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// O menu principal. O desenho todo está no prefab Resources/MenuPrincipal: abra-o no editor para mudar posição, cor, texto
/// e o que cada botão faz (OnClick). Este código só abre as páginas e começa o jogo. O menu aparece sozinho ao dar Play.
/// Durante o jogo, abre pelo botão "MENU", pela tecla Esc ou pelo botão de voltar do celular.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Tooltip("Desligue para o jogo começar direto, sem passar pelo menu.")]
    [SerializeField] bool openOnStart = true;

    [Header("Partes")]
    [Tooltip("Tudo o que aparece com o menu aberto.")]
    [SerializeField] GameObject screen;
    [Tooltip("O que aparece com o menu fechado: o botão MENU.")]
    [SerializeField] GameObject gameButtons;
    [SerializeField] GameObject homePage;
    [Tooltip("Todas as páginas, incluindo a inicial. Só uma aparece de cada vez.")]
    [SerializeField] GameObject[] pages;
    [Tooltip("Botões que só fazem sentido com um jogo começado: continuar e reiniciar.")]
    [SerializeField] GameObject[] onlyInGame;
    [SerializeField] TMP_InputField playerName;

    [Header("Câmera da abertura")]
    [SerializeField] float cameraSpin = 4f; // graus por segundo

    public static MainMenu Instance { get; private set; }

    public bool IsOpen => screen.activeSelf;
    public bool Started { get; private set; }

    static NetworkGame Game => NetworkGame.Instance;
    static PlayerController Player => PlayerController.Local;

    readonly List<Canvas> hidden = new List<Canvas>();
    AircraftController shown; // o avião que a câmera da abertura está mostrando
    bool paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameInput.Blocked = false;
        if (Instance || !Player) return; // o menu também pode ser colocado direto na cena
        var prefab = Resources.Load<MainMenu>("MenuPrincipal");
        if (prefab) Instantiate(prefab).name = prefab.name;
    }

    void Awake()
    {
        Instance = this;
        playerName.characterLimit = PlayerName.MaxLength;
        playerName.SetTextWithoutNotify(PlayerName.Value);
        playerName.onEndEdit.AddListener(SetPlayerName);
        screen.SetActive(false);
    }

    void Start()
    {
        if (openOnStart) Open();
        else Started = true;
        gameButtons.SetActive(!IsOpen);
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        GameInput.Blocked = false;
        Pause(false);
    }

    // ---- Chamados pelos botões do prefab ----

    public void Open()
    {
        if (IsOpen) return;
        HideGameInterface();
        GameInput.Blocked = true;
        screen.SetActive(true);
        gameButtons.SetActive(false);
        ShowPage(homePage);
    }

    /// <summary>Fecha o menu e volta para o jogo de onde parou.</summary>
    public void Resume()
    {
        if (!Started) EndOpening();
        Started = true;
        Pause(false);
        GameInput.Blocked = false;
        screen.SetActive(false);
        gameButtons.SetActive(true);
        foreach (Canvas canvas in hidden) if (canvas) canvas.enabled = true;
        hidden.Clear();
    }

    public void PlaySolo()
    {
        if (Game && Game.IsOnline) Game.Leave();
        Resume();
    }

    /// <summary>Volta ao ponto inicial, com o avião escolhido.</summary>
    public void RestartCharacter()
    {
        AircraftSpawner.Instance.Restart();
        Resume();
    }

    public void ShowPage(GameObject page)
    {
        foreach (GameObject other in pages) other.SetActive(other == page);
        foreach (GameObject item in onlyInGame) item.SetActive(Started);
    }

    public void ShowHome() => ShowPage(homePage);

    void SetPlayerName(string value)
    {
        PlayerName.Value = value;
        playerName.SetTextWithoutNotify(PlayerName.Value);
    }

    // -----------------------------------------

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) GoBack();
        if (!IsOpen) return;
        Pause(Started && !(Game && (Game.IsOnline || Game.IsConnecting))); // com mais gente jogando, o mundo não para
        if (!Started) ShowAircraft();
    }

    void GoBack()
    {
        if (!IsOpen) Open();
        else if (!homePage.activeSelf) ShowHome();
        else if (Started) Resume();
    }

    void Pause(bool value)
    {
        if (paused == value) return;
        paused = value;
        Time.timeScale = value ? 0f : 1f;
    }

    void HideGameInterface()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas.transform.IsChildOf(transform) || canvas.GetComponent<FpsCounter>()) continue;
            canvas.enabled = false;
            hidden.Add(canvas);
        }
    }

    // Antes de começar, a câmera gira em volta do avião escolhido.
    void ShowAircraft()
    {
        AircraftController aircraft = AircraftSpawner.Instance ? AircraftSpawner.Instance.Mine : null;
        if (!aircraft || aircraft == shown) return;
        foreach (CameraPoint point in aircraft.GetComponent<CameraSet>().CameraPoints)
        {
            if (point.mode != global::CameraMode.Orbit) continue;
            shown = aircraft;
            Player.cameraManeger.UpdateCameraSet(new[] { point });
            SetSpin(cameraSpin);
            return;
        }
    }

    void EndOpening()
    {
        SetSpin(0f);
        Player.ResetCamera();
    }

    static void SetSpin(float speed)
    {
        var orbit = Player.cameraManeger.DynamicCameraController.GetComponent<OrbitBehaviour>();
        if (orbit) orbit.Spin = speed;
    }
}
