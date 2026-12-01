"""Dalles de béton de l'ingénieur CPC (mods/fictifs/bits/beton.cpc.png).

81 images de 24 × 24 en RGBA (indépendantes de la palette du jeu de tuiles), une par
combinaison de voisins. Chaque côté a 3 états : 0 = dalle voisine (joint de dilatation),
1 = terre (bordure), 2 = eau ou pont (quai : margelle, ligne de sécurité jaune, bitte
d'amarrage, mur de quai). Image = nord + 3 × est + 9 × sud + 27 × ouest.
Usage : python3 tools/beton_cpc.py
"""
import math
import os
from PIL import Image, PngImagePlugin

T = 24
BITS = os.path.join(os.path.dirname(__file__), "..", "mods", "fictifs", "bits")

BETON = (136, 134, 126)
JOINT = (104, 102, 96)
BORDURE = (96, 94, 88)
MARGELLE = (176, 174, 164)
MUR = (82, 80, 76)
MUR_OMBRE = (60, 62, 64)
FLOTTAISON = (44, 54, 64)
JAUNE = (196, 164, 44)
BITTE = (46, 46, 48)
BITTE_REFLET = (120, 120, 124)


def bruit(x, y, k=0):
    v = math.sin(x * 12.9898 + y * 78.233 + k * 37.719) * 43758.5453
    return v - math.floor(v)


def teinte(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c) + (255,)


