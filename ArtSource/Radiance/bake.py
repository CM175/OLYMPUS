"""Derive the RAD1 visual rigs from the original FBX and OBJ assets."""
import os, sys, struct, gzip
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from studio import *
out = '../../Assets/OlympusDawn/Resources/Radiance/'
accent = '6ee6ff ff6950 7effcf ff3968 43e7ff 2bffdb ff8136 ffd766'.split()
cloth = '224bb3 bc102b 086a61 6b217a 024481 008899 9a2638 c74416'.split()
gold = 'efac42'
glint = 'ffe195'
bronze = 'b66428'
dark = '172034'
ink = '0d1022'
silver = 'adcfed'
ivory = 'ffefcf'

def style(k, m):
    m = m.lower()
    if 'socket' in k or 'opening' in k:
        return ink
    if any((x in m for x in ['glow', 'energy', 'crimson eyes', 'hellfire', 'solar eyes'])) or 'jewel' in k or 'gem' in k or ('solar ray' in k):
        return light
    if 'eye' in k and 'brow' not in k:
        return light if 'highlight' not in k else ivory
    if 'eyebrow' in k:
        return ink
    if 'hair' in m:
        return ['', '', 'dae8ff', '231632', '9dcfe3', '', '', 'fa9c33'][i]
    if 'skin' in m:
        return ['', 'ba6644', 'e19771', '976384', 'b55c38', 'cc6e42', '', 'e88b4d'][i]
    if 'fur' in m:
        return '512333' if 'facial' not in m else '351627'
    if 'horn' in m or 'ivory' in m or 'white' in m or ('bone' in m):
        return ivory
    if 'gold' in m:
        return gold if 'trim' not in k else glint
    if 'silver' in m:
        return silver
    if 'bronze' in m:
        return bronze if 'dark' not in m else '663235'
    if 'leather' in m:
        return '4c2530'
    if 'tunic' in k or 'teal' in m or 'green' in m or ('crimson' in m) or ('turquoise' in m):
        return fabric
    return dark

def section(k, x):
    """Split the named rigid meshes into trunk, arm and leg draws."""
    a = 1 if x < 0 else 2
    if re.search('leg|foot|sandal|knee|greave|thigh|hoof|shin', k):
        return a + 2
    if re.search('arm |bracer|elbow|hand|shoulder|pauldron|spear|hoplon|shield|bident|weapon flame|trident|caduceus|serpent|staff |bow|floating solar', k) or k.endswith('arm') or 'armour teal' in k:
        return a
    return 0

def part(j):
    return parts[j]

def tri(j, a, b, c, col):
    a, b, c = map(V, (a, b, c))
    nr = (b - a).cross(c - a).normalized()
    if nr.length < 0.1:
        return
    verts, faces = part(j)
    idx = len(verts)
    verts.extend([(q, nr, col) for q in [a, b, c]])
    faces.append((idx, idx + 1, idx + 2))

def plate(j, col, coords, y, depth=0.03):
    p = [V((x, y, z)) for x, z in coords]
    ctr = sum(p, V()) / len(p)
    if (p[1] - p[0]).cross(p[2] - p[0]).y > 0:
        p.reverse()
    for a, b in zip(p, p[1:] + p[:1]):
        tri(j, a, b, ctr + V((0, -depth, 0)), col)
        tri(j, b, a, ctr + V((0, depth * 0.6, 0)), col)

def gem(j, col, x, y, z, w, h, d=0.016):
    plate(j, col, [(x, z + h), (x - w, z), (x, z - h), (x + w, z)], y, d)

def ray(j, col, start, end, r=0.014, w=0.006, N=6):
    a, b = (V(start), V(end))
    q = (b - a).to_track_quat('Z', 'Y')
    for t in range(N):
        p, l = [q @ V((cos(i * 2 * pi / N), sin(i * 2 * pi / N), 0)) for i in (t, t + 1)]
        tri(j, a + p * r, a + l * r, b + p * w, col)
        tri(j, b + p * w, a + l * r, b + l * w, col)

def hoop(j, col, x, y, z, R, r, ns=24, start=0, end=2 * pi):

    def pt(u):
        return (x + R * cos(u), y, z + R * sin(u))
    for k in range(ns):
        ray(j, col, pt(start + (end - start) * k / ns), pt(start + (end - start) * (k + 1) / ns), r, r, 5)

