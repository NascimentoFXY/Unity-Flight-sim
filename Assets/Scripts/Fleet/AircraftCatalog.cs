using System;
using UnityEngine;

/// <summary>
/// A lista de aviões que aparece no menu. O arquivo é Resources/AircraftCatalog: para pôr um avião novo no jogo, adicione uma
/// linha nele com o prefab, o nome e a foto (menu FSIM > Aviões ajuda com o prefab e a foto).
/// </summary>
[CreateAssetMenu(menuName = "FSIM/Lista de aviões", fileName = "AircraftCatalog")]
public class AircraftCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string name;
        [TextArea] public string description;
        public Sprite photo;
        public AircraftController prefab;
    }

    [Tooltip("O primeiro é o avião que já está na cena. A ordem precisa ser igual em todos os aparelhos.")]
    [SerializeField] Entry[] aircraft = new Entry[0];

    static AircraftCatalog instance;
    public static AircraftCatalog Instance => instance ? instance : instance = Resources.Load<AircraftCatalog>("AircraftCatalog");

    public int Count => aircraft.Length;
    /// <summary>Um número que não existe (de outra versão do jogo, por exemplo) vira o primeiro avião.</summary>
    public Entry this[int index] => aircraft[IsValid(index) ? index : 0];
    public bool IsValid(int index) => index >= 0 && index < aircraft.Length;
}
