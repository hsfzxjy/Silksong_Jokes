"""Original Jokes icon: a speech bubble with a star, drawn without dependencies."""
from math import cos, pi, sin
import struct
import zlib

def make_icon():
    size = 256
    vertices = []
    for i in range(10):
        a = -pi / 2 + i * pi / 5
        r = 48 if i % 2 == 0 else 22
        vertices.append((125 + r * cos(a), 115 + r * sin(a)))

    def inside(x, y, points):
        hit = False
        for (ax, ay), (bx, by) in zip(points, points[1:] + points[:1]):
            if (ay > y) != (by > y) and x < (bx - ax) * (y - ay) / (by - ay) + ax:
                hit = not hit
        return hit

    tail = [(82, 164), (68, 209), (122, 180)]
    rgba = bytearray()
    for y in range(size):
        rgba.append(0)
        for x in range(size):
            if (x - 128)**2 + (y - 128)**2 > 120**2:
                ink = (0, 0, 0, 0)
            elif inside(x, y, vertices):
                ink = (255, 206, 100, 255)
            elif ((x - 128) / 84)**2 + ((y - 119) / 63)**2 <= 1 or inside(x, y, tail):
                ink = (28, 44, 54, 255)
            else:
                ink = (49 + y // 24, 91 + y // 16, 97 + y // 20, 255)
            rgba.extend(ink)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rgba, 9)) + chunk(b"IEND", b"")
