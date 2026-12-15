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

## Repo yapısı (şu anki prototip)
```
app/src/main/java/com/karaman/obdprototip/
  MainActivity.kt          Compose arayüzü (Emülatör/Bluetooth seçimi, Bağlan / Kodları oku / Kes)
  ObdSession.kt            bağlantı durumu, okuma, log (Dispatchers.IO)
  obd/Elm327Client.kt      AT init (ATZ, ATE0, ATL0, ATH0, ATSP0, 0100, ATDPN), mod 03/07, ATRV
  obd/DtcParser.kt         SAE J2012 çözümleme; CAN sayım baytı, çok çerçeveli yanıt, K-Line dolgu, emülatör tuhaflıkları
  obd/transport/           ObdTransport arayüzü, TcpTransport (emülatör), BluetoothTransport (SPP UUID + yansıma yedeği)
  data/DtcRepository.kt    assets/dtc_tr.json okuyucu (org.json)
app/src/main/assets/dtc_tr.json   10 kod (P0101, P0113, P0128, P0133, P0171, P0300, P0301, P0420, P0500, P0562)
app/src/test/.../DtcParserTest.kt 14 JUnit testi (hepsi geçiyor)
emulator/emulator_baslat.py       ELM327-emulator'ü istenen kodlarla başlatır (pip install ELM327-emulator)
test_kaydi.csv                    test kayıtları
```
Repoda henüz Gradle dosyaları yok; bunlar Android Studio'nun oluşturduğu projeden gelecek.

## Sıradaki iş (ilk oturum)
1. Kullanıcı Android Studio'da **Empty Activity (Compose)** projesi oluşturur: ad `AracArizaAsistani`, paket `com.karaman.arizaasistani`, minSdk 24, Kotlin DSL.
2. Bu projeyi bu repoyla birleştir: Android Studio'nun ürettiği Gradle dosyaları (wrapper, `settings.gradle.kts`, `build.gradle.kts`, `gradle/libs.versions.toml`) korunur, prototip kodu `com.karaman.arizaasistani` paketine taşınır, eski `obdprototip` klasörü kaldırılır. Git geçmişi korunmalı (repo: https://github.com/Karaman65/arac-ariza-asistani, dal `main`).
3. Manifest izinleri: `INTERNET`; `BLUETOOTH` ve `BLUETOOTH_ADMIN` (`android:maxSdkVersion="30"`); `BLUETOOTH_CONNECT`. Ekran yönü dikey.
4. `./gradlew test` ile 14 testi çalıştır, sonra derleyip telefona yükle (Xiaomi Redmi Note 10S, USB hata ayıklama).
5. Araçsız test: bilgisayarda `python emulator/emulator_baslat.py` çalıştır (varsayılan port 35000). Telefon aynı Wi-Fi'da olmalı; uygulamada Emülatör seçilip bilgisayarın yerel IP'si ve port girilir. Windows güvenlik duvarı portu engelleyebilir.
6. Adaptör (Vgate iCar Pro V2.1, BT 3.0, eşleşme adı V-LINK, PIN 1234) gelince ödünç bir araçta ilk gerçek test yapılır ve `test_kaydi.csv`'ye işlenir.

## Sonraki aşamalar (raporlardaki plan)
- Bilgi tabanını 30, sonra 50 koda çıkarmak; doğrulananları işaretlemek.
- 3D model kaynağını ve lisansını kesinleştirmek; Unity + AR Foundation tarafı (Android uygulamaya Unity as a Library ya da ayrı modül olarak).
- Ölçülecek hedefler: kod okuma doğruluğu, kod-parça eşleştirme, 3D/AR performansı (≥ 30 FPS, vurgulama ≤ 1 s), uyarı ışığı tanıma (makro F1 ≥ 0,85, ek hedef), SUS ≥ 70.

## Bilinen notlar
- ELM327-emulator gerçek CAN araçlarından farklı yanıt verir (CAN sayım baytı yok, çok çerçeveli yanıtta `n:` öneki yok). `DtcParser` ikisini de destekliyor; bu davranışı bozma, testler bunu kapsıyor.
- Commit mesajları Türkçe yazılıyor.
