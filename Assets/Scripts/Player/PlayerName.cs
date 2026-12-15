using UnityEngine;

/// <summary>O nome do jogador deste aparelho. Fica salvo.</summary>
public static class PlayerName
{
    public const int MaxLength = 16;
    const string SaveKey = "FSIM.Nome";

    static string current;

    public static string Value
    {
        get
        {
            if (!string.IsNullOrEmpty(current)) return current;
            if (!PlayerPrefs.HasKey(SaveKey)) PlayerPrefs.SetString(SaveKey, "Piloto " + Random.Range(10, 100));
            return current = PlayerPrefs.GetString(SaveKey);
        }
        set
        {
            string name = value.Trim();
            if (name.Length == 0) return; // vazio: fica o que já estava
            if (name.Length > MaxLength) name = name.Substring(0, MaxLength);
            current = name;
            PlayerPrefs.SetString(SaveKey, name);
            if (NetworkPlayer.Local) NetworkPlayer.Local.Rename(name);
        }
    }
}
