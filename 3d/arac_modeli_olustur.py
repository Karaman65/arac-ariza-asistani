"""
Araç Arıza Asistanı — temsilî benzinli araç modeli (Blender 4.2+ / 5.x)

Bu betik modeli sıfırdan üretir. İki şekilde çalışır:
  1. Blender'da: Scripting sekmesi → Open → bu dosya → Run Script
  2. Komut satırında: blender --background --python arac_modeli_olustur.py
     (ya da pip ile kurulan bpy modülüyle: python arac_modeli_olustur.py)

Eksenler (Blender): +X ileri (aracın önü), +Y sol, +Z yukarı. Birim metre.
glTF/FBX dışa aktarımında Unity'nin Y-yukarı eksenine çevrilir.

Hiyerarşi:  arac → sistem (govde, motor, atesleme, emme, egzoz, sogutma, elektrik, yakit)
            → parça. Bilgi tabanındaki her parcaId bir nesnenin adıdır (ör. "buji_1",
            "katalizor"). Unity tarafında ada göre bulunur, altındaki tüm görseller vurgulanır.
Her parçada özel özellikler (glTF "extras"):
  ad_tr     Türkçe görünen ad
  sistem    sistem adı
  yakit     "benzin" | "dizel" | "ortak"   (dizel parça seti ileride eklenecek)
  patlatma  patlatılmış görünümde parçanın kayma vektörü [x, y, z] (Blender ekseni)
"""
import bpy
import bmesh
import json
import math
import os
import sys
from mathutils import Vector, Matrix

CIKTI = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()

# ---------------------------------------------------------------------------
# Sahneyi temizle
# ---------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene
sahne.unit_settings.system = "METRIC"


def kok_koleksiyon():
    return sahne.collection


# ---------------------------------------------------------------------------
# Malzemeler
# ---------------------------------------------------------------------------
def malzeme(ad, renk, metal=0.0, puruz=0.5, alfa=1.0, isik=0.0):
    m = bpy.data.materials.new(ad)
    m.use_nodes = True
    p = m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = (*renk, 1.0)
    p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = puruz
    p.inputs["Alpha"].default_value = alfa
    if isik > 0:
        p.inputs["Emission Color"].default_value = (*renk, 1.0)
        p.inputs["Emission Strength"].default_value = isik
    if alfa < 1.0:
        if hasattr(m, "surface_render_method"):
            m.surface_render_method = "BLENDED"
        else:
            m.blend_method = "BLEND"
        if hasattr(m, "use_transparency_overlap"):
            m.use_transparency_overlap = False
    m.diffuse_color = (*renk, alfa)
    return m


M = {
    "kaporta": malzeme("kaporta_saydam", (0.45, 0.62, 0.85), puruz=0.15, alfa=0.22),
    "cam": malzeme("cam_saydam", (0.55, 0.70, 0.85), puruz=0.05, alfa=0.10),
    "lastik": malzeme("lastik", (0.05, 0.05, 0.05), puruz=0.85),
    "jant": malzeme("jant", (0.72, 0.74, 0.77), metal=1.0, puruz=0.3),
    "sasi": malzeme("sasi", (0.30, 0.31, 0.33), metal=0.3, puruz=0.6),
    "ic": malzeme("ic_mekan", (0.22, 0.23, 0.26), puruz=0.8),
    "motor": malzeme("motor_aluminyum", (0.62, 0.64, 0.67), metal=0.8, puruz=0.35),
    "dokum": malzeme("dokum_gri", (0.36, 0.37, 0.39), metal=0.6, puruz=0.5),
    "kapak": malzeme("supap_kapagi", (0.12, 0.12, 0.13), puruz=0.4),
    "atesleme": malzeme("atesleme_siyah", (0.08, 0.08, 0.09), puruz=0.5),
    "seramik": malzeme("buji_seramik", (0.93, 0.93, 0.90), puruz=0.25),
    "emme": malzeme("emme_mavi", (0.16, 0.40, 0.72), puruz=0.45),
    "egzoz": malzeme("egzoz_bakir", (0.62, 0.36, 0.20), metal=0.7, puruz=0.45),
    "sogutma": malzeme("sogutma_turkuaz", (0.10, 0.62, 0.66), puruz=0.45),
    "radyator": malzeme("radyator_cekirdek", (0.16, 0.17, 0.18), metal=0.7, puruz=0.45),
    "sensor": malzeme("sensor_mor", (0.55, 0.25, 0.78), puruz=0.4),
    "elektrik": malzeme("aku_sari", (0.95, 0.72, 0.12), puruz=0.5),
    "arti": malzeme("kutup_kirmizi", (0.85, 0.12, 0.10), puruz=0.4),
    "eksi": malzeme("kutup_siyah", (0.06, 0.06, 0.06), puruz=0.4),
    "yakit": malzeme("yakit_yesil", (0.20, 0.55, 0.28), puruz=0.6),
    "far": malzeme("far", (1.0, 0.97, 0.88), puruz=0.1, isik=2.0),
    "stop": malzeme("stop", (0.9, 0.08, 0.06), puruz=0.2, isik=1.5),
}


# ---------------------------------------------------------------------------
# Yardımcılar
# ---------------------------------------------------------------------------
def _baglan(obj):
    kok_koleksiyon().objects.link(obj)
    return obj


def mesh_nesne(ad, bm, mat):
    me = bpy.data.meshes.new(ad)
    bm.to_mesh(me)
    bm.free()
    ob = _baglan(bpy.data.objects.new(ad, me))
    if mat:
        me.materials.append(mat)
    return ob


def yumusat(ob, aci=35):
    me = ob.data
    if hasattr(me, "shade_smooth"):
        me.shade_smooth()
        if hasattr(me, "set_sharp_from_angle"):
            me.set_sharp_from_angle(angle=math.radians(aci))
    else:
        for p in me.polygons:
            p.use_smooth = True


