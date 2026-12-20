#!/usr/bin/env python3
"""Icône du bouton « Diplomatie » (cessez-le-feu, vente d'énergie) en haut à gauche en partie.

Produit mods/fictifs/uibits/diplomatie.png, -2x, -3x : trois icônes de 24×24 côte à côte
(normale, désactivée, alerte : proposition en attente), planche en puissance de deux.
"""
import os
from PIL import Image, ImageDraw

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.join(ICI, "..", "mods", "fictifs", "uibits")
TAILLE = 24
SURECHANTILLON = 8


def icone(echelle, etat):
    s = echelle * SURECHANTILLON
    im = Image.new("RGBA", (TAILLE * s, TAILLE * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    gris = etat == "desactive"
    hampe = (110, 110, 110, 255) if gris else (150, 100, 50, 255)
    drapeau = (170, 170, 170, 255) if gris else (250, 250, 245, 255)
    contour = (60, 60, 60, 255) if gris else (40, 40, 40, 255)
    d.rectangle([4 * s, 2 * s, 5.6 * s, 22 * s], fill=hampe, outline=contour, width=max(1, int(0.5 * s)))
    pts = [(5.6, 3), (12, 2), (17, 4.5), (21, 3.5), (21, 12.5), (16, 14), (11, 11.5), (5.6, 12.5)]
    d.polygon([(x * s, y * s) for x, y in pts], fill=drapeau, outline=contour, width=max(1, int(0.8 * s)))
    if etat == "alerte":
        d.ellipse([14 * s, 13 * s, 23.5 * s, 22.5 * s], fill=(220, 30, 30, 255), outline=(60, 0, 0, 255), width=max(1, int(0.6 * s)))
        d.rectangle([18.2 * s, 14.8 * s, 19.4 * s, 19 * s], fill=(255, 255, 255, 255))
        d.rectangle([18.2 * s, 19.8 * s, 19.4 * s, 21 * s], fill=(255, 255, 255, 255))
    return im.resize((TAILLE * echelle, TAILLE * echelle), Image.LANCZOS)


def puissance_de_deux(n):
    p = 1
    while p < n:
        p *= 2
    return p


def main():
    for echelle, suffixe in ((1, ""), (2, "-2x"), (3, "-3x")):
        taille = (puissance_de_deux(3 * TAILLE * echelle), puissance_de_deux(TAILLE * echelle))
        planche = Image.new("RGBA", taille, (0, 0, 0, 0))
        for k, etat in enumerate(("normal", "desactive", "alerte")):
            planche.paste(icone(echelle, etat), (k * TAILLE * echelle, 0))
        planche.save(os.path.join(SORTIE, "diplomatie%s.png" % suffixe))


if __name__ == "__main__":
    main()
