using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// "Arızayı bul" (eğitim modu): araç ve adaptör gerekmez. Oyun bir arıza kodu verir, öğrenci kodla ilgili parçayı 3D
/// modelde bulup dokunur. 10 soru; her soruda 3 hak, ilk denemede 10, ikincide 5, üçüncüde 2 puan; ipucu 2 puan düşürür.
///
/// Kapalı bekler; istekte "mod" = "arizayi_bul" varsa (Android'de bağlantı ekranındaki düğme) AcilisAkisi başlatır. Yoksa
/// 3D ekranı "3D modelde göster"deki gibi davranır. Dokunuşlar ParcaSecici'den gelir (aynı ışın, aynı kısa dokunuş
/// kuralları), burada yalnızca değerlendirilir. Test kapısı ArizayiBulTest.cs'de.
/// </summary>
public partial class ArizayiBul : MonoBehaviour
{
    public ParcaSecici picker;
    public PartHighlighter highlighter;
    public PatlatilmisGorunum explode;
    public OrbitCamera orbitCamera;
    public AltSerit bar;

    private const int QuestionsPerGame = 10;
    private const int MaxLives = 3;
    /// <summary>Kaçıncı denemede kaç puan.</summary>
    private static readonly int[] PointsByAttempt = { 10, 5, 2 };
    private const int HintCost = 2;
    private const string BestKey = "arizayi_bul_en_iyi"; // PlayerPrefs

    private const string Instruction = "Bu arızayla ilgili parçayı modelde bul ve dokun.";
    private const string Gestures = "Tek parmakla döndür, iki parmakla yakınlaştır.";
    private const string Near = "Yaklaştın, doğru bölge; şimdi tam parçaya dokun.";
    private const string OtherCylinder =
        "Doğru parça türü ama başka silindir. Bu modelde 1. silindir triger kapağı tarafında (araca göre değişebilir).";
    private const string Nothing = "Burada seçilebilir bir parça yok. Hakkın düşmedi.";
    private const string RotateOrExplode = "Bu açıdan görünmüyor; modeli döndür ya da 'Parçaları ayır'ı dene.";
    private const string Rotate = "Bu açıdan görünmüyor; modeli döndür.";
    private const string Unverified = "Bu bilgi henüz bir usta tarafından doğrulanmadı.";
    private const string HintButton = "İpucu (−2 puan)", ShowButton = "Cevabı göster", NextButton = "Sonraki soru",
        EndButton = "Sonucu gör", AgainButton = "Tekrar oyna";

    private static readonly Color Body = new Color(0.86f, 0.91f, 1f);
    private static readonly Color Muted = new Color(0.62f, 0.69f, 0.8f);
    private static readonly Color HintColor = new Color(0.56f, 0.86f, 1f);
    private static readonly Color Good = new Color(0.47f, 0.93f, 0.55f);
    private static readonly Color Warn = new Color(1f, 0.74f, 0.38f);
    private static readonly Color Bad = new Color(1f, 0.52f, 0.44f);

    private enum State { Asking, Answered, Finished }

    private State state;
    private float stateTime;
    private List<ParcaVerisi.Kod> questions;
    private readonly List<ParcaVerisi.Kod> missed = new List<ParcaVerisi.Kod>();
    private readonly HashSet<string> tried = new HashSet<string>(); // bu soruda hak düşüren parçalar
    private int index, lives, score, correctCount, best;
    private bool hintUsed, hintHidden, hintChecked;
    private Vector3 viewPosition;
    private Quaternion viewRotation;
    private string message; // son dokunuşun geri bildirimi ya da cevap
    private Color messageColor;

    private ParcaVerisi.Kod Current => questions[index];

    /// <summary>Oyunu açar (AcilisAkisi). O zamana kadar bileşen kapalıdır: Update ve OnGUI çalışmaz.</summary>
    public void Begin()
    {
        enabled = true;
        ReadTestExtras();
        picker.StartGame(this);
        bar.showMessage = false;
        orbitCamera.autoRotateDegreesPerSecond = 0f;
        orbitCamera.zoomToFingers = true;
        NewGame();
        StartTest();
    }

    private void NewGame()
    {
        questions = PickQuestions(questionCount, testSeed.HasValue ? new System.Random(testSeed.Value) : new System.Random());
        missed.Clear();
        score = correctCount = 0;
        StartQuestion(0);
    }

