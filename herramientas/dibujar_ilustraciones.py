"""Dibuja las ilustraciones propias de la interfaz «Jugar por LAN» (arte de píxeles) y las deja en recursos\\.

Es la fuente única de ese arte: no se retocan los PNG a mano. Cada PNG mide un TERCIO del rectángulo de referencia
(1920x1080) donde lo pinta el juego, para que escale por enteros con filtro de punto: x2 a 720p, x3 a 1080p, x4 a 1440p.

Escala del dibujo (medida sobre el arte del juego, 28-nov-2026):
  - Los presos del juego miden unos 30-33 píxeles de dibujo de alto y 17 de cabeza: PRESO es de ese tamaño (24x33),
    con tres tonos por material y contorno de 1 píxel.
  - La ficha del menú (76x57) va a esa escala 1:1, como las fichas vecinas.
  - Las dos fichas grandes del inicio (269x105) se dibujan a la MITAD (135x53) y se doblan enteras, personajes y
    fondo a la vez, como hace el juego en la rueda de reconocimiento de la pausa. No se mezclan dos escalas en una
    misma imagen: un preso doblado sobre un fondo sin doblar es lo que se veía tosco.

    python herramientas\\dibujar_ilustraciones.py [carpeta de salida] [--vista N]
        sin argumentos escribe en recursos\\; con --vista N deja además <nombre>-vista.png ampliado N veces para mirarlo.

Salida (una línea por imagen): nombre, tamaño y número de colores.
"""
from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image

# ------------------------------------------------------------------ paleta
BLANCO = (255, 255, 255)
NEGRO = (0, 0, 0)
C = {
    "o": (38, 26, 20),        # contorno (marrón muy oscuro, como el del juego; no negro)
    "j": (236, 132, 34),      # mono naranja
    "J": (190, 92, 22),       # mono, sombra
    "k": (255, 172, 76),      # mono, luz
    "w": (244, 240, 232),     # camiseta blanca
    "b": (52, 44, 40),        # botas
    "B": (92, 82, 76),        # botas, luz
    "e": (30, 24, 22),        # ojos
    "x": (255, 255, 255),     # brillo del ojo
}
PIELES = {
    "clara": ((241, 197, 154), (208, 152, 108)),
    "media": ((214, 160, 113), (172, 116, 76)),
    "oscura": ((158, 100, 60), (118, 70, 40)),
}
PELOS = {
    "rubio": ((228, 181, 77), (176, 128, 40)),
    "castano": ((120, 76, 44), (78, 46, 24)),
    "negro": ((58, 48, 44), (30, 24, 22)),
    "rojo": ((196, 90, 44), (140, 56, 26)),
}

# Preso de frente, 24x33. h pelo (i luz, H sombra), s piel (t luz, S sombra), j mono (k luz, J sombra), w camiseta,
# b/B botas, e ojos, x brillo, m boca, o contorno, . nada.
PRESO = [
    "......oooooooooooo......",
    "....oohhhiiihhhhhhoo....",
    "...ohhhiiiihhhhhhhhHo...",
    "..ohhhiihhhhhhhhhhhHHo..",
    "..ohhhhhhhhhhhhhhhhHHo..",
    "..ohhhhhhhhhhhhhhhhhHo..",
    "..ohhSSSSSSSSSSSSSShHo..",
    "..ohhtssssssssssssShHo..",
    "..ohtssxessssssxessSho..",
    "..ohtsseesssssseessSho..",
    "..ohtsseesssssseessSho..",
    "..otsssssssssssssssSSo..",
    "..otssssssmmmmssssssSo..",
    "...oSssssssssssssssSo...",
    "....ooSSssssssssSSoo....",
    "......oooooooooooo......",
    ".....okkjwwwwwwjjJo.....",
    "....okkjjjwwwwjjjjJo....",
    "....okjjjjjwwjjjjjJo....",
    "....okjJjjjjjjjjJjJo....",
    "....okjJkjjjjjjjJjJo....",
    "....okjJkjjjjjjjJjJo....",
    "....ojjJjjjjjjjjJjJo....",
    "....ojjJJJJJJJJJJjJo....",
    "....otsJjjjjjjjjJsSo....",
    "....ossJjjjjjjjjJsSo....",
    ".....ooojjjjjjjjooo.....",
    ".......okjjJJjjJo.......",
    ".......okjjoojjJo.......",
    ".......okjjoojjJo.......",
    "......oBbbboobBbbo......",
    "......obbbboobbbbo......",
    "......oooooooooooo......",
]
ANCHO_PRESO, ALTO_PRESO = 24, 33
assert len(PRESO) == ALTO_PRESO and all(len(f) == ANCHO_PRESO for f in PRESO), "PRESO debe medir 24x33"

