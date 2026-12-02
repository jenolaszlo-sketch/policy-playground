# Generates favicon.png and the 1200x630 LinkedIn/Open Graph card without third-party packages.
# usage: python tools/generate-images.py [output-directory]
import os
import struct
import sys
import zlib

FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01111", "10000", "10000", "10111", "10001", "10001", "01111"],
    "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "J": ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "Q": ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
    "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
    "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "5": ["11111", "10000", "10000", "11110", "00001", "00001", "11110"],
    "6": ["01110", "10000", "10000", "11110", "10001", "10001", "01110"],
    "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    "9": ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
    "+": ["00000", "00100", "00100", "11111", "00100", "00100", "00000"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    "/": ["00001", "00001", "00010", "00100", "01000", "10000", "10000"],
    ".": ["00000", "00000", "00000", "00000", "00000", "00110", "00110"],
    "%": ["11001", "11010", "00100", "01000", "10110", "00110", "00000"],
    ":": ["00000", "00110", "00110", "00000", "00110", "00110", "00000"],
    " ": ["00000"] * 7,
}


class Image:
    def __init__(self, width, height, top=(15, 22, 38), bottom=(27, 43, 68)):
        self.width, self.height = width, height
        self.pixels = bytearray(width * height * 4)
        for y in range(height):
            t = y / max(1, height - 1)
            color = tuple(round(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
            for x in range(width):
                self.set(x, y, color)

    def set(self, x, y, color, alpha=255):
        if 0 <= x < self.width and 0 <= y < self.height:
            offset = (y * self.width + x) * 4
            self.pixels[offset:offset + 4] = bytes((*color[:3], alpha))

    def rect(self, x, y, width, height, color):
        for yy in range(max(0, y), min(self.height, y + height)):
            for xx in range(max(0, x), min(self.width, x + width)):
                self.set(xx, yy, color)

    def line(self, x0, y0, x1, y1, color, thickness=1):
        dx, dy = abs(x1 - x0), -abs(y1 - y0)
        sx, sy = (1 if x0 < x1 else -1), (1 if y0 < y1 else -1)
        error = dx + dy
        while True:
            self.rect(x0 - thickness // 2, y0 - thickness // 2, thickness, thickness, color)
            if x0 == x1 and y0 == y1:
                break
            twice = 2 * error
            if twice >= dy:
                error += dy
                x0 += sx
            if twice <= dx:
                error += dx
                y0 += sy

    def text(self, x, y, text, color, scale=4, spacing=1):
        cursor = x
        for char in text.upper():
            glyph = FONT.get(char, FONT[" "])
            for row, bits in enumerate(glyph):
                for column, bit in enumerate(bits):
                    if bit == "1":
                        self.rect(cursor + column * scale, y + row * scale, scale, scale, color)
            cursor += (5 + spacing) * scale
        return cursor

    def save(self, path):
        def chunk(kind, data):
            return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
        rows = b"".join(b"\0" + bytes(self.pixels[y * self.width * 4:(y + 1) * self.width * 4])
                        for y in range(self.height))
        payload = b"\x89PNG\r\n\x1a\n"
        payload += chunk(b"IHDR", struct.pack(">IIBBBBB", self.width, self.height, 8, 6, 0, 0, 0))
        payload += chunk(b"IDAT", zlib.compress(rows, 9))
        payload += chunk(b"IEND", b"")
        with open(path, "wb") as stream:
            stream.write(payload)


def shield(image, x, y, scale=1):
    white, green = (232, 240, 233), (159, 216, 168)
    points = [(32, 4), (56, 14), (56, 34), (50, 47), (42, 55), (32, 60),
              (22, 55), (14, 47), (8, 34), (8, 14), (32, 4)]
    for a, b in zip(points, points[1:]):
        image.line(x + a[0] * scale, y + a[1] * scale,
                   x + b[0] * scale, y + b[1] * scale, white, max(2, scale))
    image.line(x + 32 * scale, y + 18 * scale, x + 32 * scale, y + 48 * scale, green, max(2, 2 * scale))
    branches = [((32, 25), (22, 19)), ((32, 25), (42, 19)),
                ((32, 33), (19, 26)), ((32, 33), (45, 26)),
                ((32, 41), (23, 35)), ((32, 41), (41, 35))]
    for (ax, ay), (bx, by) in branches:
        image.line(x + ax * scale, y + ay * scale, x + bx * scale, y + by * scale,
                   green, max(2, 2 * scale))


def main():
    output = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(
        os.path.dirname(__file__), "..", "src", "PolicySharp.Playground", "wwwroot")
    os.makedirs(output, exist_ok=True)

    icon = Image(180, 180, (27, 42, 74), (32, 77, 61))
    shield(icon, 26, 24, 2)
    icon.save(os.path.join(output, "favicon.png"))

    card = Image(1200, 630)
    card.rect(54, 48, 1092, 534, (24, 34, 56))
    card.rect(54, 48, 1092, 5, (110, 168, 254))
    card.text(92, 96, "POLICYSHARP", (232, 237, 247), 9)
    card.text(92, 190, "PLAYGROUND", (159, 216, 168), 9)
    card.text(94, 302, "CEDAR + DOGWOOD", (110, 168, 254), 5)
    card.text(94, 362, "REAL RUST ENGINES / WEBASSEMBLY", (198, 208, 228), 3)
    card.rect(92, 421, 480, 58, (18, 53, 31))
    card.text(112, 438, "100% BROWSER-LOCAL", (159, 216, 168), 3)
    card.text(94, 516, "NO SERVER. NO UPLOADS.", (154, 167, 192), 3)
    shield(card, 850, 168, 4)
    card.save(os.path.join(output, "og-image.png"))
    for name in ("favicon.png", "og-image.png"):
        path = os.path.join(output, name)
        print(f"{path}: {os.path.getsize(path)} bytes")


if __name__ == "__main__":
    main()
