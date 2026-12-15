using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Teste de desempenho no próprio aparelho: desliga uma parte do jogo de cada vez, mede quanto o quadro fica mais rápido e mostra a lista.
/// Abre pelo botão "TESTE". O jogo fica pausado enquanto mede, para a imagem ser sempre a mesma.
/// Para tirar do jogo, apague este arquivo e o PerformanceParts.cs.
/// </summary>
public class PerformanceTest : MonoBehaviour
{
    const float SettleTime = 0.4f, SampleTime = 1.2f;   // segundos esperando a mudança assentar, e medindo
    const int SettleFrames = 5, SampleFrames = 12;      // no mínimo, para aparelhos muito lentos
    const float Trim = 0.15f;                           // ignora os quadros mais rápidos e mais lentos
    const int MaxRows = 17;

    static readonly Color High = new Color(1f, 0.4f, 0.35f), Medium = new Color(1f, 0.85f, 0.35f), Low = new Color(0.5f, 0.85f, 0.6f);

    struct Result
    {
        public string name, detail;
        public float cost; // ms por quadro
    }

    readonly List<float> samples = new List<float>();
    readonly List<Result> results = new List<Result>();
    readonly FrameTiming[] timing = new FrameTiming[1];

    Canvas canvas;
    Transform area;
    GameObject report;
    Text buttonLabel, status;
    Coroutine running;
    PerformancePart disabled; // a parte que está desligada agora
    float measured;           // resultado da última medição, em ms
    float cpuMain, cpuRender, gpu;

