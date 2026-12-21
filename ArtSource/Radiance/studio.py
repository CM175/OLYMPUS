"""Common orthographic Blender studio for the eight supplied character meshes."""
import bpy, glob, os, re, json
from mathutils import Vector as V
if not bpy.app.background:
    raise RuntimeError('Run in a separate Blender background process.')
os.chdir(os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)

def load(n):
    path = '../../Assets/Characters/ZeusModel.obj' if n == 'Zeus' else '../../Assets/Models/' + n + 'Model.fbx'
    if path.endswith('fbx'):
        bpy.ops.import_scene.fbx(filepath=os.path.abspath(path))
    else:
        bpy.ops.wm.obj_import(filepath=os.path.abspath(path))
    models = [o for o in bpy.context.selected_objects if o.type == 'MESH']
    for ob in [o for o in bpy.context.selected_objects if o.type != 'MESH']:
        bpy.data.objects.remove(ob, do_unlink=True)
    return models

def clean(n):
    return re.sub('\\.\\d+$', '', n)
import bpy, sys, os, math, re, json
from mathutils import Vector as V, Matrix, Quaternion
from math import pi, sin, cos
order = ['Zeus', 'Achillies', 'Artemis', 'Hades', 'Poseidon', 'Hermes', 'Minotaur', 'Apollo']
s = bpy.context.scene
s.render.engine = 'CYCLES'
s.cycles.samples = int(os.environ.get('SAMPLES', 3))
s.cycles.use_denoising = False
s.cycles.max_bounces = 1
s.render.resolution_x = 1440
s.render.resolution_y = 840
s.render.resolution_percentage = 100
s.view_settings.view_transform = 'AgX'
s.view_settings.look = 'AgX - Medium High Contrast'

def rgb(v):
    return tuple((pow(int(v[i:i + 2], 16) / 255, 2.2) for i in (0, 2, 4))) + (1.0,)

def obj(name, data):
    o = bpy.data.objects.new(name, data)
    s.collection.objects.link(o)
    return o

def sun(pos, strength, color):
    l = bpy.data.lights.new('Studio', 'SUN')
    l.energy = strength
    l.angle = 0.22
    l.color = rgb(color)[:3]
    o = obj('Studio', l)
    o.rotation_euler = V(pos).to_track_quat('-Z', 'Y').to_euler()
cam = obj('Lens', bpy.data.cameras.new('Lens'))
s.camera = cam
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 8
cam.location = (0, -22, 0)
cam.rotation_euler = (pi / 2, 0, 0)
sun((1, 1, -1.4), 3.1, 'FFE3C2')
sun((-1, 0.6, -0.18), 1.4, '90C9FF')
sun((0.2, -1, -0.6), 4.4, 'FFCB84')
s.world = bpy.data.worlds.new('Nocturne')
s.world.color = rgb('424F63')[:3]

def get_geo(n):
    """Bake source transforms and discard studio props before calculating proportions."""
    bpy.ops.object.select_all(action='DESELECT')
    geo = load(n)
    for o in geo[:]:
        if o.name.lower().startswith(('ground', 'display floor', 'camera', 'plane')) or max(o.dimensions) > 40:
            geo.remove(o)
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        o.data = o.data.copy()
        o.data.transform(o.matrix_world)
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        o.data.update()
    bpy.context.view_layer.update()
    return geo

def center(o):
    return sum((V(c) for c in o.bound_box), V()) / 8

def bounds(geo):
    vv = [pt for obj in geo for pt in obj.bound_box]
    return (V([min((p[i] for p in vv)) for i in range(3)]), V([max((p[i] for p in vv)) for i in range(3)]))

def render(path):
    s.render.filepath = os.path.abspath(path + '.png')
    bpy.ops.render.render(write_still=True)
