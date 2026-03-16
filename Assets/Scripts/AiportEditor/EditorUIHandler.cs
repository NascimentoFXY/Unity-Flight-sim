using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EditorHandler : MonoBehaviour
{
    public AirportEditor editor;

    public GameObject panelTools;
    public GameObject panelHierarchy;

    public Transform contentParent;
    public GameObject buttomPrefab;


    public void UpdateHierarchyUI()
    {
        foreach (Transform child in contentParent)
        {
            Destroy(child.gameObject);

        }

        foreach (AirportNode node in editor.allNodes)
        {
            GameObject newItem = Instantiate(buttomPrefab, contentParent);

            TextMeshProUGUI btnText = newItem.GetComponentInChildren<TextMeshProUGUI>();

            if(btnText != null)
                btnText.text = $"{node.nodeType} #{node.id}";
        }
    }
}
