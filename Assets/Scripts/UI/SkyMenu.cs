using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu do céu: horário, duração do dia e cobertura das nuvens. Abre pelo botão "CÉU" ou pela tecla M.
/// Cria a si mesmo em qualquer cena que tenha céu ou nuvens; para tirar, apague este arquivo.
/// Vale só até fechar o jogo: os valores iniciais continuam no SkyGeneral e no CloudSettings. A qualidade está no menu principal.
/// </summary>
public class SkyMenu : MonoBehaviour
{
    // As opções de duração do dia, em minutos reais. Para mudar, adicione ou retire números.
    const float RealTime = 24f * 60f, Stopped = float.PositiveInfinity;
    static readonly float[] DayLengths = { 1f, 2f, 5f, 10f, 15f, 20f, 30f, 45f, 60f, 120f, 240f, RealTime, Stopped };

    const float LastMinute = 24f - 1f / 60f; // 23:59

    SkyGeneral sky;
    CloudField clouds;

    GameObject content, panel;
    Text buttonLabel;
    MenuSlider time, dayLength, coverage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("SkyMenu", typeof(SkyMenu)));

    void Awake()
    {
        Build();
        Connect();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Connect();

    void Build()
    {
        Transform area = MenuParts.CreateCanvas(gameObject, 150);
        content = area.gameObject;

        Button button = MenuParts.CreateButton(area, new Vector2(170f, -24f), new Vector2(150f, 76f), out buttonLabel);
        button.onClick.AddListener(Toggle);

        panel = MenuParts.CreatePanel(area, new Vector2(170f, -116f), new Vector2(680f, 360f));
        time = MenuParts.CreateSlider(panel.transform, 0, "Horário", 0f, LastMinute, false);
        dayLength = MenuParts.CreateSlider(panel.transform, 1, "Duração do dia", 0f, DayLengths.Length - 1, true);
        coverage = MenuParts.CreateSlider(panel.transform, 2, "Nuvens", 0f, 1f, false);

        time.Changed += value => sky.timeOfDay = value;
        dayLength.Changed += value => sky.dayDuration = DayLengths[Mathf.RoundToInt(value)];
        coverage.Changed += value => clouds.Coverage = value;

        Show(false);
    }

    // Procura o céu e as nuvens da cena. Sem nenhum dos dois, o botão nem aparece.
    void Connect()
    {
        sky = FindFirstObjectByType<SkyGeneral>();
        clouds = FindFirstObjectByType<CloudField>();
        content.SetActive(sky || clouds);
        time.Visible = dayLength.Visible = sky;
        coverage.Visible = clouds;
    }

    void Update()
    {
        if (!sky && !clouds) return;
        if (GameInput.MenuPressed) Toggle();
        if (!panel.activeSelf) return;

        if (sky)
        {
            time.Show(sky.timeOfDay, ClockText(sky.timeOfDay));
            dayLength.Show(ClosestLength(sky.dayDuration), LengthText(sky.dayDuration));
        }
        if (clouds) coverage.Show(clouds.Coverage, Mathf.RoundToInt(clouds.Coverage * 100f) + "%");
    }

    void LateUpdate()
    {
        // Um controle selecionado também reage ao teclado: as teclas de pilotar mexeriam no menu.
        EventSystem events = EventSystem.current;
        if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
            events.SetSelectedGameObject(null);
    }

    void Toggle() => Show(!panel.activeSelf);

    void Show(bool open)
    {
        panel.SetActive(open);
        buttonLabel.text = open ? "FECHAR" : "CÉU";
    }

    static string ClockText(float hours)
    {
        int minutes = Mathf.FloorToInt(hours * 60f);
        return $"{minutes / 60 % 24:00}:{minutes % 60:00}";
    }

    static string LengthText(float minutes)
    {
        if (float.IsInfinity(minutes)) return "Parado";
        if (minutes >= RealTime) return "Tempo real";
        return minutes < 60f ? $"{minutes:0.#} min" : $"{minutes / 60f:0.#} h";
    }

    static int ClosestLength(float minutes)
    {
        int closest = DayLengths.Length - 1;
        if (float.IsInfinity(minutes)) return closest;
        for (int i = closest - 1; i >= 0; i--)
            if (Mathf.Abs(DayLengths[i] - minutes) <= Mathf.Abs(DayLengths[closest] - minutes)) closest = i;
        return closest;
    }
}
