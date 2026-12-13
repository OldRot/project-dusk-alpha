import bpy, bmesh, math, random, sys, os
from math import radians, sin, cos, pi
from mathutils import Vector

# ---------------------------------------------------------------- args
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.getcwd()
SAMPLES = int(argv[1]) if len(argv) > 1 else 96
RES = int(argv[2]) if len(argv) > 2 else 1280
VIEWS = argv[3].split(",") if len(argv) > 3 else ["hero", "left", "close", "rear"]
random.seed(7)
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- scene reset
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ---------------------------------------------------------------- mesh builder
class MB:
    def __init__(self):
        self.v, self.f, self.sm = [], [], []

    def box(self, p0, p1):
        x0, y0, z0 = min(p0[0], p1[0]), min(p0[1], p1[1]), min(p0[2], p1[2])
        x1, y1, z1 = max(p0[0], p1[0]), max(p0[1], p1[1]), max(p0[2], p1[2])
        i = len(self.v)
        self.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                   (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        self.f += [(i, i + 3, i + 2, i + 1), (i + 4, i + 5, i + 6, i + 7), (i, i + 1, i + 5, i + 4),
                   (i + 1, i + 2, i + 6, i + 5), (i + 2, i + 3, i + 7, i + 6), (i + 3, i, i + 4, i + 7)]
        self.sm += [False] * 6

    def prism(self, profile, axis, c0, c1, smooth=False, radii=None):
        """profile: list of (p,q). axis 'z' -> (x,y); 'y' -> (x,z); 'x' -> (y,z)."""
        def P(pq, c):
            if axis == "z": return (pq[0], pq[1], c)
            if axis == "y": return (pq[0], c, pq[1])
            return (c, pq[0], pq[1])
        if radii is not None:  # tapered cylinder: profile scaled per cap
            cx = sum(p for p, q in profile) / len(profile)
            cy = sum(q for p, q in profile) / len(profile)
            lo = [(cx + (p - cx) * radii[0], cy + (q - cy) * radii[0]) for p, q in profile]
            hi = [(cx + (p - cx) * radii[1], cy + (q - cy) * radii[1]) for p, q in profile]
        else:
            lo = hi = profile
        n = len(profile)
        i = len(self.v)
        self.v += [P(pq, c0) for pq in lo] + [P(pq, c1) for pq in hi]
        for k in range(n):
            j = (k + 1) % n
            self.f.append((i + k, i + j, i + n + j, i + n + k))
            self.sm.append(smooth)
        self.f.append(tuple(range(i + n - 1, i - 1, -1))); self.sm.append(False)
        self.f.append(tuple(range(i + n, i + 2 * n))); self.sm.append(False)

    def cyl(self, cx, cy, z0, z1, r0, r1=None, n=16):
        prof = [(cx + r0 * cos(2 * pi * k / n), cy + r0 * sin(2 * pi * k / n)) for k in range(n)]
        self.prism(prof, "z", z0, z1, smooth=True, radii=(1.0, 1.0) if r1 is None else (1.0, r1 / r0))

    def obj(self, name, mat):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.validate()
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me); bm.free()
        for p, s in zip(me.polygons, self.sm):
            p.use_smooth = s
        ob = bpy.data.objects.new(name, me)
        me.materials.append(mat)
        scene.collection.objects.link(ob)
        return ob

def circle(cx, cy, r, n=16):
    return [(cx + r * cos(2 * pi * k / n), cy + r * sin(2 * pi * k / n)) for k in range(n)]

# ---------------------------------------------------------------- frame (wall-local coords)
class F:
    """u along wall, d outward from face, z up."""
    def __init__(self, ox, oy, ax, ay, nx, ny):
        self.o = (ox, oy); self.a = (ax, ay); self.n = (nx, ny)
    def P(self, u, d, z):
        return (self.o[0] + self.a[0] * u + self.n[0] * d,
                self.o[1] + self.a[1] * u + self.n[1] * d, z)
    def box(self, mb, u0, u1, d0, d1, z0, z1):
        mb.box(self.P(u0, d0, z0), self.P(u1, d1, z1))
    def boxc(self, mb, uc, w, d0, d1, z0, z1):
        self.box(mb, uc - w / 2, uc + w / 2, d0, d1, z0, z1)

# ---------------------------------------------------------------- materials
def sock(node, ident, kind="in"):
    coll = node.inputs if kind == "in" else node.outputs
    for s in coll:
        if s.identifier == ident: return s
    raise KeyError(ident)

def base_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    return m, nt, nt.nodes["Principled BSDF"]

def mk(name, color, rough=0.5, metal=0.0, emis=None, estr=0.0):
    m, nt, b = base_mat(name)
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emis:
        b.inputs["Emission Color"].default_value = (*emis, 1)
        b.inputs["Emission Strength"].default_value = estr
    return m

