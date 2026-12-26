# CLAUDE.md — Araç Arıza Asistanı (bitirme projesi)

Bu dosya, projeye yeni bir Claude oturumunda (Claude Code, VS Code veya Android Studio) devam edilirken bağlamı vermek için yazıldı.
Kullanıcıyla **Türkçe ve samimi** konuş.

## Kim, ne, neden
- Öğrenci: Ahmet Karaman (Bitlis Eren Üniversitesi, Bilgisayar Mühendisliği). Danışman: Dr. Öğr. Üyesi Davut ARI.
- Ders: BMU1401 Proje Önerisi (2026–2027 Güz). Bahar döneminde bitirme projesi olarak uygulama geliştirilecek.
- Proje başlığı: **3D/AR Destekli Araç Anatomisi ve Arıza Teşhis Asistanı**.
- Tek cümle: ELM327 Bluetooth adaptörüyle araçtan OBD-II arıza kodlarını okuyan, kodu Türkçe açıklayan ve ilgili parçayı 3D/AR araç modelinde vurgulayan Android uygulaması.
- Ara Rapor 1 ve 2 teslim edildi (bu repoda değil). Raporlardaki kapsam ve kararlar aşağıda, bunlarla çelişme.

## Kapsam (raporlarla aynı)
- **Çekirdek (asgari):** Android uygulaması; klasik Bluetooth (SPP) ELM327 bağlantısı; kayıtlı (mod 03) ve bekleyen (mod 07) kodların okunması; en az 50 yaygın P0 kodu için Türkçe bilgi tabanı (JSON); tek bir temsilî benzinli araç 3D modeli + patlatılmış görünüm; okunan kodun 3D modelde ilgili parçada vurgulanması.
- **Hedeflenen ekler:** kamera ile 10–15 uyarı ışığı tanıma (YOLO, cihaz üstü); ARCore ile AR modu; kural tabanlı uzman sistem (belirtiden olası parça); eğitim modu (söküm-montaj, "arızayı bul"); dizel/elektrikli modeller.
- **Kapsam dışı:** tüm marka/modellerin 3D modelleri; üreticiye özel kodlar (P1xxx); **arıza kodu silme (mod 04)**; ECU'ya yazma/kodlama; kesin teşhis; iOS; BLE/Wi-Fi adaptör; araç sürülürken kullanım.
- 3D model tek bir aracı birebir değil, benzinli motorların ortak yapısını temsil eder. Parçanın tam konumu araca göre değişebilir; uygulama bunu kullanıcıya söyler.

