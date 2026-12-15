# Отдельная сцена туалета забегаловки: оригинальная планировка туалета из DINER.fbx
# (стены/пол/потолок — полигоны корпуса DINER, кабинки вдоль задней стены с дверями к центру,
# раковины с зеркалами и дозаторами вдоль передней стены, дверь с табличкой, сушилка, бумажные
# дозаторы), холодный флуоресцентный свет и одна тусклая лампа над кабинками.
# 2.5D-обзор — со срезом передней стены и потолка, близкие кадры — изнутри. Cycles CPU, lens 45.
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, outdir = argv[0], argv[1]
os.makedirs(outdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
scene = bpy.context.scene
IMPORTED = list(scene.objects)

base = os.path.dirname(src)
TEXDIR = os.path.join(os.path.dirname(base), "Textures")
if not os.path.isdir(TEXDIR):
    TEXDIR = os.path.join(base, "Textures")
bpy.ops.file.find_missing_files(directory=TEXDIR)

for ob in IMPORTED:
    ob.hide_render = True
    ob.hide_viewport = True


def find(name):
    for ob in IMPORTED:
        if ob.name == name:
            return ob
    return None


def texpath(tex_file):
    # в копиях пака расширения местами .jpg вместо .jpeg — ищем по имени без расширения
    p = os.path.join(TEXDIR, tex_file)
    if os.path.exists(p):
        return p
    stem = os.path.splitext(tex_file)[0]
    for e in (".jpg", ".jpeg", ".png"):
        q = os.path.join(TEXDIR, stem + e)
        if os.path.exists(q):
            return q
    print("NO TEX", tex_file)
    return p


def mat(name, tex_file, rough=0.6, metal=0.0, tint=None, worlduv=None):
    # материал с текстурой и тайлингом по мировым координатам
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    path = texpath(tex_file)
    if not os.path.exists(path):
        return m
    img = bpy.data.images.load(path)
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    out = t.outputs["Color"]
    if worlduv:
        mp = nt.nodes.new("ShaderNodeMapping")
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        mp.inputs["Scale"].default_value = (worlduv, worlduv, worlduv)
        nt.links.new(geo.outputs["Position"], mp.inputs["Vector"])
        nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
    if tint:
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        nt.links.new(out, mix.inputs[6])
        mix.inputs[7].default_value = tint + (1.0,)
        out = mix.outputs[2]
    nt.links.new(out, bsdf.inputs["Base Color"])
    return m


def emission_mat(name, color, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = color + (1.0,)
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return m


def plain(name, color, rough=0.5, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = color + (1.0,)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m


def bbox(ob):
    pts = [ob.matrix_world @ Vector(v) for v in ob.bound_box]
    mn = Vector((min(p[i] for p in pts) for i in range(3)))
    mx = Vector((max(p[i] for p in pts) for i in range(3)))
    return mn, mx


def show(ob):
    if ob is None:
        return None
    ob.hide_render = False
    ob.hide_viewport = False
    return ob


def bake_world(ob):
    # запечь мировую матрицу в меш и обнулить трансформ (удобно для среза/новых материалов)
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.update()


def add_area(name, loc, size, energy, color, size_y=None, aim=None):
    # area-свет; aim — точка, на которую смотрит свет (по умолчанию вниз)
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = energy
    ld.color = color
    ld.shape = "RECTANGLE"
    ld.size = size
    ld.size_y = size_y if size_y is not None else size
    ob = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(ob)
    ob.location = loc
    if aim is not None:
        d = Vector(aim) - Vector(loc)
        ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return ob


# ---------------- корпус туалета: полигоны DINER ----------------
# индексы полигонов исходного меша DINER (из probe_shell)
KEEP_BACK = {221, 223, 224, 225, 226}          # задняя, левая и правая стены (Wood_05)
KEEP_FRONT = {165, 217, 218, 219}              # передняя стена с дверным проёмом и откосы
KEEP_CEIL = {240, 241}                         # потолок (Concrete_01)
SHELL_ALL = KEEP_BACK | KEEP_FRONT | KEEP_CEIL

M_WOOD = mat("ToiletWood", "Wood_05.jpg", 0.55, tint=(0.92, 0.98, 0.90), worlduv=0.42)
M_CEIL = mat("CeilMat", "Concrete_01.png", 0.92, tint=(0.62, 0.68, 0.62), worlduv=0.55)
M_REVEAL = mat("RevealMat", "Plaste.jpg", 0.80, tint=(0.72, 0.78, 0.72), worlduv=0.8)
M_FLOOR = mat("FloorTile", "Tiles_01.jpg", 0.34, tint=(1.05, 1.12, 1.08), worlduv=0.85)


def shell_from(diner, keep, name):
    # копия меша DINER только с нужными полигонами; материалы FBX заменены на мировые UV
    me = diner.data.copy()
    for i, m in enumerate(me.materials):
        nm = m.name if m else ""
        if nm.startswith("Wood_05"):
            me.materials[i] = M_WOOD
        elif nm.startswith("Concrete_01"):
            me.materials[i] = M_CEIL
        elif nm.startswith("Plaste"):
            me.materials[i] = M_REVEAL
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    kill = [f for f in bm.faces if f.index not in keep]
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.matrix_world = diner.matrix_world.copy()
    bake_world(ob)
    return show(ob)


diner = find("DINER")
ROOM_ALL = shell_from(diner, SHELL_ALL, "RoomShell")
ROOM_BACK = shell_from(diner, KEEP_BACK, "RoomWallsBack")      # для обзора-среза: без передней стены и потолка


def crop_floor():
    # оригинальный пол Tiles_01 уходит за правую стену в соседнюю комнату — обрезаем по толщине стены
    fl = show(find("Tiles_01"))
    fl.data = fl.data.copy()
    bake_world(fl)
    fl.data.materials.clear()
    fl.data.materials.append(M_FLOOR)
    bm = bmesh.new()
    bm.from_mesh(fl.data)
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector((-3.75, 0, 0)), plane_no=Vector((1, 0, 0)), clear_outer=True)
    # подстраховать масштаб UV не нужно: тайлинг мировой (Geometry Position)
    bm.to_mesh(fl.data)
    bm.free()
    return fl


FLOOR = crop_floor()

# передняя стена и потолок для обзора-среза скрываются вместе с дверью, зеркалами и табличкой
FRONT_PARTS = [ROOM_ALL]


def set_cutaway(cut):
    # cut=True — обзор-срез: убрать переднюю стену, потолок, дверь, зеркала, табличку и откосы
    ROOM_ALL.hide_render = cut
    ROOM_ALL.hide_viewport = cut
    ROOM_BACK.hide_render = not cut
    ROOM_BACK.hide_viewport = not cut
    for ob in CUT_HIDE:
        if ob is not None:
            ob.hide_render = cut
            ob.hide_viewport = cut


# ---------------- оригинальные объекты туалета на родных местах ----------------
for nm in ("Cubicles", "Cubicles_Door", "Cubicles_Door_01", "Cubicles_Door_02",
           "Toilet", "Toilet_01", "Toilet_02",
           "Paper_dispenser", "Paper_dispenser_01", "Paper_dispenser_02", "Paper_dispenser_03",
           "Washbasin", "Soap_dispenser", "Soap_dispenser_01", "Hand_dryer",
           "Door", "Door_frame_01", "M"):
    show(find(nm))

# зеркала: материал-зеркало вместо пустых слотов
MIRROR = plain("MirrorMat", (0.92, 0.94, 0.95), 0.06, 1.0)
mir = show(find("Mirrors"))
mir.data.materials.clear()
mir.data.materials.append(MIRROR)

# табличка TOILET: оригинальная геометрия + непрозрачная текстура Toilet_sing.jpeg
sing = show(find("Toilet_sing"))
M_SING = bpy.data.materials.new("SingMat")
M_SING.use_nodes = True
_sb = M_SING.node_tree.nodes["Principled BSDF"]
_sb.inputs["Roughness"].default_value = 0.5
_tex_sing = os.path.join(TEXDIR, "Toilet_sing.jpeg")
if os.path.exists(_tex_sing):
    _img = bpy.data.images.load(_tex_sing, check_existing=True)
    _tn = M_SING.node_tree.nodes.new("ShaderNodeTexImage")
    _tn.image = _img
    M_SING.node_tree.links.new(_tn.outputs["Color"], _sb.inputs["Base Color"])
    M_SING.node_tree.links.new(_tn.outputs["Color"], _sb.inputs["Emission Color"])
    _sb.inputs["Emission Strength"].default_value = 0.9
else:
    print("NO TEX Toilet_sing.jpeg")
sing.data.materials.clear()
sing.data.materials.append(M_SING)

CUT_HIDE = [mir, sing, find("Door"), find("Door_frame_01"), find("M")]

# среднюю дверцу кабинки приоткрываем (вращение вокруг родной петли) — видно унитаз
# все три дверцы кабинок приоткрыты вокруг родных петель — видны унитазы и перегородки
for _dn in ("Cubicles_Door", "Cubicles_Door_01", "Cubicles_Door_02"):
    _d = find(_dn)
    if _d is not None:
        _d.rotation_euler.z += math.radians(80)

# дверь — своя текстура Door.jpg
M_DOOR = mat("DoorMat", "Door.jpg", 0.5, tint=(0.98, 1.0, 0.96))
_door = find("Door")
if _door is not None:
    _door.data.materials.clear()
    _door.data.materials.append(M_DOOR)


# ---------------- свет: холодный флуоресцент ----------------
# потолочный светильник Lights_12 — эмиссия зеленовато-белая
lamp = show(find("Lights_12"))
if lamp is not None and len(lamp.data.materials):
    for i in range(len(lamp.data.materials)):
        lamp.data.materials[i] = emission_mat("TubeGlow_%d" % i, (0.80, 1.0, 0.86), 9.0)

# основной холодный свет под потолком и тусклая лампа над кабинками
add_area("KeyCold", (-8.0, 10.3, 3.28), 1.6, 320, (0.78, 0.96, 0.85), size_y=2.2)
add_area("DimTube", (-7.0, 13.2, 3.24), 1.0, 75, (0.62, 0.85, 0.66), size_y=1.2)
# мягкая подсветка от двери/раковины, чтобы не проваливались углы
add_area("SinkFill", (-8.4, 8.5, 2.5), 1.0, 45, (0.80, 0.95, 0.88), size_y=0.5,
         aim=(-8.4, 9.0, 1.0))

world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = (0.010, 0.014, 0.012, 1.0)
bg.inputs["Strength"].default_value = 0.35

# ---------------- рендер и кадры ----------------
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

# обзор — 2.5D-срез: передняя стена и потолок скрыты, камера сверху-спереди
shots = {
    "t_overview": dict(pos=(-6.0, -1.6, 5.9), tgt=(-7.35, 11.23, 1.05), cut=True),
    "t_cubicles": dict(pos=(-6.35, 8.42, 1.78), tgt=(-7.15, 12.9, 1.22), cut=False),
    "t_sink": dict(pos=(-5.55, 11.0, 1.62), tgt=(-8.7, 8.35, 1.28), cut=False),
    "t_door": dict(pos=(-4.55, 11.25, 1.62), tgt=(-6.0, 8.0, 1.35), cut=False),
}
only = os.environ.get("TOI_SHOTS")
if only:
    keep = set(s.strip() for s in only.split(","))
    shots = {k: v for k, v in shots.items() if k in keep}

for name, s in shots.items():
    set_cutaway(bool(s.get("cut")))
    # в обзоре-срезе светим шире, чтобы читалась комната целиком
    for ob in scene.objects:
        if ob.type == "LIGHT" and ob.name.startswith(("KeyCold", "DimTube")):
            pass
    cam.location = Vector(s["pos"])
    d = Vector(s["tgt"]) - Vector(s["pos"])
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(outdir, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("WROTE", scene.render.filepath)
