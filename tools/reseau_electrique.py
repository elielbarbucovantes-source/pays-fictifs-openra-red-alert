#!/usr/bin/env python3
"""Sprites du réseau électrique (common/reseau-electrique.yaml) dans mods/fictifs/bits/ :

- transformateur.png : poste de transformation 2x2 (48x48) — 4 images normales (arcs
  électriques), 4 endommagées, 8 de construction ;
- transformateuricon.png : icône 64x48 ;
- ligneht.png : pylône de ligne haute tension (24x24), 16 images selon les voisins
  (masque WithWallSpriteBody : 1 haut, 2 droite, 4 bas, 8 gauche) puis 16 endommagées ;
- lignehticon.png : icône 64x48.

Usage : python3 tools/reseau_electrique.py
"""
from PIL import Image
from sprites import canvas, shrink, to_indexed, save, SS

ACIER = (150, 156, 164)
ACIER_SOMBRE = (70, 74, 80)
ACIER_CLAIR = (200, 206, 212)
CABLE = (34, 34, 38)
ROUILLE = (120, 72, 40)
BETON = (112, 110, 104)
JAUNE = (236, 200, 40)
ARC = [(170, 220, 255), (230, 245, 255), (120, 190, 255), (200, 235, 255)]


def pylone_frame(mask, damaged=False):
    """Un pylône en treillis au centre de la case, câbles vers les voisins."""
    im, d = canvas(24, 24)
    s = SS
    c = 12 * s
    if mask == 0:
        mask = 2 | 8
    bras = {1: (c, c, c, 0), 2: (c, c, 24 * s, c), 4: (c, c, c, 24 * s), 8: (c, c, 0, c)}
    # Ombre portée des câbles puis câbles (deux conducteurs de part et d'autre de l'axe).
    for bit, (x0, y0, x1, y1) in bras.items():
        if mask & bit:
            for off in (-3, 3):
                if bit in (2, 8):
                    d.line([(x0, y0 + off * s + s), (x1, y1 + off * s + s)], fill=(20, 20, 20, 90), width=s)
                else:
                    d.line([(x0 + off * s + s, y0), (x1 + off * s + s, y1)], fill=(20, 20, 20, 90), width=s)
    for bit, (x0, y0, x1, y1) in bras.items():
        if mask & bit and not (damaged and bit == 4):
            for off in (-3, 3):
                if bit in (2, 8):
                    d.line([(x0, y0 + off * s), (x1, y1 + off * s)], fill=CABLE + (255,), width=s)
                else:
                    d.line([(x0 + off * s, y0), (x1 + off * s, y1)], fill=CABLE + (255,), width=s)
    # Pied du pylône (ombre) puis treillis vu de 3/4 : base large, sommet étroit, traverse.
    d.ellipse([7 * s, 15 * s, 18 * s, 20 * s], fill=(20, 20, 20, 110))
    corps = ROUILLE if damaged else ACIER
    pts = [(8 * s, 18 * s), (16 * s, 18 * s), (13.5 * s, 5 * s), (10.5 * s, 5 * s)]
    if damaged:
        pts = [(8 * s, 18 * s), (16 * s, 18 * s), (15 * s, 8 * s), (11 * s, 7 * s)]
    d.polygon(pts, outline=ACIER_SOMBRE + (255,), fill=None, width=s)
    d.line([pts[0], pts[2]], fill=corps + (255,), width=s)
    d.line([pts[1], pts[3]], fill=corps + (255,), width=s)
    d.line([(9 * s, 13 * s), (15 * s, 13 * s)], fill=corps + (255,), width=s)
    d.line([(6 * s, pts[3][1] + s), (18 * s, pts[2][1] + s)], fill=ACIER_CLAIR + (255,), width=s)  # traverse
    for x in (6, 18):                                                                            # isolateurs
        d.rectangle([(x - 0.7) * s, (pts[3][1] + s), (x + 0.7) * s, (pts[3][1] + 3 * s)], fill=(220, 220, 200, 255))
    if damaged:
        d.ellipse([15 * s, 16 * s, 20 * s, 20 * s], fill=(14, 14, 14, 200))
        d.line([(12 * s, 18 * s), (14 * s, 22 * s)], fill=CABLE + (255,), width=s)               # câble tombé
    return shrink(im, 24, 24)