# Cifras de 3x5 para carteles y papeles
CIFRAS = {
    "0": ["###", "#.#", "#.#", "#.#", "###"], "1": [".#.", "##.", ".#.", ".#.", "###"],
    "2": ["###", "..#", "###", "#..", "###"], "3": ["###", "..#", ".##", "..#", "###"],
    "4": ["#.#", "#.#", "###", "..#", "..#"], "5": ["###", "#..", "###", "..#", "###"],
    "6": ["###", "#..", "###", "#.#", "###"], "7": ["###", "..#", ".#.", ".#.", ".#."],
    "8": ["###", "#.#", "###", "#.#", "###"], "9": ["###", "#.#", "###", "..#", "###"],
    ".": ["...", "...", "...", "...", ".#."],
}


# ------------------------------------------------------------------ utilidades
def ruido(x: int, y: int, n: int) -> int:
    """Número fijo de 0 a n-1 para cada píxel: mismo dibujo en cada ejecución."""
    v = (x * 374761393 + y * 668265263) & 0xFFFFFFFF
    v = ((v ^ (v >> 13)) * 1274126177) & 0xFFFFFFFF
    return (v ^ (v >> 16)) % n


def mezcla(a, b, t: float):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def ancho_texto(t: str) -> int:
    return sum(2 if ch == "." else 4 for ch in t) - 1