    /// <summary>
    /// Rastgele kodlar: kod da parça da tekrar etmez. Parça sayısından çok soru istenirse (yalnızca test) önce her
    /// parçadan bir kod, sonra kalan kodlar gelir.
    /// </summary>
    private static List<ParcaVerisi.Kod> PickQuestions(int count, System.Random random)
    {
        var codes = ParcaVerisi.All.SelectMany(p => p.Kodlar).OrderBy(k => k.kod, System.StringComparer.Ordinal).ToList();
        for (int i = codes.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (codes[i], codes[j]) = (codes[j], codes[i]);
        }
        var parts = new HashSet<string>();
        var first = codes.Where(k => parts.Add(k.parcaId)).ToList();
        return first.Concat(codes.Except(first)).Take(count).ToList();
    }

    /// <summary>Her soru aynı yerden başlar: vurgu ve seçim yok, parçalar toplu, kamera aracın tamamında.</summary>
    private void StartQuestion(int i)
    {
        index = i;
        lives = MaxLives;
        hintUsed = hintHidden = false;
        tried.Clear();
        SetState(State.Asking, null, Body);
        ResetView();
        Log("basladi");
    }

    private void ResetView()
    {
        highlighter.ClearHighlight();
        picker.Deselect();
        if (explode.Exploded) explode.Toggle(null);
        orbitCamera.FlyHome(explode.Moving ? explode.seconds : 0.8f);
    }

    private void SetState(State s, string text, Color color)
    {
        state = s;
        stateTime = Time.unscaledTime;
        Say(text, color);
    }

    private void Say(string text, Color color)
    {
        message = text;
        messageColor = color;
        dirty = true;
    }

    /// <summary>ParcaSecici'den: dokunulan parça; boş yere ya da parça olmayana (teker, koltuk) dokununca null.</summary>
    public void OnPartTapped(string id)
    {
        if (state != State.Asking) return; // cevaptan sonraki dokunuşlar yalnızca ışıtır
        var part = ParcaVerisi.Get(id);
        if (part == null)
        {
            Say(Nothing, Muted);
            LogTap("yok", "bos");
        }
        else if (highlighter.IsSameOrBelow(id, Current.parcaId))
        {
            int points = PointsByAttempt[MaxLives - lives];
            if (hintUsed) points = Mathf.Max(1, points - HintCost);
            score += points;
            correctCount++;
            SetState(State.Answered, $"Doğru! {PartName(Current)} (+{points})", Good);
            LogTap(id, "dogru");
        }
        else if (highlighter.IsSameOrBelow(Current.parcaId, id))
        {
            Say(Near, Warn);
            LogTap(id, "yaklasti");
        }
        else if (IsOtherCause(id))
        {
            Say($"Bu da olası bir neden: {part.Ad}. Bu soruda aranan başka bir parça, aramaya devam et.", Warn);
            LogTap(id, "olasi_neden");
        }
        else if (!tried.Add(id))
        {
            Say($"Bunu zaten denedin: {part.Ad} ({part.Sistem}). {lives} hakkın var.", Muted);
            LogTap(id, "tekrar");
        }
        else
        {
            lives--;
            bool otherCylinder = Kind(id) != null && Kind(id) == Kind(Current.parcaId);
            Say(otherCylinder ? $"{OtherCylinder} {lives} hakkın kaldı."
                : $"Bu {part.Ad} ({part.Sistem}). Tekrar dene: {lives} hakkın kaldı.", Warn);
            LogTap(id, otherCylinder ? "yanlis(baska_silindir)" : "yanlis");
            if (lives == 0) ShowAnswer("3_yanlis");
        }
    }

    /// <summary>
    /// Kodun olası nedenlerinde adı geçen başka bir parça (dtc_tr.json "digerParcalar") ya da onun altındaki bir parça mı?
    /// Öyleyse dokunmak yanlış sayılmaz.
    /// </summary>
    private bool IsOtherCause(string id) =>
        Current.digerParcalar != null && Current.digerParcalar.Any(other => highlighter.IsSameOrBelow(id, other));

    /// <summary>Silindir numaralı parçanın türü (buji_3 → buji); numarasızsa null.</summary>
    private static string Kind(string id)
    {
        int i = id.LastIndexOf('_');
        return i > 0 && int.TryParse(id.Substring(i + 1), out _) ? id.Substring(0, i) : null;
    }

    private static string PartName(ParcaVerisi.Kod k) => ParcaVerisi.Get(k.parcaId).Ad;

