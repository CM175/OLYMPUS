"""Rebuild Portraits.png from exported figures."""
import sys, os, gzip, struct, io
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from studio import *
out = '../../Assets/OlympusDawn/Resources/Radiance/'
trans = True
s.render.film_transparent = trans
s.render.resolution_x = 1792
s.render.resolution_y = s.render.resolution_x * 5 // 8
s.render.image_settings.color_mode = 'RGBA'
s.render.image_settings.compression = 85
s.cycles.use_denoising = False
s.cycles.max_bounces = 1
s.cycles.sample_clamp_indirect = 1.6
s.cycles.sample_clamp_direct = 3.5
cam.data.ortho_scale = 9.6
s.world.color = rgb('5e7088')[:3]

def surface(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    T = m.node_tree
    m.cycles.emission_sampling = 'NONE'
    bs = T.nodes.get('Principled BSDF')
    for key, attr in [('Base Color', 'Tint'), ('Emission Color', 'Emissive')]:
        node = T.nodes.new('ShaderNodeVertexColor')
        node.layer_name = attr
        T.links.new(node.outputs[0], bs.inputs[key])
    bs.inputs['Emission Strength'].default_value = 2.25
    bs.inputs['Metallic'].default_value = 0.23
    bs.inputs['Roughness'].default_value = 0.37
    return m
material = surface('Ambrosia')

def read(n):
    """Reconstruct the same RAD1 data that ships to Unity, including emission."""
    b = io.BytesIO(gzip.decompress(open(out + n + '.bytes', 'rb').read()))

    def get(code):
        return struct.unpack('<' + code, b.read(struct.calcsize('<' + code)))

    def vec(x, y, z):
        return V((-x, -z, y))
    assert b.read(4) == b'RAD1'
    for j in range(get('B')[0]):
        x, y, z, v, f = get('fffii')
        pivot = vec(x, y, z)
        pts = []
        norms = []
        cols = []
        emit = []
        for k in range(v):
            x, y, z, u, vv, w, r, g, l, a = get('hhhbbbBBBB')
            pts.append(vec(x, y, z) / 8192)
            norms.append(vec(u, vv, w).normalized())
            c = tuple(((t / 255) ** 2.2 for t in (r, g, l))) + (1.0,)
            cols.append(c)
            emit.append(c if a == 255 else (0, 0, 0, 1))
        faces = [(a, b, c) for a, c, b in (get('HHH') for k in range(f // 3))]
        mesh = bpy.data.meshes.new(n)
        mesh.from_pydata(pts, [], faces)
        mesh.update()
        mesh.shade_smooth()
        mesh.normals_split_custom_set_from_vertices(norms)
        for key, arr in [('Tint', cols), ('Emissive', emit)]:
            layer = mesh.color_attributes.new(name=key, type='FLOAT_COLOR', domain='POINT')
            layer.data.foreach_set('color', [z for c in arr for z in c])
        mesh.materials.append(material)
        yield (obj(n, mesh), pivot)
for i, n in enumerate(order):
    x = -3.6 + 2.4 * (i % 4)
    h = [2.48, 2.48, 2.48, 2.64, 2.6, 2.5, 2.57, 2.57][i]
    z = 0.23 - 3 * (i // 4)
    angle = [0.12, -0.23, -0.14, 0.23, 0.24, 0.25, 0.18, -0.18][i]
    mat = Matrix.Translation((x, 0, z)) @ Matrix.Rotation(angle, 4, 'Z') @ Matrix.Scale(2.56 / h, 4)
    for j, (o, p) in enumerate(read(n)):
        rotX = [0, 0.2, -0.125, -0.14, 0.13][j]
        if j < 3 and j > 0 and (i != 6):
            rotX = -0.15 if i in (1, 2, 7) and j == 1 or (i in (3, 4, 5) and j == 2) else 0.14
        o.matrix_world = mat @ Matrix.Translation(p) @ Matrix.Rotation(rotX, 4, 'X') @ Matrix.Rotation([0, 0.046, -0.046, 0.118, -0.118][j], 4, 'Y')
s.cycles.samples = int(os.environ.get('SAMPLES', 48))
render(out + 'Portraits')
