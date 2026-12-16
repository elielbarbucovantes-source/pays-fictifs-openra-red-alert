"""Modèles 3D du Fétichistan : « Liberté, égalité, pied ». Tout ce qui peut être un pied est un pied :
caisses en forme de pied (orteils et ongles compris), tong, escarpin, sandale, chaussette ; bâtiments
ornés de pieds dorés. Couleurs nationales : bleu lagon et or.

Le pied de base (pied()) : +y vers les orteils, x vers l'extérieur (pied droit : gros orteil côté -x),
la plante posée sur z = z0.
"""
import math
import rendu3d as R
from rendu3d import Mesh, Mat, merge, prism, box, tube, sphere, rrect, ngon, panels, noise, combine, stripes
from modeles.communs import (blinde, chenilles, canon, antenne, roue, ACIER, ACIER_SOMBRE, GRILLE, CAOUTCHOUC,
                             VITRE, missile)

LAGON = (40, 178, 196)
OR = (232, 190, 64)
BLANC = (238, 236, 228)
CHAIR = Mat((188, 128, 98), spec=0.2, shine=14)
CHAIR_SOMBRE = Mat((176, 122, 90), spec=0.2)
ONGLE = Mat((226, 190, 180), spec=0.7, shine=30)
DORE = Mat(OR, spec=1.0, shine=40)
LAGON_M = Mat(LAGON, spec=0.5, shine=24)
BLANC_M = Mat(BLANC, spec=0.3)
MARBRE = Mat((224, 222, 212), spec=0.35, tex=noise(402, 0.05, 1.5))
MARBRE_SOMBRE = Mat((170, 168, 160), spec=0.25, tex=noise(403, 0.05, 1.5))
VERRE_F = Mat((40, 70, 96), spec=1.2, shine=50, tex=stripes(2.2, 0.8, axis=0))
VERRE_FV = Mat((40, 70, 96), spec=1.2, shine=50, tex=stripes(2.2, 0.8, axis=1))
LAMPE = Mat((255, 236, 150), emit=True)
BETON = Mat((170, 172, 166), spec=0.15, tex=combine(panels(6.0, 0.3, 0.88), noise(404, 0.05, 1.2)))
BETON_SOMBRE = Mat((110, 112, 108), spec=0.1, tex=combine(panels(6.0, 0.35, 0.86), noise(405, 0.06, 1.2)))


def peau_equipe(seed, step=4.0):
    return R.team(spec=0.35, tex=combine(panels(step, 0.3, 0.86), noise(seed, 0.04)))


# ---------------------------------------------------------------------------
# Le pied
# ---------------------------------------------------------------------------
# (position le long du pied, demi-largeur, hauteur, décalage vers l'intérieur), en fractions de L, W, H
_STATIONS = [(-0.50, 0.20, 0.30, 0.0), (-0.47, 0.31, 0.55, 0.0), (-0.36, 0.35, 0.80, 0.0), (-0.18, 0.37, 1.00, 0.02),
             (0.00, 0.42, 0.85, 0.04), (0.16, 0.48, 0.58, 0.04), (0.27, 0.50, 0.42, 0.03), (0.31, 0.48, 0.26, 0.02)]
# orteils : (x en W, avancée en L, rayon en W), du gros orteil au petit
_ORTEILS = [(-0.30, 0.165, 0.17), (-0.08, 0.15, 0.115), (0.10, 0.125, 0.105), (0.26, 0.095, 0.095), (0.39, 0.06, 0.085)]


def _anneau(y, hw, h, xc, z0, n=10):
    pts = [(xc + hw * math.cos(math.pi * k / n), y, z0 + h * math.sin(math.pi * k / n)) for k in range(n + 1)]
    return pts[::-1]


def pied(L, W, H, mat=None, z0=0.0, ongles=True, droit=True):
    """Pied nu : talon, voûte, cou-de-pied, cinq orteils et leurs ongles."""
    mat = mat or CHAIR
    m = Mesh()
    rings = [_anneau(s * L, hw * W, h * H, -xc * W, z0) for s, hw, h, xc in _STATIONS]
    m.add(R.loft(rings, mat))
    for x, av, r in _ORTEILS:
        x, r = x * W, r * W
        y = 0.31 * L + av * L * 0.75
        zc = z0 + r * 0.85
        m.add(tube((x, 0.26 * L, zc), (x, y, zc), r * 0.8, mat=mat, seg=8))
        m.add(sphere((x, y, zc), r, mat, seg=8, rings=4, sz=0.95))
        if ongles:
            m.add(sphere((x, y + r * 0.35, zc + r * 0.6), r * 0.45, ONGLE, seg=8, rings=3, sz=0.35))
    return m if droit else m.mirror_x()


def contour_pied(L, W, marge=0.0, n=6):
    """Contour vu de dessus (semelle, tong) : polygone dans le sens antihoraire."""
    gauche, droite = [], []
    for s, hw, h, xc in _STATIONS:
        gauche.append((-xc * W - hw * W - marge, s * L))
        droite.append((-xc * W + hw * W + marge, s * L))
    avant = []
    for k in range(n + 1):                                     # arrondi des orteils
        a = math.pi * k / n
        avant.append((0.02 * W + (0.5 * W + marge) * math.cos(a), 0.31 * L + (0.13 * L + marge) * math.sin(a)))
    return droite + avant[1:-1] + gauche[::-1]


def cheville(x, y, z, r, h, mat=None):
    return merge(tube((x, y, z), (x, y, z + h), r, r * 0.92, mat=mat or CHAIR, seg=10),
                 sphere((x, y, z + h * 0.1), r * 1.05, mat or CHAIR, seg=10, rings=4, sz=0.6))


def emblème(cx, cy, z, L, mat=None):
    """Pied doré à plat (empreinte), pour les toits et les façades."""
    return pied(L, L * 0.42, L * 0.06, mat=mat or DORE, ongles=False).move(cx, cy, z)


# ---------------------------------------------------------------------------
# Véhicules
# ---------------------------------------------------------------------------
def _chassis_roues(L, W, z, r, n=2, mat=None):
    m = Mesh()
    m.add(box(-W / 2 + 0.8, -L / 2, z, W / 2 - 0.8, L / 2, z + 1.4, mat or ACIER_SOMBRE, bevel=0.3))
    for i in range(n):
        y = -L / 2 + 2.0 + (L - 4.0) * i / max(1, n - 1)
        for s in (1, -1):
            m.add(roue(s * (W / 2 - 0.9), y, r, r, 1.2, s))
    return m


# Panard : buggy de reconnaissance, un pied sur quatre roues, mitrailleuse sur la cheville
def panard_caisse():
    m = _chassis_roues(13.0, 7.0, 1.2, 1.5)
    m.add(pied(15.0, 6.6, 3.6, z0=2.4).move(0, -0.6, 0))
    m.add(prism(rrect(-3.2, -8.4, 3.2, -6.0, 0.6), 1.0, 2.6, peau_equipe(411), bevel=0.3))   # pare-chocs
    return m


def panard_tourelle():
    m = cheville(0, 0, 0.0, 1.25, 1.6)
    m.add(box(-0.9, -0.8, 1.4, 0.9, 1.0, 2.4, ACIER_SOMBRE, bevel=0.2))
    m.add(tube((0.0, 0.8, 1.9), (0.0, 4.4, 1.9), 0.22, mat=ACIER, seg=6))
    m.add(box(-1.2, -0.2, 1.3, 1.2, 0.2, 2.6, peau_equipe(412)))                            # bouclier
    return m