def transformateur_frame(t, damaged=False, build=None):
    """Poste 2x2 : dalle, deux transformateurs à ailettes, portique et arcs électriques."""
    w = h = 48
    im, d = canvas(w, h)
    s = SS
    d.rectangle([1 * s, 12 * s, 47 * s, 47 * s], fill=BETON + (255,))
    d.rectangle([1 * s, 12 * s, 47 * s, 13 * s], fill=(150, 148, 140, 255))
    for x in range(3, 46, 6):                                                                    # clôture
        d.rectangle([x * s, 12 * s, (x + 1) * s, 16 * s], fill=ACIER_SOMBRE + (255,))
    d.line([(2 * s, 13 * s), (46 * s, 13 * s)], fill=ACIER_SOMBRE + (255,), width=s)
    cuve = (96, 110, 96) if not damaged else (80, 74, 62)
    for x0 in (4, 25):                                                                           # transformateurs
        d.rectangle([x0 * s, 24 * s, (x0 + 18) * s, 42 * s], fill=cuve + (255,))
        d.rectangle([x0 * s, 24 * s, (x0 + 18) * s, 26 * s], fill=(140, 156, 140, 255))
        for k in range(x0 + 2, x0 + 17, 3):                                                       # ailettes
            d.rectangle([k * s, 27 * s, (k + 1) * s, 41 * s], fill=(60, 70, 60, 255))
        for k in (x0 + 4, x0 + 9, x0 + 14):                                                       # traversées
            d.rectangle([k * s, 17 * s, (k + 1.5) * s, 24 * s], fill=(215, 210, 190, 255))
            for y in (18, 20, 22):
                d.rectangle([(k - 0.6) * s, y * s, (k + 2.1) * s, (y + 0.8) * s], fill=(170, 160, 140, 255))
        d.rectangle([(x0 + 6) * s, 32 * s, (x0 + 12) * s, 37 * s], fill=JAUNE + (255,))           # panneau danger
        d.polygon([((x0 + 9) * s, 32.6 * s), ((x0 + 8) * s, 35 * s), ((x0 + 10) * s, 34.4 * s), ((x0 + 9) * s, 36.6 * s)],
                  fill=(20, 20, 20, 255))
    d.rectangle([2 * s, 6 * s, 4 * s, 24 * s], fill=ACIER + (255,))                              # portique
    d.rectangle([44 * s, 6 * s, 46 * s, 24 * s], fill=ACIER + (255,))
    d.rectangle([2 * s, 6 * s, 46 * s, 8 * s], fill=ACIER_CLAIR + (255,))
    for k in (8, 14, 20, 29, 35, 41):
        d.line([(k * s, 8 * s), ((k + 0.5) * s, 17 * s)], fill=CABLE + (255,), width=s)
    if not damaged or t % 2 == 0:                                                                # arcs électriques
        col = ARC[t % 4]
        xa = [10, 31, 16, 37][t % 4]
        d.line([(xa * s, 16 * s), ((xa + 2) * s, 13 * s), ((xa + 1) * s, 11 * s), ((xa + 3) * s, 8.5 * s)],
               fill=col + (255,), width=s)
    if damaged:
        for x, y in ((8, 40), (30, 28), (40, 44)):
            d.ellipse([x * s, y * s, (x + 5) * s, (y + 4) * s], fill=(22, 20, 18, 255))
    im = shrink(im, w, h)
    if build is not None:
        cut = int(h * (1 - build))
        masque = Image.new("L", (w, h), 0)
        masque.paste(255, (0, cut, w, h))
        im = Image.composite(im, Image.new("RGBA", (w, h), (0, 0, 0, 0)), masque)
    return im


def fond_icone():
    im, d = canvas(64, 48, (40, 52, 70, 255))
    d.rectangle([0, 0, 64 * SS - 1, 48 * SS - 1], outline=(20, 20, 20, 255), width=2 * SS)
    return im, d


def eclair(d, x, y, s):
    d.polygon([((x + 4) * s, y * s), (x * s, (y + 9) * s), ((x + 3) * s, (y + 9) * s), ((x + 1) * s, (y + 16) * s),
               ((x + 7) * s, (y + 6) * s), ((x + 4) * s, (y + 6) * s), ((x + 6) * s, y * s)],
              fill=JAUNE + (255,), outline=(60, 40, 0, 255))


def icone_transformateur():
    im, d = fond_icone()
    s = SS
    poste = transformateur_frame(1).resize((48 * s, 48 * s), Image.LANCZOS)
    im.alpha_composite(poste, (14 * s, 0))
    eclair(d, 3, 4, s)
    return shrink(im, 64, 48)


def icone_ligneht():
    im, d = fond_icone()
    s = SS
    for mask, x, y in ((2 | 8, 2, 16), (2 | 8, 20, 16), (2 | 8, 38, 16)):
        seg = pylone_frame(mask).resize((22 * s, 22 * s), Image.LANCZOS)
        im.alpha_composite(seg, (x * s, y * s))
    eclair(d, 52, 2, s)
    return shrink(im, 64, 48)


if __name__ == "__main__":
    frames = [transformateur_frame(t) for t in range(4)]
    frames += [transformateur_frame(t, damaged=True) for t in range(4)]
    frames += [transformateur_frame(0, build=(k + 1) / 8) for k in range(8)]
    save(to_indexed(frames, 48, 48), "transformateur", 48, 48, len(frames))
    save(to_indexed([icone_transformateur()], 64, 48), "transformateuricon", 64, 48, 1)
    pylones = [pylone_frame(m) for m in range(16)] + [pylone_frame(m, damaged=True) for m in range(16)]
    save(to_indexed(pylones, 24, 24), "ligneht", 24, 24, len(pylones))
    save(to_indexed([icone_ligneht()], 64, 48), "lignehticon", 64, 48, 1)
    print("ok")