def planar_coords(nt, wall=True):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    if not wall:
        return tc.outputs["Object"]
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sep.inputs[0])
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    nsep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], nsep.inputs[0])
    ab = nt.nodes.new("ShaderNodeMath"); ab.operation = "ABSOLUTE"; nt.links.new(nsep.outputs["X"], ab.inputs[0])
    ab2 = nt.nodes.new("ShaderNodeMath"); ab2.operation = "ABSOLUTE"; nt.links.new(nsep.outputs["Y"], ab2.inputs[0])
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"
    nt.links.new(ab.outputs[0], gt.inputs[0]); nt.links.new(ab2.outputs[0], gt.inputs[1])
    c1 = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(sep.outputs["Y"], c1.inputs["X"]); nt.links.new(sep.outputs["Z"], c1.inputs["Y"])
    c2 = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(sep.outputs["X"], c2.inputs["X"]); nt.links.new(sep.outputs["Z"], c2.inputs["Y"])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "VECTOR"
    nt.links.new(gt.outputs[0], sock(mx, "Factor_Float"))
    nt.links.new(c2.outputs[0], sock(mx, "A_Vector")); nt.links.new(c1.outputs[0], sock(mx, "B_Vector"))
    return sock(mx, "Result_Vector", "out")

def noise_mul(nt, color_socket, vec, scale=2.5, lo=0.72, hi=1.0):
    nz = nt.nodes.new("ShaderNodeTexNoise"); nt.links.new(vec, nz.inputs["Vector"])
    nz.inputs["Scale"].default_value = scale; nz.inputs["Detail"].default_value = 6; nz.inputs["Roughness"].default_value = 0.6
    mr = nt.nodes.new("ShaderNodeMapRange")
    nt.links.new(nz.outputs["Fac"], mr.inputs["Value"])
    mr.inputs["From Min"].default_value = 0.35; mr.inputs["From Max"].default_value = 0.65
    mr.inputs["To Min"].default_value = lo; mr.inputs["To Max"].default_value = hi
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"
    sock(mx, "Factor_Float").default_value = 1.0
    nt.links.new(color_socket, sock(mx, "A_Color")); nt.links.new(mr.outputs["Result"], sock(mx, "B_Color"))
    return sock(mx, "Result_Color", "out")

def tex_mat(name, c1, c2, mortar, bw, rh, rough, bump, wall=True, msz=0.012, lo=0.72):
    m, nt, b = base_mat(name)
    vec = planar_coords(nt, wall)
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Color1"].default_value = (*c1, 1); br.inputs["Color2"].default_value = (*c2, 1)
    br.inputs["Mortar"].default_value = (*mortar, 1)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = msz
    br.inputs["Brick Width"].default_value = bw; br.inputs["Row Height"].default_value = rh
    nt.links.new(vec, br.inputs["Vector"])
    col = noise_mul(nt, br.outputs["Color"], vec, lo=lo)
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0; nt.links.new(br.outputs["Fac"], inv.inputs[1])
    bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.02
    nt.links.new(inv.outputs[0], bp.inputs["Height"]); nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m

M = {}
M["brick"] = tex_mat("Brick", (0.43, 0.17, 0.10), (0.31, 0.11, 0.07), (0.70, 0.66, 0.58), 0.235, 0.085, 0.85, 0.35)
M["stone"] = tex_mat("StoneRustic", (0.70, 0.64, 0.52), (0.62, 0.56, 0.45), (0.40, 0.37, 0.31), 1.15, 0.52, 0.75, 0.7, msz=0.02)
M["slate"] = tex_mat("Slate", (0.11, 0.12, 0.15), (0.18, 0.19, 0.23), (0.06, 0.06, 0.07), 0.32, 0.22, 0.45, 0.45, msz=0.006)
M["pave"] = tex_mat("Pavement", (0.50, 0.49, 0.46), (0.44, 0.43, 0.41), (0.30, 0.30, 0.29), 0.62, 0.62, 0.8, 0.3, wall=False, msz=0.008)
M["asphalt"] = tex_mat("Asphalt", (0.07, 0.07, 0.075), (0.10, 0.10, 0.10), (0.07, 0.07, 0.07), 0.05, 0.05, 0.9, 0.5, wall=False, msz=0.006, lo=0.6)