## Değişmez kurallar
- Uygulama **sadece okur**. Mod 04 (kod silme) ve ECU'ya yazan hiçbir komut eklenmez.
- `dtc_tr.json` içindeki açıklamalar SAE J2012 genel tanımlarına dayanır; `dogrulandi: false` olanlar bir oto ustasına doğrulatılacak. Uydurma neden/aciliyet yazma.
- 3D model markasız/jenerik ve lisansı belgelenmiş olmalı (lisanslı kaynak ya da Blender'da sade model).

## Repo yapısı
Eksiksiz Android Studio projesi: Gradle 9.3.1, AGP 9.1.1 (yerleşik Kotlin), Kotlin Compose eklentisi 2.2.10, Compose BOM 2026.02.01, compileSdk 36.1, minSdk 25 (Unity 6.3 nedeniyle; önce 24), Java 11. Sürümler kullanıcının çalışan MedMinder projesiyle aynı tutuldu; değiştirirken buna dikkat et.
```
app/src/main/java/com/karaman/arizaasistani/
  MainActivity.kt          ekran geçişi (bağlantı → kod listesi → ayrıntı; kütüphanesiz, BackHandler); Unity'yi açar: Intent
                           "parcaId" (3D modelde göster) ya da "mod"="arizayi_bul" (oyun); debug test kapısı. İlk ekran çizilince
                           ModelService'e bağlanıp Unity'yi arka planda hazırlatır (Android 10+ ve ≥ 4 GB bellek).
                           enableEdgeToEdge: durum çubuğu saydam, simgeleri temaya göre koyu / açık
  ObdSession.kt            bağlantı durumu, okuma, log, isError, lastReadAt (Dispatchers.IO)
  ui/ConnectionScreen.kt   bağlantı türü, IP/port (USB 127.0.0.1 / sanal telefon 10.0.2.2), BT cihaz listesi, günlük;
                           "Arızayı bul (eğitim modu)" düğmesi (yalnızca unityLibrary varsa)
  ui/CodesScreen.kt        özet, kayıtlı/bekleyen bölümleri, aciliyete göre sıralı satırlar
  ui/DetailScreen.kt       aciliyet kartı, açıklama, nedenler, 3D parça ve "3D modelde göster" düğmesi (Unity modülü yoksa pasif)
  ui/ConnectionPrefs.kt    son IP/port/mod/BT adresi (SharedPreferences)
  ui/Theme.kt, Components.kt  açık/koyu tema, sabit aciliyet renkleri, ortak bileşenler
  obd/Elm327Client.kt      AT init (ATZ, ATE0, ATL0, ATH0, ATSP0, 0100, ATDPN), mod 03/07, ATRV
  obd/DtcParser.kt         SAE J2012 çözümleme; CAN sayım baytı, çok çerçeveli yanıt, K-Line dolgu, emülatör tuhaflıkları
  obd/transport/           ObdTransport arayüzü, TcpTransport (emülatör), BluetoothTransport (SPP UUID + yansıma yedeği)
  data/DtcRepository.kt    assets/dtc_tr.json okuyucu (org.json)
app/src/main/assets/dtc_tr.json   50 genel P0 kodu, koda göre sıralı, hepsi dogrulandi: false; isteğe bağlı "digerParcalar" (17 kodda):
                                  olasiNedenler'de adı geçen başka parçalar, "Arızayı bul"da hak düşürmez
app/src/test/.../DtcParserTest.kt     14 JUnit testi (ayrıştırıcı)
app/src/test/.../DtcRepositoryTest.kt 6 JUnit testi (dtc_tr.json denetimi; digerParcalar 3d/parcalar.json'da mı; test bağımlılığı org.json)
app/src/main/AndroidManifest.xml  INTERNET; BLUETOOTH/BLUETOOTH_ADMIN (maxSdk 30); BLUETOOTH_CONNECT; dikey ekran
emulator/emulator_baslat.py       ELM327-emulator'ü istenen kodlarla başlatır (pip install ELM327-emulator)
unity/AracModel3D/                Unity 6.3 LTS (6000.3.22f1) projesi, yerleşik render hattı, eski Input Manager
  Assets/Models/arac_modeli.fbx       3d/arac_modeli.fbx'in kopyası (Scale Factor 1, Convert Units açık); 3d/ değişince yeniden kopyala
  Assets/Plugins/Android/com/karaman/arizaasistani/model3d/   ":Unity" sürecinin Java tarafı (dışa aktarmada unityLibrary'ye girer):
                                      ModelHost    tek Unity oynatıcısı, ekrana değil sürece ait: ekran yokken görünmeyen bir yüzeyde
                                                   (ImageReader) hazırlanır, küçük yüzeyde duraklatılıp bekler; ekran kapanınca kapanmaz
                                      ModelActivity  3D ekranı (UnityPlayerActivity'nin yerine); oynatıcıyı ModelHost'tan ödünç alır
                                      ModelService   uygulama açıkken oynatıcıyı hazır tutar (MainActivity bağlanır)
  Assets/Scripts/Istek.cs             ModelHost'a köprü: ekrandaki isteğin numarası (ekran yoksa 0) ve Intent ekstraları, "hazır", ekranı kapat
  Assets/Scripts/AcilisAkisi.cs       açılış akışı: istek yokken sahneyi ve yazıları ısıtıp "hazır" der; istek gelince parçayı vurgular
                                      ("parcaId", isteğe bağlı "gorunum"="patlatilmis") ya da oyunu başlatır ("mod"); ekran kapanınca
                                      sahneyi baştan yükler. Hazırlık yokken önce vurgulu parça çizilir, arayüz 4 kare sonra gelir
  Assets/Scripts/VurguSuresi.cs       vurgulama süresi ölçümü (H3): basış anından ("basma_ms") vurgulu ilk kareye, günlüğe yazar
  Assets/Scripts/PartHighlighter.cs   ad → altındaki TÜM Renderer'lar (grup parçalar); kırmızı yanıp söner (nabız en parlaktan başlar) +
                                      üstten görünen katman (Shaders/VurguUstte, ZTest Always) + ışıma + kamera parçaya geçer
  Assets/Scripts/AltSerit.cs          üstte "Vurgulanan parça" yazısı, altta "Parçaları ayır/topla" ve "Uygulamaya dön" düğmeleri
  Assets/Scripts/ParcaSecici.cs       "parçaya dokun, adını gör": kısa dokunuş (≤ 0,35 s, ≤ 12 dp kayma; sürükleme, kıstırma, uzun basma
                                      seçmez; ilk değilen nokta kullanılır) → raycast → çarpılan alt ağdan yukarı, parcalar.json'daki ilk üst
                                      nesne (katalizor_govde → katalizor); sağ üstte kart (Türkçe ad, sistem, ilgili kodlar, konum notu); boş
                                      yere / teker, koltuk gibi listede olmayana dokunmak seçimi kaldırır; arıza vurgulu parça önceliklidir
                                      (üstten çizildiği için); seçimde kamera oynamaz. Oyunda (StartGame) kart çizilmez, dokunulan parça
                                      ArizayiBul.OnPartTapped'e gider; küçük parçanın çizilen yüzeyi komşunun büyütülmüş kutusundan önce gelir
  Assets/Scripts/ArizayiBul.cs        "Arızayı bul" oyunu (kapalı bekler, isteğe göre AcilisAkisi başlatır): soru, hak, puan, ipucu, cevap,
                                      oyun sonu; soru kartı ve düğmeleri (IMGUI), yazı ısıtması; en iyi skor PlayerPrefs "arizayi_bul_en_iyi"
  Assets/Scripts/ArizayiBulTest.cs    oyunun test kapısı (partial): sabit soru sırası, soru sayısı, kendi kendine doğru/yanlış oynama
  Assets/Scripts/ParcaVerisi.cs       Resources/Veri/parcalar.json + dtc_tr.json okuyucu: parcaId → ad, sistem, ilgili kodlar
                                      (başlık, açıklama, dogrulandi)
  Assets/Scripts/EkranDuzeni.cs       ortak ekran yerleşimi (alt düğme şeridi, kartın üst kenarı, oyunun soru kartı ve düğme şeridi)
  Assets/Scripts/OrbitCamera.cs       hedef çevresinde dönen kamera; tek parmak döndür, iki parmak yakınlaştır; parçaya 0,5 s bekleyip
                                      1,3 s yumuşak geçiş; dokunma bırakılınca 3 s sonra dönüş yavaşça yeniden başlar; ana ışık (önden)
                                      ve mavi kenar ışığı (arkadan) kameraya göre döner. Yalnızca oyunda: iki parmak, parmakların altına
                                      yakınlaşır ve kaydırır (zoomToFingers); her soruda açılış görünümüne dönüş (FlyHome)
  Assets/Scripts/VurguIsimasi.cs      seçici bloom (CommandBuffer): yalnızca arıza vurgulu parça (R kanalı, kırmızı nabız) ve dokunarak
                                      seçilen parça (G kanalı, camgöbeği, maske ekranda 5 px genişler) 1/4 çözünürlükte çizilip
                                      bulanıklaştırılır, ikisi aynı anda çalışır; seçilen parçanın görünen yüzeyine ayrıca hafif ton
                                      (AfterForwardAlpha, derinlik testli; küçük parçalarda ışıma tek başına zor görülüyor)
  Assets/Scripts/PatlatilmisGorunum.cs  FBX "patlatma" × 1,35 (radyatör/fan × 1,25), araç 0,42 m yükselir (Blender önizlemesiyle aynı);
                                      gövde röntgen hayalete döner; Blender ekseni tekerlerden ölçülür
  Assets/Scripts/Patlatma.cs          parçanın patlatma vektörü (Blender ekseni); Editor/ParcaOzellikleri.cs FBX'ten okuyup ekler
  Assets/Shaders/                     Rontgen (kaporta/cam: Fresnel mavi kenar), GradyanArkaPlan (gökyüzü), Zemin (ızgara + ışık havuzu),
                                      SahteGolge, Isima, VurguUstte
  Assets/Materials/                   kaporta_saydam / cam_saydam (Rontgen) FBX malzemelerine remap; diğerleri sahne kurulurken koddan
  Assets/Editor/AndroidLibraryExport.cs  Model sahnesini koddan kurar (elle düzenleme yok; malzeme değerleri de burada), dtc_tr.json
                                      parcaId'lerini modelde denetler, IL2CPP ARM64+x86_64, minSdk 25, Activity girişi, Unity açılış
                                      ekranı ve ses sistemi kapalı; dışa aktarır ve gömme yamaları yapar (manifest: ModelActivity ve
                                      ModelService, ikisi de ":Unity" sürecinde). Parça verisini (3d/parcalar.json, app/src/main/assets/dtc_tr.json) her
                                      kurulumda Assets/Uretilen/Resources/Veri'ye kopyalar (gitignore; elle kopya tutulmaz). Dokunarak seçim
                                      için katmanlar: 8 Rontgen (kaporta, cam, torpido; çarpıştırıcısız, ışın içinden geçer), 9 Govde (opak
                                      gövde; MeshCollider, öndeyse seçimi engeller); parçalar katman 0, MeshCollider; ≤ 15 cm parçalarda
                                      her kenarı en az 3,5 cm (ve ağın 1,2 katı) BoxCollider (buji, sensör parmakla kolay seçilsin);
                                      bu küçüklerin kendi ağı da kapalı MeshCollider olarak durur, yalnızca oyun açar
  Assets/Editor/Onizleme.cs           telefona derlemeden sahne görüntüsü: -executeMethod Onizleme.Render -onizleme <klasör>
                                      (genel, katalizor, buji_1, patlatilmis .png; PartHighlighter çalışmadığı için vurgu/ışıma görünmez)
  Assets/Scenes/Model.unity           üretilen sahne: AracModeli (FBX + PartHighlighter + PatlatilmisGorunum + AltSerit + ParcaSecici + ArizayiBul +
                                      AcilisAkisi), OrbitCamera (+ VurguIsimasi), iki yönlü ışık, Sahne (zemin + sahte gölgeler)
unity/export/                     dışa aktarılan Gradle projesi (gitignore; ~230 MB). settings.gradle.kts varsa :unityLibrary'yi ekler
test_kaydi.csv                    test kayıtları
docs/ekran/                       raporda kullanılacak ekran görüntüleri (arizayi_bul_soru, arizayi_bul_dogru_cevap, arizayi_bul_oyun_sonu)
3d/                               temsilî benzinli araç modeli (.blend, .glb, .fbx), parcalar.json, üretici betik, önizlemeler
```
3D model `3d/arac_modeli_olustur.py` ile bpy (Blender 5.x) kullanılarak kodla üretilir. Bilgi tabanındaki 50 kodun bütün `parcaId`'leri modelde var (36 farklı parça; modelde toplam 53 adlandırılmış parça); yeni kod eklenince parçası modelde yoksa betiğe eklenmeli. **Unity notu:** modeldeki parçaların çoğu birden fazla alt ağdan oluşan grup; `PartHighlighter.cs` ad → tek Renderer yerine ad → altındaki tüm Renderer'lar eşlemesi kurmalı (örnek kod `3d/README.md` "Unity'ye alma" bölümünde). Elle düzenleme yerine betiği değiştirip yeniden üret. Her `parcaId` modelde bir nesnenin adıdır; parçalarda `ad_tr`, `sistem`, `yakit`, `patlatma` ek bilgileri vardır (ayrıntı: `3d/README.md`).
Proje kullanıcının bilgisayarında `C:\Users\acer\AndroidStudioProjects\arac-ariza-asistani` konumunda açılır.

## Sıradaki iş
Tamamlananlar (2026-12-16): git origin/main'e bağlandı; `gradlew test` geçiyor; emülatörle uçtan uca test hem Android Studio sanal telefonunda hem Redmi Note 10S'te geçti (`test_kaydi.csv`); bilgi tabanı 30 koda çıktı; arayüz üç ekrana (bağlantı, kod listesi, kod ayrıntısı) ayrıldı; Unity as a Library bağlantı testi geçti (ayrıntı → "3D modelde göster" → Unity ayrı süreçte açılır, parça vurgulanır, geri dönünce OBD bağlantısı korunur).
3D model Unity'de (2026-12-17): katalizor ve buji_1 vurgusu sanal telefonda ve Redmi'de (2026-12-19) çalışıyor. Redmi FPS ölçümü (SurfaceFlinger, `adb shell dumpsys SurfaceFlinger --latency`): Unity Android'de varsayılan 30'a kilitlediği için `PartHighlighter.Awake`'te `Application.targetFrameRate = 60`; ortalama 58,9 / 58,4 FPS (ilk 3 s hariç), en düşük 1 sn 43 FPS. İlk 2 s Unity açılış ekranı (30 FPS); ardından sahnenin ilk karesi Redmi'de ~0,7–0,8 s sürüyor (2026-12-22 ölçümü, ısıtma dahil; 2026-12-19'da ~0,5 s idi). 3D ekranı güzelleştirildi (2026-12-21): röntgen gövde, gradyan arka plan + ızgaralı zemin + sahte gölge, ana + mavi kenar ışığı, parçaya yumuşak kamera geçişi + dokunulmayınca dönüş, vurgu ışıması, patlatılmış görünüm. Her adımdan sonra Redmi'de ölçüldü; son hâl normal 59,8 / 59,6 / 60,0, patlatılmış 60,1 / 59,9 / 60,2 FPS (katalizor / buji_1 / genel), en düşük 1 sn 49. Parçaları ayır/topla düğmesi ve dokunma sonrası dönüş Redmi'de elle denendi, çalışıyor. "Parçaya dokun, adını gör" eklendi (2026-12-22): kısa dokunuşla seçilen parçanın Türkçe adı, sistemi ve ilgili kodları sağ üstte kartta; parça camgöbeği ışır (arıza kırmızısıyla aynı anda çalışır); boş yere dokunmak seçimi kaldırır. Sanal telefonda gerçek dokunuşla (`input tap`), Redmi'de sentetik dokunuşla buji_1, maf_sensoru, katalizor, aku, enjektor_1 doğru; sürükleme, uzun basma ve hızlı kayma seçim yapmıyor. Redmi FPS seçim açıkken 59,7 / 60,1 / 60,0 (genel / katalizor / buji_1), patlatılmış 60,1, en düşük 1 sn 56. İlk seçimdeki 0,1–0,18 s takılma (GPU programlarının ve TextCore harf dokusunun ilk hazırlanması) açılışta görünmeden ısıtılarak giderildi. Model içe aktarmada Read/Write kapalı (açıkken açılış karesi ~0,73 s'den ~1,03 s'ye çıkıyordu). Normal görünümde katalizör tabanın altında kaldığı için dokunulamaz; arıza vurgusu varken ya da patlatılmış görünümde seçilir.
Bilgi tabanı 50 koda çıktı (2026-12-22): 20 yeni kod (P0010, P0011, P0016, P0100, P0107, P0112, P0117, P0125, P0131, P0136, P0202–P0204, P0217, P0230, P0351, P0480, P0520, P0606, P0620), hepsi `dogrulandi: false`. Modele 6 parça eklendi: `eksantrik_ayar_valfi`, `triger_kayisi`, `yag_basinc_sensoru`, `alternator`, `motor_kontrol_unitesi`, `yakit_pompasi`; `egr_borusu.001` adı `egr_borusu` oldu. `unity/AracModel3D/Assets/Models/arac_modeli.fbx` güncellendi. Testler (19) geçiyor.
Unity sahnesi yeni modelle yeniden kuruldu (2026-12-24): dokunarak seçim 53/53 parça, bilgi tabanındaki 36 parcaId'nin hepsi modelde. Redmi'de alternator, motor_kontrol_unitesi, eksantrik_ayar_valfi, yag_basinc_sensoru (normal görünüm) ve yakit_pompasi, triger_kayisi (patlatılmış görünüm) vurgulanıyor ve dokunarak doğru ad, sistem ve kodla seçiliyor. Bir parça vurgulanınca kamera ona yaklaştığı için diğer yeni parçaların çoğu ekrana girmiyor (beklenen). FPS (vurgu + seçim açık, 20 s) 59,7–60,1, en düşük 1 sn 56–59.
"Arızayı bul" eğitim modu eklendi (2026-12-24): bağlantı ekranındaki düğmeyle açılır, araç ve adaptör gerekmez. 10 rastgele kod (kod ve parça tekrar etmez), soru başına 3 hak, puan 10 / 5 / 2, ipucu −2; hedefi içeren üst gruba dokunmak hak düşürmez. Kabul testi (50 kodun hepsi, Redmi, sentetik dokunuş): `test_oyun dogru` 50/50 ve 500/500 puan, `test_oyun yanlis` 50/50 cevap doğru parçada gösterildi. Sanal telefonda gerçek dokunuşla 44 kural adımı ve tam oyunlar oynandı. Redmi FPS (20 s) soru ekranında 59,5, oynanırken 59,6, en düşük 1 sn 56. Açılış görünümünde 16 kodun parçası görünmüyor: 4'ü yalnızca parçalar ayrılınca bulunuyor (P0016 `triger_kayisi`, P0136 ve P0141 `oksijen_sensoru_arka`, P0230 `yakit_pompasi`), 12'si modeli döndürünce de görünüyor (P0010, P0011, P0117, P0118, P0125, P0128, P0325, P0420, P0442, P0455, P0480, P0620). "3D modelde göster" akışı değişmedi (seçim günlüğü ve görüntü önceki sürümle aynı). Açılış karesi bu ölçümde ~1,06 s; değişiklikten önceki sürüm de aynı gün aynı çıktı (2026-12-22'de 0,73–0,83 s idi, farkın nedeni belli değil). Oyunda ~1,3 s (daha çok harf ısıtılıyor).
Oyunda olası diğer parçalar (2026-12-26): kodun `digerParcalar` listesindeki parçaya (ya da altındakine) dokununca hak ve puan düşmüyor, "Bu da olası bir neden: <ad>. Bu soruda aranan başka bir parça, aramaya devam et." yazıyor. Alan 17 kodda var (P0011, P0016, P0101, P0125, P0128, P0171, P0172, P0217, P0300–P0304, P0420, P0562, P0606, P0620) ve yalnızca mevcut `olasiNedenler` metninde adı geçen parçaları içerir. Bir parçanın üst grubu listede yoksa (P0301'de yakıt rayı) dokunuş yanlış sayılır. Redmi'de 50 soruluk doğru ve yanlış oyun yine hatasız; iki oyunda da 17 kodun 34 olası parçasına dokunuldu, hak ve puan hiç düşmedi. Testler 20.
Vurgulama süresi ölçüldü ve kısaltıldı (2026-12-26; rapor hedefi H3: ≤ 1 s). Ölçülen: "3D modelde göster"e basıldığı andan parçanın kırmızı vurguyla ekrana çizildiği ilk kareye kadar. Redmi, 5 tekrar, ortalama ± standart sapma:
  - Önce: soğuk 4082 ± 36 ms, ikinci açılış 4080 ± 33 ms. Süreç ve motor ~1,1 s, Unity açılış ekranı ~2,15 s, ilk kare ~0,8 s.
  - Sonra: soğuk (uygulama açıldıktan 6 s sonra basınca) 301 ± 55 ms, ikinci açılış 224 ± 27 ms. **Hedef tutuyor.** Uygulama ekranı gelir gelmez (~0,2 s sonra) basılırsa 927 ± 40 ms.
  - Hazırlıksız açılış (4 GB'tan az bellekli ya da Android 9 ve öncesi telefonların yolu; Redmi'de `test_hazirlik 0` ile ölçüldü, o telefonlar daha yavaş olabilir): adb ile kurulan debug APK'sında 1144 ± 27 ms, yani **hedefi aşıyor**; telefonun normal kurulumdaki gibi önceden işlediği uygulamada 830 ± 35 ms (bkz. Bilinen notlar).
  - İlk karenin uzun sürmesinin nedeni çizim değil yazıydı: 809 ms'nin 727'si Unity'nin yazı sisteminin ilk hazırlığı (Android yazı tiplerinin taranması 371 ms, 137 yedek yazı tipi dosyasıyla harflerin hazırlanması 335 ms), kameranın çizimi 33 ms.
  - Yapılanlar: Unity açılış ekranı kapatıldı (Unity 6'da Personal lisansta da isteğe bağlı: https://unity.com/blog/unity-is-canceling-the-runtime-fee); kullanılmayan ses sistemi kapatıldı (~0,15 s); Unity, uygulama açılınca arka planda görünmeden hazırlanıp duraklatılıyor ve 3D ekranı kapanınca kapanmıyor; hazırlık yoksa vurgulu kare arayüzden önce çiziliyor.
  - Bedeli bellek (PSS, uygulama + ":Unity"): 3D hiç açılmadan 106 → 324 MB, 3D açıkken 354 → 376 MB, uygulamaya dönünce 118 → 342 MB. Beklerken işlemci kullanımı 0; uygulamanın kendi açılış süresi değişmedi (~1,32 s); 20 aç-kapada bellek sürekli büyümedi.
  - FPS, T5 yöntemiyle (60 s, 5 tekrar, katalizör vurgulu, kamera dönerken): 60,1 ± 0,1; en düşük 1 sn 57; 50 ms'yi aşan kare yok.
  - Sanal telefonda gerçek dokunuşla: OBD bağlantısı 3D'den ve oyundan dönünce duruyor; geri tuşu, ana ekrana çıkıp dönme, ekranı kapatıp açma, hızlı aç-kapa, Unity sürecinin ölmesi, tema değişimi, son uygulamalardan atma ve hazırlık bitmeden basma denendi, sorun çıkmadı. Oyunun 50 soruluk doğru ve yanlış testi Redmi'de yine hatasız.
Durum çubuğu simgeleri temaya uyuyor (2026-12-26): simge rengi ayarlanmadığı için hep beyazdı; Android 15'ten beri çubuk saydam olduğundan açık temada beyaz zeminde kayboluyordu. `MainActivity`'de `enableEdgeToEdge()` ile düzeldi, ekran düzeni değişmedi. Simge / zemin kontrastı: sanal telefon (Android 17) açık temada 1,1 → 20,0, koyu temada 18,6 (aynı); Redmi (Android 12, eskiden iki temada da gri şerit) 4,1 → açık temada 10,1, koyu temada 15,2. Uygulama açıkken tema değişince ve 3D'den ya da oyundan dönünce de doğru. Koyu temada sanal telefonun açılış ekranı beyaz (`themes.xml` yalnızca açık tema); ondan uygulamaya geçerken simgeler ~0,4 s koyu kalıyor, önceki sürümde de aynıydı. Redmi'de yok (MIUI açılış ekranını koyu çiziyor).
1. Adaptör (Vgate iCar Pro V2.1, BT 3.0, eşleşme adı V-LINK, PIN 1234) gelince ödünç bir araçta ilk gerçek test yapılır ve `test_kaydi.csv`'ye işlenir. Mümkünse aynı gün bir oto ustasına açıklamalar doğrulatılır, onaylananlar `dogrulandi: true` yapılır.

## Sonraki aşamalar (raporlardaki plan)
- Bilgi tabanı 50 kod (tamam); bir oto ustasına doğrulatıp doğrulananları işaretlemek.
- 3D model hazır (3d/, kendi üretimimiz, lisans sorunu yok) ve Unity as a Library ile uygulamaya gömülü. Sırada: AR Foundation (ek hedef). Dikkat: `ModelHost` oynatıcıyı Activity ile değil uygulama Context'iyle kuruyor ve ekran yokken de çalıştırıyor; ARCore oturumu eklenince bu düzen yeniden denenmeli.
- Ölçülecek hedefler: kod okuma doğruluğu, kod-parça eşleştirme, 3D/AR performansı (≥ 30 FPS, vurgulama ≤ 1 s; 3D tarafı ölçüldü, ikisi de tutuyor), uyarı ışığı tanıma (makro F1 ≥ 0,85, ek hedef), SUS ≥ 70.

## Bilinen notlar
- ELM327-emulator gerçek CAN araçlarından farklı yanıt verir (CAN sayım baytı yok, çok çerçeveli yanıtta `n:` öneki yok). `DtcParser` ikisini de destekliyor; bu davranışı bozma, testler bunu kapsıyor.
- Araçsız test (emülatör): Windows'ta `python` yerine `py` çalışır. Bilgisayar okul ağında kabloyla, telefon Wi-Fi'da; okul ağı cihazları ayırdığı için Wi-Fi ile bağlanılamaz. Yöntemler:
  - Android Studio sanal telefonu: IP `10.0.2.2`, port 35000.
  - Gerçek telefon USB ile: `adb reverse tcp:35000 tcp:35000`, uygulamada IP `127.0.0.1` (kablo çıkınca köprü yeniden kurulur). Emülatör `--arayuz 127.0.0.1` ile başlatılabilir.
  - `--bluetooth` seçeneği bilgisayarda SPP sunucusu açar (Windows'ta çalıştığı görüldü, telefonla henüz denenmedi; emülatör kanal 4 seçti, uygulamanın yedek yolu kanal 1'i dener).
- ELM327-emulator aynı anda tek TCP istemcisine hizmet verir (ikinci istemci "5000 ms içinde cevap vermedi" alır). İstemci aniden koparsa Windows WinError 10053 (ConnectionAbortedError) verir; emülatör yalnızca ConnectionResetError'u tanıdığı için sonsuz döngüye giriyordu. `emulator_baslat.py` bunu `elm_core.ConnectionResetError = ConnectionError` ile düzeltiyor; emülatörü hep bu betikle başlat.
- Xiaomi'de `adb shell input tap` ek güvenlik ayarı olmadan reddedilir; arayüzü otomatik dolaşmak için Android Studio sanal telefonu kullanılır (ona da `adb reverse` yapılınca IP 127.0.0.1 çalışır).
- Unity derleme sırası: (1) `"C:/Program Files/Unity/Hub/Editor/6000.3.22f1/Editor/Unity.exe" -batchmode -quit -projectPath unity/AracModel3D -buildTarget Android -executeMethod AndroidLibraryExport.Export -logFile <log>` (lisans Hub üzerinden çalışıyor; birkaç dakika) (2) `gradlew assembleDebug` (unityLibrary'nin C++'ı ilk seferde ~3,5 dk). Dışa aktarılan projeye elle dokunma; gerekli değişiklikleri `AndroidLibraryExport.PatchForEmbedding`'e ekle (yalnızca yama için `-executeMethod AndroidLibraryExport.PatchOnly`). Dışa aktarma `Assets/Scenes/Model.unity`'yi her seferinde yeniden yazar; sahne kodu değişmediyse fark yalnızca rastgele kimliklerdir (fileID), commit'e almadan `git checkout` ile geri alınır.
- Unity 6.3 dışa aktarması AGP 9.0.0 kullanıyor; bizim AGP 9.1.1 ile sorunsuz. Unity en az API 25 istediği için uygulamanın minSdk'sı 24'ten 25'e çıktı.
- 3D ekranı (`ModelActivity`) ve `ModelService` `android:process=":Unity"` ile ayrı süreçte: Unity kapanırken kendi sürecini öldürür; aynı süreçte olsa ana uygulama ve OBD bağlantısı da kapanırdı. `MainActivity` yok edilince (tema değişimi, son uygulamalardan atma) servis bağı kopar, Unity süreci kapanır; ekran yeniden kurulursa yeniden hazırlanır. Sistem bellek için Unity sürecini kapatırsa 3D ekranı hazırlıksız yoldan açılır, uygulamaya dönülünce yeniden hazırlanır.
- Unity bir yüzeyin tamponlarını yenisi gelene kadar bırakmıyor; bu yüzden `ModelHost` beklerken ekranın 1/20'si boyutunda bir yüzeye geçiriyor (bekleyen süreçte 55-70 MB kazandırdı).
- Vurgulama süresi ölçümü: uygulamayı aç, birkaç saniye bekle, `adb shell am start --activity-single-top -n com.karaman.arizaasistani/.MainActivity --es test3d katalizor --es test_don 2` (düğmeyle aynı `start3D` yolu; 2 s sonra kendiliğinden döner, ikinci açılış için tekrarla). Günlük: `adb logcat -s Unity | grep Vurgu` (`[Vurgu] katalizor sure=... ms | basıştan sonra: süreç, motor, hazır, vurgu, çizim komutları, ekranda`; basıştan önce olanlar eksi). Raporlanan süre, aynı karenin SurfaceFlinger'daki ekrana çıkış zamanıdır (`--latency` ikinci sütunu, CLOCK_MONOTONIC; `saat elapsed=... mono=...` ile çevrilir), uygulama içi süreden 30-70 ms uzun çıkıyor. Hazırlıksız açılış için uygulama `--es test_hazirlik 0` ile açılır.
- adb ile kurulan debug APK'sının dex dosyalarını telefon önceden işlemiyor; her süreç açılışı ~0,4 s uzuyor (uygulamanın kendi açılışı da 1,32 s, işlenmiş hâlde ~0,72 s). `adb shell cmd package compile -m verify -f com.karaman.arizaasistani` normal kurulumdaki hâli verir; yeniden kurunca sıfırlanır.
- Redmi'de 3D ölçümü elle gezinmeden: `MainActivity` yalnızca debug derlemede `adb shell am start -n com.karaman.arizaasistani/.MainActivity --es test3d buji_1 [--es gorunum patlatilmis]` ile 3D ekranını doğrudan açar (Xiaomi `input tap`'e ve `run-as ... am start`'a izin vermiyor). Uygulama açıkken aynı komut `--activity-single-top` ile verilir. Diğer ekstralar Unity'ye aynen geçer: `--es test_dokun buji_1,aku` (sentetik dokunuş, 3 s arayla; gerçek dokunuşla aynı `Tap` yolu), `--es test_konum buji_1` (dokunulacak ekran noktasını yazar; sanal telefonda `adb shell input tap X Y` ile gerçek dokunuş), `--es test_donme 0` (kamera kendiliğinden dönmez), `--es test_don 2` (2 s sonra "Uygulamaya dön"; tam sayı). Seçim günlüğü: `adb logcat -s Unity | grep Secim` (`[Secim] <parcaId> | ad | sistem | kodlar`, `süre`, `ısıtma`). FPS: `adb shell dumpsys SurfaceFlinger --latency 'SurfaceView[com.karaman.arizaasistani/com.karaman.arizaasistani.model3d.ModelActivity](BLAST)#0'`. Ölçüm sırasında telefonun kilidi açık olmalı. Ölçüm sırasında `screencap` alınmamalı: Redmi'de ~1,5 s sürüyor ve o saniyelerde FPS 35–51'e düşüyor (2026-12-24'te görüldü; ekran görüntüsünü ölçümden önce ya da sonra al).
- "Arızayı bul" oyununun test kapısı (yalnızca debug): `adb shell am start -n com.karaman.arizaasistani/.MainActivity --es mod arizayi_bul [--es test_tohum 7] [--es test_soru 50] [--es test_oyun dogru|yanlis] [--es test_hiz 4]`. `test_tohum` soru sırasını sabitler. `dogru` parçayı görünene kadar arar (normal görünüm → parçaları ayır → döndür), `yanlis` ipucunu açıp 3 yanlış parçaya dokunur; ikisi de önce kodun `digerParcalar` parçalarına dokunup hak ve puanın düşmediğini denetler (`[Oyun] test_olasi ... sonuc=dusmedi`). `test_hiz` kamera geçişlerini ve patlatmayı hızlandırır (50 soru Redmi'de ~70 s). adb ile açılan oyunlar en iyi skoru değiştirmez (`MainActivity` "test_kapisi"="1" ekler). Günlük: `adb logcat -s Unity | grep Oyun` (`[Oyun] soru 3/10 P0420 hedef=katalizor dokunulan=egzoz_manifoldu sonuc=yanlis hak=2 puan=25`, `[Oyun] test ...`, `[Oyun] bitti ...`).
- Sanal telefonda iki parmak hareketi `input` ile yapılamıyor (`sendevent` de SELinux'a takılıyor); `adb shell monkey -p com.karaman.arizaasistani -f <betik> 1` betiğindeki `PinchZoom(...)` çalışıyor.
- `emulator_baslat.py` arka planda stdin kapanınca hemen çıkıyor; stdin açık tutulmalı (ör. `sleep 240 | py emulator/emulator_baslat.py --kayitli P0420 --arayuz 127.0.0.1`).
- Unity ve gradle derlemesi sırasında adb sunucusu yeniden başlayıp logcat'i koparabiliyor; günlüğe dayalı testi derleme bittikten sonra çalıştır.
- Unity 6'da IMGUI yazıları TextCore ile çiziliyor: harf ilk kullanıldığında dokuya işleniyor (Redmi'de ilk kart ~80 ms); süreçteki ilk yazıda ayrıca telefonun bütün yazı tipleri taranıyor (~0,7 s, hazırlıkta yapılır). `Font.RequestCharactersInTexture` bunu ısıtmaz; `ParcaSecici.WarmFont` kartın stilleriyle `CalcHeight` çağırıyor.
- Redmi'nin USB bağlantısı oynayınca MIUI USB ayarları ekranını (`Settings$UsbDetailsActivity`) öne açıyor ve Unity duraklıyor. FPS ölçümünde 0 FPS'li saniyeler görülürse `adb logcat -b events | grep UsbDetailsActivity` ile bak, ölçümü tekrarla.
- Sanal telefonda yer az: debug APK ~120 MB (artımlı paketleme dosyada boşluk bırakıyor, içerik ~83 MB); `INSTALL_FAILED_INSUFFICIENT_STORAGE` olursa önce `adb -s emulator-5554 uninstall com.karaman.arizaasistani`. Saatlerce açık kalınca bellek dolup çok yavaşlıyor; `adb reboot` düzeltiyor.
- Commit mesajları Türkçe yazılıyor.
