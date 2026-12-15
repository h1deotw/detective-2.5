# Плоская диорама забегаловки: корпус боксами, мебель из DINER.fbx.
# Зал вытянут вдоль X, глубина один ряд, камера почти фронтальная, тёмный нуар.
import bpy, sys, os, math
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


def mat(name, tex_file, rough=0.6, metal=0.0, tint=None, uvscale=None, worlduv=None):
    # материал с текстурой и, если нужно, тонировкой (умножение цвета)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    path = os.path.join(TEXDIR, tex_file)
    img = bpy.data.images.load(path) if os.path.exists(path) else None
    if img:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = img
        if worlduv:
            # тайлинг по мировым координатам: у бокса UV всего 0..1 на грань, иначе текстура растянута
            mp = nt.nodes.new("ShaderNodeMapping")
            geo = nt.nodes.new("ShaderNodeNewGeometry")
            mp.inputs["Scale"].default_value = (worlduv, worlduv, worlduv)
            nt.links.new(geo.outputs["Position"], mp.inputs["Vector"])
            nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        elif uvscale:
            mp = nt.nodes.new("ShaderNodeMapping")
            tc = nt.nodes.new("ShaderNodeTexCoord")
            mp.inputs["Scale"].default_value = (uvscale, uvscale, uvscale)
            nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
            nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        out = t.outputs["Color"]
        if tint:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(out, mix.inputs[6])
            mix.inputs[7].default_value = tint + (1.0,)
            out = mix.outputs[2]
        nt.links.new(out, bsdf.inputs["Base Color"])
    else:
        print("NO TEX", tex_file)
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
    # однотонный материал без текстуры: шнуры, мелкая фурнитура
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = color + (1.0,)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m


def lit_plain(name, color, emis_col, emis_str, rough=0.5, metal=0.0):
    # однотонный материал с лёгкой собственной подсветкой: абажур лампы, плафоны
    m = plain(name, color, rough, metal)
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Emission Color"].default_value = emis_col + (1.0,)
    b.inputs["Emission Strength"].default_value = emis_str
    return m


def floor_mat(name, tex_file, rough=0.95, tint=(2.7, 2.55, 2.2), worlduv=1.15):
    # пол: тот же линолеум, что на исходной модели, но мелко затайлен и матовый —
    # крупная плитка из текстуры давала в кадре тёмную «клетку»
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nodes, links = nt.nodes, nt.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.12
    path = os.path.join(TEXDIR, tex_file)
    if not os.path.exists(path):
        print("NO TEX", tex_file)
        return m
    geo = nodes.new("ShaderNodeNewGeometry")
    mp = nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (worlduv, worlduv, worlduv)
    links.new(geo.outputs["Position"], mp.inputs["Vector"])
    t = nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(path)
    t.interpolation = "Linear"
    links.new(mp.outputs["Vector"], t.inputs["Vector"])
    mix = nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    links.new(t.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = tint + (1.0,)
    # неровность альбедо: крупный шум 0.8…1.18, чтобы тайлинг не бросался в глаза
    nz = nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.22
    nz.inputs["Detail"].default_value = 2.0
    links.new(mp.outputs["Vector"], nz.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.80, 0.80, 0.80, 1.0)
    ramp.color_ramp.elements[1].color = (1.18, 1.18, 1.18, 1.0)
    links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    mul = nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs["Factor"].default_value = 1.0
    links.new(mix.outputs[2], mul.inputs[6])
    links.new(ramp.outputs["Color"], mul.inputs[7])
    links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    return m


def box(name, mn, mx, material, uv=2.0):
    # куб по двум углам: пол, стены, потолок, стойка
    c = [(mn[i] + mx[i]) / 2 for i in range(3)]
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=c)
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        ob.data.materials.append(material)
    try:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.cube_project(cube_size=uv)
        bpy.ops.object.mode_set(mode="OBJECT")
    except Exception as e:
        print("UV FAIL", name, e)
    return ob


def bbox(ob):
    pts = [ob.matrix_world @ Vector(v) for v in ob.bound_box]
    mn = Vector((min(p[i] for p in pts) for i in range(3)))
    mx = Vector((max(p[i] for p in pts) for i in range(3)))
    return mn, mx


def brighten(ob, k):
    # множитель к текстуре материала: тёмные кожа/дерево иначе проваливаются в чёрный
    rgb = k if isinstance(k, (tuple, list)) else (k, k, k)
    for m in ob.data.materials:
        if not m or not m.use_nodes:
            continue
        b = m.node_tree.nodes.get("Principled BSDF")
        if not b:
            continue
        src = b.inputs["Base Color"]
        if not src.is_linked:
            c = src.default_value
            src.default_value = (c[0] * rgb[0], c[1] * rgb[1], c[2] * rgb[2], 1.0)
            continue
        tex = src.links[0].from_socket
        mix = m.node_tree.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        m.node_tree.links.new(tex, mix.inputs[6])
        mix.inputs[7].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        m.node_tree.links.new(mix.outputs[2], b.inputs["Base Color"])
    return ob


def dull(ob, col_mul, rough_add):
    # столешницы кабинок выбивались в белое: копия материала, ниже альбедо, выше шероховатость
    for i, m in enumerate(ob.data.materials):
        if not m or not m.use_nodes:
            continue
        m = m.copy()
        ob.data.materials[i] = m
        b = m.node_tree.nodes.get("Principled BSDF")
        if not b:
            continue
        src = b.inputs["Base Color"]
        if not src.is_linked:
            c = src.default_value
            src.default_value = (c[0] * col_mul, c[1] * col_mul, c[2] * col_mul, 1.0)
        r = b.inputs["Roughness"]
        r.default_value = min(1.0, r.default_value + rough_add)
    return ob


