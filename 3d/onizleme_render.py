"""
arac_modeli.blend dosyasından önizleme görüntüleri üretir (Cycles, CPU).
Kullanım: python onizleme_render.py [genel|motor|patlatilmis|vurgu|hepsi] [ornek_sayisi]
Çıktılar: onizleme/*.png
"""
import bpy
import json
import math
import os
import sys
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

KLASOR = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(KLASOR, "onizleme")
os.makedirs(CIKTI, exist_ok=True)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
HEDEF = argv[0] if argv else "hepsi"
ORNEK = int(argv[1]) if len(argv) > 1 else 64
GEN, YUK = 1600, 900


def ac():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(KLASOR, "arac_modeli.blend"))
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = ORNEK
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 6
    s.cycles.transparent_max_bounces = 24
    s.cycles.transmission_bounces = 2
    s.render.resolution_x, s.render.resolution_y = GEN, YUK
    s.render.film_transparent = False
    s.view_settings.view_transform = "AgX"
    s.render.resolution_percentage = int(os.environ.get("YUZDE", "100"))
    w = bpy.data.worlds.new("dunya")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.035, 0.040, 0.050, 1)
    bg.inputs["Strength"].default_value = 1.0
    s.world = w
    # Zemin
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
    zemin = bpy.context.active_object
    zemin.name = "_zemin"
    zm = bpy.data.materials.new("_zemin")
    zm.use_nodes = True
    p = zm.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (0.10, 0.11, 0.13, 1)
    p.inputs["Roughness"].default_value = 0.55
    zemin.data.materials.append(zm)
    # Işıklar
    gunes = bpy.data.lights.new("_gunes", "SUN")
    gunes.energy = 2.2
    gunes.angle = math.radians(8)
    g = bpy.data.objects.new("_gunes", gunes)
    s.collection.objects.link(g)
    g.rotation_euler = (math.radians(40), math.radians(-10), math.radians(-135))
    alan = bpy.data.lights.new("_alan", "AREA")
    alan.energy = 900
    alan.size = 6
    a = bpy.data.objects.new("_alan", alan)
    s.collection.objects.link(a)
    a.location = (1.5, 2.5, 5.0)
    a.rotation_euler = (math.radians(20), 0, math.radians(150))
    arka = bpy.data.lights.new("_arka", "AREA")
    arka.energy = 700
    arka.size = 4
    arka.color = (0.75, 0.85, 1.0)
    r = bpy.data.objects.new("_arka", arka)
    s.collection.objects.link(r)
    r.location = (-4.0, -2.5, 2.5)
    r.rotation_euler = Vector((4.0, 2.5, -1.8)).to_track_quat("Z", "Y").to_euler()
    rontgen()
    return s


def rontgen():
    """Gövdeye kenarları parlayan saydam cam görünümü (yalnızca önizleme için)."""
    m = bpy.data.materials.new("_rontgen")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    cikis = N("ShaderNodeOutputMaterial")
    karis = N("ShaderNodeMixShader")
    saydam = N("ShaderNodeBsdfTransparent")
    parlak = N("ShaderNodeBsdfGlossy")
    parlak.inputs["Roughness"].default_value = 0.06
    parlak.inputs["Color"].default_value = (0.75, 0.88, 1.0, 1)
    isik = N("ShaderNodeEmission")
    isik.inputs["Color"].default_value = (0.32, 0.62, 1.0, 1)
    isik.inputs["Strength"].default_value = 1.4
    topla = N("ShaderNodeAddShader")
    katman = N("ShaderNodeLayerWeight")
    katman.inputs["Blend"].default_value = 0.25
    rampa = N("ShaderNodeValToRGB")
    rampa.color_ramp.elements[0].position = 0.25
    rampa.color_ramp.elements[0].color = (0.035, 0.035, 0.035, 1)
    rampa.color_ramp.elements[1].position = 1.0
    rampa.color_ramp.elements[1].color = (0.75, 0.75, 0.75, 1)
    geo = N("ShaderNodeNewGeometry")
    ters = N("ShaderNodeMath"); ters.operation = "SUBTRACT"; ters.inputs[0].default_value = 1.0
    carp = N("ShaderNodeMath"); carp.operation = "MULTIPLY"
    L = nt.links.new
    L(katman.outputs["Facing"], rampa.inputs["Fac"])
    L(geo.outputs["Backfacing"], ters.inputs[1])
    L(rampa.outputs["Color"], carp.inputs[0])
    L(ters.outputs[0], carp.inputs[1])
    L(carp.outputs[0], karis.inputs["Fac"])
    L(parlak.outputs["BSDF"], topla.inputs[0])
    L(isik.outputs["Emission"], topla.inputs[1])
    L(saydam.outputs["BSDF"], karis.inputs[1])
    L(topla.outputs["Shader"], karis.inputs[2])
    L(karis.outputs["Shader"], cikis.inputs["Surface"])
    for ad in ["kaporta", "camlar", "torpido_saci"]:
        ob = bpy.data.objects[ad]
        ob.data.materials.clear()
        ob.data.materials.append(m)
        ob.visible_shadow = False


def kamera(s, konum, hedef, odak=40):
    cam = bpy.data.cameras.new("_kamera")
    cam.lens = odak
    ob = bpy.data.objects.new("_kamera", cam)
    s.collection.objects.link(ob)
    ob.location = konum
    yon = Vector(hedef) - Vector(konum)
    ob.rotation_euler = yon.to_track_quat("-Z", "Y").to_euler()
    s.camera = ob
    return ob