# Grand Panard : char de combat, énorme pied blindé sur chenilles, tourelle-mollet et canon
def grand_panard_caisse():
    p = peau_equipe(413)
    m = Mesh()
    tr = chenilles(19.0, 2.6, 3.4, 5.0, 0.0, wheels=6)
    m.add(tr).add(tr.mirror_x())
    m.add(prism(rrect(-4.0, -9.6, 4.0, 9.0, 1.0), 1.2, 3.0, p, bevel=0.6))
    m.add(pied(21.0, 9.0, 4.6, z0=2.8).move(0, -0.4, 0))
    for s in (1, -1):                                                                         # plaques de blindage
        m.add(box(s * 3.9 - 0.4, -7.0, 3.0, s * 3.9 + 0.4, 2.0, 5.4, p, bevel=0.2))
    return m


def grand_panard_tourelle():
    p = peau_equipe(414)
    m = cheville(0, 0, 0.0, 2.9, 2.6)
    m.add(tube((0, 0, 1.2), (0, 0, 2.6), 3.05, mat=p, seg=12))                                # bracelet blindé
    m.add(canon(2.2, 13.5, 1.8, 0.5, manchon=(0.2, 0.55)))
    m.add(box(-1.2, 1.6, 1.0, 1.2, 3.0, 2.6, p, bevel=0.2))                                   # masque
    m.add(antenne(-1.8, -1.6, 2.6, 4.0))
    return m


# Tong : transport de troupes, un pied chaussé d'une tong géante sur six roues
def tong():
    p = peau_equipe(415)
    m = _chassis_roues(15.0, 8.4, 1.2, 1.6, n=3)
    m.add(prism(contour_pied(19.0, 8.6, 0.8), 2.4, 3.8, p, bevel=0.4))                       # semelle de la tong
    m.add(pied(19.0, 8.6, 4.2, z0=3.8))
    bride = Mat(OR, spec=0.6, shine=24)
    poteau = (-0.19 * 8.6, 0.31 * 19.0 + 0.1, 3.9)
    for s in (1, -1):
        m.add(tube(poteau, (s * 3.6, -0.5, 6.2), 0.45, mat=bride, seg=6))
        m.add(tube((s * 3.6, -0.5, 6.2), (s * 4.6, -0.8, 3.9), 0.45, mat=bride, seg=6))
    m.add(box(-2.0, -9.8, 3.8, 2.0, -9.0, 5.4, ACIER_SOMBRE))                                 # rampe arrière
    return m


# Escarpin : défense antiaérienne mobile, chaussure à talon aiguille, lanceurs sur le talon
def escarpin_caisse():
    p = peau_equipe(416)
    m = _chassis_roues(13.0, 7.2, 1.2, 1.5)
    # semelle inclinée : du talon (haut) à la pointe (bas)
    rings = []
    for y, hw, z in ((-6.0, 2.4, 6.2), (-3.0, 2.8, 5.0), (0.0, 3.1, 3.6), (3.5, 3.0, 2.8), (6.5, 2.0, 2.6), (8.5, 0.4, 2.6)):
        rings.append([(hw * math.cos(math.pi * k / 8), y, z + 2.6 * math.sin(math.pi * k / 8) * (1 if y < 6 else 0.6))
                      for k in range(9)])
    m.add(R.loft(rings, Mat((190, 30, 50), spec=1.0, shine=40)))                             # vernis rouge
    m.add(prism(contour_pied(15.0, 6.4), 2.4, 2.8, ACIER_SOMBRE).move(0, 0.5, 0))
    m.add(tube((0, -5.6, 2.6), (0, -5.8, 6.2), 0.9, 0.5, mat=p, seg=8))                       # talon aiguille
    m.add(pied(13.0, 5.6, 2.8, z0=4.2).rot_x(-14, cy=0, cz=4.2).move(0, 0.4, 0))
    return m


def escarpin_tourelle():
    p = peau_equipe(417)
    m = Mesh()
    m.add(tube((0, 0, 0), (0, 0, 0.8), 1.8, mat=ACIER_SOMBRE, seg=10))
    for s in (1, -1):
        b = box(-1.0, -2.4, 0.0, 1.0, 2.4, 2.0, p, bevel=0.2)
        for i in (-0.45, 0.45):
            for j in (0.55, 1.45):
                b.add(tube((i, 2.4, j), (i, 2.6, j), 0.35, mat=ACIER_SOMBRE, seg=6))
        m.add(b.rot_x(25, cy=0, cz=1.0).move(s * 2.2, 0, 1.0))
    m.add(box(-0.7, -1.2, 0.8, 0.7, 0.4, 2.4, ACIER, bevel=0.2))                              # radar
    return m


# Orteil-7 : lanceur de missiles balistiques, le missile est un orteil géant
def orteil7():
    p = peau_equipe(418)
    m = _chassis_roues(18.0, 7.6, 1.2, 1.5, n=3)
    m.add(box(-3.4, 5.6, 2.6, 3.4, 9.0, 6.4, p, bevel=0.5))                                   # cabine
    m.add(box(-3.0, 8.9, 4.4, 3.0, 9.1, 6.0, VITRE))
    m.add(box(-3.4, -9.0, 2.6, 3.4, 5.4, 3.4, ACIER_SOMBRE))                                  # plateau
    mi = Mesh()
    mi.add(tube((0, -8.0, 0), (0, 2.6, 0), 1.5, mat=BLANC_M, seg=10))
    mi.add(tube((0, -3.0, 0), (0, -1.6, 0), 1.56, mat=p, seg=10))                             # bande équipe
    mi.add(tube((0, 2.6, 0), (0, 4.4, 0), 1.5, 1.7, mat=CHAIR, seg=10))                       # l'orteil
    mi.add(sphere((0, 4.4, 0), 1.7, CHAIR, seg=10, rings=5))
    mi.add(sphere((0, 5.0, 0.9), 1.05, ONGLE, seg=8, rings=3, sz=0.4))
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        mi.add(box(-0.1, -8.4, 0.0, 0.1, -6.4, 2.6, ACIER).rot_y(a).move(0, 0, 0) if False else
               box(1.3 * math.cos(r) - 0.12, -8.4, 1.3 * math.sin(r) - 0.12, 1.3 * math.cos(r) + 0.12, -6.4, 1.3 * math.sin(r) + 0.12, ACIER))
    m.add(mi.rot_x(12, cy=0, cz=0).move(0, -0.6, 5.2))
    m.add(box(-1.0, -6.0, 3.4, 1.0, -5.0, 5.2, ACIER))                                        # vérin
    return m


# Sandale : lanceur de missile de précision, pied en sandale sur chenilles, rampe tournante
def sandale_caisse():
    p = peau_equipe(419)
    m = Mesh()
    tr = chenilles(16.0, 2.2, 3.0, 4.2, 0.0, wheels=5)
    m.add(tr).add(tr.mirror_x())
    m.add(prism(contour_pied(18.0, 8.0, 0.6), 2.6, 3.6, Mat((120, 84, 50), spec=0.2)))     # semelle cuir
    m.add(pied(18.0, 8.0, 3.8, z0=3.6))
    for y in (-5.5, 0.5, 4.5):                                                               # lanières
        m.add(R.loft([_anneau(y + d, 3.9, 3.0 if y < 0 else 2.0, 0.0, 3.5) for d in (-0.6, 0.6)], p, cap0=False, cap1=False))
    return m