    float oldTimeScale, oldRenderScale;
    int oldFrameRate, oldVSync, oldSleep;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("PerformanceTest", typeof(PerformanceTest)));

    void Awake()
    {
        area = MenuParts.CreateCanvas(gameObject, 160);
        canvas = GetComponent<Canvas>();
        Button button = MenuParts.CreateButton(area, new Vector2(335f, -24f), new Vector2(170f, 76f), out buttonLabel);
        button.onClick.AddListener(Press);
        status = MenuParts.CreateLabel("Estado", area, 30, TextAnchor.MiddleLeft);
        MenuParts.Place(status.rectTransform, new Vector2(525f, -24f), new Vector2(900f, 76f));
        ShowIdle();
    }

    void OnDestroy() => Stop();

    void Press()
    {
        if (running != null) Stop();
        else if (report) CloseReport();
        else running = StartCoroutine(Run());
    }

    void ShowIdle()
    {
        buttonLabel.text = "TESTE";
        status.text = "";
    }

    void CloseReport()
    {
        Destroy(report);
        report = null;
        ShowIdle();
    }

    void Stop()
    {
        if (running == null) return;
        StopCoroutine(running);
        Restore();
        if (buttonLabel) ShowIdle();
    }

    void Prepare()
    {
        (oldTimeScale, oldFrameRate, oldVSync, oldSleep) = (Time.timeScale, Application.targetFrameRate, QualitySettings.vSyncCount, Screen.sleepTimeout);
        oldRenderScale = UniversalRenderPipeline.asset.renderScale;
        // Sem limite de FPS, que esconderia as diferenças.
        Application.targetFrameRate = 1000;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        results.Clear();
        buttonLabel.text = "PARAR";
    }

    void Restore()
    {
        disabled?.turnOff(false);
        disabled = null;
        running = null;
        UniversalRenderPipeline.asset.renderScale = oldRenderScale;
        Time.timeScale = oldTimeScale;
        Application.targetFrameRate = oldFrameRate;
        QualitySettings.vSyncCount = oldVSync;
        Screen.sleepTimeout = oldSleep;
    }

    IEnumerator Run()
    {
        Prepare();
        status.text = "Medindo o jogo inteiro...";
        yield return Measure();
        float whole = measured;
        (float main, float render, float graphics) = (cpuMain, cpuRender, gpu);

        Time.timeScale = 0f;
        yield return Measure();
        float before = measured;
        results.Add(new Result { name = "Voo e física", detail = "simulação do avião", cost = whole - before });

        List<PerformancePart> parts = PerformanceParts.Find(canvas);
        parts.Add(new PerformancePart("Resolução", "metade da largura e da altura", off => UniversalRenderPipeline.asset.renderScale = oldRenderScale * (off ? 0.5f : 1f)));

        for (int i = 0; i < parts.Count; i++)
        {
            status.text = $"Medindo: {parts[i].name} ({i + 1} de {parts.Count})";
            disabled = parts[i];
            parts[i].turnOff(true);
            yield return Measure();
            float without = measured;
            parts[i].turnOff(false);
            disabled = null;

            // Mede de novo com tudo ligado: o aparelho esquenta e muda de velocidade durante o teste.
            yield return Measure();
            results.Add(new Result { name = parts[i].name, detail = parts[i].detail, cost = (before + measured) * 0.5f - without });
            before = measured;
        }

        // O que sobra com tudo desligado: os outros scripts e o próprio sistema.
        status.text = "Medindo: todo o resto";
        disabled = new PerformancePart("Todo o resto", "outros scripts e sistema", off => parts.ForEach(part => part.turnOff(off)));
        disabled.turnOff(true);
        yield return Measure();
        results.Add(new Result { name = disabled.name, detail = disabled.detail, cost = measured });

        Restore();
        ShowReport(whole, main, render, graphics);
    }

    IEnumerator Measure()
    {
        float elapsed = 0f;
        for (int frame = 0; frame < SettleFrames || elapsed < SettleTime; frame++)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        samples.Clear();
        cpuMain = cpuRender = gpu = 0f;
        int timed = 0;
        elapsed = 0f;
        while (samples.Count < SampleFrames || elapsed < SampleTime)
        {
            yield return null;
            samples.Add(Time.unscaledDeltaTime * 1000f);
            elapsed += Time.unscaledDeltaTime;

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
            timed++;
            cpuMain += (float)timing[0].cpuMainThreadFrameTime;
            cpuRender += (float)timing[0].cpuRenderThreadFrameTime;
            gpu += (float)timing[0].gpuFrameTime;
        }
        if (timed > 0) (cpuMain, cpuRender, gpu) = (cpuMain / timed, cpuRender / timed, gpu / timed);

        samples.Sort();
        int skip = Mathf.FloorToInt(samples.Count * Trim);
        measured = samples.Skip(skip).Take(samples.Count - skip * 2).Average();
    }

    void ShowReport(float whole, float main, float render, float graphics)
    {
        status.text = "";
        buttonLabel.text = "FECHAR";
        results.Sort((a, b) => b.cost.CompareTo(a.cost));

        const float Row = 46f, Width = 1440f, Header = 144f;
        int rows = Mathf.Min(results.Count, MaxRows);
        report = MenuParts.CreatePanel(area, new Vector2(170f, -116f), new Vector2(Width, Header + rows * Row + 12f));
        report.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.11f, 0.96f);

        string title = $"Quadro: {whole:0.0} ms ({1000f / whole:0} FPS)";
        if (main > 0f) title += $"   CPU: {main:0.0} ms   Desenho: {render:0.0} ms";
        if (graphics > 0f) title += $"   GPU: {graphics:0.0} ms";
        string device = $"{SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height} x {oldRenderScale:0.##}, qualidade {GameQuality.Current.name}";
        AddText(title, 30, 24f, -14f, Width - 48f);
        AddText(device, 20, 24f, -50f, Width - 48f);
        AddText("PARTE", 20, 24f, -94f, 300f);
        AddText("PESA", 20, 700f, -94f, 140f);
        AddText("SEM ELA", 20, 840f, -94f, 120f);

        var log = new StringBuilder("TESTE DE DESEMPENHO\n").AppendLine(title).AppendLine(device);
        float largest = Mathf.Max(results[0].cost, 1f);
        for (int i = 0; i < results.Count; i++)
        {
            Result result = results[i];
            float cost = Mathf.Max(0f, result.cost), share = cost / whole;
            string value = $"{cost:0.0} ms";
            string gain = $"{1000f / Mathf.Max(whole - cost, 1f):0} FPS";
            log.AppendLine($"{result.name}: {value} ({gain}) {result.detail}");
            if (i >= rows) continue;

            float y = -(Header + i * Row);
            Image bar = MenuParts.CreateImage("Custo", report.transform, share > 0.15f ? High : share > 0.05f ? Medium : Low);
            bar.raycastTarget = false;
            MenuParts.Place(bar.rectTransform, new Vector2(400f, y - 12f), new Vector2(Mathf.Max(24f, 280f * cost / largest), 24f));
            bar.pixelsPerUnitMultiplier = 2f;
            AddText(result.name, 26, 24f, y, 370f);
            AddText(value, 26, 700f, y, 140f);
            AddText(gain, 26, 840f, y, 120f);
            AddText(result.detail, 21, 965f, y, Width - 980f);
        }
        Debug.Log(log);
    }

    void AddText(string text, int size, float x, float y, float width)
    {
        Text label = MenuParts.CreateLabel("Texto", report.transform, size, TextAnchor.MiddleLeft);
        MenuParts.Place(label.rectTransform, new Vector2(x, y), new Vector2(width, 48f));
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.text = text;
    }
}