def modifikatorleri_uygula(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    yeni = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    eski = ob.data
    ob.modifiers.clear()
    ob.data = yeni
    if eski.users == 0:
        bpy.data.meshes.remove(eski)
    yeni.name = ob.name


def pahla(ob, genislik, parca=3):
    m = ob.modifiers.new("pah", "BEVEL")
    m.width = genislik
    m.segments = parca
    m.limit_method = "ANGLE"
    m.angle_limit = math.radians(40)
    modifikatorleri_uygula(ob)


def kutu(ad, boyut, konum, mat, pah=0.0, parca=3):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(boyut), verts=bm.verts)
    ob = mesh_nesne(ad, bm, mat)
    ob.location = konum
    if pah > 0:
        pahla(ob, pah, parca)
        yumusat(ob)
    return ob


def silindir(ad, r, uzunluk, konum, eksen="Z", mat=None, kenar=32, pah=0.0, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=kenar, radius1=r,
                          radius2=r if r2 is None else r2, depth=uzunluk)
    if eksen == "X":
        bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    elif eksen == "Y":
        bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    ob = mesh_nesne(ad, bm, mat)
    ob.location = konum
    if pah > 0:
        pahla(ob, pah, 2)
    yumusat(ob)
    return ob


def boru(ad, noktalar, r, mat, yumusak=True, kapali=True):
    """Noktalardan geçen yuvarlak kesitli boru/hortum."""
    cu = bpy.data.curves.new(ad, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = r
    cu.bevel_resolution = 4
    cu.use_fill_caps = kapali
    if yumusak and len(noktalar) > 2:
        sp = cu.splines.new("BEZIER")
        sp.bezier_points.add(len(noktalar) - 1)
        for bp, p in zip(sp.bezier_points, noktalar):
            bp.co = p
            bp.handle_left_type = bp.handle_right_type = "AUTO"
    else:
        sp = cu.splines.new("POLY")
        sp.points.add(len(noktalar) - 1)
        for pt, p in zip(sp.points, noktalar):
            pt.co = (*p, 1.0)
    sp.resolution_u = 16
    gecici = bpy.data.objects.new(ad + "_egri", cu)
    _baglan(gecici)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(gecici.evaluated_get(dg))
    bpy.data.objects.remove(gecici)
    bpy.data.curves.remove(cu)
    me.name = ad
    ob = _baglan(bpy.data.objects.new(ad, me))
    me.materials.append(mat)
    yumusat(ob, 60)
    return ob


def profil_uzat(ad, profil_xz, genislik, mat, y0=0.0):
    """X-Z düzlemindeki çokgeni Y yönünde uzatır (yan profil → gövde)."""
    bm = bmesh.new()
    alt = [bm.verts.new((x, y0 - genislik / 2, z)) for x, z in profil_xz]
    ust = [bm.verts.new((x, y0 + genislik / 2, z)) for x, z in profil_xz]
    n = len(profil_xz)
    bm.faces.new(alt)
    bm.faces.new(list(reversed(ust)))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((alt[i], alt[j], ust[j], ust[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_nesne(ad, bm, mat)


def grup(ad, cocuklar, ust=None, **ozellik):
    """Parçaları tek bir adlandırılmış nesne altında toplar (pivot: parçaların merkezi)."""
    noktalar = []
    for c in cocuklar:
        for k in c.bound_box:
            noktalar.append(c.matrix_world @ Vector(k))
    merkez = sum(noktalar, Vector()) / len(noktalar) if noktalar else Vector()
    bos = _baglan(bpy.data.objects.new(ad, None))
    bos.empty_display_type = "PLAIN_AXES"
    bos.empty_display_size = 0.05
    bos.location = merkez
    bpy.context.view_layer.update()
    for c in cocuklar:
        mw = c.matrix_world.copy()
        c.parent = bos
        c.matrix_parent_inverse = bos.matrix_world.inverted()
        c.matrix_world = mw
    if ust is not None:
        baglan_ust(bos, ust)
    for k, v in ozellik.items():
        bos[k] = v
    return bos


def baglan_ust(ob, ust):
    mw = ob.matrix_world.copy()
    ob.parent = ust
    ob.matrix_parent_inverse = ust.matrix_world.inverted()
    ob.matrix_world = mw


PARCALAR = []  # parcalar.json için


def parca(ob, ad_tr, sistem, yakit="ortak", patlatma=(0, 0, 0), ust=None):
    ob["ad_tr"] = ad_tr
    ob["sistem"] = sistem
    ob["yakit"] = yakit
    ob["patlatma"] = [float(v) for v in patlatma]
    if ust is not None:
        baglan_ust(ob, ust)
    PARCALAR.append({"parcaId": ob.name, "ad": ad_tr, "sistem": sistem, "yakit": yakit})
    return ob


# ---------------------------------------------------------------------------
# Ölçüler
# ---------------------------------------------------------------------------
ON_AKS_X, ARKA_AKS_X = 1.30, -1.30
TEKER_R, TEKER_G, TEKER_Y = 0.31, 0.20, 0.78
ME_Y = -0.12          # motorun Y merkezi (sağa kaydırılmış, şanzıman solda)
DZ = -0.03            # motor yığınının dikey kaydırması
SIL_Y = [ME_Y - 0.21, ME_Y - 0.07, ME_Y + 0.07, ME_Y + 0.21]   # 1. silindir sağ uçta

arac = _baglan(bpy.data.objects.new("arac", None))
arac.empty_display_type = "ARROWS"
arac["aciklama"] = ("Araç Arıza Asistanı temsilî benzinli araç modeli. Tek bir aracı birebir değil, "
                    "benzinli motorların ortak yapısını gösterir; parçaların tam konumu araca göre değişebilir.")
arac["lisans"] = "Bu betikle sıfırdan üretilmiştir; proje sahibine aittir."

SISTEM = {}
for s in ["govde", "motor", "atesleme", "emme", "egzoz", "sogutma", "elektrik", "yakit_sistemi"]:
    SISTEM[s] = _baglan(bpy.data.objects.new(s, None))
    SISTEM[s].empty_display_size = 0.1
    baglan_ust(SISTEM[s], arac)

# ---------------------------------------------------------------------------
# GÖVDE
# ---------------------------------------------------------------------------
alt_profil = [(2.08, 0.22), (2.13, 0.40), (2.11, 0.62), (2.03, 0.80), (0.78, 0.98),
              (-1.85, 0.98), (-2.05, 0.92), (-2.11, 0.62), (-2.09, 0.28), (-1.96, 0.20),
              (1.96, 0.20)]
kaporta = profil_uzat("kaporta", alt_profil, 1.76, M["kaporta"])
# Çamurluk kavisleri
for x in (ON_AKS_X, ARKA_AKS_X):
    kesici = silindir("_kesici", 0.37, 2.2, (x, 0, TEKER_R), eksen="Y", kenar=48)
    b = kaporta.modifiers.new("kavis", "BOOLEAN")
    b.operation = "DIFFERENCE"
    b.object = kesici
    modifikatorleri_uygula(kaporta)
    bpy.data.objects.remove(kesici)
pahla(kaporta, 0.10, 5)
yumusat(kaporta, 40)

kabin_profil = [(0.80, 0.98), (-0.02, 1.42), (-1.32, 1.45), (-1.86, 1.06), (-1.86, 0.98)]
camlar = profil_uzat("camlar", kabin_profil, 1.62, M["cam"])
for v in camlar.data.vertices:
    if v.co.z > 1.2:
        v.co.y *= 0.86
pahla(camlar, 0.07, 4)
yumusat(camlar, 40)

sasi = kutu("sasi", (3.6, 1.50, 0.03), (-0.15, 0, 0.235), M["sasi"])
torpido = kutu("torpido_saci", (0.03, 1.50, 0.62), (0.78, 0, 0.56), M["sasi"])
alt_cerceve = kutu("motor_alt_cercevesi", (0.62, 1.30, 0.05), (1.22, 0, 0.17), M["sasi"], pah=0.01)

tekerler = []
for ad, x, y in [("on_sol", ON_AKS_X, TEKER_Y), ("on_sag", ON_AKS_X, -TEKER_Y),
                 ("arka_sol", ARKA_AKS_X, TEKER_Y), ("arka_sag", ARKA_AKS_X, -TEKER_Y)]:
    lastik = silindir(f"lastik_{ad}", TEKER_R, TEKER_G, (x, y, TEKER_R), "Y", M["lastik"], 48, pah=0.04)
    jant = silindir(f"jant_{ad}", 0.20, TEKER_G + 0.01, (x, y, TEKER_R), "Y", M["jant"], 32, pah=0.01)
    disk = silindir(f"fren_diski_{ad}", 0.15, 0.025, (x, y - math.copysign(0.07, y), TEKER_R), "Y", M["dokum"], 32)
    tekerler.append(grup(f"teker_{ad}", [lastik, jant, disk]))

koltuklar = []
for ad, y in [("sol", 0.38), ("sag", -0.38)]:
    oturak = kutu(f"koltuk_oturak_{ad}", (0.48, 0.48, 0.10), (-0.05, y, 0.40), M["ic"], pah=0.04)
    sirt = kutu(f"koltuk_sirt_{ad}", (0.10, 0.46, 0.62), (-0.33, y, 0.74), M["ic"], pah=0.04)
    sirt.rotation_euler = (0, math.radians(-12), 0)
    koltuklar += [oturak, sirt]
arka_oturak = kutu("arka_koltuk_oturak", (0.48, 1.30, 0.10), (-1.05, 0, 0.42), M["ic"], pah=0.04)
arka_sirt = kutu("arka_koltuk_sirt", (0.10, 1.30, 0.55), (-1.33, 0, 0.74), M["ic"], pah=0.04)
arka_sirt.rotation_euler = (0, math.radians(-10), 0)
koltuklar += [arka_oturak, arka_sirt]

# Direksiyon: sürücüye bakan, 25° eğik halka ve kolon
DC = Vector((0.30, 0.38, 0.90))
_u, _v = Vector((0, 1, 0)), Vector((math.sin(math.radians(25)), 0, math.cos(math.radians(25))))
_n = Vector((math.cos(math.radians(25)), 0, -math.sin(math.radians(25))))
direksiyon = boru("direksiyon", [tuple(DC + 0.17 * (math.cos(a) * _u + math.sin(a) * _v))
                                 for a in [i * math.pi / 16 for i in range(33)]], 0.015, M["ic"], yumusak=False)
direksiyon_mili = boru("direksiyon_mili", [tuple(DC), tuple(DC + 0.36 * _n)], 0.02, M["ic"], yumusak=False)

farlar = [kutu(f"far_{ad}", (0.06, 0.30, 0.10), (2.06, y, 0.68), M["far"], pah=0.02)
          for ad, y in [("sol", 0.62), ("sag", -0.62)]]
stoplar = [kutu(f"stop_{ad}", (0.05, 0.26, 0.10), (-2.08, y, 0.80), M["stop"], pah=0.02)
           for ad, y in [("sol", 0.66), ("sag", -0.66)]]

for ob in [kaporta, camlar, sasi, torpido, alt_cerceve, direksiyon, direksiyon_mili] + tekerler + koltuklar + farlar + stoplar:
    baglan_ust(ob, SISTEM["govde"])

# ---------------------------------------------------------------------------
# MOTOR VE AKTARMA
# ---------------------------------------------------------------------------
MX = 1.20  # motorun X merkezi
blok = kutu("motor_blogu_govde", (0.30, 0.56, 0.32), (MX, ME_Y, 0.44 + DZ), M["motor"], pah=0.015)
# blok yan nervürleri
nervurler = [kutu(f"motor_blogu_nervur_{i}", (0.32, 0.02, 0.26), (MX, y, 0.44 + DZ), M["motor"], pah=0.005)
             for i, y in enumerate([ME_Y - 0.14, ME_Y, ME_Y + 0.14])]
motor_blogu = grup("motor_blogu", [blok] + nervurler)
parca(motor_blogu, "Motor bloğu", "motor", patlatma=(0, 0, 0), ust=SISTEM["motor"])

karter = kutu("karter", (0.27, 0.50, 0.09), (MX, ME_Y, 0.235 + DZ), M["dokum"], pah=0.02)
parca(karter, "Karter (yağ haznesi)", "motor", patlatma=(0, 0, -0.22), ust=SISTEM["motor"])

kapak = kutu("silindir_kapagi", (0.29, 0.56, 0.10), (MX, ME_Y, 0.65 + DZ), M["motor"], pah=0.012)
parca(kapak, "Silindir kapağı", "motor", patlatma=(0, 0, 0.18), ust=SISTEM["motor"])

supap = kutu("supap_kapagi", (0.23, 0.54, 0.06), (MX, ME_Y, 0.73 + DZ), M["kapak"], pah=0.02)
parca(supap, "Supap kapağı", "motor", patlatma=(0, 0, 0.34), ust=SISTEM["motor"])

triger = kutu("triger_kapagi", (0.26, 0.04, 0.46), (MX, ME_Y - 0.30, 0.50 + DZ), M["kapak"], pah=0.015)
parca(triger, "Triger kapağı", "motor", patlatma=(0, -0.25, 0), ust=SISTEM["motor"])

sanziman_ana = kutu("sanziman_govde", (0.30, 0.26, 0.28), (MX - 0.02, ME_Y + 0.41, 0.40 + DZ), M["dokum"], pah=0.04)
kampana = silindir("sanziman_kampana", 0.17, 0.08, (MX, ME_Y + 0.31, 0.42 + DZ), "Y", M["dokum"], 40, pah=0.01)
sanziman = grup("sanziman", [sanziman_ana, kampana])
parca(sanziman, "Şanzıman", "motor", patlatma=(0, 0.30, 0), ust=SISTEM["motor"])

hiz_govde = silindir("hiz_sensoru_govde", 0.014, 0.06, (MX - 0.10, ME_Y + 0.45, 0.565 + DZ), "Z", M["sensor"], 20)
hiz_soket = kutu("hiz_sensoru_soket", (0.03, 0.025, 0.02), (MX - 0.10, ME_Y + 0.45, 0.60 + DZ), M["atesleme"])
hiz_sensoru = grup("hiz_sensoru", [hiz_govde, hiz_soket])
parca(hiz_sensoru, "Araç hız sensörü", "motor", patlatma=(0, 0.30, 0.20), ust=SISTEM["motor"])

aks_sol = boru("aks_sol", [(MX + 0.08, ME_Y + 0.50, TEKER_R), (ON_AKS_X, TEKER_Y - 0.12, TEKER_R)], 0.022, M["dokum"], yumusak=False)
aks_sag = boru("aks_sag", [(MX + 0.08, ME_Y - 0.26, TEKER_R), (ON_AKS_X, -TEKER_Y + 0.12, TEKER_R)], 0.022, M["dokum"], yumusak=False)
for a in (aks_sol, aks_sag):
    parca(a, "Aks", "motor", patlatma=(0, 0, -0.15), ust=SISTEM["motor"])

# ---------------------------------------------------------------------------
# ATEŞLEME (bobin üstü buji: her silindirde bir bobin)
# ---------------------------------------------------------------------------
UST = 0.76 + DZ  # supap kapağı üst yüzü
bobinler = []
for i, y in enumerate(SIL_Y, start=1):
    seramik = silindir(f"buji_{i}_seramik", 0.010, 0.07, (MX, y, UST + 0.02), "Z", M["seramik"], 20)
    somun = silindir(f"buji_{i}_somun", 0.016, 0.018, (MX, y, UST + 0.005), "Z", M["motor"], 6)
    buji = grup(f"buji_{i}", [seramik, somun])
    parca(buji, f"Buji ({i}. silindir)", "atesleme", "benzin", patlatma=(0, 0, 0.42), ust=SISTEM["atesleme"])

    govde = silindir(f"atesleme_bobini_{i}_govde", 0.022, 0.085, (MX, y, UST + 0.095), "Z", M["atesleme"], 24, pah=0.004)
    soket = kutu(f"atesleme_bobini_{i}_soket", (0.05, 0.035, 0.022), (MX - 0.012, y, UST + 0.145), M["atesleme"], pah=0.004)
    bobin = grup(f"atesleme_bobini_{i}", [govde, soket])
    bobin["ad_tr"] = f"Ateşleme bobini ({i}. silindir)"
    bobinler.append(bobin)
atesleme_bobini = grup("atesleme_bobini", bobinler)
parca(atesleme_bobini, "Ateşleme bobinleri", "atesleme", "benzin", patlatma=(0, 0, 0.60), ust=SISTEM["atesleme"])

# ---------------------------------------------------------------------------
# HAVA EMİŞ
# ---------------------------------------------------------------------------
filtre_kutu = kutu("hava_filtresi_kutusu", (0.30, 0.24, 0.17), (1.60, 0.52, 0.66), M["emme"], pah=0.03)
parca(filtre_kutu, "Hava filtresi kutusu", "emme", patlatma=(0.25, 0.10, 0.15), ust=SISTEM["emme"])

emme_borusu = boru("emme_borusu", [(1.45, 0.52, 0.70), (1.20, 0.52, 0.70), (1.03, 0.40, 0.76),
                                   (0.93, ME_Y + 0.42, 0.79 + DZ)], 0.035, M["emme"])
parca(emme_borusu, "Emme hortumu", "emme", patlatma=(0.05, 0.12, 0.25), ust=SISTEM["emme"])

maf_govde = silindir("maf_sensoru_govde", 0.043, 0.09, (1.33, 0.52, 0.70), "X", M["sensor"], 32, pah=0.005)
maf_soket = kutu("maf_sensoru_soket", (0.05, 0.03, 0.035), (1.33, 0.52, 0.755), M["atesleme"], pah=0.004)
maf = grup("maf_sensoru", [maf_govde, maf_soket])
parca(maf, "Hava kütle ölçer (MAF sensörü)", "emme", patlatma=(0.10, 0.18, 0.38), ust=SISTEM["emme"])

iat_govde = silindir("emme_havasi_sicaklik_sensoru_govde", 0.010, 0.04, (1.22, 0.52, 0.745), "Z", M["sensor"], 16)
iat_soket = kutu("emme_havasi_sicaklik_sensoru_soket", (0.025, 0.02, 0.018), (1.22, 0.52, 0.772), M["atesleme"])
iat = grup("emme_havasi_sicaklik_sensoru", [iat_govde, iat_soket])
parca(iat, "Emme havası sıcaklık sensörü", "emme", patlatma=(0.0, 0.22, 0.45), ust=SISTEM["emme"])

kelebek = silindir("gaz_kelebegi", 0.045, 0.07, (0.93, ME_Y + 0.40, 0.79 + DZ), "Y", M["dokum"], 32, pah=0.006)
parca(kelebek, "Gaz kelebeği", "emme", patlatma=(-0.10, 0.20, 0.30), ust=SISTEM["emme"])

plenum = silindir("emme_manifoldu_plenum", 0.055, 0.66, (0.92, ME_Y, 0.79 + DZ), "Y", M["emme"], 40, pah=0.02)
runnerlar = [boru(f"emme_manifoldu_kanal_{i}", [(MX - 0.145, y, 0.64 + DZ), (MX - 0.22, y, 0.66 + DZ),
                                                  (0.94, y, 0.76 + DZ)], 0.026, M["emme"])
             for i, y in enumerate(SIL_Y, start=1)]
emme_manifoldu = grup("emme_manifoldu", [plenum] + runnerlar)
parca(emme_manifoldu, "Emme manifoldu", "emme", patlatma=(-0.28, 0, 0.22), ust=SISTEM["emme"])

# ---------------------------------------------------------------------------
# EGZOZ VE EMİSYON
# ---------------------------------------------------------------------------
kolektor_z = 0.44 + DZ
egzoz_kanallari = [boru(f"egzoz_manifoldu_kanal_{i}", [(MX + 0.145, y, 0.64 + DZ), (MX + 0.21, y, 0.60 + DZ),
                                                        (MX + 0.23, ME_Y + (y - ME_Y) * 0.3, kolektor_z + 0.05),
                                                        (MX + 0.23, ME_Y, kolektor_z)], 0.024, M["egzoz"])
                   for i, y in enumerate(SIL_Y, start=1)]
egzoz_manifoldu = grup("egzoz_manifoldu", egzoz_kanallari)
parca(egzoz_manifoldu, "Egzoz manifoldu", "egzoz", patlatma=(0.28, 0, 0.10), ust=SISTEM["egzoz"])

on_boru = boru("egzoz_on_boru", [(MX + 0.23, ME_Y, kolektor_z), (MX + 0.26, ME_Y, 0.26), (MX + 0.12, ME_Y + 0.06, 0.13),
                                  (0.95, 0.0, 0.12), (0.86, 0.0, 0.12)], 0.030, M["egzoz"])
parca(on_boru, "Egzoz ön borusu", "egzoz", patlatma=(0.20, 0, -0.12), ust=SISTEM["egzoz"])

o2_govde = silindir("oksijen_sensoru_on_govde", 0.011, 0.05, (MX + 0.27, ME_Y, kolektor_z - 0.08), "X", M["sensor"], 16)
o2_somun = silindir("oksijen_sensoru_on_somun", 0.016, 0.012, (MX + 0.25, ME_Y, kolektor_z - 0.08), "X", M["motor"], 6)
o2_kablo = boru("oksijen_sensoru_on_kablo", [(MX + 0.295, ME_Y, kolektor_z - 0.08), (MX + 0.33, ME_Y, kolektor_z),
                                              (MX + 0.30, ME_Y + 0.10, kolektor_z + 0.12)], 0.004, M["atesleme"])
o2_on = grup("oksijen_sensoru_on", [o2_govde, o2_somun, o2_kablo])
parca(o2_on, "Oksijen sensörü (katalizör öncesi)", "egzoz", patlatma=(0.40, 0, 0.05), ust=SISTEM["egzoz"])

kat_govde = silindir("katalizor_govde", 0.075, 0.30, (0.70, 0.0, 0.12), "X", M["egzoz"], 40, pah=0.03)
kat_on = silindir("katalizor_on_konik", 0.075, 0.05, (0.875, 0.0, 0.12), "X", M["egzoz"], 40, r2=0.03)
kat_arka = silindir("katalizor_arka_konik", 0.03, 0.05, (0.525, 0.0, 0.12), "X", M["egzoz"], 40, r2=0.075)
katalizor = grup("katalizor", [kat_govde, kat_on, kat_arka])
parca(katalizor, "Katalitik konvertör (katalizör)", "egzoz", "benzin", patlatma=(0, 0, -0.25), ust=SISTEM["egzoz"])

o2a_govde = silindir("oksijen_sensoru_arka_govde", 0.011, 0.05, (0.44, 0.0, 0.17), "Z", M["sensor"], 16)
o2a_somun = silindir("oksijen_sensoru_arka_somun", 0.016, 0.012, (0.44, 0.0, 0.15), "Z", M["motor"], 6)
o2_arka = grup("oksijen_sensoru_arka", [o2a_govde, o2a_somun])
parca(o2_arka, "Oksijen sensörü (katalizör sonrası)", "egzoz", patlatma=(0, 0, -0.20), ust=SISTEM["egzoz"])

egzoz_borusu = boru("egzoz_borusu", [(0.50, 0.0, 0.12), (0.30, 0.20, 0.12), (-0.60, 0.33, 0.12),
                                      (-1.55, 0.33, 0.12)], 0.028, M["egzoz"])
parca(egzoz_borusu, "Egzoz borusu", "egzoz", patlatma=(0, 0, -0.18), ust=SISTEM["egzoz"])

sus_govde = silindir("susturucu_govde", 0.11, 0.55, (-1.75, 0.18, 0.17), "Y", M["egzoz"], 40, pah=0.04)
sus_bag = boru("susturucu_baglanti", [(-1.55, 0.33, 0.12), (-1.65, 0.36, 0.14), (-1.70, 0.40, 0.16)], 0.028, M["egzoz"])
sus_cikis = boru("susturucu_cikis", [(-1.80, -0.05, 0.13), (-1.95, -0.10, 0.12), (-2.16, -0.10, 0.12)], 0.025, M["egzoz"])
susturucu = grup("susturucu", [sus_govde, sus_bag, sus_cikis])
parca(susturucu, "Susturucu", "egzoz", patlatma=(0, 0, -0.18), ust=SISTEM["egzoz"])

# ---------------------------------------------------------------------------
# SOĞUTMA
# ---------------------------------------------------------------------------
rad_govde = kutu("radyator_govde", (0.04, 1.16, 0.38), (1.88, -0.02, 0.48), M["radyator"], pah=0.01)
rad_ust = kutu("radyator_ust_depo", (0.06, 1.22, 0.04), (1.88, -0.02, 0.69), M["sogutma"], pah=0.01)
rad_alt = kutu("radyator_alt_depo", (0.06, 1.22, 0.04), (1.88, -0.02, 0.27), M["sogutma"], pah=0.01)
radyator = grup("radyator", [rad_govde, rad_ust, rad_alt])
parca(radyator, "Radyatör", "sogutma", patlatma=(0.35, 0, 0), ust=SISTEM["sogutma"])

fan_cerceve = silindir("fan_cerceve", 0.19, 0.05, (1.82, -0.15, 0.48), "X", M["atesleme"], 40)
fan_motor = silindir("fan_motor", 0.05, 0.07, (1.78, -0.15, 0.48), "X", M["atesleme"], 24)
fan = grup("fan", [fan_cerceve, fan_motor])
parca(fan, "Radyatör fanı", "sogutma", patlatma=(0.22, 0, 0), ust=SISTEM["sogutma"])

ter_govde = kutu("termostat_govde", (0.07, 0.06, 0.06), (MX + 0.04, ME_Y - 0.32, 0.62 + DZ), M["sogutma"], pah=0.01)
ter_agiz = silindir("termostat_agiz", 0.022, 0.05, (MX + 0.04, ME_Y - 0.36, 0.62 + DZ), "Y", M["sogutma"], 24)
termostat = grup("termostat", [ter_govde, ter_agiz])
parca(termostat, "Termostat", "sogutma", patlatma=(0.05, -0.30, 0.15), ust=SISTEM["sogutma"])

ust_hortum = boru("ust_hortum", [(MX + 0.04, ME_Y - 0.385, 0.62 + DZ), (MX + 0.16, -0.58, 0.64), (1.55, -0.55, 0.68),
                                  (1.86, -0.50, 0.66)], 0.022, M["sogutma"])
alt_hortum = boru("alt_hortum", [(1.86, -0.45, 0.30), (1.62, -0.48, 0.27), (1.40, -0.44, 0.32),
                                  (MX + 0.10, ME_Y - 0.30, 0.36 + DZ)], 0.022, M["sogutma"])
for h, ad in [(ust_hortum, "Radyatör üst hortumu"), (alt_hortum, "Radyatör alt hortumu")]:
    parca(h, ad, "sogutma", patlatma=(0.15, -0.20, 0), ust=SISTEM["sogutma"])

# ---------------------------------------------------------------------------
# ELEKTRİK
# ---------------------------------------------------------------------------
aku_govde = kutu("aku_govde", (0.18, 0.26, 0.18), (0.93, -0.55, 0.50), M["elektrik"], pah=0.012)
aku_kapak = kutu("aku_kapak", (0.17, 0.25, 0.02), (0.93, -0.55, 0.60), M["atesleme"], pah=0.006)
arti = silindir("aku_arti_kutup", 0.012, 0.025, (0.93, -0.46, 0.62), "Z", M["arti"], 16)
eksi = silindir("aku_eksi_kutup", 0.012, 0.025, (0.93, -0.64, 0.62), "Z", M["eksi"], 16)
aku = grup("aku", [aku_govde, aku_kapak, arti, eksi])
parca(aku, "Akü", "elektrik", patlatma=(-0.05, -0.30, 0.30), ust=SISTEM["elektrik"])

# ---------------------------------------------------------------------------
# YAKIT
# ---------------------------------------------------------------------------
depo = kutu("yakit_deposu", (0.48, 0.62, 0.15), (-0.95, -0.15, 0.135), M["yakit"], pah=0.04)
parca(depo, "Yakıt deposu", "yakit_sistemi", patlatma=(0, 0, -0.20), ust=SISTEM["yakit_sistemi"])

# ---------------------------------------------------------------------------
# YAKIT ENJEKSİYONU (porttan enjeksiyon: her emme kanalında bir enjektör)
# ---------------------------------------------------------------------------
enjektorler = []
for i, y in enumerate(SIL_Y, start=1):
    g = silindir(f"enjektor_{i}_govde", 0.011, 0.055, (1.025, y, 0.655), "Z", M["atesleme"], 20)
    g.rotation_euler = (0, math.radians(-35), 0)
    s_ = kutu(f"enjektor_{i}_soket", (0.022, 0.02, 0.018), (1.006, y, 0.688), M["kapak"], pah=0.003)
    enj = grup(f"enjektor_{i}", [g, s_])
    parca(enj, f"Enjektör ({i}. silindir)", "yakit_sistemi", "benzin", patlatma=(-0.10, 0, 0.30))
    enjektorler.append(enj)
yakit_rayi = silindir("yakit_rayi", 0.011, 0.54, (0.998, ME_Y, 0.708), "Y", M["motor"], 20)
yakit_enjektorleri = grup("yakit_enjektorleri", enjektorler + [yakit_rayi])
parca(yakit_enjektorleri, "Yakıt enjektörleri", "yakit_sistemi", "benzin", patlatma=(-0.12, 0, 0.32),
      ust=SISTEM["yakit_sistemi"])

# ---------------------------------------------------------------------------
# EK SENSÖRLER
# ---------------------------------------------------------------------------
map_g = kutu("map_sensoru_govde", (0.045, 0.035, 0.025), (0.92, ME_Y - 0.28, 0.826), M["sensor"], pah=0.004)
map_s = kutu("map_sensoru_soket", (0.022, 0.02, 0.016), (0.92, ME_Y - 0.28, 0.846), M["atesleme"])
map_sensoru = grup("map_sensoru", [map_g, map_s])
parca(map_sensoru, "Emme manifoldu basınç sensörü (MAP)", "emme", patlatma=(-0.30, 0, 0.42), ust=SISTEM["emme"])

ssc_g = silindir("sogutma_suyu_sicaklik_sensoru_govde", 0.009, 0.04, (MX + 0.06, ME_Y - 0.32, 0.64), "Z", M["sensor"], 16)
ssc_s = kutu("sogutma_suyu_sicaklik_sensoru_soket", (0.022, 0.018, 0.016), (MX + 0.06, ME_Y - 0.32, 0.668), M["atesleme"])
ssc = grup("sogutma_suyu_sicaklik_sensoru", [ssc_g, ssc_s])
parca(ssc, "Soğutma suyu sıcaklık sensörü", "sogutma", patlatma=(0.05, -0.30, 0.32), ust=SISTEM["sogutma"])

vur_g = silindir("vuruntu_sensoru_govde", 0.02, 0.02, (MX - 0.16, ME_Y + 0.07, 0.42), "X", M["sensor"], 24)
vur_s = kutu("vuruntu_sensoru_soket", (0.02, 0.02, 0.018), (MX - 0.175, ME_Y + 0.07, 0.445), M["atesleme"])
vuruntu = grup("vuruntu_sensoru", [vur_g, vur_s])
parca(vuruntu, "Vuruntu sensörü", "motor", "benzin", patlatma=(-0.22, 0, 0), ust=SISTEM["motor"])

ckp_g = silindir("krank_konum_sensoru_govde", 0.012, 0.04, (MX + 0.17, ME_Y - 0.22, 0.30), "X", M["sensor"], 20)
ckp_s = kutu("krank_konum_sensoru_soket", (0.02, 0.022, 0.018), (MX + 0.195, ME_Y - 0.22, 0.30), M["atesleme"])
krank = grup("krank_konum_sensoru", [ckp_g, ckp_s])
parca(krank, "Krank mili konum sensörü", "motor", patlatma=(0.25, -0.10, -0.05), ust=SISTEM["motor"])

cmp_g = silindir("eksantrik_konum_sensoru_govde", 0.011, 0.035, (MX - 0.13, ME_Y - 0.25, 0.6875), "Z", M["sensor"], 20)
cmp_s = kutu("eksantrik_konum_sensoru_soket", (0.02, 0.022, 0.016), (MX - 0.13, ME_Y - 0.25, 0.713), M["atesleme"])
eksantrik = grup("eksantrik_konum_sensoru", [cmp_g, cmp_s])
parca(eksantrik, "Eksantrik mili konum sensörü", "motor", patlatma=(-0.15, -0.18, 0.30), ust=SISTEM["motor"])

# ---------------------------------------------------------------------------
# EGR (egzozdan emmeye geri dönüş) ve EVAP (yakıt buharı)
# ---------------------------------------------------------------------------
egr_g = silindir("egr_valfi_govde", 0.03, 0.05, (1.07, ME_Y + 0.32, 0.665), "Z", M["dokum"], 32, pah=0.005)
egr_a = kutu("egr_valfi_aktuator", (0.05, 0.05, 0.03), (1.07, ME_Y + 0.32, 0.705), M["kapak"], pah=0.005)
egr_valfi = grup("egr_valfi", [egr_g, egr_a])
parca(egr_valfi, "EGR valfi", "egzoz", patlatma=(-0.10, 0.22, 0.30), ust=SISTEM["egzoz"])
# İç boru "egr_borusu_hat": grup "egr_borusu" adını alabilsin (aynı ad Blender'da .001 olurdu).
egr_borusu = boru("egr_borusu_hat", [(MX + 0.23, ME_Y + 0.05, kolektor_z), (MX + 0.22, ME_Y + 0.32, 0.60),
                                  (MX + 0.02, ME_Y + 0.34, 0.70), (1.10, ME_Y + 0.32, 0.665)], 0.012, M["egzoz"])
egr_emme = boru("egr_emme_baglantisi", [(1.045, ME_Y + 0.32, 0.665), (0.98, ME_Y + 0.29, 0.73),
                                         (0.93, ME_Y + 0.29, 0.76)], 0.012, M["egzoz"])
egr_hatti = grup("egr_borusu", [egr_borusu, egr_emme])
parca(egr_hatti, "EGR borusu", "egzoz", patlatma=(0.05, 0.25, 0.20), ust=SISTEM["egzoz"])

evap_g = silindir("evap_kanisteri_govde", 0.055, 0.25, (-0.62, -0.53, 0.14), "X", M["yakit"], 32, pah=0.01)
evap_h = boru("evap_kanisteri_hortum", [(-0.745, -0.50, 0.15), (-0.80, -0.44, 0.16), (-0.85, -0.40, 0.19)], 0.008, M["atesleme"])
evap = grup("evap_kanisteri", [evap_g, evap_h])
parca(evap, "Yakıt buharı (EVAP) kanisteri", "yakit_sistemi", "benzin", patlatma=(0, -0.15, -0.15),
      ust=SISTEM["yakit_sistemi"])

# ---------------------------------------------------------------------------
# BİLGİ TABANI 50 KOD İÇİN EK PARÇALAR
# ---------------------------------------------------------------------------
# Eksantrik ayar (VVT) solenoid valfi: silindir kapağının emme tarafında, triger ucuna yakın (P0010, P0011)
vvt_g = silindir("eksantrik_ayar_valfi_govde", 0.014, 0.05, (1.035, ME_Y - 0.265, 0.605), "X", M["motor"], 24, pah=0.003)
vvt_f = kutu("eksantrik_ayar_valfi_flans", (0.008, 0.04, 0.035), (1.056, ME_Y - 0.265, 0.605), M["motor"], pah=0.003)
vvt_s = kutu("eksantrik_ayar_valfi_soket", (0.022, 0.022, 0.02), (1.002, ME_Y - 0.265, 0.605), M["atesleme"], pah=0.003)
vvt = grup("eksantrik_ayar_valfi", [vvt_g, vvt_f, vvt_s])
parca(vvt, "Eksantrik ayar (VVT) solenoid valfi", "motor", patlatma=(-0.25, -0.05, 0.10), ust=SISTEM["motor"])


def _kasnak_cevresi(merkezler, pay, adim=48):
    """X-Z düzlemindeki kasnakları saran kayışın yolu (dış bükey zarf), kapalı nokta listesi."""
    pts = []
    for (cx, cz, r) in merkezler:
        for i in range(adim):
            a = 2 * math.pi * i / adim
            pts.append((cx + (r + pay) * math.cos(a), cz + (r + pay) * math.sin(a)))
    pts = sorted(set(pts))

    def capraz(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    alt, ust = [], []
    for p in pts:
        while len(alt) >= 2 and capraz(alt[-2], alt[-1], p) <= 0:
            alt.pop()
        alt.append(p)
    for p in reversed(pts):
        while len(ust) >= 2 and capraz(ust[-2], ust[-1], p) <= 0:
            ust.pop()
        ust.append(p)
    zarf = alt[:-1] + ust[:-1]
    return zarf + [zarf[0]]


# Triger kayışı/zinciri ve dişlileri: triger kapağının içinde; kapak patlatılınca görünür (P0016)
TY = ME_Y - 0.30
KASNAKLAR = [(MX, 0.31, 0.045), (MX - 0.065, 0.62, 0.05), (MX + 0.065, 0.62, 0.05)]
kayis = boru("triger_kayisi_kayis", [(x, TY, z) for x, z in _kasnak_cevresi(KASNAKLAR, 0.006)], 0.006,
             M["atesleme"], yumusak=False)
disliler = [silindir(f"triger_kayisi_disli_{i}", r, 0.016, (x, TY, z), "Y", M["dokum"], 32)
            for i, (x, z, r) in enumerate(KASNAKLAR, start=1)]
triger_kayisi = grup("triger_kayisi", [kayis] + disliler)
parca(triger_kayisi, "Triger kayışı/zinciri ve dişlileri", "motor", patlatma=(0, -0.12, 0), ust=SISTEM["motor"])

# Yağ basınç sensörü (müşürü): motor bloğunun ön yüzünde (P0520)
ybs_a = silindir("yag_basinc_sensoru_somun", 0.014, 0.012, (1.362, ME_Y + 0.08, 0.33), "X", M["motor"], 6)
ybs_g = silindir("yag_basinc_sensoru_govde", 0.011, 0.035, (1.385, ME_Y + 0.08, 0.33), "X", M["sensor"], 16)
ybs_s = kutu("yag_basinc_sensoru_soket", (0.014, 0.018, 0.016), (1.409, ME_Y + 0.08, 0.33), M["atesleme"])
yag_basinc = grup("yag_basinc_sensoru", [ybs_a, ybs_g, ybs_s])
parca(yag_basinc, "Yağ basınç sensörü (müşürü)", "motor", patlatma=(0.30, 0.05, -0.05), ust=SISTEM["motor"])

# Alternatör (şarj dinamosu): bloğun emme tarafında altta, kasnağı triger ucunda (P0620)
ALT = Vector((0.97, ME_Y - 0.24, 0.33))
alt_govde = silindir("alternator_govde", 0.058, 0.11, tuple(ALT), "Y", M["motor"], 40, pah=0.008)
alt_nervur = [silindir(f"alternator_nervur_{i}", 0.061, 0.006, (ALT.x, ALT.y + dy, ALT.z), "Y", M["motor"], 40)
              for i, dy in enumerate((-0.03, 0.0, 0.03), start=1)]
alt_kasnak = silindir("alternator_kasnak", 0.028, 0.02, (ALT.x, ALT.y - 0.065, ALT.z), "Y", M["dokum"], 32, pah=0.003)
alt_uc = kutu("alternator_baglanti_ucu", (0.025, 0.025, 0.02), (ALT.x - 0.035, ALT.y + 0.03, ALT.z + 0.055),
              M["atesleme"], pah=0.003)
alternator = grup("alternator", [alt_govde] + alt_nervur + [alt_kasnak, alt_uc])
parca(alternator, "Alternatör (şarj dinamosu)", "elektrik", patlatma=(-0.22, -0.08, -0.06), ust=SISTEM["elektrik"])

# Motor kontrol ünitesi (ECU): motor bölmesinde torpido sacının önünde (P0606)
ecu_g = kutu("motor_kontrol_unitesi_govde", (0.035, 0.20, 0.15), (0.82, 0.45, 0.58), M["motor"], pah=0.006)
ecu_n = [kutu(f"motor_kontrol_unitesi_nervur_{i}", (0.012, 0.18, 0.006), (0.843, 0.45, 0.53 + 0.025 * i),
              M["motor"]) for i in range(5)]
ecu_s = kutu("motor_kontrol_unitesi_soket", (0.03, 0.09, 0.03), (0.82, 0.45, 0.67), M["atesleme"], pah=0.004)
ecu = grup("motor_kontrol_unitesi", [ecu_g] + ecu_n + [ecu_s])
parca(ecu, "Motor kontrol ünitesi (ECU)", "elektrik", patlatma=(-0.05, 0.25, 0.30), ust=SISTEM["elektrik"])

# Yakıt pompası: depo içinde, flanşı deponun üstünde; patlatılınca depodan çıkar (P0230)
yp_g = silindir("yakit_pompasi_govde", 0.035, 0.12, (-0.85, -0.25, 0.145), "Z", M["atesleme"], 32, pah=0.004)
yp_f = silindir("yakit_pompasi_flans", 0.055, 0.010, (-0.85, -0.25, 0.214), "Z", M["motor"], 40)
yp_s = kutu("yakit_pompasi_soket", (0.025, 0.02, 0.004), (-0.83, -0.25, 0.2165), M["sensor"])
yakit_pompasi = grup("yakit_pompasi", [yp_g, yp_f, yp_s])
parca(yakit_pompasi, "Yakıt pompası (depo içi)", "yakit_sistemi", patlatma=(0, 0, -0.04), ust=SISTEM["yakit_sistemi"])

bpy.context.view_layer.update()

# ---------------------------------------------------------------------------
# Kayıt ve dışa aktarım
# ---------------------------------------------------------------------------
sahne["parca_listesi"] = json.dumps(PARCALAR, ensure_ascii=False)
with open(os.path.join(CIKTI, "parcalar.json"), "w", encoding="utf-8") as f:
    json.dump({"model": "arac_modeli", "eksen": "Blender: +X ileri, +Y sol, +Z yukarı (dışa aktarımda Y-yukarı)",
               "parcalar": PARCALAR}, f, ensure_ascii=False, indent=2)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(CIKTI, "arac_modeli.blend"))

for ob in bpy.data.objects:
    ob.select_set(True)
bpy.ops.export_scene.gltf(filepath=os.path.join(CIKTI, "arac_modeli.glb"), export_format="GLB",
                          use_selection=True, export_extras=True, export_apply=True, export_yup=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(CIKTI, "arac_modeli.fbx"), use_selection=True,
                         use_custom_props=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         bake_space_transform=False, object_types={"EMPTY", "MESH"}, path_mode="AUTO")
print(f"Tamam: {len(PARCALAR)} parça, {sum(1 for o in bpy.data.objects if o.type == 'MESH')} ağ nesnesi")