class Lienzo:
    def __init__(self, ancho: int, alto: int, fondo=(0, 0, 0)):
        self.w, self.h = ancho, alto
        self.im = Image.new("RGB", (ancho, alto), fondo)
        self.px = self.im.load()

    def punto(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[x, y] = c

    def leer(self, x, y):
        return self.px[x, y] if 0 <= x < self.w and 0 <= y < self.h else None

    def tenir(self, x, y, c, t: float):
        """Mezcla el píxel con un color (sombras y luces)."""
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[x, y] = mezcla(self.px[x, y], c, t)

    def rect(self, x, y, w, h, c):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.punto(xx, yy, c)

    def marco(self, x, y, w, h, c):
        self.rect(x, y, w, 1, c)
        self.rect(x, y + h - 1, w, 1, c)
        self.rect(x, y, 1, h, c)
        self.rect(x + w - 1, y, 1, h, c)

    def trama(self, x, y, w, h, c, cada=2, fase=0):
        """Tramado de tablero: un píxel sí y otro no."""
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                if (xx + yy + fase) % cada == 0:
                    self.punto(xx, yy, c)

    def sprite(self, filas, x, y, paleta, espejo=False):
        for j, fila in enumerate(filas):
            fila = fila[::-1] if espejo else fila
            for i, ch in enumerate(fila):
                if ch != ".":
                    self.punto(x + i, y + j, paleta[ch])

    def texto(self, t: str, x: int, y: int, c, punto=None):
        for ch in t:
            if ch == ".":
                self.punto(x, y + 4, punto or c)
                x += 2
                continue
            for j, fila in enumerate(CIFRAS[ch]):
                for i, v in enumerate(fila):
                    if v == "#":
                        self.punto(x + i, y + j, c)
            x += 4
        return x

    def sombra_suelo(self, cx, y, ancho):
        """Sombra ovalada bajo los pies: llena en el centro y tramada en los bordes."""
        for dy, fuerza, recorte in ((0, 0.42, 0), (1, 0.30, 3)):
            for xx in range(cx - ancho // 2 + recorte, cx + ancho // 2 + 1 - recorte):
                d = abs(xx - cx) / (ancho / 2)
                if d < 0.6 or (xx + y + dy) % 2 == 0:
                    self.tenir(xx, y + dy, NEGRO, fuerza)

    def doblada(self, ancho: int, alto: int) -> Image.Image:
        """La imagen al doble, sin suavizar, recortada al tamaño pedido."""
        return self.im.resize((self.w * 2, self.h * 2), Image.NEAREST).crop((0, 0, ancho, alto))


def paleta(piel="clara", pelo="castano"):
    p = dict(C)
    p["s"], p["S"] = PIELES[piel]
    p["t"] = mezcla(p["s"], BLANCO, 0.22)
    p["m"] = mezcla(p["S"], (120, 40, 36), 0.55)
    p["h"], p["H"] = PELOS[pelo]
    p["i"] = mezcla(p["h"], BLANCO, 0.28)
    return p


def preso(l: Lienzo, x, y, piel, pelo, espejo=False):
    l.sprite(PRESO, x, y, paleta(piel, pelo), espejo)


def preso_con_lata(l: Lienzo, x, y, piel, pelo, hacia_derecha=True):
    """Preso con el brazo de un lado levantado y la lata al oído. Devuelve el punto de la lata donde sale el hilo."""
    p = paleta(piel, pelo)
    filas = [list(f) for f in PRESO]
    for r in range(19, 26):                                         # sin el brazo caído de ese lado
        filas[r][17:20] = ["o", ".", "."]
    filas[26][16:19] = ["o", ".", "."]
    l.sprite(["".join(f) for f in filas], x, y, p, espejo=not hacia_derecha)

    def col(c):                                                     # columna del sprite -> x del lienzo
        return x + (c if hacia_derecha else ANCHO_PRESO - 1 - c)

    def caja(c0, r0, ancho, alto, relleno, sombra=None):
        for r in range(r0, r0 + alto):
            for c in range(c0, c0 + ancho):
                borde = r in (r0, r0 + alto - 1) or c in (c0, c0 + ancho - 1)
                color = p["o"] if borde else (sombra if sombra and c == c0 + ancho - 2 else relleno)
                l.punto(col(c), y + r, color)

    caja(18, 13, 5, 7, p["j"], p["J"])                               # manga, del hombro a la oreja
    for r in (17, 18):                                              # unión con el hombro
        l.punto(col(17), y + r, p["j"])
        l.punto(col(18), y + r, p["j"])
    l.punto(col(19), y + 14, p["k"])
    caja(18, 10, 5, 4, p["s"], p["S"])                               # mano
    l.punto(col(19), y + 11, p["t"])
    lata_x = col(19) if hacia_derecha else col(19) - 5
    lata(l, lata_x, y + 4, hacia_derecha)
    return (col(25) if hacia_derecha else col(25)), y + 7


def lata(l: Lienzo, x, y, hacia_derecha=True):
    """Lata de conservas, 6x7: la boca mira al oído y el hilo sale del culo."""
    filas = ["oooooo", "oLccCo", "oLccCo", "orrrro", "oLccCo", "oLccCo", "oooooo"]
    p = {"o": C["o"], "c": (188, 196, 204), "C": (126, 136, 146), "L": (236, 240, 244), "r": (196, 64, 52)}
    l.sprite(filas, x, y, p, espejo=not hacia_derecha)


def cuerda(l: Lienzo, x0, y0, x1, y1, caida):
    """Hilo entre dos puntos con su comba: luz arriba y sombra debajo."""
    if x1 < x0:
        x0, y0, x1, y1 = x1, y1, x0, y0
    antes = None
    for x in range(x0, x1 + 1):
        t = (x - x0) / max(1, x1 - x0)
        y = int(round(y0 + (y1 - y0) * t + caida * 4 * t * (1 - t)))
        tramo = range(min(antes, y), max(antes, y) + 1) if antes is not None else (y,)
        for yy in tramo:
            l.punto(x, yy + 1, (138, 112, 40))
            l.punto(x, yy, (244, 220, 110))
        antes = y


def ladrillos(l: Lienzo, x0, y0, w, h, lw=10, lh=5, base=(132, 140, 150), junta=(84, 92, 102)):
    """Pared de ladrillo con cuatro tonos, canto con luz, canto con sombra y grano."""
    tonos = [mezcla(base, BLANCO, 0.10), base, mezcla(base, NEGRO, 0.08), mezcla(base, (84, 104, 140), 0.16)]
    for y in range(y0, y0 + h):
        fila = (y - y0) // lh
        for x in range(x0, x0 + w):
            xx = x - x0 + (lw // 2 if fila % 2 else 0)
            col = xx // lw
            en_fila, en_col = (y - y0) % lh, xx % lw
            if en_fila == lh - 1 or en_col == lw - 1:
                c = junta if ruido(x, y, 7) else mezcla(junta, NEGRO, 0.18)
            else:
                c = tonos[ruido(col, fila, 4)]
                if en_fila == 0:
                    c = mezcla(c, BLANCO, 0.14)                     # canto con luz
                elif en_fila == lh - 2:
                    c = mezcla(c, NEGRO, 0.07)                      # canto con sombra
                if ruido(x, y, 9) == 0:
                    c = mezcla(c, NEGRO, 0.09)                      # grano
                elif ruido(x + 3, y + 5, 13) == 0:
                    c = mezcla(c, BLANCO, 0.08)
            l.punto(x, y, c)


def penumbra(l: Lienzo, y0, y1, ancho, fuerza):
    """Esquinas de la habitación en sombra, tramada para que no sea un degradado liso."""
    for k in range(ancho):
        t = fuerza * (1 - k / ancho)
        for y in range(y0, y1):
            for x in (k, l.w - 1 - k):
                if t > 0.12 or (x + y) % 2 == 0:
                    l.tenir(x, y, (20, 26, 40), t)


def suelo_celda(l: Lienzo, y0, base=(70, 76, 86)):
    """Suelo de hormigón: canto oscuro, filo de luz, grano y tramado hacia el borde de abajo."""
    for y in range(y0, l.h):
        for x in range(l.w):
            c = base
            if ruido(x, y, 5) == 0:
                c = mezcla(c, NEGRO, 0.10)
            elif ruido(x + 7, y, 11) == 0:
                c = mezcla(c, BLANCO, 0.07)
            l.punto(x, y, c)
    l.rect(0, y0, l.w, 1, (36, 40, 48))
    l.rect(0, y0 + 1, l.w, 1, (104, 112, 122))
    l.trama(0, l.h - 3, l.w, 3, (50, 55, 64))


def ventana(l: Lienzo, x, y, w, h, barrotes):
    """Ventana con cielo, barrotes y alféizar."""
    l.rect(x - 2, y - 2, w + 4, h + 4, (40, 44, 52))
    l.rect(x - 1, y - 1, w + 2, h + 2, (78, 84, 94))
    for yy in range(h):
        t = yy / max(1, h - 1)
        c = mezcla((88, 152, 220), (182, 220, 246), t)
        for xx in range(w):
            claro = (xx + yy) % 2 == 0 and ruido(xx // 3, yy // 2, 3) == 0
            l.punto(x + xx, y + yy, mezcla(c, BLANCO, 0.18) if claro else c)
    paso = w / (barrotes + 1)
    for i in range(1, barrotes + 1):
        bx = int(round(x + paso * i - 1))
        l.rect(bx, y, 2, h, (26, 29, 35))
        l.rect(bx, y, 1, h, (70, 76, 86))
    l.rect(x, y + h // 2, w, 1, (26, 29, 35))
    l.rect(x - 3, y + h + 2, w + 6, 1, (158, 166, 176))             # alféizar: luz
    l.rect(x - 3, y + h + 3, w + 6, 1, (56, 62, 70))                # y sombra


def cartel(l: Lienzo, cx, y, t: str, piel):
    """Cartel negro con la dirección, sujeto con las dos manos."""
    w, h = ancho_texto(t) + 6, 9
    x = cx - w // 2
    l.rect(x - 1, y - 1, w + 2, h + 2, C["o"])
    l.rect(x, y, w, h, (24, 29, 37))
    l.marco(x, y, w, h, (74, 86, 104))
    l.texto(t, x + 3, y + 2, BLANCO, punto=(248, 237, 123))
    for mx in (x - 2, x + w - 2):                                   # manos
        l.rect(mx, y + 2, 4, 5, C["o"])
        l.rect(mx + 1, y + 3, 2, 3, piel[0])
        l.punto(mx + 2, y + 5, piel[1])


# ------------------------------------------------------------------ las ilustraciones
def crear_partida() -> Image.Image:
    """Rueda de reconocimiento: el del centro enseña el cartel con la dirección que hay que dictar. 269x105."""
    l = Lienzo(135, 53)
    suelo = 44
    # Pared clara con grano, las líneas de altura y sus cifras a los dos lados
    for y in range(suelo):
        base = mezcla((226, 229, 234), (196, 201, 210), y / suelo)
        for x in range(l.w):
            c = base
            if ruido(x, y, 6) == 0:
                c = mezcla(c, NEGRO, 0.05)
            elif ruido(x + 11, y, 9) == 0:
                c = mezcla(c, BLANCO, 0.30)
            l.punto(x, y, c)
    for i, cm in enumerate(("190", "180", "170", "160", "150")):
        y = 8 + i * 8
        l.rect(0, y, l.w, 1, (150, 158, 170))
        for x in range(3, l.w, 6):
            l.punto(x, y - 1, (150, 158, 170))                      # marcas cortas
        l.texto(cm, 2, y - 6, (108, 116, 130))
        l.texto(cm, l.w - 13, y - 6, (108, 116, 130))
    # Lámpara y su cono de luz, tramado
    lx = l.w // 2
    l.rect(lx - 1, 0, 2, 2, (60, 65, 74))
    l.rect(lx - 5, 2, 10, 2, (44, 48, 56))
    l.rect(lx - 4, 4, 8, 1, (255, 244, 190))
    for k in range(1, suelo - 5):
        medio = 5 + k
        for x in range(lx - medio, lx + medio):
            if (x + k) % 2 == 0 and l.leer(x, 4 + k) and l.leer(x, 4 + k)[0] > 150:
                l.tenir(x, 4 + k, (255, 250, 226), 0.45)
    penumbra(l, 0, suelo, 16, 0.26)
    l.trama(0, suelo - 2, l.w, 2, (150, 158, 170))                  # rodapié
    # Suelo oscuro con juntas en perspectiva
    suelo_celda(l, suelo, (78, 84, 94))
    for x in range(-10, l.w, 17):
        for k in range(l.h - suelo - 2):
            l.punto(x + k, suelo + 2 + k, (58, 63, 72))
    # Tres presos; el del centro enseña el cartel
    pies = suelo + 5
    for cx, (piel, pelo) in zip((30, 67, 104), (("clara", "rubio"), ("media", "castano"), ("oscura", "negro"))):
        l.sombra_suelo(cx, pies - 1, 22)
        preso(l, cx - ANCHO_PRESO // 2, pies - ALTO_PRESO, piel, pelo)
    cartel(l, 67, pies - ALTO_PRESO + 18, "192.168.1.34", PIELES["media"])
    return l.doblada(269, 105)


def unirse() -> Image.Image:
    """En la celda, con el teléfono de latas al oído y la dirección apuntada en un papel. 269x105."""
    l = Lienzo(135, 53)
    suelo = 44
    ladrillos(l, 0, 0, l.w, suelo)
    l.trama(0, 0, l.w, 2, (84, 92, 102))
    penumbra(l, 0, suelo, 18, 0.34)
    suelo_celda(l, suelo)
    ventana(l, 12, 7, 22, 15, 3)
    for k in range(l.h - suelo - 2):                                # luz de la ventana sobre el suelo
        for x in range(16 + k * 2, 16 + k * 2 + 22):
            if (x + k) % 2 == 0:
                l.tenir(x, suelo + 2 + k, (196, 220, 246), 0.30)
    # Papel con la dirección, clavado en la pared
    t = "192.168.1.34"
    pw, ph = ancho_texto(t) + 8, 13
    px, py = 82, 8
    l.rect(px + 1, py + 1, pw, ph, (74, 82, 92))                    # sombra
    l.rect(px, py, pw, ph, (244, 236, 212))
    l.marco(px, py, pw, ph, (178, 162, 124))
    l.trama(px + 1, py + ph - 3, pw - 2, 2, (226, 216, 188))
    l.rect(px + pw // 2 - 1, py - 1, 2, 2, (200, 60, 52))           # chincheta
    l.punto(px + pw // 2 - 1, py - 1, (255, 156, 144))
    l.texto(t, px + 4, py + 3, (50, 44, 40), punto=(200, 60, 52))
    l.rect(px + 4, py + 10, 24, 1, (186, 172, 138))
    # Litera a la derecha
    l.rect(106, 32, 29, 2, (44, 48, 56))
    l.rect(106, 34, 29, 4, (220, 214, 202))
    l.trama(106, 36, 29, 2, (184, 178, 166))
    l.rect(106, 38, 29, 1, (44, 48, 56))
    l.rect(108, 39, 2, 8, (44, 48, 56))
    l.rect(124, 29, 10, 4, (240, 236, 226))                         # almohada
    l.marco(124, 29, 10, 4, (150, 146, 136))
    # El preso con la lata al oído y el hilo que sale hacia la casa del amigo
    pies = suelo + 5
    cx = 58
    l.sombra_suelo(cx, pies - 1, 22)
    hx, hy = preso_con_lata(l, cx - ANCHO_PRESO // 2, pies - ALTO_PRESO, "media", "castano", True)
    cuerda(l, hx, hy, l.w - 1, hy + 1, 4)                           # pasa entre el papel y la litera, sin tocarlos
    return l.doblada(269, 105)


def ficha_lan() -> Image.Image:
    """Dos presos hablando por un teléfono de latas, a la escala de las fichas del juego. 76x57."""
    l = Lienzo(76, 57)
    suelo = 47
    ladrillos(l, 0, 0, l.w, suelo)
    l.trama(0, 0, l.w, 2, (84, 92, 102))
    ventana(l, 29, 6, 18, 13, 3)
    penumbra(l, 0, suelo, 12, 0.36)
    suelo_celda(l, suelo)
    for k in range(l.h - suelo - 2):                                # luz de la ventana sobre el suelo
        for x in range(29 + k, 29 + k + 18):
            if (x + k) % 2 == 0:
                l.tenir(x, suelo + 2 + k, (196, 220, 246), 0.30)
    pies = suelo + 6
    y = pies - ALTO_PRESO
    l.sombra_suelo(11, pies - 1, 22)
    l.sombra_suelo(64, pies - 1, 22)
    ax, ay = preso_con_lata(l, -1, y, "clara", "rubio", True)
    bx, by = preso_con_lata(l, 76 - ANCHO_PRESO + 1, y, "oscura", "negro", False)
    cuerda(l, ax, ay, bx, by, 6)
    return l.im


ILUSTRACIONES = {
    "crear-partida-269x105.png": crear_partida,
    "unirse-269x105.png": unirse,
    "ficha-lan-76x57.png": ficha_lan,
}


def main() -> None:
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    vista = int(sys.argv[sys.argv.index("--vista") + 1]) if "--vista" in sys.argv else 0
    if vista and str(vista) in args:
        args.remove(str(vista))
    salida = Path(args[0]) if args else Path(__file__).resolve().parent.parent / "recursos"
    salida.mkdir(parents=True, exist_ok=True)
    for nombre, dibujar in ILUSTRACIONES.items():
        im = dibujar()
        im.save(salida / nombre)
        print(nombre, im.size, len(im.getcolors(maxcolors=100000)), "colores")
        if vista:
            im.resize((im.width * vista, im.height * vista), Image.NEAREST).save(salida / nombre.replace(".png", "-vista.png"))


if __name__ == "__main__":
    main()
