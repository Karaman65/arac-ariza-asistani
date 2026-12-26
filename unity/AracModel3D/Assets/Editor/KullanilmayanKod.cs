using System.Linq;
using UnityEditor;
using UnityEditor.Build;

/// <summary>
/// AR Foundation'ın zorunlu tuttuğu Input System paketi projede kapalı (activeInputHandler 0), ama UI Toolkit köprüsü
/// "kullanılmasa da ekle" diye işaretli olduğu için derlemeye giriyor. Hiçbir şey ona bağlı değil; çıkarılır.
/// </summary>
public class KullanilmayanKod : IFilterBuildAssemblies
{
    public int callbackOrder => 0;

    public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies) =>
        assemblies.Where(a => !a.EndsWith("Unity.InputSystem.ForUI.dll")).ToArray();
}