def sandale_tourelle():
    p = peau_equipe(420)
    m = cheville(0, 0, 0.0, 2.0, 1.6)
    m.add(box(-1.0, -4.0, 1.6, 1.0, 6.0, 2.4, ACIER_SOMBRE, bevel=0.2))                      # rampe
    m.add(tube((0, -3.6, 3.0), (0, 5.2, 3.0), 0.55, mat=BLANC_M, seg=8))                     # le missile
    m.add(tube((0, 5.2, 3.0), (0, 6.6, 3.0), 0.55, 0.05, mat=Mat((200, 30, 30), spec=0.6), seg=8))
    m.add(tube((0, -1.0, 3.0), (0, 0.0, 3.0), 0.6, mat=p, seg=8))
    for s in (1, -1):
        m.add(box(s * 0.5, -3.6, 2.9, s * 1.1, -2.6, 3.1, ACIER))
    m.add(box(-1.4, 2.0, 1.6, -1.0, 3.6, 3.0, p))
    return m


# Chaussette : brouilleur furtif, un pied en chaussette rayée, antenne au sommet de la tige
def chaussette():
    rayures = R.team(spec=0.1, tex=stripes(1.6, 0.55, axis=2))
    rayures_y = R.team(spec=0.1, tex=stripes(1.6, 0.55, axis=1))
    m = Mesh()
    tr = chenilles(15.0, 2.2, 3.0, 4.2, 0.0, wheels=5)
    m.add(tr).add(tr.mirror_x())
    m.add(box(-3.2, -7.4, 1.2, 3.2, 7.0, 2.8, ACIER_SOMBRE))
    m.add(pied(17.0, 7.6, 3.6, mat=rayures_y, z0=2.8, ongles=False))
    m.add(tube((0, -3.4, 4.0), (0, -3.4, 11.0), 2.5, 2.6, mat=rayures, seg=12))              # tige de la chaussette
    m.add(tube((0, -3.4, 11.0), (0, -3.4, 11.8), 2.75, mat=BLANC_M, seg=12))                  # revers
    m.add(tube((0, -3.4, 11.8), (0, -3.4, 13.0), 0.3, mat=ACIER_SOMBRE, seg=5))
    m.add(sphere((0, -3.4, 13.6), 1.6, Mat((210, 214, 220), spec=0.8, shine=30), seg=10, rings=4, sz=0.4))
    return m


# ---------------------------------------------------------------------------
# Bâtiments (2×3, rangée sud dégagée comme l'institut ananthanien)
# ---------------------------------------------------------------------------
def drapeau(x, y, z, h=10.0):
    """Mât et drapeau bleu lagon, pied doré."""
    def tex(q, n):
        u, v = q[0] - (x + 4.6), q[2] - (z + h - 2.6)
        if (u / 1.1) ** 2 + (v / 1.8) ** 2 < 1.0:
            return OR
        return 1.0
    return merge(tube((x, y, z), (x, y, z + h), 0.3, mat=ACIER, seg=4),
                 box(x + 0.2, y - 0.1, z + h - 5.0, x + 9.0, y + 0.1, z + h - 0.2, Mat(LAGON, flat=True, tex=tex)))


# Banque d'Hortielle : temple de marbre à colonnes, fronton, pied d'or sur le toit
def banque(t=0.0):
    m = Mesh()
    m.add(prism(rrect(-23, -34, 23, 34, 2.0), 0.0, 1.2, BETON_SOMBRE))
    for k in range(3):                                                                        # marches
        m.add(box(-20 + k, -10 + k * 1.2, 1.2 + k * 0.8, 20 - k, 30, 2.0 + k * 0.8, MARBRE))
    m.add(box(-17, -4, 3.6, 17, 28, 16.0, MARBRE))                                            # cella
    for k in range(6):                                                                        # colonnade
        x = -15 + k * 6.0
        m.add(tube((x, -6.5, 3.6), (x, -6.5, 16.0), 1.2, 1.0, mat=MARBRE, seg=10))
    m.add(box(-18, -8.5, 16.0, 18, 29, 18.0, MARBRE_SOMBRE))                                  # entablement
    m.add(R.loft([[(-18.5, y, 18.0), (18.5, y, 18.0), (0, y, 24.0)] for y in (-9.0, 29.5)], MARBRE))   # fronton et toit
    m.add(box(-6, -5.8, 3.6, 6, -4.2, 11.0, Mat((60, 44, 28), spec=0.3)))                    # porte
    m.add(box(-12, -9.6, 16.4, 12, -9.2, 17.6, DORE))                                          # inscription
    # pied d'or sur le toit, qui tourne lentement
    m.add(tube((0, 10, 21.0), (0, 10, 25.0), 2.0, mat=MARBRE_SOMBRE, seg=10))
    m.add(pied(14.0, 6.0, 3.6, mat=DORE).rot_z(t * 360).move(0, 10, 25.0))
    m.add(drapeau(15, 24, 18.0, 9.0))
    return m


# Siège du FIRO : tour de verre sombre hexagonale, empreinte dorée, antennes et parabole tournante
def siege_firo(t=0.0):
    p = peau_equipe(421)
    m = Mesh()
    m.add(prism(rrect(-23, -34, 23, 34, 2.0), 0.0, 1.2, BETON_SOMBRE))
    m.add(prism(rrect(-20, -6, 20, 30, 3.0), 1.2, 8.0, BETON, bevel=1.0))                    # socle
    m.add(prism(ngon(0, 12, 14.0, 6, start=math.pi / 6), 8.0, 38.0, VERRE_FV))               # tour
    for k in range(6):
        z = 10.0 + k * 5.0
        m.add(prism(ngon(0, 12, 14.3, 6, start=math.pi / 6), z, z + 0.6, p))
    m.add(prism(ngon(0, 12, 12.0, 6, start=math.pi / 6), 38.0, 40.0, BETON_SOMBRE))
    m.add(emblème(0, -6.4, 4.0, 9.0).rot_x(90, cy=-6.4, cz=4.0).move(0, 0, 0))               # empreinte en façade
    m.add(tube((-5, 12, 40), (-5, 12, 52), 0.4, 0.15, mat=ACIER_SOMBRE, seg=5))
    m.add(sphere((-5, 12, 52.4), 0.5, Mat((255, 60, 60), emit=True) if int(t * 4) % 2 == 0 else Mat((90, 30, 30)), seg=6, rings=3))
    par = sphere((0, 0, 0), 3.4, Mat((214, 216, 208), spec=0.5), seg=10, rings=5, sz=0.45).rot_x(-50)
    m.add(par.rot_z(t * 360).move(5, 14, 42.0))
    m.add(box(-6, -6.4, 1.2, 6, -6.0, 6.0, Mat((30, 32, 36))))                                # entrée
    m.add(drapeau(-17, 24, 8.0, 10.0))
    return m