def place(ob, tx, ty, tz=None, rotz=0.0, snap_floor=True):
    # bbox-центр объекта в (tx,ty,tz), поворот вокруг центра; snap_floor ставит низ на 0
    mn, mx = bbox(ob)
    c = (mn + mx) / 2
    M = Matrix.Translation(Vector((tx, ty, tz if tz is not None else c.z))) \
        @ Matrix.Rotation(rotz, 4, "Z") @ Matrix.Translation(-c)
    ob.matrix_world = M @ ob.matrix_world
    bpy.context.view_layer.update()
    if snap_floor:
        mn2, _ = bbox(ob)
        ob.matrix_world = Matrix.Translation(Vector((0, 0, -mn2.z))) @ ob.matrix_world
    ob.hide_render = False
    ob.hide_viewport = False
    bpy.context.view_layer.update()
    return ob


def squeeze_x(ob, k):
    # ужать объект по мировой оси X вокруг его центра (перегородка кабинки)
    mn, mx = bbox(ob)
    cx = (mn.x + mx.x) / 2
    T = Matrix.Translation((cx, 0, 0)) @ Matrix.Diagonal((k, 1.0, 1.0, 1.0)) \
        @ Matrix.Translation((-cx, 0, 0))
    ob.matrix_world = T @ ob.matrix_world
    bpy.context.view_layer.update()
    return ob


def squeeze_z(ob, k):
    # ужать по мировой Z от пола: передний силуэт остаётся стоять на полу, но не лезет в кадр
    mn, mx = bbox(ob)
    z0 = mn.z
    T = Matrix.Translation((0, 0, z0)) @ Matrix.Diagonal((1.0, 1.0, k, 1.0)) \
        @ Matrix.Translation((0, 0, -z0))
    ob.matrix_world = T @ ob.matrix_world
    bpy.context.view_layer.update()
    return ob


def clone(ob, suffix):
    n = ob.copy()
    n.data = ob.data.copy()
    n.name = ob.name + suffix
    for coll in ob.users_collection:
        coll.objects.link(n)
    return n


# ---------------- корпус ----------------
X0, X1 = -1.9, 27.0          # зал продлён влево: там выход на улицу
YW, T = 6.20, 0.30          # YW — внутренняя плоскость задней стены
CZ = 3.30                    # потолок
SILL, HEAD = 1.25, 2.66      # подоконник / верх окна
YFRONT = -2.0                # обрез диорамы: пол/стены/потолок кончаются в 5 м перед камерой (было 8.5 — пустого пола в кадре вдвое больше, чем нужно)

# пол как на исходной модели: светлый тёплый крапчатый линолеум, матовый, без крупной клетки
M_FLOOR = floor_mat("FloorMat", "Tiles.jpg", 0.95, tint=(3.05, 2.72, 2.15), worlduv=1.15)
M_WALL = mat("WallMat", "Plaste.jpg", 0.70, tint=(0.42, 0.42, 0.38))
M_WALLR = mat("WallEndMat", "Plaste.jpg", 0.70, tint=(0.17, 0.14, 0.11))
M_WAIN = mat("WainMat", "Wood_03.jpg", 0.55, tint=(0.30, 0.21, 0.15))
M_CEIL = mat("CeilMat", "Plaste.jpg", 0.90, tint=(0.20, 0.19, 0.17))
M_WOOD = mat("CounterWood", "Wood_03.jpg", 0.50, tint=(0.45, 0.34, 0.26))
M_FACADE = mat("CounterFacade", "Wood_03.jpg", 0.50, tint=(0.72, 0.55, 0.42))
M_TOP = mat("CounterTop", "Marble.jpg", 0.50, tint=(0.55, 0.52, 0.46))
M_BLIND = mat("BlindsMat", "V.png", 0.85, tint=(0.34, 0.44, 0.58))
M_CORD = plain("CordDark", (0.05, 0.045, 0.04), 0.45, 0.8)
M_SHADE = lit_plain("PendantShade", (0.62, 0.62, 0.64), (0.95, 0.80, 0.60), 0.55, 0.45, 0.35)

box("Floor", (X0, YFRONT, -0.20), (X1, YW + T, 0.0), M_FLOOR, 1.0)
# торец-срез пола: та же плитка, притемнённая — низ кадра читается как край сцены,
# а не как чёрная дыра (при укороченной диораме на срез приходится четверть кадра)
M_CUT = floor_mat("CutFaceMat", "Tiles.jpg", 1.0, tint=(0.40, 0.35, 0.29), worlduv=1.15)
box("CutFace", (X0, YFRONT - 1.40, -9.0), (X1, YFRONT + 0.01, 0.005), M_CUT, 1.0)
ceil = box("Ceiling", (X0 - T, YFRONT - 1.0, CZ), (X1 + T, YW + T, CZ + 0.20), M_CEIL, 2.0)
ceil.visible_glossy = False      # иначе по потолку пошли светлые полосы/дуга от ламп

