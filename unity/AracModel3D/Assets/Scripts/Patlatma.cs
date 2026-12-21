using UnityEngine;

/// <summary>
/// FBX'teki "patlatma" özel özelliği: patlatılmış görünümde parçanın kayma vektörü, Blender ekseninde
/// (+X ileri, +Y sol, +Z yukarı; metre). Model içe aktarılırken ParcaOzellikleri (Editor) ekler,
/// PatlatilmisGorunum Unity eksenine çevirip kullanır. Elle eklenmez.
/// </summary>
public class Patlatma : MonoBehaviour
{
    public Vector3 blender;
}