# Académie : université à dôme, tour de l'horloge surmontée d'un pied
def academie(t=0.0):
    m = Mesh()
    brique = Mat((176, 112, 82), spec=0.15, tex=combine(panels(1.6, 0.2, 0.9), noise(406, 0.05)))
    m.add(prism(rrect(-23, -34, 23, 34, 2.0), 0.0, 1.2, BETON_SOMBRE))
    m.add(box(-20, -4, 1.2, 20, 26, 13.0, brique))
    for k in range(7):
        m.add(box(-17.5 + k * 5.4, -4.2, 4.0, -14.5 + k * 5.4, -3.9, 11.0, VERRE_FV))
    m.add(box(-21, -5, 13.0, 21, 27, 14.4, MARBRE))
    m.add(tube((-6, 12, 14.4), (-6, 12, 16.0), 9.0, mat=MARBRE, seg=24))
    m.add(sphere((-6, 12, 16.0), 9.0, LAGON_M, seg=24, rings=8, sz=0.75))
    m.add(sphere((-6, 12, 22.8), 1.0, DORE, seg=8, rings=4))
    # tour de l'horloge
    m.add(box(10, 4, 1.2, 18, 12, 30.0, brique))
    m.add(prism(ngon(14, 8, 2.6, 16), 22.0, 22.4, BLANC_M).rot_x(90, cy=4.0, cz=26.0).move(0, -0.2, 0) if False else
          tube((14, 3.8, 26.0), (14, 3.6, 26.0), 2.8, mat=BLANC_M, seg=16))
    a = t * 2 * math.pi
    m.add(box(13.8, 3.4, 26.0, 14.2, 3.5, 28.2, ACIER_SOMBRE).rot_y(math.degrees(a), cx=14, cz=26.0) if False else
          box(13.85, 3.4, 26.0, 14.15, 3.5, 28.2, ACIER_SOMBRE))
    m.add(R.loft([[(9.5, 3.5, 30.0), (18.5, 3.5, 30.0), (18.5, 12.5, 30.0), (9.5, 12.5, 30.0)],
                  [(14, 8, 35.0)] * 4], MARBRE_SOMBRE))
    m.add(pied(6.0, 2.6, 1.6, mat=DORE).rot_z(t * 360).move(14, 8, 35.0))
    m.add(drapeau(-18, 22, 14.4, 9.0))
    return m


# ---------------------------------------------------------------------------
# Défenses (1×1, socle + tourelle)
# ---------------------------------------------------------------------------
def socle():
    m = Mesh()
    m.add(prism(rrect(-11, -11, 11, 11, 3.5), 0.0, 3.0, BETON, bevel=1.2))
    m.add(prism(ngon(0, 0, 8.0, 16), 3.0, 3.4, BETON_SOMBRE))
    return m


# Durillon : batterie antiaérienne lourde, deux caissons de quatre missiles
def durillon_tourelle(recul=0.0):
    p = peau_equipe(422)
    m = Mesh()
    m.add(tube((0, 0, 3.4), (0, 0, 5.0), 5.0, mat=p, seg=14))
    for s in (1, -1):
        b = box(-2.0, -3.4, 0.0, 2.0, 3.4, 3.6, p, bevel=0.3)
        for i in (-0.9, 0.9):
            for j in (0.9, 2.7):
                b.add(tube((i, 3.4, j), (i, 3.7, j), 0.6, mat=ACIER_SOMBRE if recul == 0 else Mat((255, 200, 90), emit=True), seg=6))
        m.add(b.rot_x(35, cy=0, cz=1.8).move(s * 3.6, 0, 5.4))
    m.add(box(-1.2, -2.4, 5.0, 1.2, 0.0, 9.0, ACIER_SOMBRE))
    m.add(box(-2.6, -0.8, 8.2, 2.6, -0.4, 10.6, Mat((214, 216, 208), spec=0.5)))             # radar plat
    return m


# Batterie Hallux : batterie côtière, un gros orteil-canon
def hallux_tourelle(recul=0.0):
    p = peau_equipe(423)
    m = Mesh()
    m.add(prism(rrect(-5.0, -5.5, 5.0, 4.5, 1.6), 3.4, 7.4, p, bevel=0.8))
    y0 = 2.0 - recul
    m.add(tube((0, y0, 5.6), (0, y0 + 9.0, 5.6), 2.2, 2.4, mat=CHAIR, seg=12))              # l'orteil
    m.add(sphere((0, y0 + 9.0, 5.6), 2.4, CHAIR, seg=12, rings=5, sz=0.9))
    m.add(sphere((0, y0 + 9.8, 6.9), 1.5, ONGLE, seg=8, rings=3, sz=0.4))
    m.add(tube((0, y0 + 9.0, 4.6), (0, y0 + 11.6, 4.6), 0.7, mat=ACIER_SOMBRE, seg=8))       # bouche
    m.add(antenne(-3.6, -4.0, 7.4, 3.0))
    return m


# Coup de Pied : jambe mécanique qui écrase tout ce qui approche
def coup_de_pied_tourelle(recul=0.0):
    p = peau_equipe(424)
    m = Mesh()
    m.add(tube((0, 0, 3.4), (0, 0, 6.0), 5.4, 5.0, mat=p, seg=14))                            # pivot
    m.add(box(-1.6, -3.0, 6.0, 1.6, 1.0, 9.0, ACIER_SOMBRE, bevel=0.3))
    # cuisse (vérin) puis tibia vers le pied : levé (recul = 0) ou abattu (recul > 0)
    genou = (0.0, 2.0, 17.0) if recul == 0 else (0.0, 5.0, 11.0)
    talon = (0.0, 5.0, 15.0) if recul == 0 else (0.0, 7.0, 1.2)
    m.add(tube((0, -1.0, 8.0), genou, 1.8, 1.5, mat=ACIER, seg=10))
    m.add(sphere(genou, 2.0, p, seg=10, rings=5))
    m.add(tube(genou, talon, 1.8, 2.2, mat=CHAIR, seg=10))
    f = pied(17.0, 8.4, 4.6).move(0, 0.47 * 17.0, 0)                                         # talon à l'origine
    f = f.rot_x(-25 if recul == 0 else 0, cy=0, cz=0)
    m.add(f.move(talon[0], talon[1] - 1.0, talon[2] - 1.4))
    if recul:
        for k in range(6):                                                                    # poussière de l'impact
            a = 2 * math.pi * k / 6
            m.add(sphere((7.0 * math.cos(a), 14.0 + 8.0 * math.sin(a), 0.8), 1.6, Mat((180, 160, 120), spec=0.05), seg=6, rings=3))
    return m


# ---------------------------------------------------------------------------
# Aviation (lot 2)
# ---------------------------------------------------------------------------
from modeles.communs import fuselage, verriere, sillage  # noqa: E402

TUYERE_F = Mat((58, 56, 54), spec=0.5, shine=30)
REACTEUR = Mat((250, 170, 80), emit=True)
NOIR_FURTIF = Mat((48, 50, 56), spec=0.6, shine=30, tex=panels(3.0, 0.25, 0.9))
COQUE_NOIRE = Mat((46, 50, 54), spec=0.35, shine=22, tex=combine(panels(4.0, 0.2, 0.9, axis="y"), noise(431, 0.05)))


def _orteils_plats(L, W, z, mat=None, ongles=True, ecrase=0.45):
    """Les cinq orteils, posés à plat au bout d'une plante de pied (voilure, coque)."""
    m = Mesh()
    for x, av, r in _ORTEILS:
        x, r = x * W, r * W
        y = 0.31 * L + av * L * 0.75
        m.add(sphere((x, y, z), r, mat or CHAIR, seg=8, rings=4, sz=ecrase))
        if ongles:
            m.add(sphere((x, y + r * 0.35, z + r * ecrase * 0.75), r * 0.45, ONGLE, seg=8, rings=3, sz=0.3))
    return m


def _derive(pts, mat, dx=0.0, ep=0.25):
    return R.loft([[(dx + e, y, z) for y, z in pts] for e in (-ep, ep)], mat)


