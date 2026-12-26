using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// "Arızayı bul" oyununun test kapısı. MainActivity yalnızca debug derlemede, adb ile açılan oyuna "test_kapisi" = "1"
/// koyar ve ekstraları Unity'ye aynen geçirir; bu oyunlar en iyi skoru değiştirmez. Ekstralar:
///   test_tohum 7               sabit soru sırası
///   test_soru 50               soru sayısı (50: bilgi tabanının tamamı)
///   test_oyun dogru            her soruda doğru parçaya dokunur; görünmüyorsa parçaları ayırır, yine görünmüyorsa döndürür
///   test_oyun yanlis           her soruda ipucuna bakar, üç yanlış parçaya dokunur, cevabın gösterilmesini denetler
///                              (ikisi de önce kodun olası diğer parçalarına dokunur: hak ve puan değişmemeli)
///   test_hiz 4                 kamera geçişleri ve patlatma bu kadar hızlı oynar (50 soruluk test ~1 dakika sürsün)
/// Sentetik dokunuşlar gerçek dokunuşla aynı yoldan (ParcaSecici.Tap) geçer.
/// </summary>
public partial class ArizayiBul
{
    private bool testGame;
    private int? testSeed;
    private int questionCount = QuestionsPerGame;
    private string autoPlay;

    private void ReadTestExtras()
    {
        testGame = PartHighlighter.ReadIntentExtra("test_kapisi") == "1";
        if (!testGame) return;
        if (int.TryParse(PartHighlighter.ReadIntentExtra("test_tohum"), out int seed)) testSeed = seed;
        if (int.TryParse(PartHighlighter.ReadIntentExtra("test_soru"), out int count) && count > 0) questionCount = count;
        autoPlay = PartHighlighter.ReadIntentExtra("test_oyun");
        if (float.TryParse(PartHighlighter.ReadIntentExtra("test_hiz"), NumberStyles.Float, CultureInfo.InvariantCulture, out float speed))
            Time.timeScale = Mathf.Clamp(speed, 1f, 10f);
    }

    private void StartTest()
    {
        if (autoPlay == "dogru" || autoPlay == "yanlis") StartCoroutine(AutoPlay(autoPlay == "dogru"));
    }

    private IEnumerator AutoPlay(bool correct)
    {
        while (!SplashScreen.isFinished) yield return null;
        yield return new WaitForSecondsRealtime(1f); // açılış karesi ve ısıtma bitsin
        var random = new System.Random(testSeed ?? 0);
        while (state != State.Finished)
        {
            yield return Settled();
            string target = Current.parcaId, report;
            if (!correct)
            {
                UseHint();
                yield return Frames("ipucu");
            }
            yield return TapOtherCauses();
            if (correct)
            {
                string view = "normal";
                bool found = IsVisible(target, out var point);
                if (!found)
                {
                    // Rapor için: parçaları ayırmadan, yalnızca modeli döndürerek de görülebiliyor mu?
                    bool byRotating = RotateUntilVisible(target, out _, keep: false);
                    explode.Toggle(null);
                    yield return Settled();
                    view = "patlatildi";
                    found = IsVisible(target, out point);
                    if (!found)
                    {
                        view += "+donduruldu";
                        found = RotateUntilVisible(target, out point, keep: true);
                    }
                    view += " donunce_gorunur=" + (byRotating ? "evet" : "hayir");
                }
                int before = score;
                if (found)
                {
                    yield return null; // arama süresi dokunuş karesine karışmasın
                    picker.Tap(point);
                    yield return Frames("dogru_dokunus");
                }
                report = $"gorunum={view} sonuc={(found && state == State.Answered && score == before + 10 ? "dogru" : "KALDI")}";
            }
            else
            {
                foreach (var id in WrongParts(target, random))
                {
                    if (state != State.Asking) break;
                    if (!picker.TryFindTapPoint(id, out var point)) continue;
                    yield return null;
                    picker.Tap(point);
                    yield return Frames("yanlis_dokunus");
                }
                yield return Settled();
                bool shown = state == State.Answered && highlighter.CurrentPartId == target;
                bool onScreen = picker.TryFindTapPoint(target, out _, orBelow: true);
                report = $"yanlis={tried.Count} vurgu={highlighter.CurrentPartId} ekranda={(onScreen ? "evet" : "hayir")} " +
                         $"sonuc={(shown && onScreen && tried.Count == MaxLives ? "gosterildi" : "KALDI")}";
            }
            Debug.Log($"[Oyun] test {index + 1}/{questions.Count} {Current.kod} hedef={target} {report}");
            yield return new WaitForSeconds(1f);
            Next();
            yield return Frames(state == State.Finished ? "oyun_sonu" : "yeni_soru");
        }
    }

