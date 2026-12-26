using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 3D ekranının açılış akışı. Unity ekran açılmadan hazırlanır, ekran kapanınca da kapanmaz (Java: ModelHost). Bu
/// bileşen sahneyi isteğe (Istek) göre yönetir:
///  - ekran yokken sahne, çizim ve yazılar görünmeden ısıtılır; bitince Unity duraklatılır (Istek.Hazir);
///  - istek gelince parça vurgulanır ya da oyun başlar; ekranda çizilen ilk karede vurgu vardır;
///  - ekran kapanınca ya da yeni bir istek gelince sahne baştan yüklenir: her açılış aynı temiz sahneden başlar.
/// Hazırlık yokken istek gelirse (uygulama açılır açılmaz basıldı, telefonun belleği az) önce vurgulu parça çizilir,
/// yazılar ve düğmeler birkaç kare sonra gelir.
/// </summary>
[DefaultExecutionOrder(-100)]
public class AcilisAkisi : MonoBehaviour
{
    public PartHighlighter highlighter;
    public ParcaSecici picker;
    public AltSerit bar;
    public ArizayiBul game;
    public PatlatilmisGorunum explode;

    private int applied; // bu sahneye uygulanan istek; 0: istek bekleniyor

    IEnumerator Start()
    {
        Time.timeScale = 1f; // önceki istekten kalmasın (test_hiz)
        highlighter.FrameAll();
        bool waiting = Istek.No == 0;
        if (!waiting) Apply(Istek.No);
        if (!waiting && !game.enabled)
        {
            // Yazı sisteminin ilk hazırlığı uzun: önce vurgulu parça ekrana çıksın (VurguSuresi de bu kareleri ölçer).
            for (int i = 0; i < 4; i++) yield return null;
        }
        bar.enabled = picker.enabled = true;
        yield return picker.Warmup(waiting ? game : null);
        if (waiting && applied == 0)
        {
            VurguSuresi.OnReady();
            Istek.Hazir();
        }
    }

    void Update()
    {
        int request = Istek.No;
        if (request == applied) return;
        if (applied == 0) Apply(request);
        else SceneManager.LoadScene(0);
    }

    private void Apply(int request)
    {
        applied = request;
        if (Istek.Ekstra("mod") == "ar") // ayrı sahne; ekran kapanınca bu sahneye kendisi döner (ArAkisi)
        {
            SceneManager.LoadScene(ArAkisi.SceneIndex);
            return;
        }
        highlighter.FrameAll(); // ısıtma sırasında kendiliğinden dönmüş olabilir
        if (Istek.Ekstra("mod") == "arizayi_bul") game.Begin();
        else
        {
            var part = Istek.Ekstra("parcaId");
            if (!string.IsNullOrEmpty(part))
            {
                highlighter.Highlight(part);
                StartCoroutine(VurguSuresi.Report(part));
            }
            // İsteğe bağlı: doğrudan patlatılmış görünümle aç.
            if (Istek.Ekstra("gorunum") == "patlatilmis") explode.Toggle(highlighter.Current);
        }
        picker.StartCoroutine(picker.RunTests());
    }
}
