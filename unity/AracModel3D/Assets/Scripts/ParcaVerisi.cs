using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Parça bilgisi: Türkçe ad ve sistem 3d/parcalar.json'dan, ilgili arıza kodları app/src/main/assets/dtc_tr.json'daki
/// parcaId eşleşmesinden. İki dosya Unity'de elle tutulmaz: sahne kurulurken (AndroidLibraryExport) asıl yerlerinden
/// Assets/Uretilen/Resources/Veri/ altına kopyalanır (klasör git'e girmez; tek kaynak asıl dosyalardır).
/// </summary>
public static class ParcaVerisi
{
    [System.Serializable]
    public class Parca
    {
        public string parcaId;
        public string ad;
        public string sistem;
        public string yakit;
    }

    [System.Serializable]
    public class Kod
    {
        public string kod;
        public string baslik;
        public string parcaId;
        public string aciklama;
        /// <summary>İsteğe bağlı: olası nedenlerde adı geçen başka parçalar ("Arızayı bul"da hak düşürmez).</summary>
        public string[] digerParcalar;
        public bool dogrulandi;
    }

    [System.Serializable] private class ParcaListesi { public Parca[] parcalar; }
    [System.Serializable] private class KodListesi { public Kod[] kodlar; }

    public class Bilgi
    {
        public string Id;
        public string Ad;
        public string Sistem; // görünen ad (ör. "Egzoz")
        public Kod[] Kodlar;  // koda göre sıralı; yoksa boş
    }

    private static Dictionary<string, Bilgi> table;

    /// <summary>parcalar.json'daki bir parça mı? Değilse (teker, koltuk...) seçilemez.</summary>
    public static bool IsPart(string id) => Get(id) != null;

    public static Bilgi Get(string id)
    {
        if (table == null) table = Load();
        return id != null && table.TryGetValue(id, out var b) ? b : null;
    }

    /// <summary>Bütün parçalar (parcalar.json sırasıyla).</summary>
    public static IEnumerable<Bilgi> All
    {
        get
        {
            if (table == null) table = Load();
            return table.Values;
        }
    }

    /// <summary>JSON metinlerinden tablo kurar (Editor de aynı kodu asıl dosyalarla kullanır).</summary>
    public static Dictionary<string, Bilgi> Build(string partsJson, string codesJson)
    {
        var parts = string.IsNullOrEmpty(partsJson)
            ? new Parca[0]
            : JsonUtility.FromJson<ParcaListesi>(partsJson.TrimStart('﻿')).parcalar ?? new Parca[0];
        // dtc_tr.json en üstte dizi; JsonUtility dizi okuyamadığı için bir nesneye sarılır.
        var codes = string.IsNullOrEmpty(codesJson)
            ? new Kod[0]
            : JsonUtility.FromJson<KodListesi>("{\"kodlar\":" + codesJson.TrimStart('﻿') + "}").kodlar ?? new Kod[0];

        var byPart = codes.Where(c => !string.IsNullOrEmpty(c.parcaId))
            .GroupBy(c => c.parcaId)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.kod).ToArray());
        var result = new Dictionary<string, Bilgi>();
        foreach (var p in parts)
        {
            if (string.IsNullOrEmpty(p.parcaId)) continue;
            result[p.parcaId] = new Bilgi
            {
                Id = p.parcaId,
                Ad = string.IsNullOrEmpty(p.ad) ? p.parcaId : p.ad,
                Sistem = SystemName(p.sistem),
                Kodlar = byPart.TryGetValue(p.parcaId, out var k) ? k : new Kod[0],
            };
        }
        return result;
    }

    private static Dictionary<string, Bilgi> Load()
    {
        var parts = Resources.Load<TextAsset>("Veri/parcalar");
        var codes = Resources.Load<TextAsset>("Veri/dtc_tr");
        if (parts == null || codes == null)
            Debug.LogWarning("[AracModel3D] Parça verisi yok (Resources/Veri); sahne AndroidLibraryExport ile yeniden kurulmalı.");
        return Build(parts ? parts.text : null, codes ? codes.text : null);
    }

    /// <summary>parcalar.json'daki sistem anahtarının ekranda görünen adı.</summary>
    public static string SystemName(string key)
    {
        switch (key)
        {
            case "motor": return "Motor";
            case "atesleme": return "Ateşleme";
            case "emme": return "Hava emiş";
            case "egzoz": return "Egzoz";
            case "sogutma": return "Soğutma";
            case "elektrik": return "Elektrik";
            case "yakit_sistemi": return "Yakıt sistemi";
            case null: case "": return "-";
            default:
                var s = key.Replace('_', ' ');
                return char.ToUpper(s[0], new System.Globalization.CultureInfo("tr-TR")) + s.Substring(1);
        }
    }
}