    private void ShowAnswer(string reason)
    {
        missed.Add(Current);
        SetState(State.Answered, "Doğru cevap: " + PartName(Current), Bad);
        picker.Deselect(); // son yanlış parçanın ışıması kalırsa kırmızı vurgudan çok göze çarpıyor
        highlighter.Highlight(Current.parcaId);
        // Parçalar tam ayrılırken ya da toplanırken: kamera parçanın o anki yerine değil, varacağı yere gitsin.
        if (explode.Moving)
            orbitCamera.FlyTo(explode.FinalBounds(highlighter.RenderersOf(Current.parcaId)), false,
                orbitCamera.partFlySeconds, orbitCamera.partFlyDelay);
        Log($"cevap=gosterildi({reason}) vurgu={highlighter.CurrentPartId}");
    }

    private void UseHint()
    {
        hintUsed = true;
        CheckHint();
        Log($"ipucu={ParcaVerisi.Get(Current.parcaId).Sistem} gorunur={(hintHidden ? "hayir" : "evet")}");
    }

    private void CheckHint()
    {
        hintChecked = true;
        hintHidden = !IsVisible(Current.parcaId, out _);
        dirty = true;
    }

    /// <summary>Parça (ya da altındaki bir parça) şu anki görünümde hem görünüyor hem dokunulabiliyor mu?</summary>
    private bool IsVisible(string id, out Vector2 point) => picker.TryFindTapPoint(id, out point, orBelow: true, visible: true);

    void Update()
    {
        if (state != State.Asking || !hintUsed) return;
        // İpucundaki "bu açıdan görünmüyor" hep şu anki görünüm için doğru olsun: görünüm değişip durulunca yeniden bakılır.
        var t = orbitCamera.transform;
        bool still = t.position == viewPosition && t.rotation == viewRotation && !explode.Moving;
        viewPosition = t.position;
        viewRotation = t.rotation;
        if (!still) hintChecked = false;
        else if (!hintChecked) CheckHint();
    }

    private void Next()
    {
        if (index + 1 < questions.Count)
        {
            StartQuestion(index + 1);
            return;
        }
        best = PlayerPrefs.GetInt(BestKey, -1);
        if (!testGame && score > best)
        {
            best = score;
            PlayerPrefs.SetInt(BestKey, best);
            PlayerPrefs.Save();
        }
        SetState(State.Finished, null, Body);
        ResetView();
        Debug.Log($"[Oyun] bitti puan={score}/{MaxScore} dogru={correctCount}/{questions.Count} " +
                  $"en_iyi={best}{(testGame ? " (test: kaydedilmez)" : "")}");
    }

    private int MaxScore => questions.Count * PointsByAttempt[0];

    private void LogTap(string id, string result) => Log($"dokunulan={id} sonuc={result}");

    private void Log(string what) =>
        Debug.Log($"[Oyun] soru {index + 1}/{questions.Count} {Current.kod} hedef={Current.parcaId} {what} hak={lives} puan={score}");

    // ---------------------------------------------------------------- Arayüz

    private struct Line
    {
        public GUIContent Text, Right;
        public GUIStyle Style;
        public Color Color;
        public float Gap, Height;
    }

    private readonly List<Line> lines = new List<Line>();
    private bool dirty, warmPending = true;
    private Rect cardRect;
    private float pad, accent;
    private GUIStyle codeStyle, titleStyle, textStyle, rightStyle, missedStyle, noteStyle, buttonStyle;
    private Texture2D cardTex, accentTex;
    private int styleHeight;

    /// <summary>
    /// IMGUI noktası oyunun arayüzünde mi? Kartın altına ve düğme şeridinin üstüne kadar olan bütün şeritler dahil:
    /// düğmelerin arasındaki boşluğa basmak arkadaki parçayı seçip hak düşürmesin.
    /// </summary>
    public bool OverUi(Vector2 gui) => gui.y <= cardRect.yMax || gui.y >= EkranDuzeni.GameBar.y;