# левая торцевая стена глухая: выход теперь в задней стене, у левого угла
# торцевые стены дотянуты к камере: иначе при взгляде вдоль зала в кадре
# остаётся тёмный «проём» неба на месте стены
box("LeftWall", (X0 - T, YFRONT, 0.0), (X0, YW + T, CZ), M_WALL, 2.0)
box("RightWall", (X1, YFRONT, 0.0), (X1 + T, YW + T, CZ), M_WALLR, 2.0)

# задняя стена: подоконная полоса, надоконная, простенки; два проёма — выход и туалет
BOOTH_X = [2.9, 7.87, 12.84]
WIN_W = 3.78
EXIT_X0, EXIT_X1 = -1.80, -0.30   # проём выхода на улицу, левый край задней стены
TOI_X0, TOI_X1 = 15.85, 17.35     # проём туалета
HOLES = [(EXIT_X0, EXIT_X1), (TOI_X0, TOI_X1)]


def cut(a, b):
    # вырезает из отрезка стены [a, b] все проёмы, возвращает оставшиеся куски
    segs = [(a, b)]
    for h0, h1 in HOLES:
        nxt = []
        for s0, s1 in segs:
            if h1 <= s0 or h0 >= s1:
                nxt.append((s0, s1))
                continue
            if s0 < h0:
                nxt.append((s0, h0))
            if h1 < s1:
                nxt.append((h1, s1))
        segs = nxt
    return [(s0, s1) for s0, s1 in segs if s1 - s0 > 0.01]


# низ стены до подоконника и верх над окнами: сплошные полосы, кроме проёмов
for k, (sa, sb) in enumerate(cut(X0, X1)):
    box(f"BackLow{k}", (sa, YW, 0.0), (sb, YW + T, SILL), M_WAIN, 2.0)
    box(f"BackHigh{k}", (sa, YW, HEAD), (sb, YW + T, CZ), M_WALL, 2.0)
# над проёмами стена идёт от верха окна до потолка
box("BackExitHead", (EXIT_X0, YW, HEAD), (EXIT_X1, YW + T, CZ), M_WALL, 2.0)
box("BackToiletHead", (TOI_X0, YW, HEAD), (TOI_X1, YW + T, CZ), M_WALL, 2.0)

pillars = [(X0, BOOTH_X[0] - WIN_W / 2)]
for i in range(len(BOOTH_X) - 1):
    pillars.append((BOOTH_X[i] + WIN_W / 2, BOOTH_X[i + 1] - WIN_W / 2))
pillars.append((BOOTH_X[-1] + WIN_W / 2, X1))
for i, (a, b) in enumerate(pillars):
    for j, (sa, sb) in enumerate(cut(a, b)):
        box(f"BackPillar{i}{j}", (sa, YW, SILL), (sb, YW + T, HEAD), M_WALL, 2.0)
print("ROOM DONE")

# ---------------- кабинки ----------------
SEAT, TABLE, WOOD = find("Seat"), find("Table"), find("Wood")
BOOTH_Y = YW - 0.06 - 2.33 / 2      # задний край кабинки у стены
print("BOOTH_Y", round(BOOTH_Y, 3))
for i, tx in enumerate(BOOTH_X):
    for srcob, dx, tag in ((SEAT, 0.0, "Seat"), (TABLE, 0.0, "Table"), (WOOD, 2.50, "Wood")):
        ob = srcob if i == 0 else clone(srcob, f"_{tag}{i}")
        place(ob, tx + dx, BOOTH_Y)
        if tag == "Seat":
            brighten(ob, (0.96, 0.90, 0.84))   # кожа: чуть поднять, но убрать «дневной» оранжевый
        if tag == "Table":
            dull(ob, 0.74, 0.28)    # верх стола был 230–240, предел 225; ещё -10% альбедо
        if tag == "Wood":
            squeeze_x(ob, 0.18)     # перегородка-короб → тонкая спинка 0.16
            brighten(ob, 1.7)
    # деревянный кант по верху перегородки: даёт блик и читаемую кромку модуля
    box(f"DividerCap{i}", (tx + 2.41, BOOTH_Y - 1.18, 1.58), (tx + 2.59, BOOTH_Y + 1.18, 1.68),
        M_WOOD, 1.0)

# окна над кабинками: рама и жалюзи в плоскости стены, стекло развёрнуто по Z
FRAME, BLINDS, GLASS = find("Window_frame"), find("Blinds"), find("Glass")
for i, tx in enumerate(BOOTH_X):
    for srcob, tag, dy, rot in ((FRAME, "Frame", 0.0, 0.0), (BLINDS, "Blinds", 0.12, 0.0)):
        if srcob is None:
            print("MISSING", tag)
            continue
        ob = srcob if i == 0 else clone(srcob, f"_{tag}{i}")
        place(ob, tx, YW - dy, snap_floor=False, rotz=rot)
        if tag == "Blinds":
            ob.data.materials.clear()
            ob.data.materials.append(M_BLIND)
        else:
            dull(ob, 0.62, 0.18)    # рама была того же оранжевого, что и неоновая вывеска

