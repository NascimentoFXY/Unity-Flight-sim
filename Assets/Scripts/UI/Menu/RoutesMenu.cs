using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Página de rotas: o mapa visto de cima. Tocar no mapa põe um ponto no fim da rota; tocar em um ponto escolhe ele, para mudar
/// a altitude e a velocidade ou apagar. Arrastar move o mapa; os botões + e − (ou dois dedos) mudam o zoom.
/// A rota fica no piloto automático do avião em que o jogador está. Fica no objeto do mapa, junto da RawImage.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class RoutesMenu : MonoBehaviour, IPointerClickHandler, IDragHandler, IScrollHandler
{
    [Header("No mapa")]
    [Tooltip("Modelo de ponto, com um texto dentro para o número. É copiado para cada ponto.")]
    [SerializeField] Image pointTemplate;
    [Tooltip("Modelo das linhas entre os pontos: uma imagem fina, esticada e girada.")]
    [SerializeField] Image lineTemplate;
    [SerializeField] RectTransform aircraftIcon;
    [SerializeField] Color pointColor = Color.white, selectedColor = Color.yellow, nextColor = Color.green;

    [Header("Ao lado")]
    [SerializeField] TMP_Text info;
    [SerializeField] TMP_InputField altitudeField, speedField;
    [SerializeField] Button deleteButton, followButton;
    [SerializeField] TMP_Text followLabel;

    const float MaxZoom = 12f, TouchRadius = 40f;
    const float DefaultAltitude = 1500f, DefaultSpeed = 450f; // metros e km/h

    RawImage map;
    RectTransform area;
    readonly List<Image> points = new List<Image>();
    readonly List<Image> lines = new List<Image>();
    float zoom = 1f;
    Vector2 center = new Vector2(0.5f, 0.5f); // o meio do que aparece, de 0 a 1 no desenho
    int selected = -1;
    float lastPinch;

    static RouteMap Drawing => RouteMap.Instance;

    static AircraftController Aircraft => PlayerController.Local && PlayerController.Local.currentVehicle is AircraftController current ? current
        : AircraftSpawner.Instance ? AircraftSpawner.Instance.Mine : null;
    static Autopilot Pilot => Aircraft ? Aircraft.Autopilot : null;
    static FlightRoute Route => Pilot ? Pilot.Route : null;

    void Awake()
    {
        map = GetComponent<RawImage>();
        area = (RectTransform)transform;
        if (Drawing) map.texture = Drawing.image;
        pointTemplate.gameObject.SetActive(false);
        lineTemplate.gameObject.SetActive(false);
        altitudeField.onEndEdit.AddListener(_ => Apply());
        speedField.onEndEdit.AddListener(_ => Apply());
    }

    void OnEnable()
    {
        selected = -1;
        // Abre olhando para o avião.
        if (Aircraft && Drawing) center = Clamp(Drawing.ToImage(FlightRoute.ToMap(Aircraft.transform.position)));
        ShowSelected();
    }

    // ---- Chamados pelos botões ----

    public void ZoomIn() => SetZoom(zoom * 1.6f);
    public void ZoomOut() => SetZoom(zoom / 1.6f);

    public void DeleteSelected()
    {
        if (Route == null || selected < 0 || selected >= Route.Count) return;
        Route.points.RemoveAt(selected);
        selected = Mathf.Min(selected, Route.Count - 1);
        ShowSelected();
    }

    public void ClearRoute()
    {
        if (Route == null) return;
        if (Pilot.FollowingRoute) Pilot.Disengage();
        Route.points.Clear();
        selected = -1;
        ShowSelected();
    }

    /// <summary>Começa a seguir a rota e volta para o jogo. Se já está seguindo, para.</summary>
    public void FollowOrStop()
    {
        if (!Pilot) return;
        if (Pilot.FollowingRoute)
        {
            Pilot.Disengage();
            return;
        }
        if (Route.Count == 0) return;
        Pilot.FollowRoute();
        MainMenu.Instance.Resume();
    }

    // ---- Toques no mapa ----

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Route == null || !Drawing || eventData.dragging) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out Vector2 local);
        local -= area.rect.center; // as contas daqui são a partir do meio do mapa

        // Perto de um ponto: escolhe ele.
        for (int i = Route.Count - 1; i >= 0; i--)
            if (Vector2.Distance(ToLocal(Drawing.ToImage(Route[i].position)), local) < TouchRadius)
            {
                selected = i;
                ShowSelected();
                return;
            }

        Waypoint last = Route.Count > 0 ? Route[Route.Count - 1] : null;
        Route.points.Add(new Waypoint
        {
            position = Drawing.FromImage(ToImage(local)),
            altitude = last != null ? last.altitude : Aircraft ? Mathf.Max(DefaultAltitude, Mathf.Round(Aircraft.GetAircraftData().Altitude / 100f) * 100f) : DefaultAltitude,
            speed = last != null ? last.speed : DefaultSpeed / 3.6f,
        });
        selected = Route.Count - 1;
        ShowSelected();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (Input.touchCount > 1) return; // dois dedos é zoom
        center = Clamp(center - eventData.delta / ScreenSize / zoom);
    }

    public void OnScroll(PointerEventData eventData) => SetZoom(zoom * (eventData.scrollDelta.y > 0 ? 1.25f : 0.8f));

    // ---- Desenho ----

    void Update()
    {
        Pinch();
        map.uvRect = new Rect(center - Vector2.one * (0.5f / zoom), Vector2.one / zoom);
        if (!Drawing) return;

        FlightRoute route = Route;
        int count = route != null ? route.Count : 0;
        Autopilot pilot = Pilot;
        int next = pilot && pilot.FollowingRoute ? pilot.NextWaypoint : -1;

        for (int i = 0; i < count; i++)
        {
            Image point = Get(points, pointTemplate, i);
            Vector2 uv = Drawing.ToImage(route[i].position);
            point.rectTransform.anchoredPosition = ToLocal(uv);
            point.gameObject.SetActive(Visible(uv));
            point.color = i == selected ? selectedColor : i == next ? nextColor : pointColor;
            point.GetComponentInChildren<TMP_Text>().text = (i + 1).ToString();
        }
        for (int i = count; i < points.Count; i++) points[i].gameObject.SetActive(false);

        // Linhas: do avião até o próximo ponto (quando seguindo) e de cada ponto ao seguinte.
        int line = 0;
        Vector2 plane = ToLocal(Drawing.ToImage(Aircraft ? FlightRoute.ToMap(Aircraft.transform.position) : Vector2.zero));
        if (next >= 0) Line(line++, plane, ToLocal(Drawing.ToImage(route[next].position)), 0.5f);
        for (int i = 1; i < count; i++) Line(line++, ToLocal(Drawing.ToImage(route[i - 1].position)), ToLocal(Drawing.ToImage(route[i].position)), 1f);
        for (int i = line; i < lines.Count; i++) lines[i].gameObject.SetActive(false);

        aircraftIcon.gameObject.SetActive(Aircraft);
        if (Aircraft)
        {
            Vector3 forward = Aircraft.transform.forward;
            aircraftIcon.anchoredPosition = plane;
            aircraftIcon.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(forward.z, forward.x) * Mathf.Rad2Deg); // o desenho da seta aponta para a direita
            aircraftIcon.SetAsLastSibling();
        }

        followButton.interactable = pilot && (pilot.FollowingRoute || count > 0);
        followLabel.text = pilot && pilot.FollowingRoute ? "PARAR A ROTA" : "SEGUIR A ROTA";
    }

    void Line(int index, Vector2 from, Vector2 to, float alpha)
    {
        Image line = Get(lines, lineTemplate, index);
        Vector2 step = to - from;
        RectTransform rect = line.rectTransform;
        rect.anchoredPosition = (from + to) * 0.5f;
        rect.sizeDelta = new Vector2(step.magnitude, rect.sizeDelta.y);
        rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg);
        Color color = line.color;
        color.a = alpha;
        line.color = color;
        line.gameObject.SetActive(true);
        rect.SetAsFirstSibling(); // atrás dos pontos
    }

    static Image Get(List<Image> pool, Image template, int index)
    {
        while (pool.Count <= index)
        {
            Image copy = Instantiate(template, template.transform.parent);
            copy.raycastTarget = false;
            pool.Add(copy);
        }
        return pool[index];
    }

    void ShowSelected()
    {
        bool has = Route != null && selected >= 0 && selected < Route.Count;
        altitudeField.interactable = speedField.interactable = deleteButton.interactable = has;
        if (has)
        {
            altitudeField.SetTextWithoutNotify(Route[selected].altitude.ToString("F0"));
            speedField.SetTextWithoutNotify((Route[selected].speed * 3.6f).ToString("F0"));
        }
        else
        {
            altitudeField.SetTextWithoutNotify("");
            speedField.SetTextWithoutNotify("");
        }

        if (!Pilot) info.text = "Este avião não tem piloto automático.";
        else if (!Drawing) info.text = "Falta o desenho do mapa: no editor, use o menu FSIM > Mapa > Atualizar o mapa das rotas.";
        else if (Route.Count == 0) info.text = "Toque no mapa para pôr o primeiro ponto.";
        else if (has) info.text = $"Ponto {selected + 1} de {Route.Count}. Mude a altitude e a velocidade abaixo.";
        else info.text = $"{Route.Count} pontos. Toque em um ponto para mudar, ou no mapa para pôr outro.";
    }

    void Apply()
    {
        if (Route == null || selected < 0 || selected >= Route.Count) return;
        Waypoint point = Route[selected];
        if (float.TryParse(altitudeField.text, out float altitude)) point.altitude = Mathf.Clamp(altitude, 100f, 12000f);
        if (float.TryParse(speedField.text, out float speed)) point.speed = Mathf.Clamp(speed, 200f, 900f) / 3.6f;
        ShowSelected();
    }

    void Pinch()
    {
        if (Input.touchCount != 2)
        {
            lastPinch = 0f;
            return;
        }
        float distance = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
        if (lastPinch > 0f) SetZoom(zoom * distance / lastPinch);
        lastPinch = distance;
    }

    void SetZoom(float value)
    {
        zoom = Mathf.Clamp(value, 1f, MaxZoom);
        center = Clamp(center);
    }

    // Não deixa sair do desenho.
    Vector2 Clamp(Vector2 uv)
    {
        float half = 0.5f / zoom;
        return new Vector2(Mathf.Clamp(uv.x, half, 1f - half), Mathf.Clamp(uv.y, half, 1f - half));
    }

    Vector2 ScreenSize => area.rect.size * area.lossyScale.x; // tamanho do mapa em pixels da tela
    bool Visible(Vector2 uv) => map.uvRect.Contains(uv);
    // Do desenho (0 a 1) para a posição na tela, a partir do meio do mapa, e o contrário. Os pontos ficam presos ao meio.
    Vector2 ToLocal(Vector2 uv) => (new Vector2((uv.x - map.uvRect.x) / map.uvRect.width, (uv.y - map.uvRect.y) / map.uvRect.height) - Vector2.one * 0.5f) * area.rect.size;
    Vector2 ToImage(Vector2 local) => map.uvRect.position + (local / area.rect.size + Vector2.one * 0.5f) * map.uvRect.size;
}
