"""DeadFall interior finishes. Run with Python + NumPy (including Blender's Python).
Dimensions are metres. Unity reuses these across cells, including rotated lane tiles.
"""
from pathlib import Path
import struct
import zlib
import numpy as np
from make_textures import OUT, fbm, band, normal_from_height, smoothstep


def png(path, rgb):
    # RGB8, no row filters. Keeps regeneration independent of Blender's image settings.
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
    rows = np.uint8(np.clip(rgb, 0, 1) * 255 + .5)
    raw = b"".join(b"\0" + r.tobytes() for r in rows)
    header = struct.pack(">IIBBBBB", rows.shape[1], rows.shape[0], 8, 2, 0, 0, 0)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) +
                     chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def write(name, rgb, height):
    for kind, data in (("albedo", rgb), ("normal", normal_from_height(height, 3.6))):
        png(Path(OUT) / f"{name}_{kind}.png", data)
    print(name, flush=True)


def dist(a, pitch):
    return abs((a + pitch / 2) % pitch - pitch / 2)


def rgb(value, color):
    return value[..., None] * (np.array(color) / 255.)


def seam(d, width=.006):
    return 1 - smoothstep(width, width + .009, d)


def build(n=1024):
    y, x = (np.indices((n, n)) + .5) * 4 / n
    dust = fbm(n, 1.72, 41)
    grain = band(n, 75, n // 2, 52) - .5
    wet = smoothstep(.47, .75, fbm(n, 2.44, 932))
    stains = smoothstep(.56, .82, dust + grain * .23)
    steel = .97 + grain * .19 + (dust - .5) * .25 - stains * .22
    for name, color, pitch, lane, accent in (
            ("isolation", (109, 117, 123), 2, 1.41, (235, 164, 49)),
            ("triage", (160, 166, 160), 1, 1.21, (49, 151, 147)),
            ("service", (103, 105, 102), 2, 1.19, (226, 169, 57))):
        hospital = name == "triage"
        dx, dy = dist(x, pitch), dist(y, pitch)
        joint = seam(np.minimum(dx, dy), .003 if hospital else .007)
        value = steel - joint * .49 - (.49 if name == "service" else .125) * wet
        height = grain * .085 - joint * .55 + dust * .14
        if name == "isolation":
            bolt = np.hypot(dx - .071, dy - .071)
            value += seam(bolt, .014) * .51 - seam(bolt, .024) * .4
            height += seam(bolt, .013) * .35 - seam(bolt, .026) * .18
        if hospital:
            value += ((x // 1 + y // 1) % 2) * .043
            value -= .24 * smoothstep(.72, .82, grain + .5)
        base = rgb(value, color)
        write(name, base, height)
        a = abs(x - 2) - lane
        paint = 1 - smoothstep(.56, .77, dust + grain * .48)
        for mask, tint in [(abs(a) < (.107 if hospital else .044), accent),
                           (abs(a - .135) < .012, (217, 218, 193)),
                           ((abs(a + .093) < .016) & (dist(y, 1) < .125) & (not hospital), (224, 217, 174))]:
            alpha = (mask * paint)[..., None]
            base = base * (1 - alpha) + rgb(steel - .22 * joint, tint) * alpha
        if not hospital:
            drain = abs(a - .325)
            rim = drain < .153
            holes = (drain < .118) & (dist(y, 1/14) < .021) & (dy > .043)
            base[rim] = rgb(steel, (71, 80, 83))[rim]
            base[holes] *= .19
            height += .17 * rim - .85 * holes
        write(name + "_lane", base, height)

    # Chamfered 2 m recessed ceiling pans, twin reinforcement channels and fasteners.
    a, b = abs(x % 2 - 1), abs(y % 2 - 1)
    edge = np.maximum(np.maximum(a, b), (a + b + .106) / 2)
    gasket = seam(abs(edge - .844), .041)
    rib = (abs(a - .53) < .036) & (b < .795)
    seal = seam(1 - edge, .011)
    write("coffer", rgb(steel - .39 * gasket + .17 * rib - .52 * seal, (93, 105, 113)),
          .06 * grain - .7 * gasket + .39 * rib - .58 * seal)
    # Suspended acoustic tiles on a narrow aluminium T-grid.
    d = np.minimum(dist(x, 1), dist(y, 1))
    pits = smoothstep(.69, .75, grain + .5)
    write("acoustic", rgb(steel - .29 * pits - .49 * seam(d, .018) + .32 * seam(d), (188, 197, 188)),
          grain * .12 - pits * .13 - seam(d, .018) * .42 + .72 * seam(d))
    # Fluted reinforced concrete soffit in the service tunnels.
    rib = seam(dist(x, .5), .061)
    joint = seam(dist(y, 2))
    write("soffit", rgb(steel - .29 * rib - .48 * joint - .24 * wet, (93, 88, 80)),
          grain * .13 - .36 * rib - joint * .52)
    # Washable inset armour along the lower wall. One metre repeat.
    d = np.minimum(np.minimum(dist(x, 1), dist(y, 1)), (dist(x, 1) + dist(y, 1) - .043) / 2)
    screw = seam(np.hypot(dist(x, 1) - .096, dist(y, 1) - .096), .012)
    write("kickplate", rgb(.86 * steel - .45 * seam(d, .026) + .19 * screw, (255, 255, 255)),
          grain * .04 - .46 * seam(d, .026) + .32 * screw)


if __name__ == "__main__":
    build()