# ---------------- двери ----------------
DOOR, DOORF = find("Door"), find("Door_frame")
place(clone(DOOR, "_toilet"), (TOI_X0 + TOI_X1) / 2, YW - 0.06, snap_floor=False)
place(clone(DOORF, "_toilet"), (TOI_X0 + TOI_X1) / 2, YW - 0.04, snap_floor=False)
# выход — в задней стене слева; полотно тонкое по X, поэтому развёрнуто вдоль стены
D2, D2F = find("Door_02"), find("Door_frame_02")
EXIT_CX = (EXIT_X0 + EXIT_X1) / 2
for srcob, tag, dy in ((D2, "exit", 0.115), (D2F, "exit", 0.16)):
    if srcob is None:
        print("MISSING exit", tag)
        continue
    ob = place(clone(srcob, "_" + tag), EXIT_CX, YW + dy,
               snap_floor=False, rotz=math.radians(90))
    print("EXIT", tag, [round(v, 2) for v in bbox(ob)[0]], [round(v, 2) for v in bbox(ob)[1]])

# ---------------- таблички над дверями ----------------
# плашка с тёмным фоном + светящиеся буквы: сплошная эмиссия выгорала в белое пятно
def sign_plate(name, x0, x1, z0, z1, label, panel_col, letter_col, strength, size):
    # тёмная плашка на стене и буквы на ней, повёрнутые к камере
    box(name, (x0, YW - 0.055, z0), (x1, YW - 0.005, z1),
        plain(name + "Panel", panel_col, 0.55), 1.0)
    cu = bpy.data.curves.new(name + "Tx", "FONT")
    cu.body = label
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.size = size
    ob = bpy.data.objects.new(name + "Tx", cu)
    scene.collection.objects.link(ob)
    ob.location = ((x0 + x1) / 2, YW - 0.06, (z0 + z1) / 2)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.data.materials.append(emission_mat(name + "Glow", letter_col, strength))
    return ob


sign_plate("ExitSign", EXIT_X0 + 0.06, EXIT_X1 - 0.06, 2.74, 3.06, "EXIT",
           (0.06, 0.008, 0.008), (1.0, 0.165, 0.118), 3.6, 0.30)
# WC-табличка и щель под дверью светятся холодным флуоресцентом — как свет из туалета
sign_plate("RestSign", TOI_X0 + 0.06, TOI_X1 - 0.06, 2.74, 3.06, "WC",
           (0.025, 0.034, 0.030), (0.78, 1.0, 0.86), 2.6, 0.26)
box("RestLeak", (TOI_X0 + 0.10, YW - 0.098, 0.004), (TOI_X1 - 0.10, YW - 0.072, 0.024),
    emission_mat("RestLeakGlow", (0.78, 1.0, 0.86), 5.0), 1.0)

# ---------------- стойка приёма заказов ----------------
CX0, CX1 = 17.6, 22.6
# стойка не глухая коробка до стены: за ней остаётся проход ~0.85 м для персонала,
# там стоит кассир — иначе за стойкой физически негде встать
CY0, CY1 = 4.35, 5.35
box("CounterBase", (CX0, CY0, 0.0), (CX1, CY1, 1.05), M_FACADE, 1.0)
# тёмный цоколь: отделяет светлый фасад от пола и даёт тень под ножками табуретов
box("CounterKick", (CX0, CY0 - 0.03, 0.0), (CX1, CY0 + 0.05, 0.22),
    plain("KickDark", (0.028, 0.028, 0.026), 0.55), 0.5)
box("CounterTop", (CX0 - 0.10, CY0 - 0.12, 1.05), (CX1 + 0.10, CY1, 1.13), M_TOP, 1.0)

SHOW = find("Showcase")
if SHOW:
    show = clone(SHOW, "_c")
    place(show, 18.7, 4.85, tz=1.13, snap_floor=False)
    brighten(show, 0.55)     # белый короб спорил с меню — приглушить альбедо
COFFEE = find("Coffee_machine")
if COFFEE:
    place(clone(COFFEE, "_c"), 21.4, 4.95, tz=1.13, snap_floor=False)
MENU = find("MENU")
if MENU:
    for i, mx in enumerate((18.4, 19.6, 20.8)):
        ob = clone(MENU, f"_m{i}")
        place(ob, mx, YW - 0.08, tz=2.30, snap_floor=False)
        dull(ob, 0.60, 0.12)    # меню светились как экран и уходили в жёлто-зелёный
    # продолжение меню за стойкой: правый край стены был пустым полем панели
    for i, mx in enumerate((23.9, 25.1)):
        ob = clone(MENU, f"_mr{i}")
        place(ob, mx, YW - 0.08, tz=2.30, snap_floor=False)
        dull(ob, 0.60, 0.12)

CHAIR = find("Chair")
for i, cx in enumerate((18.3, 19.9, 21.5)):
    ob = clone(CHAIR, f"_ch{i}")
    place(ob, cx, 3.75, rotz=math.radians(180))
    dull(ob, 0.58, 0.22)        # хром у стойки был самым белым объектом кадра

# вывеска над окнами между кабинками (декор)
SIGN = find("Sign")
if SIGN:
    place(clone(SIGN, "_s"), 5.4, YW - 0.10, tz=2.95, snap_floor=False)
print("FURNITURE DONE")

# ---------------- передний план: силуэты стульев у камеры ----------------
# камера 2.5D стоит на y=-14, z=1.72 и смотрит почти горизонтально, поэтому чем БЛИЖЕ объект,
# тем НИЖЕ он проецируется. Стул высотой 1.01 м в 4 м от камеры виден только верхом спинки
# в нижних ~16 % кадра, а в 3 м — тонким тёмным язычком у самой кромки.
# Это и есть передний план: мебель «из-за камеры» закрывает пустой пол, кабинки и стойка открыты.
CHAIR = find("Chair")
CAM_Z, CAM_Y = 1.72, -14.0
TILT = math.degrees(math.atan((1.72 - 0.98) / 19.9))   # игровая камера наклонена вниз на 2.1°
HALF_V = math.degrees(math.atan(9.257 / 45.0))         # полуугол по вертикали: lens 45, 16:9


