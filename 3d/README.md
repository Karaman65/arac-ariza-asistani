# 3D araç modeli

Uygulamanın 3D/AR kısmında kullanılacak **temsilî benzinli araç modeli**. Model tek bir marka ya da modeli
birebir değil, benzinli motorların ortak yapısını gösterir. Parçaların tam konumu araca göre değişebilir.
Model bu klasördeki betikle sıfırdan üretildi, dış kaynaklı bir model kullanılmadı. Bu yüzden lisans sorunu yok.

![Genel görünüm](onizleme/1_genel_gorunum.png)

## Dosyalar

| Dosya | Ne işe yarar |
|---|---|
| `arac_modeli.blend` | Blender dosyası (Blender 4.2 ve üstü açar) |
| `arac_modeli.glb` | Unity için glTF. Parça adları ve ek bilgiler (`extras`) içinde |
| `arac_modeli.fbx` | Unity'nin doğrudan içe aktardığı FBX (özel özellikler dahil) |
| `parcalar.json` | Bütün parçaların listesi: `parcaId`, Türkçe ad, sistem, yakıt türü |
| `arac_modeli_olustur.py` | Modeli üreten betik |
| `onizleme_render.py`, `etiketle.py` | Önizleme görüntülerini üreten betikler |
| `onizleme/` | Önizleme görüntüleri |

## Yapı

```
arac
├── govde          kaporta, camlar, şasi, torpido sacı, tekerlekler, koltuklar, direksiyon, farlar, stoplar
├── motor          motor_blogu, karter, silindir_kapagi, supap_kapagi, triger_kapagi, sanziman, hiz_sensoru, aks_sol, aks_sag
├── atesleme       atesleme_bobini (altında atesleme_bobini_1..4), buji_1..buji_4
├── emme           hava_filtresi_kutusu, emme_borusu, maf_sensoru, emme_havasi_sicaklik_sensoru, gaz_kelebegi, emme_manifoldu
├── egzoz          egzoz_manifoldu, egzoz_on_boru, oksijen_sensoru_on, katalizor, oksijen_sensoru_arka, egzoz_borusu, susturucu
├── sogutma        radyator, fan, termostat, ust_hortum, alt_hortum
├── elektrik       aku
└── yakit_sistemi  yakit_deposu
```

- **Ad kuralı:** `dtc_tr.json`'daki her `parcaId` modelde bir nesnenin adıdır. Unity'de `transform.Find` ya da ada göre
  arama ile bulunur. Vurgulama için o nesnenin altındaki bütün `Renderer`'lara uygulanır.
  Bilgi tabanındaki 10 parçanın hepsi modelde var. Bu, dışa aktarılan `.glb` yeniden açılarak kontrol edildi.
- **Ek bilgiler** (her parçada, glTF `extras` / FBX özel özellik):
  `ad_tr` (Türkçe ad), `sistem`, `yakit` (`benzin` / `dizel` / `ortak`), `patlatma` (patlatılmış görünümde kayma vektörü).
- **Dizel hazırlığı:** Benzine özel parçalar (`buji_*`, `atesleme_bobini`, `katalizor`) `yakit: benzin` olarak işaretli.
  Dizel parça seti eklenince aynı gövde kullanılır, yalnızca `yakit` alanına göre parçalar açılıp kapatılır.
- **Eksen:** Blender'da +X ileri, +Y sol, +Z yukarı, birim metre. glTF/FBX'e Y-yukarı olarak aktarılır.
  Unity'de gerekirse kök nesne (`arac`) döndürülür.

## Önizlemeler

| | |
|---|---|
| ![Motor bölmesi](onizleme/2_motor_bolmesi.png) | ![Patlatılmış görünüm](onizleme/3_patlatilmis_gorunum.png) |
| ![P0301 buji vurgusu](onizleme/4_vurgu_P0301_buji_1.png) | ![P0420 katalizör vurgusu](onizleme/5_vurgu_P0420_katalizor.png) |

Gövdedeki "röntgen" cam görünümü sadece önizleme renderlarında kullanıldı. Dışa aktarılan dosyalarda gövde düz
yarı saydam bir malzemedir. Unity'de kendi saydam ya da kenar parlatan shader'ımızla değiştirilecek.

## Yeniden üretme

```bash
pip install bpy            # Python 3.11 gerekir; ya da Blender'ın Scripting sekmesinden betiği çalıştır
python arac_modeli_olustur.py
python onizleme_render.py hepsi 24        # isteğe bağlı: önizleme renderları (CPU'da birkaç dakika)
python etiketle.py "Katalizör"            # patlatılmış görünüme etiket (görünmeyen parçaları argüman olarak ver)
```

Parça eklerken `parca(...)` fonksiyonunu kullan. Böylece ad, sistem, yakıt ve patlatma bilgisi
otomatik eklenir ve `parcalar.json`'a yazılır.
