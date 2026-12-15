using UnityEngine;

public class MaterialsConfig : MonoBehaviour
{
    public static MaterialsConfig instance;
    public Material terrainMaterial;
    public Material waterMaterial;

    public FloatingOrigin floatingOrigin;
   
    void Awake()
    {
       instance = this;
    }

}