# Plante : chasseur de supériorité aérienne, voilure en plante de pied, orteils à l'avant
def plante():
    m = Mesh()
    L, W = 24.0, 15.0
    p = peau_equipe(441, 3.0)
    m.add(prism(contour_pied(L, W), -0.3, 0.3, p, bevel=0.15))                                # voilure : la plante
    m.add(_orteils_plats(L, W, 0.3, ecrase=0.6))                                               # orteils couleur chair
    gris = Mat((150, 156, 160), spec=0.45, shine=26, tex=panels(3.0, 0.3, 0.86))
    m.add(fuselage([(-13.0, 0.8, 0.8, 0.3), (-11.0, 1.6, 1.3, 0.4), (-4.0, 2.0, 1.5, 0.5), (4.0, 1.8, 1.4, 0.5),
                    (9.0, 1.1, 1.0, 0.5), (12.5, 0.5, 0.5, 0.4), (14.0, 0.1, 0.1, 0.3)], gris, seg=12))
    m.add(verriere(3.5, 9.5, 0.9, 1.1, 1.6))
    for s in (1, -1):
        m.add(_derive([(-12.6, 1.0), (-7.4, 1.0), (-10.2, 5.4), (-12.4, 5.6)], p, dx=s * 2.0))
        m.add(tube((s * 0.9, -11.6, 0.4), (s * 0.9, -13.4, 0.4), 0.8, 0.9, mat=TUYERE_F, seg=8))
        m.add(tube((s * 0.9, -13.4, 0.4), (s * 0.9, -13.45, 0.4), 0.65, mat=REACTEUR, seg=8))
        m.add(missile(s * 5.0, -4.0, 1.5, -0.7, 0.35))
    return m


# Talon d'Achille : avion furtif d'attaque de précision ; une flèche dorée plantée dans le talon
def talon_achille():
    m = Mesh()
    poly = [(0.0, 14.0), (-13.0, -5.0), (-9.0, -8.0), (-4.0, -5.5), (0.0, -8.5), (4.0, -5.5), (9.0, -8.0), (13.0, -5.0)]
    m.add(prism(R.ccw(poly), -0.3, 0.3, NOIR_FURTIF))
    m.add(fuselage([(-8.0, 1.6, 0.9, 0.3), (-2.0, 2.4, 1.5, 0.5), (6.0, 1.6, 1.1, 0.4), (12.0, 0.6, 0.4, 0.2),
                    (13.6, 0.1, 0.1, 0.1)], NOIR_FURTIF, seg=4))
    m.add(verriere(4.0, 9.5, 0.8, 0.9, 1.2, mat=Mat((190, 150, 60), spec=1.4, shine=60)))
    p = peau_equipe(442, 3.0)
    for s in (1, -1):
        m.add(_derive([(-8.0, 0.6), (-3.6, 0.6), (-6.4, 4.4), (-8.2, 4.4)], p).rot_y(s * 32).move(dx=s * 2.0))
        m.add(box(s * 9.0 - 1.6, -7.6, -0.32, s * 9.0 + 1.6, -6.8, 0.32, p))                    # bords de fuite
    m.add(sphere((0, -7.8, 0.6), 2.0, CHAIR, seg=10, rings=5, sz=0.7))                         # le talon
    m.add(tube((0.6, -8.6, 1.0), (2.8, -13.0, 4.6), 0.14, mat=DORE, seg=5))                    # la flèche
    for dx, dz in ((0.6, 0), (-0.6, 0), (0, 0.6)):
        m.add(box(2.6 + dx * 0.5 - 0.1, -13.2, 4.4 + dz * 0.5 - 0.1, 2.6 + dx + 0.1, -12.4, 4.4 + dz + 0.1, Mat((236, 236, 230))))
    m.add(tube((0, -8.4, 0.2), (0, -8.8, 0.2), 0.9, mat=REACTEUR, seg=8))
    return m


# Mollet : drone de reconnaissance à quatre rotors carénés, un mollet couché ; le pied sert de dérive
def mollet():
    m = Mesh()
    m.add(fuselage([(-6.0, 0.8, 0.8, 1.0), (-4.0, 1.4, 1.4, 1.0), (0.0, 2.1, 2.0, 1.0), (3.0, 1.9, 1.8, 1.0),
                    (5.6, 1.4, 1.4, 1.0), (6.6, 0.6, 0.6, 1.0)], CHAIR, seg=12))
    m.add(sphere((0, 6.2, 1.2), 1.4, CHAIR, seg=10, rings=5))                                   # genou
    m.add(sphere((0, 6.4, 0.0), 0.7, Mat((30, 34, 40), spec=1.4, shine=60), seg=8, rings=4))    # caméra
    f = pied(5.6, 2.4, 1.6, ongles=True).rot_x(90)
    m.add(f.move(0, -6.6, 0.4))
    p = peau_equipe(443, 2.0)
    for sx in (1, -1):
        for sy in (1, -1):
            c = (sx * 4.2, sy * 3.0 + 0.5, 1.6)
            m.add(box(min(0, c[0]), c[1] - 0.25, 1.4, max(0, c[0]), c[1] + 0.25, 1.8, ACIER_SOMBRE))
            m.add(tube((c[0], c[1], 1.2), (c[0], c[1], 2.2), 1.8, mat=p, seg=12))
            m.add(tube((c[0], c[1], 1.5), (c[0], c[1], 1.6), 1.6, mat=Mat((90, 90, 92), spec=0.2), seg=12))
    return m.scale(1.35)


# ---------------------------------------------------------------------------
# Marine (lot 2)
# ---------------------------------------------------------------------------
# Semelle : sous-marin d'attaque ; une grosse semelle crantée, le pied par-dessus
def semelle():
    m = Mesh()
    L, W = 40.0, 13.0
    poly = contour_pied(L, W, marge=0.6)
    m.add(prism(poly, -0.6, 1.0, Mat((52, 48, 44), spec=0.08, tex=stripes(1.4, 0.5, axis=1))))
    m.add(pied(L, W, 3.4, mat=COQUE_NOIRE, z0=1.0, ongles=False))
    p = peau_equipe(451, 2.5)
    m.add(R.prism([(-0.9, -2.0), (0.9, -2.0), (1.0, 2.0), (0.6, 3.6), (-0.6, 3.6), (-1.0, 2.0)], 3.4, 7.0, p, bevel=0.3))
    m.add(box(-3.0, 1.6, 5.4, 3.0, 2.6, 5.7, p))
    m.add(tube((0.2, 0.0, 7.0), (0.2, 0.0, 8.6), 0.14, mat=ACIER, seg=4))
    m.add(sillage(poly, largeur=0.8))
    return m


