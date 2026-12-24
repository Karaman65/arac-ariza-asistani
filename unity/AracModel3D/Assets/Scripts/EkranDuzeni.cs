using UnityEngine;

/// <summary>
/// 3D ekranındaki arayüz parçalarının ortak yerleşimi (IMGUI koordinatı: sol üst köşe 0,0, y aşağı).
/// PartHighlighter ve ArizayiBul düğmeleri buraya çizer; ParcaSecici bu alanlara düşen dokunuşları parça seçimi saymaz.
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

    /// <summary>"Arızayı bul" oyununun düğmeleri (İpucu, Cevabı göster, Sonraki soru): alt şeridin hemen üstünde.</summary>
    public static Rect GameBar
    {
        get
        {
            var b = BottomBar;
            float h = Mathf.Round(Screen.height / 14f);
            return new Rect(b.x, b.y - Margin - h, b.width, h);
        }
    }

    /// <summary>Oyunun soru kartı: üstte, tam genişlik; varsa kamera deliğinin altından başlar.</summary>
    public static Rect GameCard(float height) =>
        new Rect(Margin, Mathf.Max(Margin, Screen.height - Screen.safeArea.yMax), Screen.width - 2f * Margin, height);
}
