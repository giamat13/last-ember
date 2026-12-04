"""Converts the Yale Bright Star Catalogue (bsc5.dat) into the game's star list.

Each star's own motion (proper motion) is applied for YEARS_AGO, so bright nearby stars
(Arcturus moves ~10 degrees) sit where they were at the end of the Ice Age.
Output: one line per star, "x y z vmag bv", a unit vector in the J2000 equatorial frame.
Precession (the slow turn of Earth's axis) is applied in the game (SkyMath), not here.

Usage: python Tools/make_stars.py <bsc5.dat> Assets/_Game/Data/Sky/Stars_BSC5.txt
"""
import math, sys

YEARS_AGO = 15000

def field(line, a, b):
    s = line[a - 1:b].strip()
    return s if s else None

def main(src, dst):
    out, skipped = [], 0
    for line in open(src, encoding="latin-1"):
        line = line.rstrip("\n").ljust(197)
        rah, vmag = field(line, 76, 77), field(line, 103, 107)
        if rah is None or vmag is None:  # novae / galaxies listed without J2000 position or magnitude
            skipped += 1
            continue
        ra = math.radians((int(rah) + int(field(line, 78, 79)) / 60 + float(field(line, 80, 83)) / 3600) * 15)
        sign = -1 if line[83] == "-" else 1
        dec = math.radians(sign * (int(field(line, 85, 86)) + int(field(line, 87, 88)) / 60 + int(field(line, 89, 90)) / 3600))
        bv = float(field(line, 110, 114) or 0.6)
        pmra = float(field(line, 149, 154) or 0)  # already multiplied by cos(dec)
        pmde = float(field(line, 155, 160) or 0)
        v = (math.cos(dec) * math.cos(ra), math.cos(dec) * math.sin(ra), math.sin(dec))
        e_ra = (-math.sin(ra), math.cos(ra), 0.0)
        e_de = (-math.sin(dec) * math.cos(ra), -math.sin(dec) * math.sin(ra), math.cos(dec))
        k = math.radians(1 / 3600) * -YEARS_AGO
        p = [v[i] + k * (pmra * e_ra[i] + pmde * e_de[i]) for i in range(3)]
        n = math.sqrt(sum(c * c for c in p))
        out.append(f"{p[0] / n:.6f} {p[1] / n:.6f} {p[2] / n:.6f} {float(vmag):.2f} {bv:.2f}")
    with open(dst, "w", newline="\n") as f:
        f.write(f"# Yale Bright Star Catalogue 5th rev. ed. (Hoffleit & Warren 1991). yearsAgo {YEARS_AGO}. x y z vmag bv (J2000 frame)\n")
        f.write("\n".join(out) + "\n")
    print(f"stars={len(out)} skipped={skipped}")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
