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
  MainActivity.kt          ekran geçişi (bağlantı → kod listesi → ayrıntı; kütüphanesiz, BackHandler)
  ObdSession.kt            bağlantı durumu, okuma, log, isError, lastReadAt (Dispatchers.IO)
  ui/ConnectionScreen.kt   bağlantı türü, IP/port (USB 127.0.0.1 / sanal telefon 10.0.2.2), BT cihaz listesi, günlük
  ui/CodesScreen.kt        özet, kayıtlı/bekleyen bölümleri, aciliyete göre sıralı satırlar
  ui/DetailScreen.kt       aciliyet kartı, açıklama, nedenler, 3D parça (düğme pasif: "yakında")
  ui/ConnectionPrefs.kt    son IP/port/mod/BT adresi (SharedPreferences)
  ui/Theme.kt, Components.kt  açık/koyu tema, sabit aciliyet renkleri, ortak bileşenler
  obd/Elm327Client.kt      AT init (ATZ, ATE0, ATL0, ATH0, ATSP0, 0100, ATDPN), mod 03/07, ATRV
  obd/DtcParser.kt         SAE J2012 çözümleme; CAN sayım baytı, çok çerçeveli yanıt, K-Line dolgu, emülatör tuhaflıkları
  obd/transport/           ObdTransport arayüzü, TcpTransport (emülatör), BluetoothTransport (SPP UUID + yansıma yedeği)
  data/DtcRepository.kt    assets/dtc_tr.json okuyucu (org.json)
app/src/main/assets/dtc_tr.json   30 genel P0 kodu, koda göre sıralı, hepsi dogrulandi: false
app/src/test/.../DtcParserTest.kt     14 JUnit testi (ayrıştırıcı)
app/src/test/.../DtcRepositoryTest.kt 5 JUnit testi (dtc_tr.json denetimi; test bağımlılığı org.json)
app/src/main/AndroidManifest.xml  INTERNET; BLUETOOTH/BLUETOOTH_ADMIN (maxSdk 30); BLUETOOTH_CONNECT; dikey ekran
emulator/emulator_baslat.py       ELM327-emulator'ü istenen kodlarla başlatır (pip install ELM327-emulator)
unity/AracModel3D/                Unity 6.3 LTS (6000.3.22f1) projesi, yerleşik render hattı, eski Input Manager
  Assets/Models/arac_modeli.fbx       3d/arac_modeli.fbx'in kopyası (Scale Factor 1, Convert Units açık); 3d/ değişince yeniden kopyala
  Assets/Scripts/PartHighlighter.cs   Intent "parcaId" → ad → altındaki TÜM Renderer'lar (grup parçalar); kırmızı yanıp söner +
                                      üstten görünen katman (Shaders/VurguUstte, ZTest Always) + ışıma + kamera parçaya geçer;
                                      "Parçaları ayır/topla" ve "Uygulamaya dön" düğmeleri; Intent "gorunum"="patlatilmis" → patlatılmış açılır
  Assets/Scripts/OrbitCamera.cs       hedef çevresinde dönen kamera; tek parmak döndür, iki parmak yakınlaştır; parçaya 0,5 s bekleyip
                                      1,3 s yumuşak geçiş; dokunma bırakılınca 3 s sonra dönüş yavaşça yeniden başlar; ana ışık (önden)
                                      ve mavi kenar ışığı (arkadan) kameraya göre döner
  Assets/Scripts/VurguIsimasi.cs      seçici bloom: yalnızca vurgulanan parça 1/4 çözünürlükte çizilip bulanıklaştırılır (CommandBuffer)
  Assets/Scripts/PatlatilmisGorunum.cs  FBX "patlatma" × 1,35 (radyatör/fan × 1,25), araç 0,42 m yükselir (Blender önizlemesiyle aynı);
                                      gövde röntgen hayalete döner; Blender ekseni tekerlerden ölçülür
  Assets/Scripts/Patlatma.cs          parçanın patlatma vektörü (Blender ekseni); Editor/ParcaOzellikleri.cs FBX'ten okuyup ekler
  Assets/Shaders/                     Rontgen (kaporta/cam: Fresnel mavi kenar), GradyanArkaPlan (gökyüzü), Zemin (ızgara + ışık havuzu),
                                      SahteGolge, Isima, VurguUstte
  Assets/Materials/                   kaporta_saydam / cam_saydam (Rontgen) FBX malzemelerine remap; diğerleri sahne kurulurken koddan
  Assets/Editor/AndroidLibraryExport.cs  Model sahnesini koddan kurar (elle düzenleme yok; malzeme değerleri de burada), dtc_tr.json
                                      parcaId'lerini modelde denetler, IL2CPP ARM64+x86_64, minSdk 25, Activity girişi; dışa aktarır ve
                                      gömme yamaları yapar
  Assets/Editor/Onizleme.cs           telefona derlemeden sahne görüntüsü: -executeMethod Onizleme.Render -onizleme <klasör>
                                      (genel, katalizor, buji_1, patlatilmis .png; PartHighlighter çalışmadığı için vurgu/ışıma görünmez)
  Assets/Scenes/Model.unity           üretilen sahne: AracModeli (FBX + PartHighlighter + PatlatilmisGorunum), OrbitCamera
                                      (+ VurguIsimasi), iki yönlü ışık, Sahne (zemin + sahte gölgeler)