def zeus(p):
    """The OBJ has no imported material library. Paint by local position."""
    x, y, z = p
    u = abs(x)
    if z > 1.57 and u < 0.26:
        if z < 1.83 and z > 1.74 and (y < -0.144) and (u < 0.125):
            return 'c87a58'
        return 'dceeff'
    if y > 0.131 and z < 1.5:
        return fabric
    if z < 0.55:
        return gold if z > 0.15 else dark
    if z < 0.976 and u < 0.315:
        return ivory if z < 0.856 else gold
    if u > 0.299:
        return gold if 0.99 < z < 1.28 or z > 1.46 else 'c87a58'
    if z > 1.44 and u > 0.16:
        return gold
    return 'bd7051'

def attire():
    """Build the armor, crowns, folded skirts and weapon details at a common two-metre scale."""
    X = [0, 0.115, 0.095, 0.25, 0.25, 0.105, 0.29, 0.14][i] * scale
    Y = [0, -0.33, -0.24, -0.51, -0.51, -0.26, -0.56, -0.325][i] * scale
    Z = ([0, 2.79, 2.69, 4.92, 4.92, 2.77, 4.83, 4.84][i] - lo.z) * scale
    chest = [1.44, 1.29, 1.34, 1.33, 1.39, 1.34, 1.35, 1.43][i]
    depth = [-0.171, -0.31, -0.281, -0.31, -0.31, -0.29, -0.32, -0.24][i]
    belt = [0.93, 0.827, 0.96, 0.765, 0.82, 0.89, 0.79, 1.0][i]
    for d in [-1, 1]:
        if i:
            ray(0, ink, (d * 0.32 * X, Y - 0.005, Z + 0.032), (d * 1.68 * X, Y + 0.01, Z + 0.071), 0.021, 0.007)
            ray(0, light, (d * 0.56 * X, Y - 0.007, Z), (d * 1.44 * X, Y - 0.006, Z + 0.015), 0.009, 0.004)
        if i in [2, 5, 7]:
            ray(3 if d < 0 else 4, bronze, (piv[3 if d < 0 else 4][0], -0.01, 0.075), (piv[3 if d < 0 else 4][0], -0.005, 0.264), 0.051, 0.056)
        if i in [2, 5, 7]:
            ray(0, '963c3c', (0, Y + 0.023, Z - 0.113), (0.033 * d, Y + 0.03, Z - 0.107), 0.007, 0.002)
        if i in [0, 2, 3, 4, 6, 7]:
            root = [1.9, 0, 1.85, 1.9, 1.88, 0, 1.85, 1.86][i]
            yy = [-0.13, 0, -0.13, -0.17, -0.176, 0, -0.19, -0.106][i]
            for u in range(3 if i != 6 else 1):
                x = d * (0.032 + 0.068 * u)
                plate(0, gold if i != 3 else bronze, [(x - 0.053, root + 0.02), (x, root - 0.04), (x + 0.053, root + 0.02), (x + d * (0.028 + 0.04 * u), root + 0.136 + (i in [3, 4]) * 0.1 - u * 0.02)], yy + 0.015 * u, 0.025)
            gem(0, light, 0, yy - 0.028, root + 0.038, 0.026, 0.053)
        if i != 0:
            a = 1 if d < 0 else 2
            x = abs(piv[a][0])
            h = piv[a][2]
            for f in range(2):
                ray(a, glint, (d * (x - 0.098), -0.139, h + 0.066 - 0.056 * f), (d * (x + 0.156), -0.105, h + 0.007 - 0.056 * f), 0.013, 0.004)
            gem(a, light, d * x, -0.202, h + 0.016, 0.026, 0.048)
            p = piv[a + 2]
            gem(a + 2, gold, p[0], -0.11, p[2] * 0.55, 0.061, 0.193, 0.027)
            gem(a + 2, light, p[0], -0.141, p[2] * 0.55, 0.021, 0.086)
        for j in range(3):
            x = d * (0.095 + 0.045 * j)
            ray(0, gold if j != 1 else glint, (d * 0.04, depth + 0.008 * j, chest - 0.018 * j), (x + d * 0.115, depth + 0.065, chest + 0.098 - 0.033 * j), 0.013, 0.005)
        if i in [3, 4, 6, 7, 5]:
            for j in range(3):
                x = d * (j * 0.105 + 0.05)
                yy = -0.186 + 0.014 * j
                plate(0, fabric if j % 2 == 0 else dark, [(x - 0.062, belt), (x - 0.064, belt - 0.242 + j * 0.02), (x, belt - 0.313 + j * 0.022), (x + 0.064, belt - 0.242 + j * 0.02), (x + 0.062, belt)], yy, 0.029)
                ray(0, gold, (x - 0.06, yy - 0.015, belt - 0.218 + j * 0.02), (x, yy - 0.015, belt - 0.276 + j * 0.022), 0.008, 0.008)
                ray(0, gold, (x + 0.06, yy - 0.015, belt - 0.218 + j * 0.02), (x, yy - 0.015, belt - 0.276 + j * 0.022), 0.008, 0.008)
        if i in [3, 4, 6]:
            for j in range(3):
                h = belt + 0.08 + j * 0.103
                plate(0, dark, [(0, h + 0.04), (0, h - 0.052), (d * 0.25, h - 0.01), (d * 0.245, h + 0.09)], -0.182, 0.029)
                ray(0, bronze, (0, -0.208, h - 0.04), (d * 0.25, -0.169, h), 0.009, 0.007)
    gem(0, gold, 0, -0.218, belt, 0.11, 0.094)
    gem(0, light, 0, -0.242, belt, 0.047, 0.055)
    gem(0, gold, 0, depth, chest, 0.093, 0.119, 0.029)
    gem(0, light, 0, depth - 0.033, chest, 0.045, 0.067)
    if i == 6:
        gem(2, glint, 0.619, -0.06, 1.794, 0.058, 0.122)
        hoop(0, gold, 0, -0.345, 1.592, 0.069, 0.016)
        ray(2, bronze, (0.619, -0.058, 0.11), (0.619, -0.058, 1.81), 0.027, 0.03)
        for d in [-1, 1]:
            x = 0.619
            plate(2, '474360', [(x, 1.63), (x + 0.24 * d, 1.76), (x + 0.34 * d, 1.55), (x + 0.266 * d, 1.36), (x, 1.47)], -0.058, 0.045)
            plate(2, gold, [(x + 0.24 * d, 1.76), (x + 0.34 * d, 1.55), (x + 0.266 * d, 1.36), (x + 0.38 * d, 1.55)], -0.062, 0.026)
        gem(2, light, 0.619, -0.12, 1.55, 0.047, 0.092)
    if i == 1:
        hoop(1, gold, -0.625, -0.3, 0.975, 0.258, 0.013)
        for j in range(12):
            a = j * pi / 6
            ray(1, glint, (-0.625 + 0.106 * cos(a), -0.311, 0.975 + 0.106 * sin(a)), (-0.625 + 0.25 * cos(a), -0.308, 0.975 + 0.25 * sin(a)), 0.016, 0.002)
        gem(1, light, -0.625, -0.334, 0.975, 0.049, 0.093)
    if not i:
        pts = [(0.54, -0.19, 1.53), (0.344, -0.19, 1.113), (0.478, -0.19, 1.15), (0.286, -0.19, 0.662)]
        for j in range(3):
            ray(0, light, pts[j], pts[j + 1], 0.04, 0.009)
        for d in [-1, 1]:
            ray(0, light, (0.023 * d, -0.187, 1.808), (0.073 * d, -0.178, 1.82), 0.009, 0.006)
            for j in range(3):
                ray(0, gold, (0.25 * d, 0.06, 1.39), ((0.304 + 0.09 * j) * d, 0.09, 1.785 - 0.079 * j), 0.054, 0)
    if i == 3:
        for d in [-1, 1]:
            for j in range(3):
                ray(1 if d < 0 else 2, ink, (0.4 * d, 0.06, 1.4), ((0.446 + 0.087 * j) * d, 0.083, 1.85 - 0.117 * j), 0.068, 0)
    if i in (2, 7, 5):
        for j in range(3):
            for d in [-1, 1]:
                if i == 5:
                    ray(0, ivory, (d * 0.181, 0.01, 1.81), (d * (0.396 - j * 0.045), 0.18, 2.17 - j * 0.07), 0.022, 0)
                else:
                    ray(1, light, (-0.48, -0.09, 0.941 if i == 7 else 0.914), (-0.48 + j * 0.023, -0.085, (0.941 if i == 7 else 0.914) + d * (0.24 - j * 0.05)), 0.009, 0.001)

