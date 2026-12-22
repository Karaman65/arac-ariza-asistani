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
├── motor          motor_blogu, karter, silindir_kapagi, supap_kapagi, triger_kapagi, sanziman, hiz_sensoru, aks_sol, aks_sag,
│                  vuruntu_sensoru, krank_konum_sensoru, eksantrik_konum_sensoru, eksantrik_ayar_valfi,
│                  triger_kayisi (triger kapağının içinde; patlatılınca görünür), yag_basinc_sensoru
├── atesleme       atesleme_bobini (altında atesleme_bobini_1..4), buji_1..buji_4
├── emme           hava_filtresi_kutusu, emme_borusu, maf_sensoru, emme_havasi_sicaklik_sensoru, gaz_kelebegi, emme_manifoldu,
│                  map_sensoru
├── egzoz          egzoz_manifoldu, egzoz_on_boru, oksijen_sensoru_on, katalizor, oksijen_sensoru_arka, egzoz_borusu, susturucu,
│                  egr_valfi, egr_borusu
├── sogutma        radyator, fan, termostat, ust_hortum, alt_hortum, sogutma_suyu_sicaklik_sensoru
├── elektrik       aku, alternator, motor_kontrol_unitesi
└── yakit_sistemi  yakit_deposu, yakit_pompasi (depo içinde), yakit_enjektorleri (altında enjektor_1..4 ve yakit_rayi),
│                  evap_kanisteri
```

- **Ad kuralı:** `dtc_tr.json`'daki her `parcaId` modelde bir nesnenin adıdır. Unity'de `transform.Find` ya da ada göre
  arama ile bulunur. Vurgulama için o nesnenin altındaki bütün `Renderer`'lara uygulanır.
  Bilgi tabanındaki 50 kodun gösterdiği 36 parçanın hepsi modelde var (toplam 53 adlandırılmış parça).
  Bu, dışa aktarılan `.fbx` yeniden açılarak kontrol edildi. Bilgi tabanına yeni kod eklenince yeni `parcaId`'nin
  modelde olup olmadığına bakılmalı; yoksa betiğe eklenir.
- **Ek bilgiler** (her parçada, glTF `extras` / FBX özel özellik):
  `ad_tr` (Türkçe ad), `sistem`, `yakit` (`benzin` / `dizel` / `ortak`), `patlatma` (patlatılmış görünümde kayma vektörü).
- **Dizel hazırlığı:** Benzine özel parçalar (`buji_*`, `atesleme_bobini`, `katalizor`, `yakit_enjektorleri`,
  `vuruntu_sensoru`, `evap_kanisteri`) `yakit: benzin` olarak işaretli.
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

## Unity'ye alma

1. `arac_modeli.fbx` dosyasını Unity projesinde `Assets/Models/` altına kopyala (FBX'i Unity doğrudan açar;
   `.glb` için glTFast paketi gerekir). İçe aktarma ayarlarında **Scale Factor 1**, **Convert Units açık** kalsın.
2. Modeli sahneye sürükle. Kök nesne `arac`. Araç Blender'da +X yönüne baktığı için Unity'de önü X eksenine bakar;
   gerekirse kökü Y ekseninde 90° döndür.
3. `PartHighlighter` bileşenini kök nesneye (`arac`) ekle.

**`PartHighlighter.cs` için gerekli değişiklik:** Modelde birçok parça (`katalizor`, `aku`, `buji_1` …) birden fazla
alt ağdan oluşan bir **gruptur**. Bileşenin şu anki hâli yalnızca kendi `Renderer`'ı olan nesneleri tanıdığı için grup
adlarını bulamaz. Sözlüğü "ad → altındaki bütün Renderer'lar" olacak şekilde kurmak yeterli:

```csharp
private readonly Dictionary<string, Renderer[]> parts = new Dictionary<string, Renderer[]>();

void Awake()
{
    foreach (var t in GetComponentsInChildren<Transform>(true))
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) continue;
        parts[t.name] = rs;                       // grup adı da, tek ağ adı da çalışır
        foreach (var r in rs)
            if (!originalColors.ContainsKey(r)) originalColors[r] = r.material.color;
    }
}
// Update ve Highlight içinde tek Renderer yerine dizideki her Renderer için aynı işlem yapılır.
```

Gövde malzemeleri (`kaporta_saydam`, `cam_saydam`) Unity'de saydam (Transparent) bir shader'a çevrilmeli,
yoksa gövde opak görünür ve motoru kapatır.