def render(s, ad):
    s.render.filepath = os.path.join(CIKTI, ad + ".png")
    bpy.ops.render.render(write_still=True)
    print("render:", s.render.filepath)


def gizle(ob, deger=True):
    ob.hide_render = deger
    for c in ob.children_recursive:
        c.hide_render = deger


def merkez(ob):
    nok = []
    for c in [ob] + list(ob.children_recursive):
        if c.type == "MESH":
            nok += [c.matrix_world @ Vector(k) for k in c.bound_box]
    return sum(nok, Vector()) / len(nok) if nok else ob.matrix_world.translation


def vurgu_malzemesi():
    m = bpy.data.materials.new("_vurgu")
    m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (1.0, 0.10, 0.05, 1)
    p.inputs["Emission Color"].default_value = (1.0, 0.12, 0.05, 1)
    p.inputs["Emission Strength"].default_value = 2.2
    return m


def malzeme_degistir(ob, mat):
    for c in [ob] + list(ob.children_recursive):
        if c.type == "MESH":
            c.data.materials.clear()
            c.data.materials.append(mat)


def saydamlastir(ob, alfa=0.15):
    for c in [ob] + list(ob.children_recursive):
        if c.type == "MESH":
            for i, m in enumerate(c.data.materials):
                k = m.copy()
                k.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = alfa
                c.data.materials[i] = k


def genel():
    s = ac()
    kamera(s, (4.6, 3.9, 2.4), (0.15, 0.0, 0.55), 38)
    render(s, "1_genel_gorunum")


def motor():
    s = ac()
    kamera(s, (2.55, 1.75, 1.75), (1.18, -0.05, 0.52), 34)
    render(s, "2_motor_bolmesi")


ETIKETLER = [
    ("aku", "Akü"), ("termostat", "Termostat"), ("radyator", "Radyatör"),
    ("atesleme_bobini", "Ateşleme bobinleri"), ("buji_1", "Buji (1. silindir)"),
    ("supap_kapagi", "Supap kapağı"), ("silindir_kapagi", "Silindir kapağı"), ("motor_blogu", "Motor bloğu"),
    ("karter", "Karter"), ("emme_manifoldu", "Emme manifoldu"), ("gaz_kelebegi", "Gaz kelebeği"),
    ("maf_sensoru", "MAF sensörü"), ("emme_havasi_sicaklik_sensoru", "Emme havası sıcaklık sensörü"),
    ("hava_filtresi_kutusu", "Hava filtresi"), ("egzoz_manifoldu", "Egzoz manifoldu"),
    ("oksijen_sensoru_on", "Oksijen sensörü (ön)"), ("katalizor", "Katalizör"),
    ("sanziman", "Şanzıman"), ("hiz_sensoru", "Hız sensörü"),
    ("yakit_enjektorleri", "Yakıt enjektörleri"), ("egr_valfi", "EGR valfi"),
]


def patlatilmis():
    s = ac()
    gizle(bpy.data.objects["govde"])
    for ad in ["susturucu", "egzoz_borusu", "yakit_deposu", "aks_sol", "aks_sag", "oksijen_sensoru_arka", "evap_kanisteri"]:
        gizle(bpy.data.objects[ad])
    for ob in bpy.data.objects:
        if "patlatma" in ob.keys() and ob.parent is not None and ob.parent.parent is not None \
                and ob.parent.parent.name == "arac":
            k = Vector(ob["patlatma"]) * 1.35
            if ob.name in ("radyator", "fan"):
                k *= 1.25
            ob.location = ob.location + k
    bpy.data.objects["arac"].location.z += 0.42
    bpy.context.view_layer.update()
    cam = kamera(s, (3.45, -2.75, 3.05), (1.22, 0.02, 0.88), 32)
    render(s, "3_patlatilmis_gorunum_ham")
    noktalar = []
    for ad, etiket in ETIKETLER:
        p = world_to_camera_view(s, cam, merkez(bpy.data.objects[ad]))
        noktalar.append((etiket, p.x, 1 - p.y))
    with open(os.path.join(CIKTI, "_etiketler.json"), "w", encoding="utf-8") as f:
        json.dump(noktalar, f, ensure_ascii=False)


def vurgu():
    s = ac()
    malzeme_degistir(bpy.data.objects["buji_1"], vurgu_malzemesi())
    saydamlastir(bpy.data.objects["atesleme_bobini_1"], 0.12)
    for ad in ["kaporta", "camlar"]:
        gizle(bpy.data.objects[ad])
    kamera(s, (1.95, -1.25, 1.45), (1.20, -0.25, 0.72), 50)
    render(s, "4_vurgu_P0301_buji_1")


def vurgu_kat():
    s = ac()
    malzeme_degistir(bpy.data.objects["katalizor"], vurgu_malzemesi())
    r = bpy.data.objects["kaporta"].data.materials[0]
    for ad in ["sasi", "motor_alt_cercevesi"]:
        ob = bpy.data.objects[ad]
        ob.data.materials.clear()
        ob.data.materials.append(r)
        ob.visible_shadow = False
    kamera(s, (0.10, -2.75, 1.15), (0.66, 0.0, 0.18), 38)
    render(s, "5_vurgu_P0420_katalizor")


ISLER = {"genel": genel, "motor": motor, "patlatilmis": patlatilmis, "vurgu": vurgu, "vurgu_kat": vurgu_kat}
for ad, f in ISLER.items():
    if HEDEF in (ad, "hepsi"):
        f()