    /// <summary>
    /// Kodun olası diğer parçalarının ve altlarındakilerin hepsine tek tek dokunur: hak ve puan aynı kalmalı. Görünmeyen
    /// parça için parçaları ayırır, gerekirse döndürür; sonunda sorunun başındaki görünüme döner.
    /// </summary>
    private IEnumerator TapOtherCauses()
    {
        var ids = ParcaVerisi.All.Select(p => p.Id).Where(IsOtherCause).ToList();
        if (ids.Count == 0) yield break;
        int before = score;
        foreach (var id in ids)
        {
            bool found = picker.TryFindTapPoint(id, out var point, visible: true);
            if (!found && !explode.Exploded)
            {
                explode.Toggle(null);
                yield return Settled();
                found = picker.TryFindTapPoint(id, out point, visible: true);
            }
            if (!found) found = RotateUntilVisible(id, out point, keep: true, orBelow: false);
            if (found)
            {
                yield return null;
                picker.Tap(point);
                yield return null;
            }
            bool kept = found && picker.SelectedId == id && state == State.Asking && lives == MaxLives && score == before
                        && tried.Count == 0;
            Debug.Log($"[Oyun] test_olasi {Current.kod} hedef={Current.parcaId} dokunulan={id} hak={lives} puan={score} " +
                      $"sonuc={(kept ? "dusmedi" : found ? "KALDI" : "KALDI(gorunmuyor)")}");
        }
        ResetView();
        yield return Settled();
    }

    /// <summary>Kamera geçişi ve patlatma bitene kadar bekler.</summary>
    private IEnumerator Settled()
    {
        yield return null;
        while (orbitCamera.Flying || explode.Moving) yield return null;
        yield return null;
    }

    /// <summary>Olaydan sonraki 4 karenin süresi (takılma var mı?).</summary>
    private static IEnumerator Frames(string what)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 4; i++)
        {
            yield return null;
            sb.Append(i > 0 ? " / " : "").Append(Mathf.RoundToInt(Time.unscaledDeltaTime * 1000f));
        }
        Debug.Log($"[Oyun] kare {what} {sb} ms");
    }

    /// <summary>
    /// Hedefle ilgisi olmayan parçalar (olası diğer parçalar da değil); hedef silindir numaralıysa önce aynı türün başka
    /// silindirleri.
    /// </summary>
    private IEnumerable<string> WrongParts(string target, System.Random random) =>
        ParcaVerisi.All.Select(p => p.Id)
            .Where(id => !highlighter.IsSameOrBelow(id, target) && !highlighter.IsSameOrBelow(target, id) && !IsOtherCause(id))
            .OrderBy(id => Kind(id) != null && Kind(id) == Kind(target) ? 0 : 1).ThenBy(_ => random.Next());

    /// <summary>
    /// Modeli parça görünene kadar döndürür: önce şu anki yükseklikten çepeçevre, sonra öteki yüksekliklerden.
    /// <paramref name="keep"/> değilse ya da parça hiç görünmüyorsa kamera eski açısına döner.
    /// </summary>
    private bool RotateUntilVisible(string id, out Vector2 point, bool keep, bool orBelow = true)
    {
        float yaw = orbitCamera.yaw, pitch = orbitCamera.pitch;
        point = default;
        foreach (float p in new[] { pitch, 4f, 15f, 50f, 70f, 85f })
        {
            for (int i = 0; i < 12; i++)
            {
                Turn(yaw + i * 30f, p);
                if (!picker.TryFindTapPoint(id, out point, orBelow, visible: true)) continue;
                if (!keep) Turn(yaw, pitch);
                return true;
            }
        }
        Turn(yaw, pitch);
        return false;
    }

    private void Turn(float yaw, float pitch)
    {
        orbitCamera.yaw = yaw;
        orbitCamera.pitch = pitch;
        orbitCamera.SnapNow();
    }
}
