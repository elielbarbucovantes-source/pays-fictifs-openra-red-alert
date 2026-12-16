"""Gâteau de Hobie (unité troll, tous les pays) : gâteau à deux étages sur un plat, crème rose,
cerises et bougies allumées. Quatre images : entier, puis 3/4, 1/2 et 1/4 (parts mangées).

Hobie elle-même est un fantassin : voir le kit « hobie » de modeles/infanterie.py.
"""
import math
from rendu3d import Mat, Mesh, prism, sphere, tube, ngon

PLAT = Mat((226, 228, 232), spec=0.6, shine=30)
GENOISE = Mat((196, 132, 64), spec=0.1)
CREME = Mat((236, 96, 150), spec=0.35, shine=20)
CREME_BLANCHE = Mat((250, 246, 236), spec=0.35, shine=20)
CERISE = Mat((196, 20, 36), spec=0.7, shine=30)
BOUGIE = Mat((120, 190, 240), spec=0.3)
FLAMME = Mat((255, 214, 90), emit=True)

PARTS = (1.0, 0.75, 0.5, 0.25)
A0 = 0.0             # la part entamée est tournée vers la caméra


def _part(r, frac, n=28):
    """Polygone d'une part de disque de rayon r (frac du tour) ; disque entier si frac = 1."""
    if frac >= 1.0:
        return ngon(0.0, 0.0, r, n)
    a0 = math.radians(A0)           # la part entamée se voit côté caméra
    k = max(3, int(n * frac))
    pts = [(0.0, 0.0)]
    for i in range(k + 1):
        a = a0 + 2 * math.pi * frac * i / k
        pts.append((r * math.cos(a), r * math.sin(a)))
    return pts


def _dans(angle, frac):
    if frac >= 1.0:
        return True
    a = (math.degrees(angle) - A0) % 360.0
    return a <= 360.0 * frac - 8.0


def gateau(frac=1.0):
    m = Mesh()
    m.add(prism(ngon(0.0, 0.0, 8.6, 28), 0.0, 0.5, PLAT, bevel=0.2))
    # étage du bas
    m.add(prism(_part(7.4, frac), 0.6, 3.8, GENOISE))
    m.add(prism(_part(7.6, frac), 2.2, 2.7, CREME))                     # crème entre les couches
    m.add(prism(_part(7.7, frac), 3.8, 4.5, CREME, bevel=0.3))
    # étage du haut
    m.add(prism(_part(4.6, frac), 4.5, 7.2, GENOISE))
    m.add(prism(_part(4.8, frac), 7.2, 7.9, CREME_BLANCHE, bevel=0.3))
    # cerises en couronne sur l'étage du bas
    for i in range(10):
        a = 2 * math.pi * i / 10
        if _dans(a, frac):
            m.add(sphere((6.1 * math.cos(a), 6.1 * math.sin(a), 4.9), 0.65, CERISE, seg=6, rings=3))
    # bougies sur le dessus
    for i in range(5):
        a = 2 * math.pi * i / 5 + 0.3
        if _dans(a, frac):
            x, y = 2.8 * math.cos(a), 2.8 * math.sin(a)
            m.add(tube((x, y, 7.9), (x, y, 10.2), 0.3, mat=BOUGIE, seg=5))
            m.add(sphere((x, y, 10.8), 0.45, FLAMME, seg=5, rings=3, sz=1.5))
    return m
