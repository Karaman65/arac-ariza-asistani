package com.karaman.arizaasistani.data

import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

/**
 * assets/dtc_tr.json bilgi tabanını denetler. JSON'da bir yazım hatası uygulamayı
 * açılışta çökertebileceği için kod eklerken bu testler bir güvenlik ağıdır.
 */
class DtcRepositoryTest {

    // Birim testleri app/ modül klasöründe çalışır.
    private val json = File("src/main/assets/dtc_tr.json").readText(Charsets.UTF_8)
    private val raw = JSONArray(json)
    private val repo = DtcRepository(json)

    private fun entries() = (0 until raw.length()).map { raw.getJSONObject(it) }

    @Test
    fun enAz50Kod_veTekrarYok() {
        assertTrue("Bilgi tabanında en az 50 kod olmalı (rapordaki asgari kapsam), ${raw.length()} var", raw.length() >= 50)
        // Aynı kod iki kez yazılırsa associateBy biri ezer, sayı düşer.
        assertEquals("Tekrarlanan kod var", raw.length(), repo.size)
    }

    @Test
    fun kodlarYalnizcaGenelP0() {
        // Kapsam: genel P0 kodları; üreticiye özel P1xxx kapsam dışı.
        val bicim = Regex("^P0[0-9A-F]{3}$")
        entries().forEach { assertTrue("Geçersiz kod: ${it.getString("kod")}", bicim.matches(it.getString("kod"))) }
    }

    @Test
    fun aciliyetDegerleriGecerli() {
        // Urgency.fromKey bilinmeyen değeri sessizce "orta" yapar; yazım hatasını burada yakala.
        val gecerli = setOf("dusuk", "orta", "yuksek")
        entries().forEach {
            assertTrue("${it.getString("kod")}: aciliyet '${it.getString("aciliyet")}'", it.getString("aciliyet") in gecerli)
        }
    }

    @Test
    fun zorunluAlanlarDolu_veParcaIdUnityAdinaUygun() {
        val parcaBicimi = Regex("^[a-z0-9_]+$")
        entries().forEach { o ->
            val kod = o.getString("kod")
            listOf("baslik", "sistem", "aciklama").forEach { alan ->
                assertTrue("$kod: '$alan' boş", o.getString(alan).isNotBlank())
            }
            assertTrue("$kod: parcaId '${o.getString("parcaId")}'", parcaBicimi.matches(o.getString("parcaId")))
            val nedenler = o.getJSONArray("olasiNedenler")
            assertTrue("$kod: olası neden yok", nedenler.length() > 0)
            (0 until nedenler.length()).forEach { assertTrue("$kod: boş neden", nedenler.getString(it).isNotBlank()) }
            assertTrue("$kod: 'dogrulandi' alanı yok", o.has("dogrulandi"))
        }
    }

    /** İsteğe bağlı alan: "Arızayı bul" oyununda hak düşürmeyen, olası nedenlerde adı geçen başka parçalar. */
    @Test
    fun digerParcalarModeldeVar_veHedefiIcermez() {
        val parcalar = JSONObject(File("../3d/parcalar.json").readText(Charsets.UTF_8)).getJSONArray("parcalar")
        val modeldekiler = (0 until parcalar.length()).map { parcalar.getJSONObject(it).getString("parcaId") }.toSet()
        val alanliKodlar = entries().filter { it.has("digerParcalar") }
        assertTrue("digerParcalar hiçbir kodda yok", alanliKodlar.isNotEmpty())
        alanliKodlar.forEach { o ->
            val kod = o.getString("kod")
            val dizi = o.getJSONArray("digerParcalar")
            val diger = (0 until dizi.length()).map { dizi.getString(it) }
            assertTrue("$kod: digerParcalar boş (diğer parça yoksa alan yazılmaz)", diger.isNotEmpty())
            assertEquals("$kod: digerParcalar içinde tekrar var", diger.toSet().size, diger.size)
            diger.forEach { assertTrue("$kod: '$it' 3d/parcalar.json'da yok", it in modeldekiler) }
            assertFalse("$kod: digerParcalar hedefi (${o.getString("parcaId")}) içeriyor", o.getString("parcaId") in diger)
        }
    }

    @Test
    fun find_buyukKucukHarfDuyarsiz_veBilinmeyenKodNull() {
        val p0420 = repo.find("p0420")
        assertNotNull(p0420)
        assertEquals("katalizor", p0420!!.partId)
        assertEquals(Urgency.MEDIUM, p0420.urgency)
        assertFalse(p0420.verified)
        assertNull(repo.find("P1234"))
    }
}
