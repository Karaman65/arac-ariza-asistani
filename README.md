# Araç Arıza Asistanı

3D/AR destekli araç anatomisi ve arıza teşhis asistanı (bitirme projesi). Uygulama ELM327 adaptörüne
bağlanıp aracın **kayıtlı (mod 03)** ve **bekleyen (mod 07)** arıza kodlarını okuyor, her kodun Türkçe
açıklamasını ve 3D modelde hangi parçaya denk geldiğini gösteriyor. Adaptör gelmeden önce bilgisayardaki
**emülatörle** test edilebilir.

> Uygulama yalnızca **okuma** yapar. Arıza kodu silme (mod 04) bilinçli olarak yok.
> Testleri araç park hâlindeyken, kontak açıkken yap. Araç sürülürken kullanma.

---

## 1. Projeyi Android Studio'da aç

Bu repo eksiksiz bir Android Studio projesidir (Gradle 9.3.1, AGP 9.1.1, Kotlin 2.2.10, Compose, minSdk 24).

- **İlk kez:** Android Studio → **File → New → Project from Version Control** → URL:
  `https://github.com/Karaman65/arac-ariza-asistani` → **Clone**.
- **Klasör zaten bilgisayardaysa:** **File → Open** ile klasörü seç.

Açılınca Gradle senkronu kendiliğinden başlar (ilk seferde birkaç dakika sürebilir). `local.properties`
dosyasını Android Studio kendisi oluşturur, repoya eklenmez.

Paket adı `com.karaman.arizaasistani`. Kod yapısı:

```
app/src/main/java/com/karaman/arizaasistani/
├── MainActivity.kt                 Compose arayüzü
├── ObdSession.kt                   bağlantı durumu, okuma, log
├── data/DtcRepository.kt           assets/dtc_tr.json okuyucu
└── obd/
    ├── DtcParser.kt                SAE J2012 arıza kodu çözümleme
    ├── Elm327Client.kt             ELM327 AT komutları, mod 03/07
    └── transport/                  TCP (emülatör) ve Bluetooth (SPP) bağlantısı
app/src/main/assets/dtc_tr.json     Türkçe arıza kodu bilgi tabanı
app/src/test/java/com/karaman/arizaasistani/obd/DtcParserTest.kt
app/src/test/java/com/karaman/arizaasistani/data/DtcRepositoryTest.kt
```

## 2. Telefona yükle

Telefonda **Geliştirici seçenekleri → USB hata ayıklama**yı aç (Xiaomi'de ayrıca **USB ile yükle**).
Telefonu USB ile bağla, Android Studio'da üstteki cihaz listesinden telefonu seç ve **Run ▶**'a bas.
Bluetooth izni ilk bağlantıda sorulur.

## 3. Birim testlerini çalıştır

`DtcParserTest.kt` dosyasına sağ tıkla → **Run 'DtcParserTest'** (ya da terminalde `gradlew test`). 19 testin hepsi geçmeli.
`DtcParserTest` (14 test) gerçek araç cevap biçimlerini ve emülatörün biçimini birlikte kontrol ediyor.
`DtcRepositoryTest` (5 test) `dtc_tr.json`'u denetliyor: en az 30 kod, tekrar yok, yalnızca P0 kodları,
geçerli aciliyet değerleri, boş alan yok. Kod ekledikten sonra mutlaka çalıştır.

## 4. Emülatörle dene (adaptör ve araç gerekmez)

Bilgisayarda (Python 3 kurulu olmalı):

```bash
pip install ELM327-emulator
python emulator/emulator_baslat.py --kayitli P0133,P0420 --bekleyen P0171
```

- Windows Güvenlik Duvarı izin isterse **Özel ağlar** için izin ver.
- Bilgisayarın IP adresini bul: komut isteminde `ipconfig` → **IPv4 Address** (ör. 192.168.1.34).
- Telefon ve bilgisayar **aynı Wi-Fi** ağında olmalı.
- Uygulamada **Emülatör** seç, IP'yi ve `35000` portunu gir → **Bağlan** → **Kodları oku**.

Farklı senaryolar dene:

| Komut | Ne test eder |
|---|---|
| `--kayitli P0133,P0420` | Tek çerçeveli cevap |
| `--kayitli P0133,P0420,P0300,P0562,P0171` | Çok çerçeveli cevap (3'ten fazla kod) |
| `--kayitli U0100` | P dışı kod (iletişim arızası) |
| `--kayitli P1234` | Tabloda olmayan kod ("tabloda yok" uyarısı) |
| (kodsuz) | Arıza kodu yok durumu |

Emülatörü kapatmak için `CMD>` istemine `quit` yaz ya da Ctrl+C'ye bas.

## 5. Gerçek adaptörle dene

1. Adaptörü aracın OBD soketine tak (genelde direksiyonun altında), kontağı aç.
2. Telefonun **Bluetooth ayarlarından** adaptörü eşleştir (ad genelde `V-LINK` ya da `OBDII`, PIN `1234` veya `0000`).
3. Uygulamada **Bluetooth adaptör** seç → **Eşleşmiş cihazları listele** → adaptörü seç → **Bağlan** → **Kodları oku**.

İlk bağlantıda protokol araması 10-15 saniye sürebilir, bu normal.

## 6. Test kaydı tut (rubrik için kanıt)

Her denemeyi `test_kaydi.csv` dosyasına bir satır olarak yaz. "Ham iletişim günlüğünü göster"
butonu adaptörle yapılan konuşmanın tamamını gösterir; ekran görüntüsünü al ya da metni kaydet.
Raporun "başlangıç testleri" bölümünde beklenen ve gözlenen sonuçlarla birlikte bu kayıtları kullanırsın.

## Bilinmesi gerekenler

- **Emülatör ile gerçek araç farkı:** Gerçek CAN araçları cevapta önce kod sayısını gönderir
  (`43 02 01 33 04 20`), emülatör göndermez (`43 01 33 04 20`). Emülatör çok çerçeveli cevapları da
  gerçek ELM327'den farklı biçimde yazar. Ayrıştırıcı ikisini de tanıyor, birim testleri bunu kontrol ediyor.
  Raporda iki katmanlı testin (emülatör + gerçek araç) gerekçesi olarak kullanabilirsin.
- **`dtc_tr.json`:** Şu an 30 yaygın P0 kodu var. Hepsi `"dogrulandi": false`; bir ustaya
  kontrol ettirdikçe `true` yap. `parcaId` alanları ileride Unity'deki 3D parça adlarıyla eşleşecek.
- **Bluetooth:** Klasik Bluetooth (SPP) adaptörler içindir (ör. Vgate iCar Pro BT 3.0).
  Yalnızca BLE kullanan adaptörlerde bağlanmaz; o durum ayrıca eklenmeli.
