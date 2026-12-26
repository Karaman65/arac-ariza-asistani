using UnityEngine;

/// <summary>
/// 3D ekranının sabit yazı ve düğmeleri: üstte "Vurgulanan parça", altta "Parçaları ayır/topla" ve "Uygulamaya dön".
/// PartHighlighter'dan ayrı bir bileşen: vurgulu ilk kare yazı sisteminin hazırlanmasını (Redmi'de ~0,7 s) beklemesin
/// diye AcilisAkisi arayüzü gerektiğinde birkaç kare sonra açar.
/// </summary>
public class AltSerit : MonoBehaviour
{
    public PartHighlighter highlighter;
    public PatlatilmisGorunum explode;

    /// <summary>Üstteki yazı; "Arızayı bul" oyununda kapalı (yerinde soru kartı var).</summary>
    [System.NonSerialized] public bool showMessage = true;

    private GUIStyle labelStyle, buttonStyle;
    private int styleHeight;

    void OnGUI()
    {
        // Stiller bir kez kurulur (her karede yeniden oluşturmak gereksiz bellek ayırır); ekran boyu değişirse yenilenir.
        if (labelStyle == null || styleHeight != Screen.height)
        {
            styleHeight = Screen.height;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 40, wordWrap = true };
            labelStyle.normal.textColor = Color.white;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Screen.height / 45 };
        }
        if (showMessage)
            GUI.Label(new Rect(EkranDuzeni.Margin, 40, Screen.width - 2 * EkranDuzeni.Margin, Screen.height / 8f),
                highlighter.Message, labelStyle);

        var bar = EkranDuzeni.BottomBar;
        float w = (bar.width - EkranDuzeni.Margin) / 2f;
        if (GUI.Button(new Rect(bar.x, bar.y, w, bar.height), explode.Exploded ? "Parçaları topla" : "Parçaları ayır", buttonStyle))
            explode.Toggle(highlighter.Current);
        if (GUI.Button(new Rect(bar.xMax - w, bar.y, w, bar.height), "Uygulamaya dön", buttonStyle))
            Istek.Kapat();
    }
}
