using UnityEditor;
using UnityEngine;

/// <summary>
/// arac_modeli.fbx içe aktarılırken parçaların FBX özel özelliklerinden "patlatma" vektörünü okuyup
/// Patlatma bileşenine yazar (Blender'daki değer olduğu gibi; eksen çevirisi PatlatilmisGorunum'da).
/// FBX "Vector" türündeki özellik Unity'ye Vector4 olarak gelir.
/// </summary>
public class ParcaOzellikleri : AssetPostprocessor
{
    // Değiştirilince Unity modeli yeniden içe aktarır.
    public override uint GetVersion() => 1;

    void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] names, object[] values)
    {
        if (!assetPath.EndsWith("arac_modeli.fbx")) return;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] != "patlatma") continue;
            if (TryVector(values[i], out var v)) go.AddComponent<Patlatma>().blender = v;
            else Debug.LogWarning($"[AracModel3D] {go.name}: patlatma okunamadı ({values[i]?.GetType().Name})");
        }
    }

    private static bool TryVector(object o, out Vector3 v)
    {
        switch (o)
        {
            case Vector4 a: v = a; return true;
            case Vector3 b: v = b; return true;
            case Color c: v = new Vector3(c.r, c.g, c.b); return true;
            default: v = default; return false;
        }
    }
}