def frame_frac(h, y):
    # доля от низа кадра, в которую проецируется точка высотой h на глубине y
    a = math.degrees(math.atan((CAM_Z - h) / (y - CAM_Y))) - TILT
    return 0.5 - 0.5 * a / HALF_V


FG_ROWS = ()   # обрез сцены: переднего ряда стульев нет, пол кончается срезом

FG_OBJECTS = []
if CHAIR is not None:
    _mn, _mx = bbox(CHAIR)
    _ch = float(_mx.z - _mn.z)
    print("FG chair", round(float(_mx.x - _mn.x), 2), "h", round(_ch, 2), "tops",
          [round(frame_frac(_ch, fy), 3) for fy, _, _ in FG_ROWS])
    for r, (fy, step, off) in enumerate(FG_ROWS):
        fx = X0 + 0.55 + off
        while fx < X1:
            ob = clone(CHAIR, f"_fgChair{r}_{int(fx * 10)}")
            # спинкой к камере + лёгкий разворот, чтобы ряд не выглядел забором
            place(ob, fx, fy, rotz=math.radians(180 + ((int(fx * 10) * 37) % 45) - 22))
            dull(ob, 0.22, 0.45)   # dull копирует материал — задние стулья и кабинки остаются светлыми
            FG_OBJECTS.append(ob)
            fx += step
print("FOREGROUND DONE")

# ---------------- свет ----------------
world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.043, 0.063, 0.094, 1.0)   # #0B1018
bg.inputs[1].default_value = 0.08

M_STREET = emission_mat("StreetNight", (0.180, 0.290, 0.470), 1.5)   # #2E4A78
# тёмное сумеречное стекло: в кадре читается как улица, а не как синяя заливка
M_STREETDIM = emission_mat("StreetDim", (0.070, 0.105, 0.175), 0.55)
M_TUBE = emission_mat("FluoTube", (1.0, 0.72, 0.44), 0.55)             # тёплая лампа ~3000K
M_CEILBOX = emission_mat("CeilBoxLamp", (1.0, 0.72, 0.46), 1.25)       # низ потолочных коробов ~3200K
M_BULB = emission_mat("Bulb", (1.0, 0.70, 0.37), 3.2)                # #FFB25E


def area(name, loc, rot, size, energy, color, size_y=None):
    d = bpy.data.lights.new(name, "AREA")
    d.size = size
    if size_y is not None:
        d.shape = "RECTANGLE"
        d.size_y = size_y
    d.energy = energy
    d.color = color
    o = bpy.data.objects.new(name, d)
    o.location = loc
    o.rotation_euler = rot
    scene.collection.objects.link(o)
    return o


def spot(name, loc, energy, color, cone=70, radius=0.15, blend=0.4):
    d = bpy.data.lights.new(name, "SPOT")
    d.energy = energy
    d.color = color
    d.spot_size = math.radians(cone)
    d.spot_blend = blend
    d.shadow_soft_size = radius
    o = bpy.data.objects.new(name, d)
    o.location = loc
    scene.collection.objects.link(o)
    return o


def point(name, loc, energy, color, radius=0.2):
    d = bpy.data.lights.new(name, "POINT")
    d.energy = energy
    d.color = color
    d.shadow_soft_size = radius
    o = bpy.data.objects.new(name, d)
    o.location = loc
    scene.collection.objects.link(o)
    return o


# ночная улица за каждым окном + свет снаружи, жалюзи работают как трафарет
for i, tx in enumerate(BOOTH_X):
    # эмиссивная плоскость уже проёма на 0.24 с каждой стороны — иначе белые щели по краям рамы
    box(f"StreetWin{i}", (tx - WIN_W / 2 + 0.24, YW + T + 0.05, SILL + 0.04),
        (tx + WIN_W / 2 - 0.24, YW + T + 0.09, HEAD - 0.04), M_STREET)
    area(f"WinIn{i}", (tx, YW + 0.55, 1.95), (math.radians(-62), 0, 0),
         2.4, 120, (0.35, 0.48, 0.70))
    # улица читается через сами жалюзи: отдельная светлая полоса сверху давала «щёлку» над окном

