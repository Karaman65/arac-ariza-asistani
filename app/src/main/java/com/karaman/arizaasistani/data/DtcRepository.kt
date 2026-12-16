package com.karaman.arizaasistani.data

import org.json.JSONArray

/** Bir arıza kodunun Türkçe açıklaması ve 3D modelde hangi parçaya karşılık geldiği. */
data class DtcInfo(
    val code: String,
    val title: String,
    val system: String,
    /** 3D modeldeki parçanın adı. Unity tarafında aynı adla eşleştirilecek. */
    val partId: String,
    val description: String,
    val possibleCauses: List<String>,
    val urgency: Urgency,
    /** Bilgi bir usta/uzman tarafından doğrulandı mı? */
    val verified: Boolean,
)

enum class Urgency(val label: String) {
    LOW("Düşük: Uygun bir zamanda kontrol ettirin"),
    MEDIUM("Orta: Yakın zamanda servise gösterin"),
    HIGH("Yüksek: Mümkün olan en kısa sürede servise gidin"),
    ;

    /** Kısa ad: "Düşük", "Orta", "Yüksek". */
    val title: String get() = label.substringBefore(":")

    /** Öneri kısmı: "Yakın zamanda servise gösterin" gibi. */
    val advice: String get() = label.substringAfter(": ")

    companion object {
        fun fromKey(key: String): Urgency = when (key.lowercase()) {
            "dusuk" -> LOW
            "yuksek" -> HIGH
            else -> MEDIUM
        }
    }
}

/**
 * Arıza kodu bilgilerini JSON'dan yükler (assets/dtc_tr.json).
 * Yeni kod eklemek için koda dokunmak gerekmez; JSON'a satır eklemek yeterli.
 */
class DtcRepository(json: String) {

    private val byCode: Map<String, DtcInfo> = parse(json).associateBy { it.code }

    val size: Int get() = byCode.size

    fun find(code: String): DtcInfo? = byCode[code.uppercase()]

    private fun parse(json: String): List<DtcInfo> {
        val array = JSONArray(json)
        return (0 until array.length()).map { i ->
            val o = array.getJSONObject(i)
            val causes = o.getJSONArray("olasiNedenler")
            DtcInfo(
                code = o.getString("kod").uppercase(),
                title = o.getString("baslik"),
                system = o.getString("sistem"),
                partId = o.getString("parcaId"),
                description = o.getString("aciklama"),
                possibleCauses = (0 until causes.length()).map { causes.getString(it) },
                urgency = Urgency.fromKey(o.getString("aciliyet")),
                verified = o.optBoolean("dogrulandi", false),
            )
        }
    }
}