def convert():
    """Pack part-local positions at 8192 units per metre and reverse winding for Unity."""
    buf = bytearray(b'RAD1')
    buf += bytes([len(parts)])

    def xyz(v):
        return (-v[0], v[2], -v[1])
    for (verts, faces), pivot in zip(parts, piv):
        assert len(verts) > 0 and len(verts) < 65535
        buf.extend(struct.pack('<fffii', *xyz(pivot), len(verts), len(faces) * 3))
        for p, nr, col in verts:
            a = 255 if col == light else 112 if col in (gold, bronze, silver, glint) else 0
            buf.extend(struct.pack('<hhhbbb', *[round(f * 8192) for f in xyz(p - V(pivot))], *[round(f * 127) for f in xyz(nr)]) + bytes.fromhex(col) + bytes([a]))
        for a, b, c in faces:
            buf.extend(struct.pack('<HHH', a, c, b))
    path = out + n + '.bytes'
    open(path, 'wb').write(gzip.compress(buf, mtime=0))
    print('BAKED', n, len(buf), os.path.getsize(path), sum((len(f) for v, f in parts)), flush=True)
for i, n in enumerate(order):
    geo = get_geo(n)
    lo, hi = bounds(geo)
    scale = 2 / ([1.0015, 3.17, 3.05, 5.48, 5.46, 3.12, 5.44, 5.46][i] - lo.z)
    fabric = cloth[i]
    light = accent[i]
    ax = [0, 0.58, 0.42, 1, 1, 0.52, 1, 0.83][i]
    az = [0, 2.15, 2.13, 3.8, 3.8, 2.16, 3.75, 3.95][i]
    lx = [0, 0.29, 0.22, 0.42, 0.42, 0.28, 0.43, 0.34][i]
    piv = [(0, 0, 0)] + [(d * ax * scale, 0, (az - lo.z) * scale) for d in [-1, 1]] + [(d * lx * scale, 0, 0.796) for d in [-1, 1]]
    if not i:
        piv = piv[:1]
    parts = [([], []) for _ in piv]
    for o in geo:
        m = o.data
        m.calc_loop_triangles()
        count = len(m.loop_triangles)
        if count > (280 if i else 15000):
            mod = o.modifiers.new('Reduce', 'DECIMATE')
            mod.ratio = (max(165, min(640, count * 0.26)) if i else 15500) / count
    dg = bpy.context.evaluated_depsgraph_get()
    for o in geo:
        k = clean(o.name).lower()
        col = style(k, clean(o.data.materials[0].name) if o.data.materials and o.data.materials[0] else '')
        j = section(k, center(o).x)
        shift = V()
        if i == 2 and 'bow' in k and (k != 'elbow'):
            shift = V((0.396, 0.04, -0.255))
        if i == 7 and ('bow' in k or 'floating solar' in k) and (k != 'elbow'):
            shift = V((0.815, -0.075, -0.88))
        if i in (3, 4) and re.search('bident|trident|weapon flame', k):
            shift.x = -0.29
        if i == 2 and 'crescent moon' in k:
            shift.z = -0.085
        if i == 5 and re.search('caduceus|serpent|staff ', k):
            shift = V((-0.132, 0.057, 0))
        if i == 6 and 'horn' in k:
            j = 0
        if i == 7 and k == 'eyebrow':
            j = 0
        verts, faces = part(j)
        m = o.evaluated_get(dg).data
        m.calc_loop_triangles()
        base = len(verts)
        for v in m.vertices:
            p = (v.co + shift - V((0, 0, lo.z))) * scale
            verts.append((p, v.normal.copy(), col if i else zeus(p)))
        for tri0 in m.loop_triangles:
            faces.append(tuple((base + x for x in tri0.vertices)))
    for o in geo:
        bpy.data.objects.remove(o, do_unlink=True)
    attire()
    convert()