unity/export/                     dışa aktarılan Gradle projesi (gitignore; ~230 MB). settings.gradle.kts varsa :unityLibrary'yi ekler
test_kaydi.csv                    test kayıtları
3d/                               temsilî benzinli araç modeli (.blend, .glb, .fbx), parcalar.json, üretici betik, önizlemeler
```
3D model `3d/arac_modeli_olustur.py` ile bpy (Blender 5.x) kullanılarak kodla üretilir. Bilgi tabanındaki 30 kodun bütün `parcaId`'leri modelde var (47 parça); yeni kod eklenince parçası modelde yoksa betiğe eklenmeli. **Unity notu:** modeldeki parçaların çoğu birden fazla alt ağdan oluşan grup; `PartHighlighter.cs` ad → tek Renderer yerine ad → altındaki tüm Renderer'lar eşlemesi kurmalı (örnek kod `3d/README.md` "Unity'ye alma" bölümünde). Elle düzenleme yerine betiği değiştirip yeniden üret. Her `parcaId` modelde bir nesnenin adıdır; parçalarda `ad_tr`, `sistem`, `yakit`, `patlatma` ek bilgileri vardır (ayrıntı: `3d/README.md`).
Proje kullanıcının bilgisayarında `C:\Users\acer\AndroidStudioProjects\arac-ariza-asistani` konumunda açılır.

## Sıradaki iş
Tamamlananlar (2026-12-16): git origin/main'e bağlandı; `gradlew test` geçiyor; emülatörle uçtan uca test hem Android Studio sanal telefonunda hem Redmi Note 10S'te geçti (`test_kaydi.csv`); bilgi tabanı 30 koda çıktı; arayüz üç ekrana (bağlantı, kod listesi, kod ayrıntısı) ayrıldı; Unity as a Library bağlantı testi geçti (ayrıntı → "3D modelde göster" → Unity ayrı süreçte açılır, parça vurgulanır, geri dönünce OBD bağlantısı korunur).
3D model Unity'de (2026-12-17): katalizor ve buji_1 vurgusu sanal telefonda ve Redmi'de (2026-12-19) çalışıyor. Redmi FPS ölçümü (SurfaceFlinger, `adb shell dumpsys SurfaceFlinger --latency`): Unity Android'de varsayılan 30'a kilitlediği için `PartHighlighter.Awake`'te `Application.targetFrameRate = 60`; ortalama 58,9 / 58,4 FPS (ilk 3 s hariç), en düşük 1 sn 43 FPS. İlk 2 s Unity açılış ekranı (30 FPS), 3. saniyede ~0,5 s'lik tek takılma var (sebebi henüz ölçülmedi). 3D ekranı güzelleştirildi (2026-12-21): röntgen gövde, gradyan arka plan + ızgaralı zemin + sahte gölge, ana + mavi kenar ışığı, parçaya yumuşak kamera geçişi + dokunulmayınca dönüş, vurgu ışıması, patlatılmış görünüm. Her adımdan sonra Redmi'de ölçüldü; son hâl normal 59,8 / 59,6 / 60,0, patlatılmış 60,1 / 59,9 / 60,2 FPS (katalizor / buji_1 / genel), en düşük 1 sn 49. Parçaları ayır/topla düğmesi ve dokunma sonrası dönüş Redmi'de elle denendi, çalışıyor. Sıradaki 3D işi: vurgulama süresi ve takılma için uygulama içi zaman ölçümü, parçanın Türkçe adı (`ad_tr`, FBX'te var; ParcaOzellikleri ile okunabilir).
1. Adaptör (Vgate iCar Pro V2.1, BT 3.0, eşleşme adı V-LINK, PIN 1234) gelince ödünç bir araçta ilk gerçek test yapılır ve `test_kaydi.csv`'ye işlenir.
2. Bilgi tabanını 50 koda çıkar.

## Sonraki aşamalar (raporlardaki plan)
- Bilgi tabanını 30, sonra 50 koda çıkarmak; doğrulananları işaretlemek.
- 3D model hazır (3d/, kendi üretimimiz, lisans sorunu yok) ve Unity as a Library ile uygulamaya gömülü. Sırada: AR Foundation (ek hedef).
- Ölçülecek hedefler: kod okuma doğruluğu, kod-parça eşleştirme, 3D/AR performansı (≥ 30 FPS, vurgulama ≤ 1 s), uyarı ışığı tanıma (makro F1 ≥ 0,85, ek hedef), SUS ≥ 70.

## Bilinen notlar
- ELM327-emulator gerçek CAN araçlarından farklı yanıt verir (CAN sayım baytı yok, çok çerçeveli yanıtta `n:` öneki yok). `DtcParser` ikisini de destekliyor; bu davranışı bozma, testler bunu kapsıyor.
- Araçsız test (emülatör): Windows'ta `python` yerine `py` çalışır. Bilgisayar okul ağında kabloyla, telefon Wi-Fi'da; okul ağı cihazları ayırdığı için Wi-Fi ile bağlanılamaz. Yöntemler:
  - Android Studio sanal telefonu: IP `10.0.2.2`, port 35000.
  - Gerçek telefon USB ile: `adb reverse tcp:35000 tcp:35000`, uygulamada IP `127.0.0.1` (kablo çıkınca köprü yeniden kurulur). Emülatör `--arayuz 127.0.0.1` ile başlatılabilir.
  - `--bluetooth` seçeneği bilgisayarda SPP sunucusu açar (Windows'ta çalıştığı görüldü, telefonla henüz denenmedi; emülatör kanal 4 seçti, uygulamanın yedek yolu kanal 1'i dener).
- ELM327-emulator aynı anda tek TCP istemcisine hizmet verir (ikinci istemci "5000 ms içinde cevap vermedi" alır). İstemci aniden koparsa Windows WinError 10053 (ConnectionAbortedError) verir; emülatör yalnızca ConnectionResetError'u tanıdığı için sonsuz döngüye giriyordu. `emulator_baslat.py` bunu `elm_core.ConnectionResetError = ConnectionError` ile düzeltiyor; emülatörü hep bu betikle başlat.
- Xiaomi'de `adb shell input tap` ek güvenlik ayarı olmadan reddedilir; arayüzü otomatik dolaşmak için Android Studio sanal telefonu kullanılır (ona da `adb reverse` yapılınca IP 127.0.0.1 çalışır).
- Unity derleme sırası: (1) `"C:/Program Files/Unity/Hub/Editor/6000.3.22f1/Editor/Unity.exe" -batchmode -quit -projectPath unity/AracModel3D -buildTarget Android -executeMethod AndroidLibraryExport.Export -logFile <log>` (lisans Hub üzerinden çalışıyor; birkaç dakika) (2) `gradlew assembleDebug` (unityLibrary'nin C++'ı ilk seferde ~3,5 dk). Dışa aktarılan projeye elle dokunma; gerekli değişiklikleri `AndroidLibraryExport.PatchForEmbedding`'e ekle (yalnızca yama için `-executeMethod AndroidLibraryExport.PatchOnly`).
- Unity 6.3 dışa aktarması AGP 9.0.0 kullanıyor; bizim AGP 9.1.1 ile sorunsuz. Unity en az API 25 istediği için uygulamanın minSdk'sı 24'ten 25'e çıktı.
- UnityPlayerActivity `android:process=":Unity"` ile ayrı süreçte: Unity kapanırken kendi sürecini öldürür; aynı süreçte olsa ana uygulama ve OBD bağlantısı da kapanırdı.
- Redmi'de 3D ölçümü elle gezinmeden: `MainActivity` yalnızca debug derlemede `adb shell am start -n com.karaman.arizaasistani/.MainActivity --es test3d buji_1 [--es gorunum patlatilmis]` ile 3D ekranını doğrudan açar (Xiaomi `input tap`'e ve `run-as ... am start`'a izin vermiyor). FPS: `adb shell dumpsys SurfaceFlinger --latency 'SurfaceView[com.karaman.arizaasistani/com.unity3d.player.UnityPlayerActivity](BLAST)#0'`. Ölçüm sırasında telefonun kilidi açık olmalı.
- Commit mesajları Türkçe yazılıyor.