# подвесы над столами кабинок: настоящий меш из DINER.fbx (серый металлический абажур + лампа внутри)
LAMP_SRC = find("Lights_18")
for i, tx in enumerate(BOOTH_X):
    if LAMP_SRC:
        lamp = clone(LAMP_SRC, f"_B{i}")
        mn0, mx0 = bbox(lamp)
        # центр по x/y под стол, верх лампы — под потолок
        lamp.matrix_world = Matrix.Translation((tx - (mn0.x + mx0.x) / 2,
                                               BOOTH_Y - (mn0.y + mx0.y) / 2,
                                               CZ - mx0.z)) @ lamp.matrix_world
        lamp.name = f"Pendant{i}"
        lamp.hide_render = False
        lamp.hide_viewport = False
        lamp.data.materials.clear()
        lamp.data.materials.append(M_SHADE)   # корпус подвеса — серый металл, а не белый
        bpy.context.view_layer.update()
        # лампа внутри абажура: светящаяся сфера у нижнего края
        bmn, bmx = bbox(lamp)
        bulb_z = bmn.z + 0.13
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.075,
                                             location=(tx, BOOTH_Y, bulb_z))
        bul = bpy.context.active_object
        bul.name = f"Bulb{i}"
        bul.data.materials.append(M_BULB)
        # светящееся дно абажура: лампа видна из зала, корпус остаётся металлом
        bpy.ops.mesh.primitive_cylinder_add(radius=0.115, depth=0.012,
                                            location=(tx, BOOTH_Y, bmn.z + 0.008))
        disc = bpy.context.active_object
        disc.name = f"BulbDisc{i}"
        disc.data.materials.append(M_BULB)
        spot_z = bmn.z - 0.22
    else:
        # запасной вариант, если меша лампы в FBX нет
        bpy.ops.mesh.primitive_cylinder_add(radius=0.014, depth=0.50,
                                            location=(tx, BOOTH_Y, CZ - 0.25))
        cord = bpy.context.active_object
        cord.name = f"Cord{i}"
        cord.data.materials.append(M_CORD)
        bpy.ops.mesh.primitive_cone_add(radius1=0.30, radius2=0.06, depth=0.26,
                                        end_fill_type="NOTHING",
                                        location=(tx, BOOTH_Y, 2.80))
        shade = bpy.context.active_object
        shade.name = f"Shade{i}"
        shade.data.materials.append(M_SHADE)
    spot(f"PendantSpot{i}", (tx, BOOTH_Y - 0.15, spot_z), 620, (1.0, 0.76, 0.48),
         cone=74, blend=0.92, radius=0.35)
    point(f"PendantGlow{i}", (tx, BOOTH_Y, spot_z + 0.05), 18, (1.0, 0.74, 0.46), 0.10)
# низкий наливной свет вдоль прохода: проявляет фасады лавок, перегородки и пол
area("AisleWash", (7.9, 3.25, 0.45), (math.radians(88), 0, 0), 10.0, 38,
     (1.0, 0.69, 0.44), size_y=0.5)
# над стойкой — две люминесцентные полосы
for i, lx in enumerate((19.4, 21.0)):
    box(f"Tube{i}", (lx - 0.55, 5.05, 3.06), (lx + 0.55, 5.35, 3.12), M_TUBE)
    area(f"TubeArea{i}", (lx, 5.20, 3.00), (0, 0, 0), 1.6, 13, (1.0, 0.84, 0.63))
spot("CounterSpot", (20.2, 5.10, 2.60), 70, (1.0, 0.80, 0.55), cone=80)
# низкий холодный свет перед стойкой: отделяет фасад от пола, проявляет табуреты
# тёплая заливка фасада стойки: правая половина кадра была нейтрально-белой и выпадала из палитры
area("CounterFront", (20.1, 3.05, 1.20), (math.radians(80), 0, 0), 4.0, 18,
     (1.0, 0.79, 0.56), size_y=0.5)
# над выходом на улицу — такой же потолочный люминесцентный светильник, как над стойкой,
# плюс свой узкий спот: полотно двери должно читаться, а не тонуть в тени
box("ExitTube", (EXIT_CX - 0.55, 5.05, 3.06), (EXIT_CX + 0.55, 5.35, 3.12), M_TUBE)
area("ExitTubeArea", (EXIT_CX, 5.20, 3.00), (0, 0, 0), 1.6, 20, (1.0, 0.82, 0.60))
spot("ExitSpot", (EXIT_CX, YW - 0.55, 2.92), 220, (1.0, 0.86, 0.66),
     cone=78, blend=0.55, radius=0.14)
# пятно на полу у порога: выход должен притягивать взгляд, а не только светить себе на полотно
spot("ExitFloorPool", (EXIT_CX, YW - 1.5, 2.60), 60, (1.0, 0.72, 0.46), cone=62, blend=0.7)
# правый край зала: слабая подсветка, чтобы продолжение стены не было чёрной дырой
area("RightFill", (25.0, 1.5, 2.4), (math.radians(78), 0, math.radians(30)),
     6.0, 8, (1.0, 0.80, 0.58))
# подсветка табличек: слабые точки перед плашкой, отодвинуты от полотна двери
point("ExitSignGlow", (EXIT_CX, YW - 0.32, 2.78), 1, (1.0, 0.45, 0.32), 0.10)
point("RestSignGlow", ((TOI_X0 + TOI_X1) / 2, YW - 0.32, 2.78), 3, (0.78, 1.0, 0.86), 0.22)
# холодный отсвет из-под двери на пол перед туалетом
point("RestDoorSpill", ((TOI_X0 + TOI_X1) / 2, YW - 0.55, 0.30), 12, (0.78, 1.0, 0.86), 0.9)
# красная подсветка сверху полотна двери: вход читается как проём, а не как дыра
point("ExitDoorGlow", (EXIT_CX, YW - 0.25, 2.45), 4, (1.0, 0.25, 0.15), 0.30)
# правый край за стойкой проваливался в ноль — тёплая подсветка задней стены
area("RightBackFill", (25.4, 5.55, 2.25), (math.radians(80), 0, 0), 2.0, 10,
     (0.85, 0.72, 0.55))
