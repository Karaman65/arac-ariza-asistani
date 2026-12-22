using UnityEngine;

/// <summary>
/// 3D ekranındaki arayüz parçalarının ortak yerleşimi (IMGUI koordinatı: sol üst köşe 0,0, y aşağı).
/// PartHighlighter düğmeleri buraya çizer; ParcaSecici bu alanlara düşen dokunuşları parça seçimi saymaz.
/// </summary>
public static class EkranDuzeni
{
    public const float Margin = 20f;

    /// <summary>Alttaki düğme şeridi ("Parçaları ayır/topla", "Uygulamaya dön").</summary>
    public static Rect BottomBar
    {
        get
        {
            float h = Screen.height / 10f;
            return new Rect(Margin, Screen.height - h - Margin, Screen.width - 2f * Margin, h);
        }
    }

    /// <summary>Parça kartının üst kenarı: üstteki "Vurgulanan parça" yazısının altı.</summary>
    public static float CardTop => Screen.height * 0.085f;
}