def tuile(n, e, s, w):
    img = Image.new("RGBA", (T, T))
    px = img.load()

    # Dalle : béton légèrement granuleux (même grain sur toutes les images : pas de couture).
    for y in range(T):
        for x in range(T):
            r = bruit(x, y)
            k = 0.94 + 0.10 * r
            if bruit(y, x, 3) > 0.97:
                k = 0.78  # gravillon sombre
            elif bruit(x, y, 5) > 0.985:
                k = 1.12  # gravillon clair
            px[x, y] = teinte(BETON, k)

    # Joints entre dalles (une seule ligne par côté partagé : nord et ouest).
    if n == 0:
        for x in range(T):
            px[x, 0] = teinte(JOINT, 0.97 + 0.06 * bruit(x, 0, 9))
    if w == 0:
        for y in range(T):
            px[0, y] = teinte(JOINT, 0.97 + 0.06 * bruit(0, y, 9))

    # Bordure contre la terre : arête sombre et liseré clair (lumière du nord-ouest).
    def bordure(cote):
        for i in range(T):
            if cote == "n":
                px[i, 0] = teinte(BORDURE, 1)
                px[i, 1] = teinte(MARGELLE, 0.92)
            elif cote == "s":
                px[i, T - 1] = teinte(BORDURE, 0.9)
            elif cote == "w":
                px[0, i] = teinte(BORDURE, 1)
                px[1, i] = teinte(MARGELLE, 0.92)
            elif cote == "e":
                px[T - 1, i] = teinte(BORDURE, 0.9)

    for cote, etat in (("n", n), ("e", e), ("s", s), ("w", w)):
        if etat == 1:
            bordure(cote)

    eau = {"n": n == 2, "e": e == 2, "s": s == 2, "w": w == 2}

    # Quai, 1re passe : ligne de sécurité jaune (tirets) à 4 pixels du bord.
    for i in range(T):
        tiret = (i // 3) % 2 == 0
        if not tiret:
            continue
        if eau["n"] and 4 <= i < T - 4 + (0 if eau["e"] else 4):
            px[i, 4] = teinte(JAUNE, 1)
        if eau["s"] and (0 if not eau["w"] else 4) <= i < T - (4 if eau["e"] else 0):
            px[i, T - 7] = teinte(JAUNE, 1)
        if eau["w"] and (0 if not eau["n"] else 5) <= i < T - (7 if eau["s"] else 0):
            px[4, i] = teinte(JAUNE, 1)
        if eau["e"] and (0 if not eau["n"] else 5) <= i < T - (7 if eau["s"] else 0):
            px[T - 5, i] = teinte(JAUNE, 1)

    # Quai, 2e passe : margelle claire le long de l'eau.
    for i in range(T):
        if eau["n"]:
            px[i, 1] = teinte(MARGELLE, 1.0)
            px[i, 2] = teinte(MARGELLE, 0.95)
        if eau["w"]:
            px[1, i] = teinte(MARGELLE, 1.0)
            px[2, i] = teinte(MARGELLE, 0.95)
        if eau["e"]:
            px[T - 3, i] = teinte(MARGELLE, 0.95)
            px[T - 2, i] = teinte(MARGELLE, 0.9)
        if eau["s"]:
            px[i, T - 6] = teinte(MARGELLE, 1.0)
            px[i, T - 5] = teinte(MARGELLE, 0.95)

    # Quai, 3e passe : murs. Le mur sud se voit de face (vue de trois quarts) ; ailleurs, une arête.
    for i in range(T):
        if eau["n"]:
            px[i, 0] = teinte(MUR_OMBRE, 1)
        if eau["w"]:
            px[0, i] = teinte(MUR_OMBRE, 1)
        if eau["e"]:
            px[T - 1, i] = teinte(MUR_OMBRE, 1)
        if eau["s"]:
            for y in (T - 4, T - 3):
                k = 0.9 + 0.2 * bruit(i, y, 11)
                px[i, y] = teinte(MUR, k)
            px[i, T - 2] = teinte(MUR_OMBRE, 1)
            px[i, T - 1] = teinte(FLOTTAISON, 0.9 + 0.2 * bruit(i, 0, 13))

    # Pour le mur sud, l'arête des côtés est et ouest descend jusqu'à l'eau.
    if eau["s"]:
        for y in range(T - 4, T):
            if eau["w"]:
                px[0, y] = teinte(MUR_OMBRE, 1)
            if eau["e"]:
                px[T - 1, y] = teinte(MUR_OMBRE, 1)

    # Bittes d'amarrage, au milieu de chaque quai.
    def bitte(x, y):
        for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
            px[x + dx, y + dy] = teinte(BITTE, 1)
        px[x, y] = teinte(BITTE_REFLET, 1)

    if eau["n"]:
        bitte(11, 2)
    if eau["s"]:
        bitte(11, T - 7)
    if eau["w"]:
        bitte(2, 11)
    if eau["e"]:
        bitte(T - 4, 11)

    return img


def main():
    frames = []
    for i in range(81):
        n, e, s, w = i % 3, (i // 3) % 3, (i // 9) % 3, (i // 27) % 3
        frames.append(tuile(n, e, s, w))

    sheet = Image.new("RGBA", (T * len(frames), T), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        sheet.paste(f, (i * T, 0))

    info = PngImagePlugin.PngInfo()
    info.add_text("FrameSize", f"{T},{T}")
    info.add_text("FrameAmount", str(len(frames)))
    sheet.save(os.path.join(BITS, "beton.cpc.png"), pnginfo=info)

    # Aperçu (non utilisé par le jeu) : un petit port.
    carte = [
        "~~~~~~~~~~",
        "~~BBBBB~~~",
        "~~BBBBBB~~",
        "GGBBB~BB~~",
        "GGBBBBBB~~",
        "GGGGBBB~~~",
        "~~~~~~~~~~",
    ]
    apercu = Image.new("RGBA", (T * 10, T * 7), (60, 92, 140, 255))
    for y, ligne in enumerate(carte):
        for x, c in enumerate(ligne):
            if c == "G":
                apercu.paste((52, 84, 44, 255), (x * T, y * T, x * T + T, y * T + T))
            if c != "B":
                continue

            def etat(dx, dy):
                xx, yy = x + dx, y + dy
                if not (0 <= yy < len(carte) and 0 <= xx < len(carte[0])):
                    return 0
                v = carte[yy][xx]
                return 0 if v == "B" else (1 if v == "G" else 2)

            idx = etat(0, -1) + 3 * etat(1, 0) + 9 * etat(0, 1) + 27 * etat(-1, 0)
            apercu.paste(frames[idx], (x * T, y * T))
    apercu.resize((T * 10 * 3, T * 7 * 3), Image.NEAREST).save(os.path.join(os.path.dirname(__file__), "apercu-beton-cpc.png"))
    print("beton.cpc.png : 81 tuiles")


if __name__ == "__main__":
    main()