def noisy(name, color, rough, scale=6, lo=0.75, metal=0.0):
    m, nt, b = base_mat(name)
    vec = planar_coords(nt, True)
    rgb = nt.nodes.new("ShaderNodeRGB"); rgb.outputs[0].default_value = (*color, 1)
    nt.links.new(noise_mul(nt, rgb.outputs[0], vec, scale, lo, 1.0), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    return m

M["trim"] = noisy("StoneTrim", (0.80, 0.76, 0.67), 0.55, 4, 0.85)
M["white"] = mk("PaintWhite", (0.86, 0.86, 0.82), 0.35)
M["dark"] = mk("Interior", (0.02, 0.02, 0.02), 0.9)
M["iron"] = mk("IronDark", (0.03, 0.035, 0.03), 0.4, 0.9)
M["zinc"] = mk("Zinc", (0.45, 0.47, 0.48), 0.45, 0.9)
M["gold"] = mk("Gold", (0.9, 0.7, 0.3), 0.3, 1.0)
M["door"] = noisy("DoorWood", (0.22, 0.11, 0.05), 0.45, 30, 0.6)
M["wood"] = noisy("DormerWood", (0.40, 0.25, 0.13), 0.6, 20, 0.7)
M["sign"] = mk("SignBoard", (0.04, 0.16, 0.10), 0.4)
M["curtain"] = mk("Curtain", (0.78, 0.73, 0.62), 0.95)
M["glow"] = mk("ShopGlow", (1, 1, 1), 0.5, emis=(1.0, 0.82, 0.55), estr=3.0)
M["shelf"] = mk("Shelf", (0.12, 0.08, 0.05), 0.7)
M["bark"] = noisy("Bark", (0.20, 0.14, 0.09), 0.9, 12, 0.6)
M["leaf"] = noisy("Leaf", (0.10, 0.30, 0.06), 0.75, 3, 0.5)
M["clay"] = mk("ClayPot", (0.55, 0.25, 0.12), 0.8)
M["plaster"] = noisy("Plaster", (0.72, 0.62, 0.47), 0.85, 5, 0.82)
M["tile"] = tex_mat("ClayTile", (0.55, 0.23, 0.14), (0.45, 0.18, 0.11), (0.30, 0.20, 0.15), 0.42, 0.20, 0.8, 0.5, wall=False, msz=0.01)
M["shutter"] = mk("ShutterBlueGreen", (0.03, 0.07, 0.10), 0.7)
M["curb"] = mk("Curb", (0.60, 0.59, 0.56), 0.8)
M["hydrant"] = mk("HydrantRed", (0.6, 0.05, 0.03), 0.4)
M["bin"] = mk("BinGreen", (0.05, 0.15, 0.08), 0.5, 0.6)

m, nt, b = base_mat("Glass")
b.inputs["Base Color"].default_value = (0.9, 0.95, 0.95, 1); b.inputs["Roughness"].default_value = 0.03
b.inputs["Transmission Weight"].default_value = 1.0; b.inputs["IOR"].default_value = 1.45
M["glass"] = m

# awning: striped fabric
m, nt, b = base_mat("Awning")
tc = nt.nodes.new("ShaderNodeTexCoord")
wv = nt.nodes.new("ShaderNodeTexWave"); wv.bands_direction = "X"; wv.inputs["Scale"].default_value = 5.0
nt.links.new(tc.outputs["Object"], wv.inputs["Vector"])
gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = 0.5
nt.links.new(wv.outputs["Fac"], gt.inputs[0])
mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
sock(mx, "A_Color").default_value = (0.55, 0.07, 0.05, 1); sock(mx, "B_Color").default_value = (0.92, 0.90, 0.82, 1)
nt.links.new(gt.outputs[0], sock(mx, "Factor_Float")); nt.links.new(sock(mx, "Result_Color", "out"), b.inputs["Base Color"])
b.inputs["Roughness"].default_value = 0.85
M["awning"] = m

# ---------------------------------------------------------------- dimensions
HX, HY, T = 4.2, 3.3, 0.35
GH = 2.9; FH = 2.8; FLOORS = [GH + i * FH for i in range(2)]; TOP = FLOORS[-1] + FH  # 5.7
WW, WH = 1.05, 1.35

B = {}  # builders per material key
def mb(k):
    if k not in B: B[k] = MB()
    return B[k]

def build_wall(key, f, L, z0, z1, openings):
    edges = sorted(set([0.0, L] + [o[0] for o in openings] + [o[1] for o in openings]))
    for i in range(len(edges) - 1):
        ua, ub = edges[i], edges[i + 1]; um = (ua + ub) / 2
        ops = sorted([(o[2], o[3]) for o in openings if o[0] < um < o[1]])
        z = z0
        for a, c in ops:
            if a > z + 1e-4: f.box(mb(key), ua, ub, -T, 0, z, a)
            z = max(z, c)
        if z < z1 - 1e-4: f.box(mb(key), ua, ub, -T, 0, z, z1)

def window(f, uc, w, z0, z1, french=False):
    fr, t = -0.17, 0.07
    # outer frame
    f.boxc(mb("white"), uc, w, fr - t, fr, z0, z0 + t)
    f.boxc(mb("white"), uc, w, fr - t, fr, z1 - t, z1)
    f.box(mb("white"), uc - w / 2, uc - w / 2 + t, fr - t, fr, z0, z1)
    f.box(mb("white"), uc + w / 2 - t, uc + w / 2, fr - t, fr, z0, z1)
    # timber shutters flanking the window
    f.box(mb("shutter"), uc - w / 2 - 0.44, uc - w / 2 - 0.05, fr - 0.02, 0.02, z0 + 0.04, z1 - 0.04)
    f.box(mb("shutter"), uc + w / 2 + 0.05, uc + w / 2 + 0.44, fr - 0.02, 0.02, z0 + 0.04, z1 - 0.04)
    # mullion + transom
    f.boxc(mb("white"), uc, 0.05, fr - t * 0.8, fr - t * 0.2, z0, z1)
    f.boxc(mb("white"), uc, w, fr - t * 0.8, fr - t * 0.2, z1 - 0.5, z1 - 0.45)
    if french:
        f.boxc(mb("white"), uc, w, fr - t * 0.8, fr - t * 0.2, z0 + 0.75, z0 + 0.80)
    # glass
    f.boxc(mb("glass"), uc, w - 2 * t, fr - 0.012, fr - 0.002, z0 + t, z1 - t)
    # curtain variety
    r = random.random()
    if r < 0.35:
        f.boxc(mb("curtain"), uc, w - 0.1, -0.36, -0.35, z0 + 0.05, z1 - 0.05)
    if not french:
        f.box(mb("trim"), uc - w / 2 - 0.12, uc + w / 2 + 0.12, 0, 0.14, z0 - 0.12, z0 + 0.02)
    f.box(mb("trim"), uc - w / 2 - 0.10, uc + w / 2 + 0.12, 0, 0.05, z1 - 0.02, z1 + 0.20)
    f.boxc(mb("trim"), uc, 0.16, 0, 0.08, z1 - 0.04, z1 + 0.26)  # keystone

def balcony(f, uc, fz):
    f.boxc(mb("trim"), uc, 2.0, 0, 0.75, fz - 0.12, fz + 0.03)
    for s in (-0.7, 0.7):
        f.boxc(mb("trim"), uc + s, 0.16, 0, 0.42, fz - 0.5, fz - 0.12)
    d = 0.72; z0, z1 = fz + 0.03, fz + 1.03
    f.box(mb("iron"), uc - 1.0, uc + 1.0, d - 0.03, d + 0.03, z1 - 0.05, z1)
    f.box(mb("iron"), uc - 1.0, uc + 1.0, d - 0.02, d + 0.02, z0 + 0.12, z0 + 0.16)
    n = int(2.0 / 0.125)
    for k in range(n + 1):
        u = uc - 1.0 + k * 2.0 / n
        f.boxc(mb("iron"), u, 0.016, d - 0.008, d + 0.008, z0, z1)
    for s in (-0.97, 0.97):
        f.box(mb("iron"), uc + s - 0.03, uc + s + 0.03, 0, d, z1 - 0.05, z1)
        for k in range(7):
            dd = 0.08 + k * 0.1
            f.box(mb("iron"), uc + s - 0.008, uc + s + 0.008, dd - 0.008, dd + 0.008, z0, z1)

def shop_window(f, uc, w=2.4, z0=0.5, z1=3.1):
    fr, t = -0.16, 0.06
    f.boxc(mb("iron"), uc, w, fr - t, fr, z0, z0 + t); f.boxc(mb("iron"), uc, w, fr - t, fr, z1 - t, z1)
    f.box(mb("iron"), uc - w / 2, uc - w / 2 + t, fr - t, fr, z0, z1)
    f.box(mb("iron"), uc + w / 2 - t, uc + w / 2, fr - t, fr, z0, z1)
    for s in (-w / 6, w / 6):
        f.boxc(mb("iron"), uc + s, 0.045, fr - t, fr, z0, z1)
    f.boxc(mb("iron"), uc, w, fr - t, fr, z0 + 0.45, z0 + 0.48)
    f.boxc(mb("glass"), uc, w - 2 * t, fr - 0.012, fr - 0.002, z0 + t, z1 - t)
    f.boxc(mb("glow"), uc, w + 0.4, -0.39, -0.38, 0.0, z1 + 0.3)
    for k, (sx, sz) in enumerate([(-0.7, 0.9), (-0.1, 1.3), (0.6, 0.7)]):
        f.boxc(mb("shelf"), uc + sx, 0.5, -0.30, -0.26, 0.6, 0.6 + sz)

def shop_door(f, uc, w=1.1, z1=2.6):
    fr, t = -0.16, 0.07
    f.boxc(mb("iron"), uc, w, fr - t, fr, z1 - t, z1)
    f.box(mb("iron"), uc - w / 2, uc - w / 2 + t, fr - t, fr, 0.0, z1)
    f.box(mb("iron"), uc + w / 2 - t, uc + w / 2, fr - t, fr, 0.0, z1)
    f.boxc(mb("iron"), uc, w, fr - t, fr, 0.0, 0.35)
    f.boxc(mb("glass"), uc, w - 2 * t, fr - 0.012, fr - 0.002, 0.35, z1 - t)
    f.box(mb("gold"), uc + w / 2 - 0.22, uc + w / 2 - 0.16, fr, fr + 0.05, 0.9, 1.4)
    f.boxc(mb("glow"), uc, w + 0.4, -0.39, -0.38, 0.0, z1 + 0.3)

def awning(f, uc, w, z=3.35):
    p = [f.P(uc - w / 2, 0.02, z), f.P(uc + w / 2, 0.02, z), f.P(uc + w / 2, 1.15, z - 0.55), f.P(uc - w / 2, 1.15, z - 0.55)]
    a = mb("awning"); i = len(a.v)
    a.v += [(x, y, z2 - 0.03) for x, y, z2 in p] + p
    a.f += [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    a.sm += [False] * 6
    f.boxc(mb("awning"), uc, w, 1.12, 1.15, z - 0.78, z - 0.55)

def sign(f, uc, w, text, z0=3.5, z1=4.05):
    f.boxc(mb("sign"), uc, w, 0, 0.07, z0, z1)
    f.boxc(mb("gold"), uc, w, 0.07, 0.075, z0, z0 + 0.03)
    f.boxc(mb("gold"), uc, w, 0.07, 0.075, z1 - 0.03, z1)
    cu = bpy.data.curves.new("txt_" + text, type="FONT")
    cu.body = text; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.extrude = 0.012; cu.size = 0.3
    ob = bpy.data.objects.new("Sign_" + text, cu)
    cu.materials.append(M["gold"])
    p = f.P(uc, 0.085, (z0 + z1) / 2)
    ob.location = p
    ob.rotation_euler = (radians(90), 0, math.atan2(f.a[1], f.a[0]))
    scene.collection.objects.link(ob)

def entrance(f, uc, w=1.5, z1=3.1, big=True):
    # stone portal
    f.box(mb("trim"), uc - w / 2 - 0.22, uc - w / 2, 0, 0.10, 0.0, z1 + 0.25)
    f.box(mb("trim"), uc + w / 2, uc + w / 2 + 0.22, 0, 0.10, 0.0, z1 + 0.25)
    f.box(mb("trim"), uc - w / 2 - 0.3, uc + w / 2 + 0.3, 0, 0.2, z1 + 0.25, z1 + 0.45)
    # double door
    z0 = 0.16
    for s in (-1, 1):
        u0 = uc + (0.01 if s > 0 else -w / 2 + 0.05); u1 = uc + (w / 2 - 0.05 if s > 0 else -0.01)
        f.box(mb("door"), u0, u1, -0.22, -0.14, z0, 2.45)
        for (za, zb) in ((z0 + 0.15, 0.9), (1.05, 1.85), (2.0, 2.3)):
            f.box(mb("door"), u0 + 0.1, u1 - 0.1, -0.14, -0.11, za, zb)
    f.boxc(mb("gold"), uc - 0.12, 0.04, -0.14, -0.08, 1.0, 1.35)
    f.boxc(mb("gold"), uc + 0.12, 0.04, -0.14, -0.08, 1.0, 1.35)
    # transom
    f.boxc(mb("white"), uc, w - 0.1, -0.22, -0.15, 2.45, 2.52)
    f.boxc(mb("glass"), uc, w - 0.2, -0.2, -0.19, 2.52, z1 - 0.06)
    f.boxc(mb("dark"), uc, w + 0.2, -0.36, -0.35, 0.0, z1 + 0.3)
    # steps
    f.boxc(mb("trim"), uc, w + 0.44, 0, 0.42, 0.0, 0.16)
    f.boxc(mb("trim"), uc, w + 0.6, 0.42, 0.72, 0.0, 0.08)
    # intercom + lamp
    f.boxc(mb("iron"), uc + w / 2 + 0.55, 0.12, 0, 0.04, 1.35, 1.65)
    f.boxc(mb("iron"), uc - w / 2 - 0.6, 0.16, 0, 0.14, 2.5, 2.95)
    f.boxc(mb("glow"), uc - w / 2 - 0.6, 0.12, 0.14, 0.16, 2.55, 2.9)
    if big:
        f.boxc(mb("glass"), uc, 2.3, 0, 1.1, 3.75, 3.79)
        for s in (-1.05, 1.05):
            f.box(mb("iron"), uc + s - 0.02, uc + s + 0.02, 0, 1.1, 3.72, 3.75)
            f.box(mb("iron"), uc + s - 0.02, uc + s + 0.02, 1.05, 1.1, 2.9, 3.75)

# ---------------------------------------------------------------- facades
FRONT_BAYS = [-2.6, 0.0, 2.6]
SIDE_BAYS_U = [1.5, 4.4]

def upper(f, bays, bal_f1=(), bal_f2=()):
    ops = []
    for fi, fz in enumerate(FLOORS):
        for bi, c in enumerate(bays):
            frz = (fi == 0 and bi in bal_f1) or (fi == 1 and bi in bal_f2)
            z0 = fz + (0.06 if frz else 0.9); z1 = fz + FH - 0.35
            ops.append((c - WW / 2, c + WW / 2, z0, z1))
            window(f, c, WW, z0, z1, french=frz)
            if frz: balcony(f, c, fz)
    return ops

# FRONT (faces -Y, street side): stone ground floor, plaster upper floor
f = F(-HX, -HY, 1, 0, 0, -1)
g_ops = []
for c in FRONT_BAYS:
    u = c + HX
    if c == 0.0: g_ops.append((u - 0.58, u + 0.58, 0.0, 2.6)); entrance(f, u, w=1.15, z1=2.6, big=False)
    else: g_ops.append((u - 0.55, u + 0.55, 0.95, 2.15)); window(f, u, 1.1, 0.95, 2.15)
build_wall("stone", f, 2 * HX, 0, GH, g_ops)
build_wall("plaster", f, 2 * HX, GH, TOP, upper(f, [c + HX for c in FRONT_BAYS]))

# BACK (faces +Y): back door + windows
f = F(-HX, HY, 1, 0, 0, 1)
g_ops = []
for c in FRONT_BAYS:
    u = c + HX
    if c == 2.6: g_ops.append((u - 0.5, u + 0.5, 0.0, 2.3)); entrance(f, u, w=1.0, z1=2.3, big=False)
    else: g_ops.append((u - 0.55, u + 0.55, 0.95, 2.15)); window(f, u, 1.1, 0.95, 2.15)
build_wall("stone", f, 2 * HX, 0, GH, g_ops)
build_wall("plaster", f, 2 * HX, GH, TOP, upper(f, [c + HX for c in FRONT_BAYS]))

# RIGHT (faces +X)
f = F(HX, -HY + T, 0, 1, 1, 0)
L = 2 * HY - 2 * T
g_ops = []
for u in SIDE_BAYS_U:
    g_ops.append((u - 0.55, u + 0.55, 0.95, 2.15)); window(f, u, 1.1, 0.95, 2.15)
build_wall("stone", f, L, 0, GH, g_ops)
build_wall("plaster", f, L, GH, TOP, upper(f, SIDE_BAYS_U))

# LEFT (faces -X)
f = F(-HX, HY - T, 0, -1, -1, 0)
g_ops = []
for u in SIDE_BAYS_U:
    if u == 4.4: g_ops.append((u - 0.5, u + 0.5, 0.0, 2.3)); entrance(f, u, w=1.0, z1=2.3, big=False)
    else: g_ops.append((u - 0.55, u + 0.55, 0.95, 2.15)); window(f, u, 1.1, 0.95, 2.15)
build_wall("stone", f, L, 0, GH, g_ops)
build_wall("plaster", f, L, GH, TOP, upper(f, SIDE_BAYS_U))

# ---------------------------------------------------------------- trims, cornice, quoins
for fz in FLOORS:
    mb("trim").box((-HX - 0.1, -HY - 0.1, fz - 0.1), (HX + 0.1, HY + 0.1, fz + 0.1))
    mb("dark").box((-HX + T, -HY + T, fz - 0.3), (HX - T, HY - T, fz))
mb("dark").box((-HX + T, -HY + T, -0.3), (HX - T, HY - T, 0.0))

for p, h in ((0.15, 0.2), (0.32, 0.2), (0.52, 0.2)):
    mb("trim").box((-HX - p, -HY - p, TOP), (HX + p, HY + p, TOP + h))
TOPR = TOP + 0.6
# dentils
x = -HX - 0.3
while x < HX + 0.3:
    for yy, s in ((-HY, -1), (HY, 1)):
        mb("trim").box((x, yy, TOP - 0.18), (x + 0.14, yy + s * 0.22, TOP))
    x += 0.36
y = -HY - 0.2
while y < HY + 0.2:
    for xx, s in ((-HX, -1), (HX, 1)):
        mb("trim").box((xx, y, TOP - 0.18), (xx + s * 0.22, y + 0.14, TOP))
    y += 0.36
# quoins
for sx in (-1, 1):
    for sy in (-1, 1):
        k = 0; z = GH + 0.1
        while z < TOP - 0.5:
            wq = 0.65 if k % 2 == 0 else 0.42
            mb("trim").box((sx * HX - sx * wq, sy * HY, z), (sx * HX + sx * 0.04, sy * HY + sy * 0.04, z + 0.5))
            mb("trim").box((sx * HX, sy * HY - sy * wq, z + 0.52), (sx * HX + sx * 0.04, sy * HY + sy * 0.04, z + 1.02))
            z += 1.04; k += 1
# downpipes
for sx in (-1, 1):
    mb("zinc").cyl(sx * (HX - 0.75), -HY - 0.09, 0.0, TOP - 0.1, 0.06)
    mb("zinc").box((sx * (HX - 0.75) - 0.08, -HY, 0.0), (sx * (HX - 0.75) + 0.08, -HY - 0.1, 0.35))

# ---------------------------------------------------------------- gable roof (clay tiles)
# Eaves at TOPR (cornice top), ridge along X at TOPR + 2.3 m.
ROOF_H = 2.3
ex, ey = HX + 0.5, HY + 0.5
rf = mb("tile")
v0 = len(rf.v)
rf.v += [
    (-ex, -ey, TOPR), (ex, -ey, TOPR),               # front eave corners
    (ex, ey, TOPR), (-ex, ey, TOPR),                 # back eave corners
    (-ex, 0.0, TOPR + ROOF_H), (ex, 0.0, TOPR + ROOF_H),  # ridge ends
]
rf.f += [
    (v0 + 0, v0 + 4, v0 + 5), (v0 + 0, v0 + 5, v0 + 1),   # front slope
    (v0 + 5, v0 + 4, v0 + 3), (v0 + 5, v0 + 3, v0 + 2),   # back slope
]
rf.sm += [False] * 4
# plaster gables closing the two ends
gp = mb("plaster")
g0 = len(gp.v)
gp.v += [
    (-HX, -HY, TOP), (-HX, HY, TOP), (-HX, 0.0, TOPR + ROOF_H - 0.06),
    (HX, -HY, TOP), (HX, 0.0, TOPR + ROOF_H - 0.06), (HX, HY, TOP),
]
gp.f += [(g0 + 0, g0 + 2, g0 + 1), (g0 + 3, g0 + 4, g0 + 5)]
gp.sm += [False] * 2
# ridge beam
mb("trim").box((-ex - 0.05, -0.09, TOPR + ROOF_H - 0.12), (ex + 0.05, 0.09, TOPR + ROOF_H + 0.04))
# chimney on the ridge
mb("brick").box((1.35, -0.32, TOPR + 1.7), (2.05, 0.32, TOPR + 3.15))
mb("trim").box((1.22, -0.45, TOPR + 3.15), (2.18, 0.45, TOPR + 3.32))
mb("clay").cyl(1.7, 0.0, TOPR + 3.32, TOPR + 3.75, 0.16)
mb("clay").cyl(1.7, 0.0, TOPR + 3.75, TOPR + 3.86, 0.20)

# ---------------------------------------------------------------- street
mb("asphalt").box((-60, -60, -0.3), (60, 60, 0.0))
mb("pave").box((-17, -11.5, 0), (17, -HY, 0.15))
mb("pave").box((HX, -HY, 0.15), (13, 12, 0.15 + 0.001))
mb("pave").box((-17, -HY, 0.15), (-HX - 0.0, 12, 0.151))
mb("curb").box((-17, -11.8, 0), (17, -11.5, 0.16))
mb("curb").box((13, -11.5, 0), (13.3, 12, 0.16))
mb("curb").box((-17.3, -11.5, 0), (-17, 12, 0.16))
# road markings
for y in (-19.5,):
    x = -50
    while x < 50:
        mb("white").box((x, y, 0.0), (x + 3, y + 0.14, 0.012)); x += 7
# bollards, bin, hydrant
for x in (-6.5, -3.0, 5.5, 9.0):
    mb("iron").cyl(x, -9.0, 0.15, 1.0, 0.07); mb("iron").cyl(x, -9.0, 1.0, 1.06, 0.075)
mb("bin").cyl(-8.8, -8.0, 0.15, 1.0, 0.27); mb("iron").cyl(-8.8, -8.0, 1.0, 1.06, 0.29)
mb("hydrant").cyl(10.4, -9.0, 0.15, 0.85, 0.12, 0.1); mb("hydrant").cyl(10.4, -9.0, 0.85, 0.95, 0.14)
mb("iron").cyl(10.4, -9.0, 0.15, 0.2, 0.17)
# street lamps
def lamp(x, y):
    mb("iron").cyl(x, y, 0.15, 0.7, 0.17, 0.12); mb("iron").cyl(x, y, 0.7, 4.7, 0.07, 0.05)
    mb("iron").box((x - 0.2, y - 0.2, 4.7), (x + 0.2, y + 0.2, 4.8))
    mb("glow").box((x - 0.17, y - 0.17, 4.8), (x + 0.17, y + 0.17, 5.25))
    for a_, b_ in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
        mb("iron").box((x + a_ * 0.19 - 0.015, y + b_ * 0.19 - 0.015, 4.8), (x + a_ * 0.19 + 0.015, y + b_ * 0.19 + 0.015, 5.25))
    mb("iron").prism([(x - 0.26, y - 0.26), (x + 0.26, y - 0.26), (x + 0.26, y + 0.26), (x - 0.26, y + 0.26)], "z", 5.25, 5.3)
    mb("iron").prism([(x - 0.26, y - 0.26), (x + 0.26, y - 0.26), (x + 0.26, y + 0.26), (x - 0.26, y + 0.26)], "z", 5.3, 5.6, radii=(1.0, 0.05))
lamp(12.0, -10.6); lamp(-14.5, -10.6); lamp(12.0, 8.0)

# trees
def tree(x, y, seed):
    rnd = random.Random(seed)
    mb("bark").cyl(x, y, 0.1, 3.2, 0.2, 0.13, n=12)
    for k in range(3):
        a_ = rnd.uniform(0, 2 * pi)
        mb("bark").prism([(x, y, 2.6), (x + 1.1 * cos(a_), y + 1.1 * sin(a_), 4.0)], "x", 0, 0.06)
    mb("pave").cyl(x, y, 0.15, 0.17, 0.7)
    for k in range(7):
        m = bpy.data.materials.new("tmp") ; bpy.data.materials.remove(m)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1.0,
            location=(x + rnd.uniform(-1.1, 1.1), y + rnd.uniform(-1.1, 1.1), 4.6 + rnd.uniform(-0.8, 1.0)))
        ob = bpy.context.object; ob.scale = (rnd.uniform(1.3, 1.9),) * 3
        ob.data.materials.append(M["leaf"])
        for p in ob.data.polygons: p.use_smooth = True
tree(-13.5, -9.3, 1); tree(11.0, 6.5, 2)

# ---------------------------------------------------------------- finish objects
for k, b_ in B.items():
    b_.obj("B_" + k, M[k])
print("Objects built:", len(B), "verts:", sum(len(b_.v) for b_ in B.values()))

# ---------------------------------------------------------------- world, sun, cameras
w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True
wn = w.node_tree; wn.nodes.clear()
out = wn.nodes.new("ShaderNodeOutputWorld"); bg = wn.nodes.new("ShaderNodeBackground")
sky_ok = False
try:
    sky = wn.nodes.new("ShaderNodeTexSky")
    sky.sky_type = "MULTIPLE_SCATTERING" if "MULTIPLE_SCATTERING" in [i.identifier for i in sky.bl_rna.properties["sky_type"].enum_items] else "NISHITA"
    for nm, val in (("Sun Elevation", radians(28)), ("Sun Rotation", radians(-40)), ("Altitude", 50), ("Air", 1.2), ("Dust", 2.5), ("Ozone", 1.0)):
        if nm in sky.inputs: sky.inputs[nm].default_value = val
    if "Sun Disc" in sky.inputs: sky.inputs["Sun Disc"].default_value = False
    wn.links.new(sky.outputs[0], bg.inputs["Color"]); sky_ok = True
except Exception as e:
    print("Sky fallback:", e)
if not sky_ok:
    bg.inputs["Color"].default_value = (0.35, 0.5, 0.8, 1)
bg.inputs["Strength"].default_value = 0.3 if sky_ok else 0.8
wn.links.new(bg.outputs[0], out.inputs[0])

sun = bpy.data.lights.new("Sun", type="SUN"); sun.energy = 5.0; sun.angle = radians(1.2); sun.color = (1.0, 0.86, 0.7)
so = bpy.data.objects.new("Sun", sun); so.rotation_euler = (radians(62), 0, radians(40)); scene.collection.objects.link(so)

cam = bpy.data.cameras.new("Cam"); cam.lens = 38; cam.sensor_width = 36
co = bpy.data.objects.new("Camera", cam); scene.collection.objects.link(co); scene.camera = co
def shoot(name, loc, tgt, lens=38, res=None):
    cam.lens = lens
    co.location = loc
    co.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = res or (RES, int(RES * 0.7))
    scene.render.filepath = os.path.join(OUT, f"render_{name}.png")
    bpy.ops.render.render(write_still=True)
    print("Rendered", name)

# ---------------------------------------------------------------- render settings
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = SAMPLES
scene.cycles.use_adaptive_sampling = True
scene.cycles.max_bounces = 8; scene.cycles.transmission_bounces = 8; scene.cycles.glossy_bounces = 6
scene.render.film_transparent = False
scene.render.image_settings.file_format = "PNG"
try: scene.view_settings.view_transform = "AgX"
except Exception as e: print("view transform:", e)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "village_house.blend"))
try:
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "village_house.glb"), export_format="GLB")
except Exception as e:
    print("glTF export failed:", e)
try:
    bpy.ops.object.select_all(action="DESELECT")
    for ob in scene.objects:
        if ob.name.startswith("B_"): ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "village_house.fbx"), use_selection=True, apply_unit_scale=True, axis_forward="-Z", axis_up="Y")
except Exception as e:
    print("FBX export failed:", e)

if "hero" in VIEWS: shoot("hero", (16, -21, 8), (0, -0.5, 3.9))
if "left" in VIEWS: shoot("left", (-12, -15, 3.5), (0, -1, 3), 40)
if "close" in VIEWS: shoot("close", (5, -9.5, 1.9), (0.5, -3.3, 2.2), 50)
if "rear" in VIEWS: shoot("rear", (-13, 15, 6.5), (0, 0, 3.2), 38)
if "detail" in VIEWS: shoot("detail", (6, -8, 4.2), (1, -3.3, 4.2), 60)
print("DONE")