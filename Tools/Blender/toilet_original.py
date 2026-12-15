# Туалет в оригинальном состоянии из DINER.fbx: без среза, без открытых дверец кабинок,
# с родными материалами и объектами на их координатах. Только добавлены камера и холодный
# свет, чтобы комнату было видно. Cycles CPU, lens 45.
import bpy, sys, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, outdir = argv[0], argv[1]
os.makedirs(outdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
scene = bpy.context.scene

base = os.path.dirname(src)
TEXDIR = os.path.join(os.path.dirname(base), "Textures")
if not os.path.isdir(TEXDIR):
    TEXDIR = os.path.join(base, "Textures")
bpy.ops.file.find_missing_files(directory=TEXDIR)


# мягкий холодный свет внутри туалета (в FBX нет ламп, только меш светильника)
def add_area(name, loc, size, energy, color, size_y=None, aim=None):
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = energy
    ld.color = color
    ld.shape = "RECTANGLE"
    ld.size = size
    ld.size_y = size_y or size
    ob = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(ob)
    ob.location = Vector(loc)
    d = Vector(aim) - Vector(loc) if aim else Vector((0, 0, -1))
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return ob


add_area("KeyCold", (-8.0, 10.3, 3.28), 1.6, 320, (0.86, 0.95, 0.94), size_y=2.2)
add_area("DimTube", (-7.0, 13.2, 3.24), 1.0, 75, (0.80, 0.92, 0.90), size_y=1.2)
add_area("SinkFill", (-8.4, 8.5, 2.5), 1.0, 45, (0.88, 0.96, 0.95), size_y=0.5,
         aim=(-8.4, 9.0, 1.0))

world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = (0.010, 0.014, 0.012, 1.0)
bg.inputs["Strength"].default_value = 0.35

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = int(os.environ.get("TOI_SAMPLES", "48"))
scene.cycles.use_denoising = True
scene.view_settings.view_transform = "AgX"
scene.view_settings.exposure = 0.05
W = int(os.environ.get("TOI_RES", "1600"))
H = int(round(W * 9 / 16))
scene.render.resolution_x = W
scene.render.resolution_y = H
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 45.0
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

# три близких кадра: кабинки с закрытыми дверцами, раковины с зеркалами, общий вид изнутри
shots = {
    "orig_cubicles": dict(pos=(-4.30, 8.35, 1.85), tgt=(-7.30, 11.95, 1.45)),
    "orig_sink": dict(pos=(-5.50, 10.95, 1.62), tgt=(-8.80, 8.30, 1.25)),
    "orig_room": dict(pos=(-9.65, 11.20, 1.68), tgt=(-6.35, 8.05, 1.25)),
}
only = os.environ.get("TOI_SHOTS")
if only:
    keep = set(s.strip() for s in only.split(","))
    shots = {k: v for k, v in shots.items() if k in keep}

for name, s in shots.items():
    cam.location = Vector(s["pos"])
    d = Vector(s["tgt"]) - Vector(s["pos"])
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(outdir, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("WROTE", scene.render.filepath)