    void OnGUI()
    {
        EnsureStyles();
        if (Event.current.type == EventType.Layout)
        {
            if (warmPending) WarmFont();
            if (dirty) BuildCard();
        }
        GUI.DrawTexture(cardRect, cardTex);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, accent, cardRect.height), accentTex);
        float x = cardRect.x + accent + pad, w = cardRect.width - accent - 2f * pad, y = cardRect.y + pad;
        foreach (var l in lines)
        {
            y += l.Gap;
            GUI.contentColor = l.Color;
            GUI.Label(new Rect(x, y, w, l.Height), l.Text, l.Style);
            if (l.Right != null) GUI.Label(new Rect(x, y, w, l.Height), l.Right, rightStyle);
            y += l.Height;
        }
        GUI.contentColor = Color.white;
        DrawButtons();
    }

    private void DrawButtons()
    {
        var bar = EkranDuzeni.GameBar;
        if (state == State.Asking)
        {
            float w = (bar.width - EkranDuzeni.Margin) / 2f;
            GUI.enabled = !hintUsed;
            if (Button(new Rect(bar.x, bar.y, w, bar.height), HintButton)) UseHint();
            GUI.enabled = true;
            if (Button(new Rect(bar.xMax - w, bar.y, w, bar.height), ShowButton)) ShowAnswer("istendi");
        }
        else if (state == State.Answered)
        {
            if (Button(bar, index + 1 < questions.Count ? NextButton : EndButton)) Next();
        }
        else if (Button(bar, AgainButton)) NewGame();
    }

    /// <summary>
    /// Düğmeler aynı şeritte yer değiştiriyor: "Sonraki soru"ya çift basınca ikinci dokunuş yeni sorunun "İpucu" ya da
    /// "Cevabı göster"ine gitmesin diye durum değiştikten hemen sonraki basışlar yok sayılır.
    /// </summary>
    private bool Button(Rect r, string text) => GUI.Button(r, text, buttonStyle) && Time.unscaledTime - stateTime > 0.4f;

    private void BuildCard()
    {
        dirty = false;
        lines.Clear();
        float gap = Mathf.Round(pad * 0.8f), tight = Mathf.Round(pad * 0.2f);
        if (state == State.Finished) BuildEndCard(gap, tight);
        else
        {
            Add($"Soru {index + 1}/{questions.Count} · Puan {score}", textStyle, Muted, 0f,
                state == State.Asking ? "Hak: " + lives : null);
            Add(Current.kod, codeStyle, Color.white, 0f);
            Add(Current.baslik, titleStyle, Body, 0f);
            if (state == State.Asking)
            {
                Add(Instruction, textStyle, Body, gap);
                if (index == 0) Add(Gestures, noteStyle, Muted, tight);
                if (hintUsed) Add(HintText(), textStyle, HintColor, gap);
                if (message != null) Add(message, textStyle, messageColor, gap);
            }
            else
            {
                Add(message, titleStyle, messageColor, gap);
                Add(Current.aciklama, textStyle, Body, tight);
                if (!Current.dogrulandi) Add(Unverified, noteStyle, Muted, gap);
                Add(ParcaSecici.Note, noteStyle, Muted, Current.dogrulandi ? gap : tight);
            }
        }
        cardRect = EkranDuzeni.GameCard(CardHeight);
    }

    private void BuildEndCard(float gap, float tight)
    {
        Add($"Oyun bitti: {score}/{MaxScore}" + (best >= 0 ? $" · En iyi: {best}" : ""), titleStyle, Color.white, 0f);
        if (missed.Count == 0)
        {
            Add("Bütün parçaları buldun!", textStyle, Good, gap);
            return;
        }
        Add("Tekrar bak:", textStyle, HintColor, gap);
        float room = EkranDuzeni.GameBar.y - EkranDuzeni.Margin - EkranDuzeni.GameCard(0f).y - 2f * textStyle.lineHeight;
        for (int i = 0; i < missed.Count; i++)
        {
            if (CardHeight > room) // yalnızca testteki uzun oyunlarda
            {
                Add($"ve {missed.Count - i} soru daha", textStyle, Muted, tight);
                break;
            }
            Add($"{missed[i].kod}  {Arrow}  {PartName(missed[i])}", missedStyle, Body, tight);
        }
    }

    /// <summary>
    /// "→" Unity'nin yazı tipinde yok, telefonun yedek yazı tipinden gelir; tam boyda satırı aşağı itip kırptırıyordu.
    /// </summary>
    private string Arrow => $"<size={textStyle.fontSize * 6 / 10}>→</size>";

    private float CardHeight => 2f * pad + lines.Sum(l => l.Gap + l.Height);

    private void Add(string text, GUIStyle style, Color color, float gap, string right = null)
    {
        var content = new GUIContent(text);
        lines.Add(new Line
        {
            Text = content,
            Right = right != null ? new GUIContent(right) : null,
            Style = style,
            Color = color,
            Gap = gap,
            Height = style.CalcHeight(content, EkranDuzeni.GameCard(0f).width - accent - 2f * pad),
        });
    }

    private string HintText()
    {
        string system = ParcaVerisi.Get(Current.parcaId).Sistem;
        if (!system.EndsWith("sistemi", System.StringComparison.Ordinal)) system += " sistemi";
        return "İpucu: " + system + (hintHidden ? ". " + (explode.Exploded ? Rotate : RotateOrExplode) : "");
    }

    private void EnsureStyles()
    {
        if (codeStyle != null && styleHeight == Screen.height) return;
        styleHeight = Screen.height;
        dirty = true;
        pad = Mathf.Round(Screen.height / 110f);
        accent = Mathf.Max(4f, Mathf.Round(Screen.width / 180f));
        // Renkler GUI.contentColor ile verilir; stiller beyaz.
        GUIStyle Label(int size, FontStyle font) => new GUIStyle(GUI.skin.label)
        {
            fontSize = Screen.height / size, fontStyle = font, wordWrap = true, normal = { textColor = Color.white },
            richText = false, clipping = TextClipping.Overflow,
        };
        codeStyle = Label(28, FontStyle.Bold);
        titleStyle = Label(50, FontStyle.Bold);
        textStyle = Label(62, FontStyle.Normal);
        rightStyle = new GUIStyle(textStyle) { alignment = TextAnchor.UpperRight };
        missedStyle = new GUIStyle(textStyle) { richText = true };
        noteStyle = Label(76, FontStyle.Italic);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Screen.height / 45 }; // alt şeritle aynı
        if (cardTex == null) cardTex = ParcaSecici.Solid(new Color(0.03f, 0.06f, 0.12f, 0.88f));
        if (accentTex == null) accentTex = ParcaSecici.Solid(new Color(0.45f, 0.9f, 1f, 1f));
    }

    /// <summary>Oyun başlamadan yazılarını hazırlar (ekran açılmadan hazırlık); OnGUI içinden çağrılmalı.</summary>
    public void WarmText()
    {
        EnsureStyles();
        if (warmPending) WarmFont();
    }

    /// <summary>
    /// ParcaSecici.WarmFont ile aynı neden: harfler ilk kullanımda dokuya işleniyor. Oyunda geçebilecek bütün karakterler
    /// (sabit metinler, kod başlıkları ve açıklamaları, parça ve sistem adları) bir kez ölçülür ki ilk soruda ve ilk geri
    /// bildirimde takılma olmasın.
    /// </summary>
    private void WarmFont()
    {
        warmPending = false;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var parts = ParcaVerisi.All.ToArray();
        var codes = parts.SelectMany(p => p.Kodlar).ToArray();
        const string digits = "0123456789";
        int n = Warm(codeStyle, codes.Select(k => k.kod));
        n += Warm(titleStyle, codes.Select(k => k.baslik).Concat(parts.Select(p => p.Ad))
            .Append(digits + "Doğru! (+) Doğru cevap: Oyun bitti: / · En iyi:"));
        n += Warm(textStyle, codes.Select(k => k.kod + k.aciklama).Concat(parts.Select(p => p.Ad + p.Sistem)).Concat(new[]
        {
            digits, Instruction, Near, OtherCylinder, Nothing, RotateOrExplode, Rotate, "Soru / · Puan Hak: İpucu: sistemi.",
            "Bu (). Tekrar dene: hakkın kaldı. Bunu zaten denedin: hakkın var.",
            "Bu da olası bir neden: . Bu soruda aranan başka bir parça, aramaya devam et.", "Tekrar bak: Bütün parçaları buldun! soru daha",
        }));
        missedStyle.CalcHeight(new GUIContent(Arrow), 4096f);
        n += Warm(noteStyle, new[] { Gestures, Unverified, ParcaSecici.Note });
        n += Warm(buttonStyle, new[] { HintButton, ShowButton, NextButton, EndButton, AgainButton });
        Debug.Log($"[Oyun] yazı ısıtma: {n} karakter, {sw.Elapsed.TotalMilliseconds:F0} ms");
    }

    private static int Warm(GUIStyle style, IEnumerable<string> texts)
    {
        var chars = new HashSet<char>(texts.SelectMany(t => t));
        style.CalcHeight(new GUIContent(new string(chars.ToArray())), 4096f);
        return chars.Count;
    }
}