# подсветка меню за стойкой: без неё правый край стены остаётся чёрным полем
point("RightMenuGlow", (24.5, 5.62, 2.35), 16, (1.0, 0.82, 0.58), 0.6)
# левая торцевая стена в кадре выхода уходила в чёрный клин — тёплая отмывка по полотну
point("LeftWallWashN", (-1.55, 3.4, 2.30), 44, (1.0, 0.80, 0.56), 2.2)
point("LeftWallWashF", (-1.55, 0.6, 2.20), 32, (0.95, 0.82, 0.66), 2.4)
# пара постеров на левой стене: дают деталь в тёмной полосе и объясняют свет
if MENU:
    for i, my in enumerate((1.1, 2.6)):
        place(clone(MENU, f"_ml{i}"), X0 + 0.06, my, tz=2.10, rotz=math.radians(90),
              snap_floor=False)
# слабая холодная подсветка фронта, чтобы силуэты не проваливались
area("Fill", (11.5, -1.0, 2.2), (math.radians(80), 0, 0), 16.0, 20, (1.0, 0.80, 0.58))
# ближняя половина зала: пол уходил в чёрное, и зал читался обрезанным по кабинкам.
# налив держим внутри диорамы (y −2…1), иначе он светит в пустоту за обрезом
area("HallFloorWash", (13.6, -0.4, 3.02), (0, 0, 0), 20.0, 80, (1.0, 0.78, 0.54), size_y=4.0)
area("FrontFloorWash", (13.0, 1.8, 3.02), (0, 0, 0), 14.0, 45, (1.0, 0.80, 0.58), size_y=4.0)
# цепочка пятен по всей длине полосы (шаг 3 м): пол получает ритм, а зал — читаемую длину.
# узкий cone и малый blend: иначе пятна сливаются в ровную полосу без «свет–тень–свет»
for _i in range(9):
    _px = 1.5 + _i * 3.0
    spot(f"AislePool{_i}", (_px, -2.2, 2.85), 95 if _i % 2 == 0 else 22,
         (1.0, 0.79, 0.55), cone=38, radius=0.30, blend=0.3)
# второй, более редкий ряд ближе к камере: разбивает мёртвую полосу перед силуэтами
for _i in range(5):
    _px = 3.0 + _i * 6.0
    spot(f"AislePoolNear{_i}", (_px, -0.9, 2.80), 26, (1.0, 0.78, 0.54),
         cone=50, radius=0.45, blend=0.5)
# короба потолочных ламп: один ряд из пяти по сетке X — при укороченной диораме
# второй ряд в кадре слипается с первым и ритм пропадает
for _i in range(5):
    _bx = 3.2 + _i * 4.9
    box(f"CeilBox{_i}", (_bx - 0.85, 2.30, 3.14), (_bx + 0.85, 2.64, 3.26),
        M_CEILBOX, 1.0)
# левая торцевая стена: без заполняющего света она читается чёрной дырой
# ближний левый угол = чёрный клин в кадре, поэтому мягкая точка с большим радиусом
point("LeftForeFill", (-0.30, -1.4, 2.15), 36, (1.0, 0.80, 0.58), 3.0)
# контровой блик по кромке переднего ряда: держим источник внутри диорамы (y=-1.4),
# иначе он светит в пустоту за обрезом и только пересвечивает срез
point("FGPostRimL", (7.9, -1.4, 2.55), 26, (1.0, 0.72, 0.46), 3.0)
point("FGPostRimR", (15.9, -1.4, 2.55), 18, (1.0, 0.74, 0.50), 3.0)

# ---------------- персонажи ----------------
# PSX-болванки Characters_psx: риг mixamo, но позы через кости рвут скиннинг,
# поэтому ставим их в A-позе (стоя), нормируя рост под 1.78 м и матовой покраской
NPC_ROOT = (r"C:\Unity\Detective 2.5 d game\Assets\Models\Building\Street\Diners"
            r"\Characters_psx\Characters_psx")


