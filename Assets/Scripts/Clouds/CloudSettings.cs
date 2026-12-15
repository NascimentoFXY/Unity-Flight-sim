using System;
using UnityEngine;

/// <summary>Dados que descrevem o céu. Mesma seed + mesmos valores = mesmas nuvens em todos os clientes.</summary>
[CreateAssetMenu(menuName = "FSIM/Clouds/Settings")]
public class CloudSettings : ScriptableObject
{
    /// <summary>Disparado quando algo é editado no Inspector.</summary>
    public static event Action Changed;
    public static void NotifyChanged() => Changed?.Invoke();

    [Tooltip("0 = céu limpo, 1 = fechado. Em jogo, use CloudField.Coverage.")]
    [Range(0f, 1f)] public float coverage = 0.4f;

    [Header("Tipos de nuvem")]
    public CloudType[] types = new CloudType[0];

    [Tooltip("Claridade das nuvens e da névoa durante o dia, mesmo se a luz da cena for fraca ou colorida. 0 = só a luz da cena.")]
    [Range(0f, 1f)] public float whiteness = 1f;

    [Header("Distribuição")]
    public int seed = 1234;
    [Tooltip("Quantidade de nuvens em volta do jogador com cobertura 1.")]
    [Range(8, CloudLayout.MaxClouds)] public int cloudCount = 256;
    [Tooltip("Lado da área em volta da câmera que contém as nuvens, em metros. Maior = nuvens até mais longe, porém mais esparsas.")]
    [Min(8000f)] public float areaSize = 30000f;
    [Tooltip("0 = espalhadas por igual. 1 = juntas em grupos, com clareiras entre eles.")]
    [Range(0f, 1f)] public float clustering = 0.65f;
    [Tooltip("Tamanho aproximado dos grupos e clareiras, em metros.")]
    [Min(1000f)] public float clusterSize = 9000f;
    [Tooltip("Quanto as nuvens crescem quando o céu fecha.")]
    [Range(1f, 2.5f)] public float overcastGrowth = 1.6f;

    [Header("Nuvens do fundo")]
    [Tooltip("Quantidade de nuvens grandes que desenham a silhueta do horizonte. 0 = nenhuma.")]
    [Range(0, CloudLayout.MaxBackdrop)] public int backgroundCount = 160;
    [Tooltip("Quantas delas são tempestades altas, com o topo achatado. 0 = nenhuma, 0.5 = metade.")]
    [Range(0f, 0.5f)] public float backgroundStorms = 0.1f;
    [Tooltip("Multiplica o tamanho de todas elas.")]
    [Range(0.3f, 2f)] public float backgroundSize = 1f;
    [Tooltip("Até que distância, em metros, elas são vistas. Menor = mais juntas.")]
    [Min(40000f)] public float backgroundReach = 130000f;

    [Header("Tufos ao longe")]
    [Tooltip("Distância, em metros, em que os tufos chegam à resolução mais baixa. Menor = borrados mais cedo. 0 = sempre nítidos.")]
    [Min(0f)] public float puffSoftDistance = 45000f;
    [Tooltip("Quanto a resolução cai ao longe: cada ponto corta pela metade. 0 = nada.")]
    [Range(0f, 4f)] public float puffSoftness = 2.5f;

    [Header("Céu encoberto")]
    [Tooltip("Nuvens volumétricas que fecham o céu. Vazio = nunca fecha.")]
    public Material deckMaterial;
    [Tooltip("Cobertura em que a camada começa a se formar. Com 1 ela está completa.")]
    [Range(0.3f, 0.95f)] public float overcastStart = 0.6f;
    [Tooltip("Força das zonas vazias entre as formações. 0 = camada uniforme. Com cobertura 1 elas quase se fecham.")]
    [Range(0f, 1.5f)] public float clearings = 1f;
    [Tooltip("Tamanho aproximado das formações e clareiras, em metros.")]
    [Min(5000f)] public float clearingSize = 26000f;
    [Tooltip("Altitude da base da camada.")]
    [Min(100f)] public float deckAltitude = 2500f;
    [Min(200f)] public float deckThickness = 900f;
    [Tooltip("Resolução das nuvens volumétricas a cada distância. Horizontal: distância em km. Vertical: % da resolução da tela (mínimo 12,5). Mais alto = mais nítido e mais pesado.")]
    [CurveRange(0f, 0f, CloudResolution.MaxDistance / 1000f, 100f)]
    public AnimationCurve resolution = AnimationCurve.Constant(0f, CloudResolution.MaxDistance / 1000f, 50f);
    [Tooltip("Amostras por pixel. Menor = mais leve e com mais granulado.")]
    [Range(6, 48)] public int volumeSteps = 20;
    [Tooltip("A partir desta distância, em metros, o volume é trocado por um mapa plano com o mesmo desenho e a mesma luz, bem mais leve. 0 = nunca trocar.")]
    [Min(0f)] public float farDistance = 12000f;
    [Tooltip("Quanto do sol direto ainda passa com o céu fechado.")]
    [Range(0f, 1f)] public float overcastSun = 0.08f;
    [Tooltip("Quanto da luz do sol vira claridade difusa. Menor = dia mais escuro.")]
    [Range(0f, 0.5f)] public float overcastScatter = 0.12f;

    [Header("Neblina do horizonte")]
    [Tooltip("Funde nuvens, terreno e céu ao longe. Só aparece quando a camada de nuvens está se formando. Vazio = sem neblina.")]
    public Material hazeMaterial;
    [Tooltip("Distância, em metros, em que o chão se funde à faixa branca, rente ao horizonte. Nunca passa do far clip da câmera.")]
    [Min(5000f)] public float hazeDistance = 40000f;
    [Tooltip("Altura da faixa branca, em graus, acima e abaixo da linha do horizonte. Fora dela não há névoa.")]
    [Range(0.5f, 15f)] public float hazeHeight = 3.5f;
    [Tooltip("A cor base vem do céu e do sol automaticamente.")]
    public Color hazeTint = Color.white;
    [Tooltip("Altitude da água, em metros.")]
    public float seaLevel = 0f;

    [Header("Movimento")]
    [Tooltip("Vento em altitude (x, z), em m/s.")]
    public Vector2 wind = new Vector2(6f, 2f);

    [Header("Desempenho")]
    [Tooltip("Tufos pequenos somem a esta distância, em múltiplos do próprio raio. Multiplicado pelo LOD Bias da qualidade gráfica.")]
    [Min(5f)] public float detailDistance = 45f;
    [Tooltip("A câmera precisa andar isto, em metros, para os tufos serem reordenados.")]
    [Min(1f)] public float resortDistance = 15f;

    void OnValidate() => NotifyChanged();
}
