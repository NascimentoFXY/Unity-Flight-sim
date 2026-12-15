using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Página de escolher o avião: foto no meio, setas dos lados e um botão para cada avião do AircraftCatalog.</summary>
public class AircraftMenu : MonoBehaviour
{
    [SerializeField] Image photo;
    [SerializeField] TMP_Text title, description;
    [Tooltip("O modelo dos botões da fileira. É copiado uma vez para cada avião da lista.")]
    [SerializeField] Button buttonTemplate;
    [SerializeField] GameObject arrows;
    [SerializeField] Button chooseButton;
    [SerializeField] TMP_Text chooseLabel;
    [SerializeField] Color normalColor = Color.gray, selectedColor = Color.white;

    static AircraftCatalog Catalog => AircraftCatalog.Instance;
    static AircraftSpawner Spawner => AircraftSpawner.Instance;

    Button[] buttons;
    int selected;

    void Awake()
    {
        buttons = new Button[Catalog.Count];
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            Button button = Instantiate(buttonTemplate, buttonTemplate.transform.parent);
            button.GetComponentInChildren<TMP_Text>().text = Catalog[i].name;
            button.onClick.AddListener(() => Select(index));
            button.gameObject.SetActive(true);
            buttons[i] = button;
        }
        buttonTemplate.gameObject.SetActive(false);
        arrows.SetActive(buttons.Length > 1);
    }

    void OnEnable() => Select(Spawner.Model);

    public void Next() => Select((selected + 1) % buttons.Length);
    public void Previous() => Select((selected + buttons.Length - 1) % buttons.Length);

    void Select(int index)
    {
        selected = index;
        AircraftCatalog.Entry entry = Catalog[index];
        photo.sprite = entry.photo;
        photo.enabled = entry.photo;
        title.text = entry.name;
        description.text = entry.description;
        for (int i = 0; i < buttons.Length; i++) buttons[i].targetGraphic.color = i == index ? selectedColor : normalColor;

        bool current = index == Spawner.Model;
        chooseButton.interactable = !current;
        chooseLabel.text = current ? "ESCOLHIDO" : "ESCOLHER";
    }

    /// <summary>Com o jogo começado, o jogador volta ao ponto inicial com o avião novo.</summary>
    public void Choose()
    {
        Spawner.Choose(selected);
        if (MainMenu.Instance.Started) MainMenu.Instance.Resume();
        else Select(selected);
    }
}
