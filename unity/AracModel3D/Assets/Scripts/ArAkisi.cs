using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// AR ekranının açılıp kapanması. Bu sahne (Ar.unity) yalnızca "mod"="ar" isteğiyle, 3D ekranı ekrandayken yüklenir
/// (AcilisAkisi); ARCore da ancak burada başlatılır. Ekran kapanınca ya da yeni bir istek gelince AR bütünüyle
/// kapatılıp Model sahnesine dönülür: kamera kapanır, "3D modelde göster" ve oyun eskisi gibi hazır bekler.
/// </summary>
[DefaultExecutionOrder(-100)]
public class ArAkisi : MonoBehaviour
{
    public const int SceneIndex = 1;

    public GameObject session;     // ARSession: açıkken kamera çalışır
    public GameObject origin;      // AR kamerası, yüzey bulma, sabitleme
    public Camera blankCamera;     // AR başlayana kadar (ya da başlayamazsa) boş ekranı çizer

    /// <summary>ARCore bu telefonda başlatılamadı.</summary>
    public bool Failed { get; private set; }

    private int applied; // bu sahneyi açan istek
    private bool running;

    IEnumerator Start()
    {
        applied = Istek.No;
        yield return null; // ARCore'un yüklenmesi uzun sürer; önce boş ekran çizilsin
        if (Istek.No != applied) yield break; // Update kapatır
        if (!ArOturumu.Baslat())
        {
            Failed = true;
            yield break;
        }
        running = true;
        origin.SetActive(true);
        session.SetActive(true);
        blankCamera.enabled = false;
        if (float.TryParse(Istek.Ekstra("test_don"), NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds))
        {
            yield return new WaitForSecondsRealtime(seconds);
            Istek.Kapat();
        }
    }

    void Update()
    {
        if (Istek.No != applied) Leave();
    }

    /// <summary>
    /// Ekran kapanırken Unity önce duraklatılır, sonra görünmeyen yüzeyde sürdürülür (Java: ModelHost.detach).
    /// Sürdürülünce ARSession kamerayı kendiliğinden yeniden açardı; bu yüzden her duraklamada kapatılır ve yalnızca
    /// aynı istek hâlâ ekrandaysa (ana ekrana çıkıp dönüldüyse) açılır.
    /// </summary>
    void OnApplicationPause(bool paused)
    {
        if (!running) return;
        if (paused) session.SetActive(false);
        else if (Istek.No == applied) session.SetActive(true);
        else Leave();
    }

    private void Leave()
    {
        enabled = running = false;
        session.SetActive(false);
        origin.SetActive(false);
        ArOturumu.Kapat();
        SceneManager.LoadScene(0);
    }
}