def npc_mat(name, tex_path):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.96      # PSX-текстуры не должны блестеть
    bsdf.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.03
    if os.path.exists(tex_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(tex_path, check_existing=True)
        tex.interpolation = "Closest"                  # палитра без сглаживания, как в игре
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        print("NPC NO TEX", tex_path)
        bsdf.inputs["Base Color"].default_value = (0.55, 0.5, 0.45, 1.0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return m


def npc(gender, char, tx, ty, rot_deg=0.0, height=1.78, tone=1.0):
    # импорт одного персонажа, рост под height, центр по X/Y в (tx,ty), низ на полу
    fbx = os.path.join(NPC_ROOT, "Models", gender, char + ".fbx")
    tex = os.path.join(NPC_ROOT, "Textures", char + ".png")
    if not os.path.exists(fbx):
        print("NPC MISSING", fbx)
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx, use_anim=False)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    tops = [o for o in new if o.parent not in new]     # корень скелета, масштабируем только его
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for mo in meshes:
        ev = mo.evaluated_get(dg)
        me = ev.to_mesh()
        for v in me.vertices:
            pts.append(ev.matrix_world @ v.co)
        ev.to_mesh_clear()
    z0 = min(p.z for p in pts)
    z1 = max(p.z for p in pts)
    s = height / max(1e-3, z1 - z0)
    for o in tops:
        o.matrix_world = Matrix.Diagonal((s, s, s, 1.0)) @ o.matrix_world
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    xs, ys = [], []
    for mo in meshes:
        ev = mo.evaluated_get(dg)
        me = ev.to_mesh()
        for v in me.vertices:
            w = ev.matrix_world @ v.co
            xs.append(w.x)
            ys.append(w.y)
        ev.to_mesh_clear()
    cx = (min(xs) + max(xs)) / 2
    cy = (min(ys) + max(ys)) / 2
    M = (Matrix.Translation((tx, ty, 0)) @ Matrix.Rotation(math.radians(rot_deg), 4, "Z")
         @ Matrix.Translation((-cx, -cy, -z0)))
    for o in tops:
        o.matrix_world = M @ o.matrix_world
    mat = npc_mat("NPC_" + char, tex)
    if tone != 1.0:
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = \
            (tone, tone * 0.98, tone * 0.95, 1.0)
    for mo in meshes:
        mo.data.materials.clear()
        mo.data.materials.append(mat)
    print("NPC %s %s at %.2f,%.2f rot %.0f" % (gender, char, tx, ty, rot_deg))
    return new


# расстановка отключена: сначала решаем, как сажать людей (поза через кости рвёт скиннинг)
# NPC_CALLS = [
#     ("Male", "Character_05", 20.30, 5.78, 0),
#     ("Male", "Character_30", 21.70, 3.55, 180),
#     ("Female", "Character_Female_11", 10.90, 2.35, -72),
#     ("Male", "Character_01", 4.40, 3.10, 35),
# ]
# for g, ch, nx, ny, nr in NPC_CALLS:
#     npc(g, ch, nx, ny, rot_deg=nr)
# подсветка персонала за стойкой: иначе кассир уходит в тень от собственной стойки
point("StaffFill", (20.30, 5.95, 2.05), 22, (1.0, 0.82, 0.60), 1.8)

# ---------------- камера и рендер ----------------
cd = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cd)
scene.collection.objects.link(cam)
scene.camera = cam
target = bpy.data.objects.new("Target", None)
scene.collection.objects.link(target)
con = cam.constraints.new("TRACK_TO")
con.target = target
con.track_axis = "TRACK_NEGATIVE_Z"
con.up_axis = "UP_Y"

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 48
scene.cycles.use_denoising = True
scene.view_settings.view_transform = "AgX"
scene.view_settings.exposure = -0.25

shots = {
    # элевация: вся стена целиком, лёгкий наклон влево — иначе торец с дверью-выходом
    # виден строго в профиль и «теряется»
    # элевация: строго фронтально, иначе левая стена перекрывает выход своим торцом
    "d_elev": dict(pos=(12.0, -26.0, 1.70), tgt=(12.0, 6.2, 1.70), ortho=33.5,
                   res=(2000, 640)),
    # игровые кадры: один FOV, одна высота и дистанция, разница только в X
    "d_booths": dict(pos=(7.87, -14.0, 1.72), tgt=(7.87, 5.9, 1.50), lens=45,
                     res=(1400, 720)),
    # левый край зала: проверка выхода на улицу и его таблички
    "d_exit": dict(pos=(1.6, -14.0, 1.72), tgt=(1.6, 5.9, 1.50), lens=45,
                   res=(1400, 720)),
    "d_counter": dict(pos=(19.8, -14.0, 1.72), tgt=(19.8, 5.9, 1.50), lens=45,
                      res=(1400, 720)),
    # диагональ вдоль зала: показывает перспективу (сход кабинок к точке схода),
    # это главная проверка «читается ли объём» на игровом объективе
    "d_oblique": dict(pos=(4.2, -13.0, 1.60), tgt=(15.0, 5.8, 1.55), lens=45,
                      res=(1400, 720)),
    # объём зала: взгляд вдоль прохода с левого ближнего угла — пол от переднего края
    # до кабинок и в глубину, т.е. зона, по которой ходят персонажи
    "d_depth": dict(pos=(1.0, -10.5, 2.70), tgt=(17.0, 1.0, 0.60), lens=24,
                    res=(1600, 720)),
    # то же с правого ближнего угла: в кадр попадает дверь выхода и весь проход
    "d_depth2": dict(pos=(24.5, -10.5, 2.70), tgt=(8.0, 1.0, 0.60), lens=24,
                     res=(1600, 720)),
    # широкий игровой кадр: кабинки + полоса ходьбы до переднего края
    "d_walk": dict(pos=(8.6, -17.5, 2.95), tgt=(8.6, 4.6, 0.92), lens=30,
                   res=(1600, 820)),
    # весь зал одним взглядом, вместе с полом от двери до камеры
    "d_wide": dict(pos=(12.6, -22.0, 2.52), tgt=(12.6, 6.0, 1.30), lens=24,
                   res=(1900, 760)),
}
# фильтр по именам кадров: DIO_SHOTS="d_depth,d_depth2" рендерит только их
only = os.environ.get("DIO_SHOTS")
if only:
    keep = {n.strip() for n in only.split(",")}
    shots = {k: v for k, v in shots.items() if k in keep}
for name, s in shots.items():
    cam.location = s["pos"]
    target.location = s["tgt"]
    # в орт-элевации (план раскладки) передний план не нужен: он ложится поверх кабинок и стойки
    for ob in FG_OBJECTS:
        ob.hide_render = (name == "d_elev")
    if "ortho" in s:
        cd.type = "ORTHO"
        cd.ortho_scale = s["ortho"]
    else:
        cd.type = "PERSP"
        cd.lens = s["lens"]
    scene.render.resolution_x, scene.render.resolution_y = s["res"]
    bpy.context.view_layer.update()
    scene.render.filepath = os.path.join(outdir, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("WROTE", scene.render.filepath)