# Ongle : sous-marin lanceur de missiles ; sur le dos, un ongle géant percé de silos
def ongle():
    m = Mesh()
    m.add(fuselage([(-24.0, 0.3, 0.3, 0.6), (-20.0, 2.0, 1.4, 0.9), (-10.0, 3.4, 2.2, 1.1), (10.0, 3.4, 2.2, 1.1),
                    (18.0, 2.8, 1.9, 1.0), (23.0, 1.4, 1.1, 0.8), (24.5, 0.3, 0.3, 0.6)], COQUE_NOIRE, seg=16))
    m.add(sphere((0, -2.0, 2.4), 6.0, ONGLE, seg=14, rings=6, sz=0.22).scale(0.62, 1.55, 1.0))   # l'ongle
    m.add(tube((0, 6.6, 2.4), (0, 7.4, 2.5), 0.6, mat=Mat((248, 236, 230), spec=0.6), seg=8).scale(4.0, 1.0, 1.0))  # lunule
    for k in range(6):
        y = -9.0 + (k // 2) * 4.0
        x = -1.1 if k % 2 == 0 else 1.1
        m.add(tube((x, y, 3.4), (x, y, 3.65), 0.75, mat=DORE, seg=10))
    p = peau_equipe(452, 2.5)
    m.add(R.prism([(-0.9, 9.0), (0.9, 9.0), (1.0, 12.5), (0.6, 14.2), (-0.6, 14.2), (-1.0, 12.5)], 2.0, 6.4, p, bevel=0.4))
    m.add(box(-3.2, 11.4, 5.0, 3.2, 12.6, 5.25, p))
    m.add(box(-4.0, -22.0, 0.3, 4.0, -20.6, 0.55, COQUE_NOIRE))
    m.add(box(-0.15, -22.0, -1.0, 0.15, -20.6, 2.8, COQUE_NOIRE))
    m.add(sillage([(3.0, -12), (3.0, 10), (2.2, 18), (0.4, 23.5), (-0.4, 23.5), (-2.2, 18), (-3.0, 10), (-3.0, -12), (-1.6, -20), (1.6, -20)], largeur=0.8))
    return m.move(dz=0.6)


# Bunion : frégate antiaérienne ; un énorme oignon (dôme radar couleur chair) à la proue
def bunion_coque():
    from modeles.australouis import coque
    m, poly = coque(46.0, 11.0, 3.0, proue=0.3, deck_mat=Mat((150, 152, 146), spec=0.15),
                    side_mat=Mat((214, 216, 210), spec=0.25, tex=panels(4.0, 0.3, 0.9)))
    p = peau_equipe(453, 3.0)
    m.add(prism(rrect(-4.0, -4.0, 4.0, 8.0, 1.0), 3.0, 8.0, p, bevel=0.5))                      # superstructure
    m.add(prism(rrect(-3.0, -2.0, 3.0, 6.0, 0.8), 8.0, 10.5, LAGON_M, bevel=0.3))
    m.add(tube((0, 2.0, 10.5), (0, 2.0, 15.0), 0.3, mat=ACIER_SOMBRE, seg=5))
    m.add(box(-2.2, 1.8, 13.6, 2.2, 2.2, 14.0, ACIER_SOMBRE))
    m.add(sphere((0, 12.5, 4.4), 4.6, CHAIR, seg=14, rings=6, sz=0.9))                         # l'oignon
    m.add(prism(rrect(-2.0, -11.0, 2.0, -6.0, 0.6), 3.0, 4.2, ACIER_SOMBRE))                   # socle de la tourelle
    return m


def bunion_tourelle():
    p = peau_equipe(454, 2.0)
    m = Mesh()
    m.add(tube((0, 0, 0.0), (0, 0, 1.2), 2.2, mat=ACIER_SOMBRE, seg=10))
    caisson = box(-2.4, -1.8, 1.2, 2.4, 2.2, 3.6, p, bevel=0.3)
    m.add(caisson.rot_x(-20, cy=0, cz=1.2))
    for x in (-1.2, 1.2):
        for z in (1.8, 3.0):
            m.add(tube((x, 2.2, z), (x, 2.4, z + 0.1), 0.45, mat=DORE, seg=6).rot_x(-20, cy=0, cz=1.2))
    return m.scale(1.8)


# Pantoufle : mini-sous-marin des agents du FIRO, une pantoufle à pompon
def pantoufle():
    m = Mesh()
    L, W = 22.0, 9.0
    poly = contour_pied(L, W, marge=0.5)
    m.add(prism(poly, -0.5, 0.8, Mat((60, 56, 52), spec=0.08)))
    duvet = R.team(spec=0.05, tex=noise(461, 0.12, 0.8))
    m.add(pied(L, W, 3.4, mat=duvet, z0=0.8, ongles=False))
    m.add(prism(R.ccw([(-2.6, -10.0), (2.4, -10.0), (2.8, -6.0), (-2.6, -6.0)]), 2.0, 2.9, Mat((30, 28, 28))))  # l'ouverture
    m.add(sphere((0.2, 4.6, 4.0), 2.4, Mat((240, 238, 234), spec=0.05, tex=noise(462, 0.15, 0.6)), seg=10, rings=5))  # pompon
    m.add(tube((0.6, -3.0, 3.6), (0.6, -3.0, 6.0), 0.14, mat=ACIER, seg=4))
    m.add(box(0.3, -3.0, 5.8, 0.9, -2.2, 6.1, ACIER))
    m.add(sillage(poly, largeur=0.7))
    return m


# ---------------------------------------------------------------------------
# Aéroport d'Hortielle (3×2) : piste, hangar lagon, tour de contrôle surmontée d'un pied d'or tournant
# ---------------------------------------------------------------------------
def aeroport(t=0.0):
    t = t or 0.0
    p = peau_equipe(471, 4.0)
    m = Mesh()
    def piste(q, n):
        if abs(q[1] + 8.0) < 0.35 and int(q[0] / 4) % 2 == 0:
            return (236, 236, 226)
        if abs(q[1] + 16.0) < 0.3 or abs(q[1] + 0.2) < 0.3:
            return OR
        return 1.0
    m.add(prism(rrect(-36, -24, 36, 24, 2.0), 0.0, 1.0, Mat((88, 90, 88), spec=0.1, tex=combine(piste, noise(472, 0.06)))))
    for x in (-24.0, -6.0, 12.0):                                                              # empreintes peintes
        m.add(emblème(x, -13.0, 1.0, 5.0, mat=Mat(OR, spec=0.2)).rot_z(-90, cx=x, cy=-13.0))
    rings = []
    for x in (-34.0, -10.0):                                                                   # hangar
        rings.append([(x, 10.0 * math.cos(math.pi * i / 12) + 12.0, 1.0 + 11.0 * math.sin(math.pi * i / 12)) for i in range(13)])
    m.add(R.loft(rings, LAGON_M))
    m.add(box(-10.2, 3.0, 1.0, -9.8, 21.0, 9.0, Mat((50, 52, 50), tex=stripes(0.9, 0.8, axis=2))))
    m.add(box(-34.2, 6.0, 1.0, -9.8, 7.0, 3.0, p))
    m.add(prism(rrect(22, 8, 30, 20, 1.0), 1.0, 18.0, BETON, bevel=0.6))                    # tour de contrôle
    m.add(prism(rrect(20.5, 6.5, 31.5, 21.5, 1.4), 18.0, 22.0, VERRE_F))
    m.add(box(20.5, 6.5, 22.0, 31.5, 21.5, 22.8, p))
    m.add(tube((26, 14, 22.8), (26, 14, 24.4), 0.5, mat=ACIER_SOMBRE, seg=5))
    m.add(emblème(0, 0, 0, 7.0).rot_z(t * 360).move(26, 14, 24.4))
    m.add(drapeau(4.0, 20.0, 1.0, 10.0))
    for x in range(-32, 36, 8):
        m.add(sphere((x, -21.5, 1.3), 0.5, LAMPE if (int(t * 8) + x // 8) % 4 == 0 else Mat((120, 110, 70)), seg=5, rings=3))
    return m


# ---------------------------------------------------------------------------
# Lot 3 : Maxi Panard, Grand Pied, Temple du Grand Pied
# ---------------------------------------------------------------------------
# Maxi Panard : marcheur géant sur deux pieds énormes ; phase de marche 0..1 (0 = à l'arrêt)
def maxi_panard(phase=None):
    p = peau_equipe(481, 3.0)
    m = Mesh()
    L, W, H = 25.0, 10.5, 5.4
    for cote in (1, -1):
        if phase is None:
            dy, lev = 0.0, 0.0
        else:
            a = 2 * math.pi * (phase + (0.0 if cote > 0 else 0.5))
            dy, lev = 4.5 * math.sin(a), max(0.0, math.cos(a)) * 2.6
        x = cote * 6.4
        m.add(pied(L, W, H, droit=cote > 0).move(x, dy, lev))
        cheville_ = (x, dy - 0.28 * L, lev + H * 0.8)
        genou = (x * 1.05, dy * 0.5 + 1.5, 11.0 + lev * 0.5)
        hanche = (cote * 4.0, -1.0, 17.0)
        m.add(tube(cheville_, genou, 1.7, 1.9, mat=CHAIR, seg=10))                              # mollet
        m.add(sphere(genou, 2.2, p, seg=10, rings=5))                                           # genouillère
        m.add(tube(genou, hanche, 1.6, mat=ACIER, seg=8))                                       # cuisse (vérin)
    # cabine blindée, verrière, pied d'or sur le toit, deux mitrailleuses
    m.add(prism(rrect(-6.0, -6.0, 6.0, 4.5, 2.0), 15.5, 21.0, p, bevel=0.9))
    m.add(box(-4.8, 4.1, 17.8, 4.8, 4.8, 19.8, VERRE_F))
    m.add(emblème(0, -1.0, 21.0, 6.0))
    for s in (1, -1):
        m.add(tube((s * 5.2, 2.0, 17.0), (s * 5.2, 7.6, 17.0), 0.4, mat=ACIER_SOMBRE, seg=6))
    m.add(antenne(-4.2, -4.8, 21.0, 4.0))
    return m


# Grand Pied : le pied géant qui tombe du ciel (vu de dessus, plante en bas, jambe vers le haut)
def grand_pied():
    m = Mesh()
    m.add(pied(40.0, 17.0, 9.0))
    m.add(cheville(0, -0.28 * 40.0, 6.0, 5.6, 30.0))
    return m.scale(1.9)


# Temple du Grand Pied (2×2) : temple de marbre ; au centre, un pied d'or géant sur un autel, nimbé de lumière
def temple(t=0.0):
    t = t or 0.0
    m = Mesh()
    m.add(prism(rrect(-23, -23, 23, 23, 2.0), 0.0, 1.2, BETON_SOMBRE))
    for k in range(3):                                                                          # degrés
        m.add(prism(rrect(-21 + k * 1.5, -21 + k * 1.5, 21 - k * 1.5, 21 - k * 1.5, 1.5), 1.2 + k * 0.9, 2.1 + k * 0.9, MARBRE))
    for i in range(8):                                                                          # colonnade circulaire
        a = 2 * math.pi * i / 8 + math.pi / 8
        m.add(tube((15 * math.cos(a), 15 * math.sin(a), 3.9), (15 * math.cos(a), 15 * math.sin(a), 16.0), 1.2, mat=MARBRE, seg=8))
    anneau = []
    for k in range(25):
        a = 2 * math.pi * k / 24
        anneau.append((17.0 * math.cos(a), 17.0 * math.sin(a)))
    m.add(prism(R.ccw(anneau[:-1]), 16.0, 18.0, MARBRE_SOMBRE))
    m.add(prism(rrect(-5, -5, 5, 5, 1.0), 3.9, 7.0, MARBRE_SOMBRE))                            # autel
    lev = 2.0 * math.sin(2 * math.pi * t)                                                       # le pied flotte
    m.add(pied(12.0, 5.2, 3.2, mat=DORE).move(0, 0.5, 8.5 + lev))
    m.add(cheville(0, 0.5 - 0.28 * 12.0, 10.5 + lev, 1.7, 5.0, mat=DORE))
    for i in range(4):                                                                          # braseros
        a = 2 * math.pi * i / 4 + math.pi / 4
        x, y = 19 * math.cos(a), 19 * math.sin(a)
        m.add(tube((x, y, 3.9), (x, y, 6.0), 0.9, mat=ACIER_SOMBRE, seg=6))
        m.add(sphere((x, y, 6.6), 0.9 + 0.3 * ((i + int(t * 8)) % 2), LAMPE, seg=6, rings=3))
    m.add(drapeau(-20, 18, 3.9, 12.0))
    return m


# ---------------------------------------------------------------------------
# Semelle céleste : méga-structure volante (porte-avions, base mobile)
# ---------------------------------------------------------------------------
# Une semelle géante en forme de pied (talon à l'arrière, orteils à l'avant), pont d'envol sur le
# dessus, île de commandement à tribord, 8 nacelles de rotors carénés sur les flancs.
# Les 4 railguns (railgun_semelle) sont rendus à part : pivots dans SEMELLE_TOURELLES.
SEMELLE_L, SEMELLE_W = 112.0, 50.0
SEMELLE_Z = 9.0                                    # hauteur du pont
SEMELLE_TOURELLES = [(-15.0, 26.0), (15.0, 26.0), (-15.0, -20.0), (15.0, -20.0)]
GOMME = Mat((52, 48, 44), spec=0.08, tex=combine(stripes(2.0, 0.55, axis=1), noise(491, 0.05)))


def _pont_semelle(q, n):
    x, y = q[0], q[1]
    if abs(x + 6.0) < 0.5 and int((y + 200) / 6) % 2 == 0 and -40 < y < 40:     # axe de piste
        return (236, 236, 226)
    if abs(abs(x + 6.0) - 7.0) < 0.35 and -44 < y < 44:                          # bords de piste
        return OR
    return 1.0


def semelle_celeste_coque(rotors=0.0):
    L, W, Z = SEMELLE_L, SEMELLE_W, SEMELLE_Z
    m = Mesh()
    poly = contour_pied(L, W)
    m.add(prism(contour_pied(L, W, marge=1.2), 0.0, 3.0, GOMME, bevel=0.6))                 # semelle crantée
    p = peau_equipe(492, 6.0)
    pont = Mat((96, 100, 102), spec=0.15, tex=combine(_pont_semelle, panels(8.0, 0.25, 0.9), noise(493, 0.04)))
    m.add(prism(poly, 3.0, Z, p, bevel=1.0, top=pont))                                      # coque et pont
    m.add(_orteils_plats(L, W, Z - 0.2, ecrase=0.5))                                         # orteils à la proue
    # île de commandement à tribord, couronnée d'un pied d'or
    m.add(prism(rrect(12.0, -6.0, 22.0, 14.0, 1.5), Z, Z + 12.0, BETON, bevel=0.6))
    m.add(prism(rrect(11.0, -7.0, 23.0, 15.0, 1.8), Z + 12.0, Z + 15.0, VERRE_F))
    m.add(box(11.0, -7.0, Z + 15.0, 23.0, 15.0, Z + 16.0, p))
    m.add(emblème(17.0, 4.0, Z + 16.0, 8.0))
    m.add(antenne(14.0, -4.0, Z + 16.0, 7.0))
    m.add(antenne(20.0, 12.0, Z + 16.0, 5.0))
    # hangar : grande trappe à l'arrière du pont, deux ascenseurs
    m.add(box(-16.0, -46.0, Z, 4.0, -32.0, Z + 0.3, Mat((70, 72, 72), tex=stripes(1.2, 0.6, axis=0))))
    for y in (-14.0, 8.0):
        m.add(box(-16.0, y, Z, -10.0, y + 8.0, Z + 0.25, Mat((80, 84, 86), spec=0.2, tex=panels(2.0, 0.3, 0.8))))
    # nacelles de rotors sur les flancs (4 par côté), disques flous qui tournent
    for i, y in enumerate((-34.0, -12.0, 10.0, 30.0)):
        for s in (1, -1):
            x = s * (W * 0.47 + (2.0 if y > 0 else 0.0) + 7.0)
            m.add(tube((s * W * 0.36, y, Z - 3.0), (x, y, Z - 3.0), 1.4, mat=ACIER_SOMBRE, seg=6))
            m.add(tube((x, y, Z - 6.0), (x, y, Z + 1.0), 6.5, mat=p, seg=14))
            m.add(tube((x, y, Z - 1.0), (x, y, Z - 0.6), 5.8, mat=Mat((120, 124, 128), spec=0.1), seg=14))
            a = math.radians(rotors * 90 + i * 25)
            for k in range(2):
                b = a + k * math.pi / 2
                m.add(box(x - 5.4 * abs(math.cos(b)) - 0.4, y - 5.4 * abs(math.sin(b)) - 0.4, Z - 1.2,
                          x + 5.4 * abs(math.cos(b)) + 0.4, y + 5.4 * abs(math.sin(b)) + 0.4, Z - 0.9, ACIER_SOMBRE))
    # feux de pont
    for y in range(-40, 44, 8):
        m.add(sphere((-6.0 - 7.0, y, Z + 0.2), 0.5, LAMPE, seg=4, rings=2))
        m.add(sphere((-6.0 + 7.0, y, Z + 0.2), 0.5, LAMPE, seg=4, rings=2))
    return m


def semelle_celeste():
    return semelle_celeste_coque(0.0)


def railgun_semelle():
    """Railgun : tourelle plate, deux rails parallèles cerclés d'or, vers +y."""
    m = Mesh()
    p = peau_equipe(494, 2.0)
    m.add(tube((0, 0, 0.0), (0, 0, 2.2), 4.0, 3.6, mat=p, seg=12))
    m.add(box(-2.6, -3.0, 2.2, 2.6, 3.0, 4.6, p, bevel=0.4))
    for s in (1, -1):
        m.add(box(s * 0.9 - 0.45, 2.0, 2.8, s * 0.9 + 0.45, 15.0, 3.8, ACIER))
    for y in (5.0, 8.5, 12.0):
        m.add(box(-1.8, y, 2.5, 1.8, y + 0.8, 4.1, DORE))
    m.add(box(-0.3, 14.6, 3.0, 0.3, 15.2, 3.6, Mat((150, 220, 255), emit=True)))
    return m


def semelle_posee(phase=0.0):
    """Semelle céleste posée (bâtiment 5×5) : la coque sur huit béquilles, rampe de débarquement."""
    m = Mesh()
    lev = 6.0
    for x in (-16.0, 16.0):
        for y in (-36.0, -12.0, 12.0, 34.0):
            m.add(tube((x, y, 0.0), (x * 0.8, y, lev + 1.0), 1.6, mat=ACIER_SOMBRE, seg=6))
            m.add(prism(ngon(x, y, 3.0, 6), 0.0, 0.8, ACIER_SOMBRE))
    m.add(semelle_celeste_coque(phase).move(0, 0, lev))
    # rampe à l'arrière (talon), ouverte
    m.add(R.prism([(-8.0, -58.0), (8.0, -58.0), (8.0, -50.0), (-8.0, -50.0)], 0.0, 1.0, Mat((110, 112, 108), tex=stripes(1.4, 0.5, axis=1))))
    return m


def cale_semelle(phase=0.0, etape=0):
    """Cale de la Semelle céleste (4×4) : bassin de béton, portiques, la Semelle en cours d'assemblage.
    etape 0..4 : rien, la semelle, la coque, le pont et l'île, presque finie (rotors)."""
    m = Mesh()
    m.add(prism(rrect(-46, -46, 46, 46, 3.0), 0.0, 2.0, BETON_SOMBRE))
    m.add(prism(rrect(-40, -44, 40, 44, 2.0), 2.0, 2.4, BETON))
    # la Semelle en chantier, réduite pour tenir dans la cale (orientée en diagonale de la cale)
    if etape >= 1:
        k = 0.72
        L, W = SEMELLE_L * k, SEMELLE_W * k
        poly = contour_pied(L, W)
        m.add(prism(contour_pied(L, W, marge=1.0), 2.4, 4.6, GOMME, bevel=0.5))
        if etape >= 2:
            m.add(prism(poly, 4.6, 8.8, peau_equipe(495, 5.0), bevel=0.8,
                        top=Mat((96, 100, 102), spec=0.15, tex=panels(6.0, 0.25, 0.9)) if etape >= 3 else None))
            if etape == 2:                                                                 # membrures apparentes
                for y in range(-34, 36, 7):
                    m.add(box(-W * 0.4, y, 8.8, W * 0.4, y + 0.8, 10.0, ACIER_SOMBRE))
        if etape >= 3:
            m.add(prism(rrect(8.0, -4.0, 15.0, 10.0, 1.0), 8.8, 17.0, BETON, bevel=0.5))
            m.add(emblème(11.5, 3.0, 17.0, 6.0))
        if etape >= 4:
            for y in (-24.0, 0.0, 22.0):
                for s in (1, -1):
                    x = s * (W * 0.47 + 5.0)
                    m.add(tube((x, y, 4.0), (x, y, 9.0), 4.6, mat=peau_equipe(496, 4.0), seg=12))
    # portiques roulants et grues
    for y in (-30.0, 6.0 + 10.0 * math.sin(2 * math.pi * phase)):
        for s in (1, -1):
            m.add(box(s * 42 - 1.2, y - 1.2, 2.0, s * 42 + 1.2, y + 1.2, 30.0, Mat(OR, spec=0.4)))
        m.add(box(-43.0, y - 1.6, 28.0, 43.0, y + 1.6, 31.0, Mat(OR, spec=0.4, tex=stripes(2.0, 0.5, axis=0))))
        m.add(box(-3.0, y - 2.0, 24.0, 3.0, y + 2.0, 28.0, ACIER_SOMBRE))
        m.add(tube((0, y, 24.0), (0, y, 14.0), 0.15, mat=ACIER_SOMBRE, seg=4))
    for i, (x, y) in enumerate(((-36, 38), (36, -38))):                                     # lampes de chantier
        m.add(tube((x, y, 2.0), (x, y, 16.0), 0.6, mat=ACIER_SOMBRE, seg=5))
        on = (int(phase * 4) + i) % 2 == 0
        m.add(sphere((x, y, 16.6), 1.2, LAMPE if on else Mat((140, 120, 70)), seg=6, rings=3))
    m.add(drapeau(-40, -40, 2.0, 14.0))
    return m


def atelier_semelle(phase=0.0):
    """Atelier de soutien (2×2) : halle à sheds, cheminée qui fume, rouleau de semelle sur le parvis."""
    m = Mesh()
    p = peau_equipe(497, 4.0)
    m.add(prism(rrect(-23, -23, 23, 23, 2.0), 0.0, 1.0, BETON_SOMBRE))
    m.add(prism(rrect(-20, -8, 20, 20, 1.0), 1.0, 12.0, BETON, bevel=0.5))
    for k in range(4):                                                                          # toit en sheds
        x0 = -20 + k * 10
        m.add(R.prism([(x0, -8), (x0 + 10, -8), (x0 + 10, 20), (x0, 20)], 12.0, 13.0, p))
        m.add(box(x0 + 7.5, -8, 13.0, x0 + 10, 20, 17.0, VERRE_FV))
    m.add(tube((14, 14, 13.0), (14, 14, 26.0), 2.2, 1.8, mat=ACIER_SOMBRE, seg=8))
    fum = 0.6 + 0.4 * math.sin(2 * math.pi * phase)
    m.add(sphere((14, 14, 27.5 + 2 * fum), 2.2 * fum + 1.2, Mat((190, 190, 186), spec=0.0), seg=6, rings=3))
    m.add(box(-12, -9.0, 1.0, 4, -8.0, 9.0, Mat((60, 62, 62), tex=stripes(1.0, 0.6, axis=2))))  # porte
    m.add(tube((-17, -16, 3.0), (5, -16, 3.0), 2.6, mat=GOMME, seg=10))                          # rouleau de gomme
    m.add(emblème(8.0, -16.0, 1.0, 9.0))
    return m
