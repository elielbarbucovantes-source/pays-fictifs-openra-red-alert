#!/usr/bin/env python3
"""Sprites de la diplomatie (common/diplomatie.yaml) dans mods/fictifs/bits/ :

- ambassade.png : bâtiment 2x2 (48x48) — 4 images normales (drapeau au vent),
  4 endommagées, 8 de construction ;
- ambassadeicon.png, ambassadeuricon.png : icônes 64x48.

Usage : python3 tools/ambassade.py
"""
from PIL import Image
from sprites import canvas, shrink, to_indexed, save, SS
from reseau_electrique import fond_icone

PIERRE = (214, 206, 186)
PIERRE_CLAIRE = (238, 232, 216)
PIERRE_SOMBRE = (150, 142, 124)
TOIT = (92, 104, 116)
PORTE = (74, 48, 30)
VITRE = (92, 140, 176)
SUIE = (34, 30, 28)
BLANC = (246, 246, 246)
AZUR = (40, 104, 190)


def drapeau(d, s, x, y, t):
    d.line([(x * s, y * s), (x * s, (y + 12) * s)], fill=(60, 60, 64, 255), width=s)
    v = (0, 0.8, 1.2, 0.6)[t % 4]
    d.polygon([(x * s, y * s), ((x + 5) * s, (y + v) * s), ((x + 10) * s, (y - v + 0.6) * s),
               ((x + 10) * s, (y - v + 6.6) * s), ((x + 5) * s, (y + v + 6) * s), (x * s, (y + 6) * s)],
              fill=AZUR + (255,))
    d.ellipse([(x + 3) * s, (y + 1.6) * s, (x + 7) * s, (y + 5) * s], fill=BLANC + (255,))


def ambassade_frame(t, damaged=False, build=None):
    im, d = canvas(48, 48)
    s = SS

    def r(x0, y0, x1, y1, c, a=255):
        d.rectangle([x0 * s, y0 * s, x1 * s - 1, y1 * s - 1], fill=c + (a,))

    r(5, 40, 47, 46, (20, 20, 20), 90)                      # ombre
    r(3, 21, 45, 42, PIERRE)                                # corps
    r(3, 21, 45, 22.5, PIERRE_CLAIRE)
    r(43, 21, 45, 42, PIERRE_SOMBRE)
    d.polygon([(3 * s, 21 * s), (7 * s, 14 * s), (41 * s, 14 * s), (45 * s, 21 * s)], fill=TOIT + (255,))
    for x in (5, 9, 35, 39):                                # fenêtres
        r(x, 25, x + 2.6, 30, VITRE if not damaged else SUIE)
        r(x, 33, x + 2.6, 38, VITRE if not damaged else SUIE)
    r(13, 20, 34, 24, PIERRE_CLAIRE)                        # portique
    d.polygon([(12 * s, 20 * s), (23.5 * s, 12 * s), (35 * s, 20 * s)], fill=PIERRE_CLAIRE + (255,),
              outline=PIERRE_SOMBRE + (255,))
    r(14, 24, 33, 41, PIERRE_SOMBRE)
    r(21, 29, 26, 41, PORTE)
    for x in (14, 18, 27, 31):                              # colonnes
        r(x, 24, x + 2.2, 41, BLANC)
        r(x + 1.6, 24, x + 2.2, 41, PIERRE)
    r(12, 41, 35, 43, PIERRE_CLAIRE)                        # marches
    r(10, 43, 37, 45, PIERRE)
    if damaged:
        for x, y, w in ((6, 15, 7), (30, 16, 9), (15, 34, 5), (36, 31, 6)):
            d.ellipse([x * s, y * s, (x + w) * s, (y + w * 0.7) * s], fill=SUIE + (255,))
    drapeau(d, s, 24, 1, t)
    im = shrink(im, 48, 48)
    if build is not None:
        masque = Image.new("L", (48, 48), 0)
        masque.paste(255, (0, int(48 * (1 - build)), 48, 48))
        im = Image.composite(im, Image.new("RGBA", (48, 48), (0, 0, 0, 0)), masque)
    return im


def icone_ambassade():
    im, _ = fond_icone()
    s = SS
    im.alpha_composite(ambassade_frame(1).resize((46 * s, 46 * s), Image.LANCZOS), (9 * s, 0))
    return shrink(im, 64, 48)


def icone_ambassadeur():
    im, d = fond_icone()
    s = SS
    noir, peau = (24, 24, 30, 255), (224, 180, 146, 255)
    d.polygon([(14 * s, 47 * s), (19 * s, 32 * s), (45 * s, 32 * s), (50 * s, 47 * s)], fill=noir)   # costume
    d.polygon([(27 * s, 31 * s), (37 * s, 31 * s), (32 * s, 46 * s)], fill=BLANC + (255,))
    d.polygon([(32 * s, 33 * s), (30 * s, 41 * s), (32 * s, 45 * s), (34 * s, 41 * s)], fill=(170, 30, 36, 255))
    d.line([(20 * s, 34 * s), (43 * s, 47 * s)], fill=AZUR + (255,), width=3 * s)                    # écharpe
    d.ellipse([25 * s, 14 * s, 39 * s, 33 * s], fill=peau)
    d.rectangle([24 * s, 5 * s, 40 * s, 15 * s], fill=noir)                                          # haut-de-forme
    d.rectangle([20 * s, 14 * s, 44 * s, 17 * s], fill=noir)
    d.rectangle([24 * s, 12 * s, 40 * s, 14 * s], fill=(170, 30, 36, 255))
    for x in (28, 34):
        d.ellipse([x * s, 20 * s, (x + 2) * s, 22 * s], fill=noir)
    d.line([(27 * s, 27 * s), (32 * s, 25.5 * s), (37 * s, 27 * s)], fill=(90, 90, 90, 255), width=2 * s)  # moustache
    return shrink(im, 64, 48)


if __name__ == "__main__":
    images = [ambassade_frame(t) for t in range(4)] + [ambassade_frame(t, damaged=True) for t in range(4)]
    images += [ambassade_frame(0, build=(k + 1) / 8) for k in range(8)]
    save(to_indexed(images, 48, 48), "ambassade", 48, 48, len(images))
    save(to_indexed([icone_ambassade()], 64, 48), "ambassadeicon", 64, 48, 1)
    save(to_indexed([icone_ambassadeur()], 64, 48), "ambassadeuricon", 64, 48, 1)
    print("ok")
