"""Patlatılmış görünüm render'ına Türkçe parça etiketlerini çizer."""
import json
import os
import sys
from PIL import Image, ImageDraw, ImageFont

K = os.path.join(os.path.dirname(os.path.abspath(__file__)), "onizleme")
GIZLE = set(sys.argv[1:])  # görünmeyen parçaların etiketlerini atla

img = Image.open(os.path.join(K, "3_patlatilmis_gorunum_ham.png")).convert("RGBA")
W, H = img.size
ust = Image.new("RGBA", img.size, (0, 0, 0, 0))
d = ImageDraw.Draw(ust)
font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 22)
baslik = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 30)

noktalar = [(e, x * W, y * H) for e, x, y in json.load(open(os.path.join(K, "_etiketler.json"), encoding="utf-8"))
            if e not in GIZLE]
sol = sorted([n for n in noktalar if n[1] < W * 0.50], key=lambda n: n[2])
sag = sorted([n for n in noktalar if n[1] >= W * 0.50], key=lambda n: n[2])


def yerlestir(liste, ust_sinir=110, aralik=46):
    ys, son = [], ust_sinir - aralik
    for _, _, y in liste:
        y2 = max(y, son + aralik)
        ys.append(y2)
        son = y2
    # alta taşarsa yukarı kaydır
    tasma = son - (H - 40)
    if tasma > 0:
        ys = [y - tasma for y in ys]
    return ys


for liste, taraf in ((sol, "sol"), (sag, "sag")):
    for (etiket, px, py), ly in zip(liste, yerlestir(liste)):
        tw = d.textlength(etiket, font=font)
        if taraf == "sol":
            kx = 40
            ux = kx + tw + 16
        else:
            kx = W - 40 - tw - 16
            ux = kx
        d.line([(ux, ly), (px, py)], fill=(255, 255, 255, 170), width=2)
        d.ellipse([px - 5, py - 5, px + 5, py + 5], fill=(255, 196, 64, 255))
        d.rounded_rectangle([kx, ly - 17, kx + tw + 16, ly + 17], 8, fill=(10, 14, 22, 200),
                            outline=(255, 255, 255, 60))
        d.text((kx + 8, ly - 13), etiket, font=font, fill=(255, 255, 255, 255))

d.text((40, 30), "Motor bölmesi — patlatılmış görünüm", font=baslik, fill=(255, 255, 255, 235))
Image.alpha_composite(img, ust).convert("RGB").save(os.path.join(K, "3_patlatilmis_gorunum.png"))
print("tamam", len(noktalar), "etiket")
