"""Icônes des pouvoirs du Fétichistan (64 × 48, IconImage: fetichistan-powers).
Usage : python3 tools/icones_fetichistan.py"""
import math
from sprites import canvas, shrink, to_indexed, save, SS
from drapeaux import WHITE, GOLD, LAGON

S = SS
CHAIR = (200, 140, 108)
ONGLE = (236, 204, 194)


def fond(bg):
    return canvas(64, 48, bg + (255,))


def fini(im, d):
    d.rectangle([0, 0, 64 * S - 1, 48 * S - 1], outline=GOLD + (255,), width=2 * S)
    return shrink(im, 64, 48)


def p(x, y):
    return (x * S, y * S)


def empreinte(d, cx, cy, k=1.0, col=GOLD):
    """Empreinte de pied droit, orteils vers le haut."""
    d.ellipse([p(cx - 5 * k, cy - 6 * k), p(cx + 5 * k, cy + 6 * k)], fill=col + (255,))
    d.ellipse([p(cx - 3.6 * k, cy + 3 * k), p(cx + 3.6 * k, cy + 11 * k)], fill=col + (255,))
    for x, y, r in ((-3.4, -8.6, 2.0), (0.0, -10.0, 1.5), (2.6, -9.6, 1.3), (4.6, -8.2, 1.2), (6.2, -6.2, 1.0)):
        d.ellipse([p(cx + (x - r) * k, cy + (y - r) * k), p(cx + (x + r) * k, cy + (y + r) * k)], fill=col + (255,))


def icon_frappe():
    """Frappe balistique : trois missiles-orteils qui plongent."""
    im, d = fond((40, 52, 70))
    for k, (x, y) in enumerate(((16, 10), (32, 16), (48, 8))):
        d.polygon([p(x - 3, y - 6), p(x + 3, y - 6), p(x + 3, y + 10), p(x, y + 15), p(x - 3, y + 10)], fill=CHAIR + (255,))
        d.ellipse([p(x - 2, y + 6), p(x + 2, y + 12)], fill=ONGLE + (255,))
        d.polygon([p(x - 2, y - 6), p(x + 2, y - 6), p(x, y - 13)], fill=(250, 190, 80, 255))
    d.ellipse([p(10, 36), p(54, 46)], fill=(230, 120, 40, 255))
    d.ellipse([p(20, 38), p(44, 44)], fill=(255, 220, 120, 255))
    return fini(im, d)


def icon_secret():
    """Secret bancaire : un coffre ouvert d'où s'envolent des pièces vers un pied d'or."""
    im, d = fond((30, 60, 70))
    d.rectangle([p(8, 22), p(30, 42)], fill=(120, 124, 130, 255), outline=(40, 40, 44, 255), width=S)
    d.ellipse([p(14, 27), p(24, 37)], outline=(40, 40, 44, 255), width=S)
    d.line([p(19, 27), p(19, 37)], fill=(40, 40, 44, 255), width=S)
    for x, y in ((30, 18), (36, 13), (42, 20), (34, 26)):
        d.ellipse([p(x - 3, y - 3), p(x + 3, y + 3)], fill=GOLD + (255,), outline=(150, 110, 20, 255), width=S)
    empreinte(d, 52, 28, 1.0)
    return fini(im, d)


def icon_reseau():
    """Réseau FIRO : un œil dont la pupille est une empreinte de pied, entouré d'ondes radar."""
    im, d = fond((20, 30, 46))
    for r in (20, 15):
        d.arc([p(32 - r, 24 - r * 0.7), p(32 + r, 24 + r * 0.7)], 200, 340, fill=LAGON + (255,), width=S)
        d.arc([p(32 - r, 24 - r * 0.7), p(32 + r, 24 + r * 0.7)], 20, 160, fill=LAGON + (255,), width=S)
    d.ellipse([p(18, 16), p(46, 32)], fill=WHITE + (255,))
    d.ellipse([p(25, 16), p(39, 32)], fill=LAGON + (255,))
    empreinte(d, 32, 25, 0.42, col=(16, 16, 20))
    return fini(im, d)


def icon_grand_pied():
    """Le Grand Pied : un pied géant qui descend des nuages sur une base minuscule."""
    im, d = fond((60, 80, 110))
    for x, y, r in ((10, 6, 7), (20, 4, 8), (44, 5, 8), (54, 7, 7)):
        d.ellipse([p(x - r, y - r * 0.6), p(x + r, y + r * 0.6)], fill=(230, 232, 236, 255))
    d.rectangle([p(26, 0), p(38, 12)], fill=CHAIR + (255,))
    d.ellipse([p(18, 10), p(46, 30)], fill=CHAIR + (255,))
    for x, r in ((21, 3.2), (27, 2.6), (32, 2.3), (37, 2.1), (41.5, 1.8)):
        d.ellipse([p(x - r, 26 - r), p(x + r, 26 + r + 1)], fill=CHAIR + (255,))
        d.ellipse([p(x - r * 0.5, 26), p(x + r * 0.5, 26 + r)], fill=ONGLE + (255,))
    d.rectangle([p(4, 42), p(60, 46)], fill=(80, 110, 60, 255))
    for x in (14, 30, 46):
        d.rectangle([p(x, 38), p(x + 5, 42)], fill=(150, 150, 146, 255))
    return fini(im, d)


if __name__ == "__main__":
    for name, fn in (("frappe.balistiqueicon", icon_frappe), ("secret.bancaireicon", icon_secret),
                     ("reseau.firoicon", icon_reseau), ("grand.piedicon", icon_grand_pied)):
        save(to_indexed([fn()], 64, 48), name, 64, 48, 1)
    print("4 icônes")
