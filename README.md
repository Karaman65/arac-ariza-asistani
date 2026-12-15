# OBD Prototip: Faz 1 deneme uygulaması

Bu uygulama ELM327 adaptörüne bağlanıp aracın **kayıtlı (mod 03)** ve **bekleyen (mod 07)**
arıza kodlarını okuyor, her kodun Türkçe açıklamasını ve 3D modelde hangi parçaya denk
geldiğini gösteriyor. Adaptör gelmeden önce bilgisayardaki **emülatörle** test edilebilir.

> Uygulama yalnızca **okuma** yapar. Arıza kodu silme (mod 04) bilinçli olarak yok.
> Testleri araç park hâlindeyken, kontak açıkken yap. Araç sürülürken kullanma.

---

## 1. Android Studio projesini oluştur

1. **New Project → Empty Activity** (Compose) seç.
2. Ayarlar:
   - Name: `ObdPrototip`
   - Package name: `com.karaman.obdprototip`
   - Minimum SDK: API 24
   - Build configuration language: Kotlin DSL
3. Proje açılınca bu klasördeki dosyaları aynı yollara kopyala:

```
app/src/main/java/com/karaman/obdprototip/
├── MainActivity.kt                 ← şablondakinin yerine geçer
├── ObdSession.kt
├── data/DtcRepository.kt
└── obd/
    ├── DtcParser.kt
    ├── Elm327Client.kt
    └── transport/
        ├── ObdTransport.kt
        ├── TcpTransport.kt
        └── BluetoothTransport.kt
app/src/main/assets/dtc_tr.json      ← assets klasörü yoksa oluştur
app/src/test/java/com/karaman/obdprototip/obd/DtcParserTest.kt
```

Şablondaki `ui/theme` klasörü kullanılmıyor, silebilir ya da bırakabilirsin.
Ek kütüphane gerekmiyor, şablonun getirdikleri yetiyor.

## 2. AndroidManifest.xml'e ekle

`<manifest>` etiketinin içine, `<application>`'dan önce:

```xml
<uses-permission android:name="android.permission.INTERNET" />
<uses-permission android:name="android.permission.BLUETOOTH" android:maxSdkVersion="30" />
<uses-permission android:name="android.permission.BLUETOOTH_ADMIN" android:maxSdkVersion="30" />
<uses-permission android:name="android.permission.BLUETOOTH_CONNECT" />
```

`<activity android:name=".MainActivity" ...>` etiketine şunu ekle (ekran dönünce bağlantı kopmasın):

```xml
android:screenOrientation="portrait"
```

## 3. Birim testlerini çalıştır

`DtcParserTest.kt` dosyasına sağ tıkla → **Run 'DtcParserTest'**. 14 testin hepsi geçmeli.
Bu testler gerçek araç cevap biçimlerini ve emülatörün biçimini birlikte kontrol ediyor.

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
- **`dtc_tr.json`:** Şu an 10 yaygın P0 kodu var. Hepsi `"dogrulandi": false`; bir ustaya
  kontrol ettirdikçe `true` yap. `parcaId` alanları ileride Unity'deki 3D parça adlarıyla eşleşecek.
- **Bluetooth:** Klasik Bluetooth (SPP) adaptörler içindir (ör. Vgate iCar Pro BT 3.0).
  Yalnızca BLE kullanan adaptörlerde bağlanmaz; o durum ayrıca eklenmeli.
