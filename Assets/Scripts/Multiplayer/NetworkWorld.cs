using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Deixa o mundo igual para todos: hora do dia, nuvens e vento são os de quem criou a partida, que os envia uma vez por segundo.
/// Entre um envio e outro, cada aparelho anda sozinho.
/// </summary>
public class NetworkWorld : NetworkBehaviour
{
    const float SendInterval = 1f; // segundos
    const float Tolerance = 0.3f; // segundos de diferença aceitos, para o céu não dar trancos por causa do atraso da internet

    SkyGeneral sky;
    CloudField clouds;
    UiManager ui;
    float nextSend;

    public override void OnNetworkSpawn()
    {
        sky = FindFirstObjectByType<SkyGeneral>();
        clouds = FindFirstObjectByType<CloudField>();
        ui = UiManager.instace;
    }

    void Update()
    {
        if (!IsSpawned || !IsServer || !IsOwner || Time.unscaledTime < nextSend) return;
        nextSend = Time.unscaledTime + SendInterval;

        var state = new WorldState { clock = WorldClock.Now };
        if (sky) (state.timeOfDay, state.dayDuration) = (sky.timeOfDay, sky.dayDuration);
        if (clouds) state.cloudCoverage = clouds.Coverage;
        if (ui)
        {
            state.windDirection = ui.DirectionSlider.value;
            state.windSpeed = float.TryParse(ui.WindSPeedInput.text, out float speed) ? speed : 0f;
            state.gustIntensity = ui.GustIntensitySlider.value;
            state.gustFrequency = ui.GustFrequencySlider.value;
        }
        SendWorldRpc(state);
    }

    [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
    void SendWorldRpc(WorldState state)
    {
        if (System.Math.Abs(WorldClock.Now - state.clock) > Tolerance)
        {
            double offset = state.clock - WorldClock.LocalTime();
            WorldClock.Source = () => WorldClock.LocalTime() + offset;
        }
        if (sky)
        {
            sky.dayDuration = state.dayDuration;
            float hoursPerSecond = 24f / (state.dayDuration * 60f);
            float difference = Mathf.Abs(Mathf.DeltaAngle(sky.timeOfDay * 15f, state.timeOfDay * 15f)) / 15f; // 24 h = 360°
            if (difference > Tolerance * hoursPerSecond) sky.timeOfDay = state.timeOfDay;
        }
        if (clouds) clouds.Coverage = state.cloudCoverage;
        if (ui)
        {
            // O WindPanel leva os valores da interface ao vento.
            ui.DirectionSlider.value = state.windDirection;
            ui.GustIntensitySlider.value = state.gustIntensity;
            ui.GustFrequencySlider.value = state.gustFrequency;
            string speed = state.windSpeed.ToString();
            if (ui.WindSPeedInput.text != speed) ui.WindSPeedInput.text = speed;
        }
    }
}
