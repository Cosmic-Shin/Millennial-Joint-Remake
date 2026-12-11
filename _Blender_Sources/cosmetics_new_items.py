"""New chef cosmetics: 6 boots + 11 other items, built for every chef from its head size.
Works in any Blender session that has <Chef>_New_Rig armatures (the user's scene or an imported chef FBX).
Chef space: x = chef's left, y = back (front is -y), z = up, origin between the feet."""
import bpy, bmesh, math
from mathutils import Vector, Matrix

P = math.pi
HEAD = {"Charles": 0.235, "Nova": 0.235, "Jake": 0.29, "Zed": 0.29}

# ---------------------------------------------------------------- materials
MATS = {  # name: (linear rgb, roughness, emission strength)
    "boot_cowboy_brown": ((0.30, 0.12, 0.04), 0.6, 0), "boot_cowboy_tan": ((0.72, 0.45, 0.20), 0.6, 0),
    "boot_sole_dark": ((0.07, 0.05, 0.04), 0.7, 0),
    "boot_rain_yellow": ((0.95, 0.68, 0.04), 0.35, 0), "boot_rain_trim": ((0.80, 0.33, 0.02), 0.4, 0),
    "sneaker_red": ((0.75, 0.04, 0.05), 0.5, 0),
    "boot_combat_black": ((0.035, 0.035, 0.04), 0.55, 0), "boot_combat_grey": ((0.30, 0.31, 0.33), 0.6, 0),
    "slipper_green": ((0.25, 0.70, 0.12), 0.9, 0),
    "hat_cowboy_brown": ((0.38, 0.17, 0.06), 0.65, 0), "hat_band_dark": ((0.10, 0.05, 0.03), 0.6, 0),
    "crown_ruby": ((0.80, 0.02, 0.06), 0.15, 0), "crown_sapphire": ((0.03, 0.15, 0.85), 0.15, 0),
    "tophat_black": ((0.025, 0.025, 0.03), 0.4, 0),
    "viking_metal": ((0.55, 0.57, 0.60), 0.35, 0), "viking_horn": ((0.88, 0.80, 0.62), 0.6, 0),
    "lens_3d_red": ((0.90, 0.05, 0.05), 0.15, 0), "lens_3d_cyan": ((0.02, 0.65, 0.85), 0.15, 0),
    "visor_glow": ((0.10, 0.95, 0.85), 0.2, 1.5),
    "scarf_red": ((0.70, 0.04, 0.06), 0.85, 0), "scarf_cream": ((0.90, 0.85, 0.70), 0.85, 0),
    "halo_glow": ((1.00, 0.85, 0.30), 0.3, 2.0),
    "wing_white": ((0.92, 0.93, 0.96), 0.7, 0), "wing_tip": ((0.65, 0.80, 0.98), 0.7, 0),
}
EXISTING = ["cos_white", "cos_black", "cos_red", "cos_gold", "cos_alien_green", "cos_alien_glow",
            "jetpack_silver", "jetpack_red", "jetpack_flame", "space_dark_metal", "moonboot_sole"]

def mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        col, rough, emit = MATS[name]
        m = bpy.data.materials.new(name)
        try: m.use_nodes = True
        except Exception: pass
        b = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
        if b:
            b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = rough
            if emit:
                b.inputs["Emission Color"].default_value = (*col, 1); b.inputs["Emission Strength"].default_value = emit
        m.diffuse_color = (*col, 1); m.roughness = rough; m.metallic = 0.0
    return m

# ---------------------------------------------------------------- mesh builder
class B:
    def __init__(s):
        s.bm = bmesh.new(); s.mats = []
    def mi(s, name):
        if name not in s.mats: s.mats.append(name)
        return s.mats.index(name)
    def loft(s, rings, m, cap0=True, cap1=True, cyclic=False):
        """Rings of equal length -> quad band (closed solid when capped)."""
        k = s.mi(m) if isinstance(m, str) else None
        R = [[s.bm.verts.new(Vector(p)) for p in r] for r in rings]
        n = len(R[0]); rows = len(R) if cyclic else len(R) - 1
        for i in range(rows):
            a, b = R[i], R[(i + 1) % len(R)]
            for j in range(n):
                f = s.bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
                f.material_index = k if k is not None else s.mi(m(i, j))
        if not cyclic:
            for r, c in ((R[0], cap0), (R[-1], cap1)):
                if c:
                    f = s.bm.faces.new(r); f.material_index = k if k is not None else s.mi(m(0, 0))
        return R
    def box(s, c, h, m, M=Matrix()):
        r = bmesh.ops.create_cube(s.bm, size=1.0, matrix=Matrix.Translation(c) @ M @ Matrix.Diagonal((2 * h[0], 2 * h[1], 2 * h[2], 1)))
        k = s.mi(m)
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = k
    def cone(s, r1, r2, d, seg, M, m):
        r = bmesh.ops.create_cone(s.bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=d, matrix=M)
        k = s.mi(m)
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = k
    def ico(s, r, c, m, sub=1, sc=(1, 1, 1)):
        res = bmesh.ops.create_icosphere(s.bm, subdivisions=sub, radius=r, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*sc, 1)))
        k = s.mi(m)
        for f in {f for v in res["verts"] for f in v.link_faces}: f.material_index = k
    def tube(s, path, rad, m, n=6, closed=False, rz=None):
        """Sweep a small n-gon along a polyline."""
        rings = []
        L = len(path)
        for i, p in enumerate(path):
            p = Vector(p)
            if closed: t = (Vector(path[(i + 1) % L]) - Vector(path[i - 1])).normalized()
            else: t = (Vector(path[min(i + 1, L - 1)]) - Vector(path[max(i - 1, 0)])).normalized()
            up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            u = t.cross(up).normalized(); w = u.cross(t).normalized()
            rr = rad(i) if callable(rad) else rad
            z2 = rz(i) if callable(rz) else (rz or rr)
            rings.append([p + u * rr * math.cos(2 * P * j / n) + w * z2 * math.sin(2 * P * j / n) for j in range(n)])
        return s.loft(rings, m, cyclic=closed)
    def mesh(s, name):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=1e-6)
        bmesh.ops.recalc_face_normals(s.bm, faces=list(s.bm.faces))
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free()
        return me

def oct_pts(cx, cy, z, hx, hy, n=8, rot=None):
    rot = P / n if rot is None else rot; c = math.cos(P / n)
    return [(cx + hx / c * math.cos(rot + 2 * P * i / n), cy + hy / c * math.sin(rot + 2 * P * i / n), z) for i in range(n)]

def rsq(cx, cy, z, hx, hy, n=16, k=4.0):
    """Rounded square (superellipse) ring, starting at +x going counter-clockwise."""
    out = []
    for i in range(n):
        a = 2 * P * i / n; ca, sa = math.cos(a), math.sin(a)
        out.append((cx + hx * math.copysign(abs(ca) ** (2 / k), ca), cy + hy * math.copysign(abs(sa) ** (2 / k), sa), z))
    return out

# ---------------------------------------------------------------- boots
FOOT_X = 0.103
# 12-point footprint around a foot centred on x = 0 (toe toward -y), heel at +y
FOOT = [(0.0, 0.098), (0.072, 0.09), (0.103, 0.045), (0.105, -0.035), (0.106, -0.125), (0.085, -0.205),
        (0.0, -0.24), (-0.085, -0.205), (-0.106, -0.125), (-0.105, -0.035), (-0.103, 0.045), (-0.072, 0.09)]
POINTY = [(0.0, 0.098), (0.072, 0.09), (0.103, 0.045), (0.105, -0.035), (0.1, -0.13), (0.06, -0.225),
          (0.0, -0.29), (-0.06, -0.225), (-0.1, -0.13), (-0.105, -0.035), (-0.103, 0.045), (-0.072, 0.09)]

def fp(x0, z, pts, grow=0.0, sx=1.0):
    return [(x0 + u * sx + (grow if u > 0 else -grow if u < 0 else 0), v + (grow if v > 0 else -grow), z) for u, v in pts]

def shaft(x0, z, r, cy=0.02, ry=None):
    """Shaft ring with the same 12 directions as the footprint (so the two loft cleanly)."""
    out = []
    for u, v in FOOT:
        a = math.atan2(v + 0.06, u)
        out.append((x0 + r * math.cos(a), cy + (ry or r) * math.sin(a), z))
    return out

def boot_body(b, x0, prof, top, m_body, m_sole, sole_h=0.03, pts=FOOT, flare=0.0, grow=0.008, m_top=None):
    """Sole slab + foot + shaft up to `top` (profile: list of (z, radius))."""
    b.loft([fp(x0, 0.0, pts, grow + 0.006), fp(x0, sole_h, pts, grow + 0.006)], m_sole)
    rings = [fp(x0, sole_h, pts, grow), fp(x0, 0.115, pts, grow - 0.004)]
    for z, r in prof: rings.append(shaft(x0, z, r))
    R = b.loft(rings, m_body, cap0=False, cap1=True)
    if m_top:  # a rim band at the top of the shaft
        z, r = prof[-1]
        b.loft([shaft(x0, z - 0.035, r + 0.008), shaft(x0, z + 0.008, r + 0.012)], m_top)

def boots_cowboy(b, x0, side):
    boot_body(b, x0, [(0.17, 0.112), (0.27, 0.118), (0.37, 0.13)], 0.37, "boot_cowboy_brown", "boot_sole_dark", pts=POINTY)
    b.box((x0, 0.06, 0.03), (0.07, 0.04, 0.03), "boot_sole_dark")                       # heel block
    b.loft([shaft(x0, 0.335, 0.134), shaft(x0, 0.375, 0.136)], "boot_cowboy_tan")       # tan top band
    # star stitched on the outer side + a spur at the heel
    sx = x0 + side * 0.121
    star = [(sx, 0.02 + (0.035 if i % 2 == 0 else 0.015) * math.cos(P / 2 + i * P / 5),
             0.25 + (0.035 if i % 2 == 0 else 0.015) * math.sin(P / 2 + i * P / 5)) for i in range(10)]
    b.loft([star, [(sx + side * 0.008, y, z) for _, y, z in star]], "boot_cowboy_tan")
    b.cone(0.028, 0.028, 0.008, 8, Matrix.Translation((x0, 0.15, 0.06)) @ Matrix.Rotation(P / 2, 4, "X"), "cos_gold")
    b.box((x0, 0.125, 0.06), (0.006, 0.02, 0.006), "cos_gold")

def boots_rain(b, x0, side):
    boot_body(b, x0, [(0.17, 0.115), (0.33, 0.12)], 0.33, "boot_rain_yellow", "boot_sole_dark", sole_h=0.035,
              m_top="boot_rain_trim")
    b.box((x0, 0.135, 0.3), (0.025, 0.012, 0.03), "boot_rain_trim")                     # pull tab

def boots_hightop(b, x0, side):
    boot_body(b, x0, [(0.16, 0.108), (0.235, 0.11)], 0.235, "sneaker_red", "cos_white", sole_h=0.045, m_top="cos_white")
    b.loft([fp(x0, 0.044, FOOT[4:9], 0.012), fp(x0, 0.075, FOOT[4:9], 0.012)], "cos_white")   # toe cap band
    for i, (y, z) in enumerate(((-0.10, 0.128), (-0.065, 0.148), (-0.03, 0.168))):          # laces up the front
        b.box((x0, y, z), (0.05, 0.008, 0.006), "cos_white", Matrix.Rotation(-0.55, 4, "X"))
    b.cone(0.035, 0.035, 0.008, 10, Matrix.Translation((x0 + side * 0.112, 0.02, 0.18)) @ Matrix.Rotation(P / 2, 4, "Y"), "cos_white")

def boots_rocket(b, x0, side):
    boot_body(b, x0, [(0.17, 0.12), (0.3, 0.125)], 0.3, "jetpack_silver", "jetpack_red", sole_h=0.05, m_top="jetpack_red")
    # thruster at the heel: nozzle + flame pointing down/back
    M = Matrix.Translation((x0, 0.145, 0.12)) @ Matrix.Rotation(-2.6, 4, "X")
    b.cone(0.045, 0.06, 0.07, 8, M, "space_dark_metal")
    b.cone(0.045, 0.0, 0.11, 8, M @ Matrix.Translation((0, 0, -0.09)) @ Matrix.Rotation(P, 4, "X"), "jetpack_flame")
    for s in (-1, 1):                                                                     # little fins
        b.box((x0 + s * 0.125, 0.07, 0.22), (0.012, 0.05, 0.06), "jetpack_red", Matrix.Rotation(-0.3, 4, "X"))

def boots_combat(b, x0, side):
    boot_body(b, x0, [(0.17, 0.115), (0.33, 0.118)], 0.33, "boot_combat_black", "boot_combat_grey", sole_h=0.045, grow=0.012)
    b.loft([shaft(x0, 0.295, 0.128), shaft(x0, 0.335, 0.13)], "boot_combat_grey")          # folded cuff
    for i in range(5):                                                                     # laces on the shin
        z = 0.15 + i * 0.03
        b.box((x0, 0.02 - 0.115 - (0.012 if z > 0.16 else 0.04), z), (0.045, 0.006, 0.006), "boot_combat_grey")
    for v in (-0.17, -0.06, 0.05):                                                          # tread lugs
        b.box((x0, v, 0.006), (0.09, 0.022, 0.012), "boot_combat_grey")

def boots_slipper(b, x0, side):
    pts = FOOT
    b.loft([fp(x0, 0.0, pts, 0.018), fp(x0, 0.025, pts, 0.02)], "slipper_green")
    rings = [fp(x0, 0.025, pts, 0.022), fp(x0, 0.10, pts, 0.016), fp(x0, 0.15, pts, -0.03, sx=0.75)]
    b.loft(rings, "slipper_green")
    for s in (-1, 1):                                                                      # googly eye stalks
        base = Vector((x0 + s * 0.045, -0.16, 0.12)); tip = base + Vector((s * 0.02, -0.02, 0.09))
        b.tube([base, tip], 0.012, "slipper_green", n=6)
        b.ico(0.032, tip + Vector((0, 0, 0.02)), "cos_white", sub=1)
        b.ico(0.014, tip + Vector((0, -0.028, 0.022)), "cos_black", sub=1)
    b.box((x0, -0.255, 0.07), (0.05, 0.006, 0.01), "cos_black")                          # grin

BOOTS = {"Shoes_CowboyBoots": boots_cowboy, "Shoes_RainBoots": boots_rain, "Shoes_HighTops": boots_hightop,
         "Shoes_RocketBoots": boots_rocket, "Shoes_CombatBoots": boots_combat, "Shoes_AlienSlippers": boots_slipper}

# ---------------------------------------------------------------- hats (H = head half-width)
def hat_cowboy(b, H):
    Bh = H + 0.047
    # brim: two rounded rings, sides curled up
    def brim(z, ex):
        pts = rsq(0, 0.0, z, Bh + 0.15 + ex, Bh + 0.12 + ex, n=24, k=2.4)
        return [(x, y, z + 0.075 * max(0.0, (abs(x) - Bh) / 0.15) ** 2 - 0.02 * max(0.0, -y - Bh) / 0.12) for x, y, z in pts]
    b.loft([brim(1.645, 0.0), brim(1.665, 0.0)], "hat_cowboy_brown")
    crown = [rsq(0, 0.0, 1.64, Bh, Bh * 0.94, k=3.0), rsq(0, 0.0, 1.9, Bh * 0.9, Bh * 0.84, k=3.0),
             rsq(0, 0.0, 1.97, Bh * 0.78, Bh * 0.72, k=3.0)]
    top = [(x, y, 1.97 - 0.05 * max(0.0, 1 - abs(x) / (Bh * 0.55))) for x, y, _ in rsq(0, 0.0, 0, Bh * 0.5, Bh * 0.66, k=3.0)]
    b.loft(crown + [top], "hat_cowboy_brown")
    b.loft([rsq(0, 0.0, 1.665, Bh + 0.006, Bh * 0.94 + 0.006, k=3.0), rsq(0, 0.0, 1.715, Bh * 0.985 + 0.006, Bh * 0.925 + 0.006, k=3.0)], "hat_band_dark")
    b.cone(0.022, 0.022, 0.01, 8, Matrix.Translation((0, -(Bh * 0.93 + 0.012), 1.69)) @ Matrix.Rotation(P / 2, 4, "X"), "cos_gold")

def hat_crown(b, H):
    R = H + 0.035
    outer0, outer1 = rsq(0, 0.0, 1.66, R, R, k=3.2), rsq(0, 0.0, 1.79, R + 0.01, R + 0.01, k=3.2)
    inner1, inner0 = rsq(0, 0.0, 1.79, R - 0.022, R - 0.022, k=3.2), rsq(0, 0.0, 1.66, R - 0.03, R - 0.03, k=3.2)
    b.loft([outer0, outer1, inner1, inner0], "cos_gold", cyclic=True)
    ring = rsq(0, 0.0, 1.79, R + 0.002, R + 0.002, n=8, k=3.2)
    for i, (x, y, z) in enumerate(ring):
        d = Vector((x, y, 0)).normalized()
        base = Vector((x, y, 1.785)); t = d.cross(Vector((0, 0, 1)))
        pts = [base + t * 0.05 - d * 0.012, base - t * 0.05 - d * 0.012, base - t * 0.05 + d * 0.012, base + t * 0.05 + d * 0.012]
        b.loft([pts, [p + Vector((0, 0, 0.0)) for p in pts]], "cos_gold") if False else None
        apex = base + Vector((0, 0, 0.12)) - d * 0.01
        b.loft([pts, [apex + (p - base) * 0.12 for p in pts]], "cos_gold")
        b.ico(0.02, apex + Vector((0, 0, 0.012)), "cos_gold", sub=1)
    for x, y, m in ((0, -(R + 0.012), "crown_ruby"), (R + 0.012, 0, "crown_sapphire"), (-(R + 0.012), 0, "crown_sapphire"),
                    (0, R + 0.012, "crown_ruby")):
        d = Vector((x, y, 0)).normalized()
        b.ico(0.028, Vector((x, y, 1.725)), m, sub=1, sc=(1 - 0.6 * abs(d.x), 1 - 0.6 * abs(d.y), 1))

def hat_tophat(b, H):
    Bh = H + 0.047
    def brim(z):
        return [(x, y, z + 0.03 * max(0.0, (abs(x) - Bh * 0.9) / 0.1) ** 2) for x, y, z in rsq(0, 0.0, z, Bh + 0.08, Bh + 0.07, n=24, k=2.6)]
    b.loft([brim(1.645), brim(1.665)], "tophat_black")
    b.loft([rsq(0, 0.0, 1.65, Bh * 0.97, Bh * 0.95, k=2.6), rsq(0, 0.0, 2.08, Bh * 0.92, Bh * 0.9, k=2.6),
            rsq(0, 0.0, 2.12, Bh * 0.98, Bh * 0.95, k=2.6)], "tophat_black")
    b.loft([rsq(0, 0.0, 1.665, Bh * 0.97 + 0.006, Bh * 0.95 + 0.006, k=2.6), rsq(0, 0.0, 1.74, Bh * 0.958 + 0.006, Bh * 0.938 + 0.006, k=2.6)], "cos_red")

def hat_viking(b, H):
    Bh = H + 0.05
    rings = [rsq(0, 0.0, 1.62, Bh, Bh, k=2.8), rsq(0, 0.0, 1.8, Bh * 0.98, Bh * 0.98, k=2.6),
             rsq(0, 0.0, 1.9, Bh * 0.8, Bh * 0.8, k=2.3), rsq(0, 0.0, 1.96, Bh * 0.45, Bh * 0.45, k=2.2)]
    b.loft(rings, "viking_metal")
    b.loft([rsq(0, 0.0, 1.615, Bh + 0.012, Bh + 0.012, k=2.8), rsq(0, 0.0, 1.675, Bh + 0.012, Bh + 0.012, k=2.8)], "hat_band_dark")
    b.box((0, 0, 1.93), (0.03, Bh * 0.75, 0.04), "hat_band_dark")                         # ridge
    for s in (-1, 1):                                                                      # horns
        path = []
        for i in range(8):
            t = i / 7
            path.append(Vector((s * (Bh * 0.92 + 0.17 * t + 0.03 * t * t), 0.0 - 0.03 * t, 1.78 + 0.08 * t + 0.16 * t ** 2.2)))
        b.tube(path, lambda i: 0.055 * (1 - i / 7.6), "viking_horn", n=8)

HATS = {"Hat_CowboyHat": hat_cowboy, "Hat_Crown": hat_crown, "Hat_TopHat": hat_tophat, "Hat_Viking": hat_viking}

# ---------------------------------------------------------------- glasses
def glasses_3d(b, H):
    yF = -H - 0.05; z = 1.585; lw = H * 0.34; lh = 0.06; cx = H * 0.44
    for s, m in ((-1, "lens_3d_cyan"), (1, "lens_3d_red")):  # chef's left (+x) = red
        x = s * cx
        b.box((x, yF, z), (lw, 0.006, lh), m)
        b.box((x, yF - 0.004, z + lh + 0.012), (lw + 0.02, 0.012, 0.012), "cos_white")
        b.box((x, yF - 0.004, z - lh - 0.012), (lw + 0.02, 0.012, 0.012), "cos_white")
        b.box((x + s * (lw + 0.012), yF - 0.004, z), (0.012, 0.012, lh + 0.024), "cos_white")
        b.box((x - s * (lw + 0.012), yF - 0.004, z), (0.012, 0.012, lh + 0.024), "cos_white")
        b.box((s * (H + 0.014), yF / 2 + 0.03, z + 0.03), (0.008, abs(yF) / 2 + 0.03, 0.012), "cos_white")   # temple
        b.box((s * (cx + lw + 0.02) * 0.5 + s * (H + 0.014) * 0.5, yF - 0.002, z + 0.03), (abs((H + 0.014) - (cx + lw + 0.02)) / 2 + 0.012, 0.01, 0.012), "cos_white")
    b.box((0, yF - 0.004, z + lh * 0.4), (cx - lw - 0.012 + 0.004, 0.012, 0.012), "cos_white")  # bridge

def glasses_visor(b, H):
    z0, z1 = 1.545, 1.635; yF = -H - 0.08
    path = []
    for i in range(13):  # around the front: x from -side to +side, curving back at the ends
        a = -P / 2 + P * i / 12
        x = math.sin(a) * (H + 0.03); y = yF + (1 - math.cos(a)) * (abs(yF) - 0.02) * 1.0
        path.append((x, min(y, 0.02)))
    rings = []
    th = 0.014
    for i, (x, y) in enumerate(path):
        j = min(i + 1, 12); k = max(i - 1, 0)
        t = Vector((path[j][0] - path[k][0], path[j][1] - path[k][1], 0)).normalized()
        n = Vector((t.y, -t.x, 0))  # outward
        rings.append([(x + n.x * th, y + n.y * th, z0), (x + n.x * th, y + n.y * th, z1),
                      (x - n.x * th, y - n.y * th, z1), (x - n.x * th, y - n.y * th, z0)])
    b.loft(rings, "visor_glow")
    for s in (-1, 1):  # dark end caps / hinges
        x, y = path[0 if s < 0 else 12]
        b.box((x, y, (z0 + z1) / 2), (0.022, 0.03, 0.055), "cos_black")

GLASSES = {"Glasses_3D": glasses_3d, "Glasses_Visor": glasses_visor}

# ---------------------------------------------------------------- neck / wrist / accessories
def neck_scarf(b, H):
    R = H + 0.04; n = 24
    path = [(x, y + 0.0, 1.29) for x, y, _ in rsq(0, 0.0, 0, R, R, n=n, k=3.2)]
    b.tube(path, 0.05, lambda i, j: "scarf_cream" if i % 6 == 5 else "scarf_red", n=8, closed=True, rz=0.045)
    for s, ang in ((-1, 0.12), (1, -0.05)):   # two tails hanging over the chest
        top = Vector((s * 0.09, -R - 0.02, 1.27)); bot = Vector((s * 0.12, -0.235, 0.98))
        d = bot - top; L = d.length
        M = Matrix.Translation((top + bot) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Rotation(ang, 4, "Z")
        for k in range(4):
            seg_c = M @ Vector((0, 0, -L / 2 + L * (k + 0.5) / 4))
            b.box(seg_c, (0.06, 0.022, L / 8 + 0.002), "scarf_cream" if k == 2 else "scarf_red", d.to_track_quat("Z", "Y").to_matrix().to_4x4())
        for f in range(4):  # fringe
            b.box(bot + Vector((-0.045 + f * 0.03, 0, -0.03)), (0.006, 0.01, 0.025), "scarf_cream")

def neck_chain(b, H):
    R = H + 0.02
    pts = []
    for i in range(11):  # back half around the head base
        a = P * i / 10
        pts.append(Vector((R * math.cos(a), R * 0.85 * math.sin(a) + 0.02, 1.3)))
    left = [Vector((-R, -0.06, 1.28)), Vector((-0.2, -0.2, 1.2)), Vector((-0.11, -0.235, 1.13)), Vector((0, -0.245, 1.1))]
    right = [Vector((0.11, -0.235, 1.13)), Vector((0.2, -0.2, 1.2)), Vector((R, -0.06, 1.28))]
    path = right[::-1][2:] if False else None
    loop = pts + left + right[::1][::-1][::-1]
    loop = [Vector((R, -0.06, 1.28))] + pts[1:-1] + [Vector((-R, -0.06, 1.28))] + left[1:] + right
    b.tube(loop, 0.012, "cos_gold", n=6, closed=True)
    c = Vector((0, -0.258, 1.04))
    b.cone(0.058, 0.058, 0.016, 12, Matrix.Translation(c) @ Matrix.Rotation(P / 2, 4, "X"), "cos_gold")
    b.box(c + Vector((0, -0.01, 0)), (0.03, 0.006, 0.03), "cos_white", Matrix.Rotation(P / 4, 4, "Y"))
    b.box((0, -0.25, 1.09), (0.012, 0.01, 0.02), "cos_gold")

def wrist_sweatbands(b, H):
    for s in (-1, 1):
        x0, x1 = s * 0.735, s * 0.805
        rr = 0.108
        rings = [oct_pts(0, 0, 0, rr, rr) for _ in range(2)]
        ring = lambda x, r: [(x, 0.02 + r / math.cos(P / 8) * math.cos(P / 8 + 2 * P * i / 8), 1.215 + r / math.cos(P / 8) * math.sin(P / 8 + 2 * P * i / 8)) for i in range(8)]
        b.loft([ring(x0, rr), ring(x1, rr), ring(x1, rr - 0.03), ring(x0, rr - 0.03)], "cos_white", cyclic=True)
        xm = (x0 + x1) / 2
        b.loft([ring(xm - s * 0.012, rr + 0.004), ring(xm + s * 0.012, rr + 0.004), ring(xm + s * 0.012, rr - 0.01), ring(xm - s * 0.012, rr - 0.01)], "cos_red", cyclic=True)

def acc_halo(b, H):
    R = H * 0.72; z = 2.22
    path = [(R * math.cos(2 * P * i / 20), 0.02 + R * 0.9 * math.sin(2 * P * i / 20), z) for i in range(20)]
    b.tube(path, 0.024, "halo_glow", n=6, closed=True)

def acc_wings(b, H):
    for s in (-1, 1):
        def W(x, z, y=0.0):   # wing plane: out to the side, swept slightly back
            return Vector((s * x, 0.24 + 0.22 * x + y, z))
        th = 0.014
        def slab(poly, m):
            front = [W(x, z, -th) for x, z in poly]; back = [W(x, z, th) for x, z in poly]
            b.loft([front, back], m)
        slab([(0.05, 1.12), (0.05, 1.3), (0.3, 1.5), (0.55, 1.6), (0.6, 1.52), (0.4, 1.32)], "wing_white")
        for k, (x0, z0, ln) in enumerate(((0.15, 1.2, 0.2), (0.28, 1.3, 0.24), (0.42, 1.42, 0.26), (0.55, 1.52, 0.24))):
            poly = [(x0 - 0.06, z0 + 0.02), (x0 + 0.06, z0 + 0.04), (x0 + 0.03, z0 - ln), (x0 - 0.04, z0 - ln + 0.02)]
            slab(poly, "wing_white")
            tip = [(x0 + 0.03, z0 - ln + 0.07), (x0 + 0.032, z0 - ln), (x0 - 0.04, z0 - ln + 0.02), (x0 - 0.045, z0 - ln + 0.08)]
            b.loft([[W(x, z, -th - 0.003) for x, z in tip], [W(x, z, th + 0.003) for x, z in tip]], "wing_tip")

OTHER = {"Neck_Scarf": (neck_scarf, "Neck"), "Neck_GoldChain": (neck_chain, "Spine2"),
         "Wrist_Sweatbands": (wrist_sweatbands, "arm"), "Acc_Halo": (acc_halo, "Head"), "Acc_Wings": (acc_wings, "Spine2")}

# ---------------------------------------------------------------- skinning + placement
def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)

ARM_RINGS = [(0.22, {"Shoulder": 0.96, "Arm": 0.04}), (0.6, {"Arm": 0.7, "ForeArm": 0.3}), (0.88, {"ForeArm": 0.43, "Hand": 0.57})]

def weights_for(kind, p):
    side = "Left" if p.x > 0 else "Right"
    if kind == "boot":
        t = smooth((p.z - 0.13) / 0.08)
        return {f"{side}Foot": 1 - t, f"{side}Leg": t}
    if kind == "arm":
        ax = abs(p.x)
        for (x0, w0), (x1, w1) in zip(ARM_RINGS, ARM_RINGS[1:]):
            if x0 <= ax <= x1 or ax > ARM_RINGS[-1][0]:
                t = min(1.0, (ax - x0) / (x1 - x0))
                return {side + k: (1 - t) * w0.get(k, 0) + t * w1.get(k, 0) for k in set(w0) | set(w1)}
    return {kind: 1.0}

def place(name, me, rig, origin, coll, kind):
    for m in me.materials: pass
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    ob.parent = rig; ob.matrix_parent_inverse = rig.matrix_world.inverted(); ob.matrix_basis = Matrix.Translation(origin)
    # matrix_basis is relative to parent-inverse space: world = rig.world @ inv(rig.world) @ T(origin) = T(origin)
    groups = {}
    for v in me.vertices:
        for bn, w in weights_for(kind, v.co).items():
            if w < 1e-4: continue
            g = groups.get(bn) or ob.vertex_groups.new(name="mixamorig:" + bn); groups[bn] = g
            g.add([v.index], w, "REPLACE")
    ob.modifiers.new("Armature", "ARMATURE").object = rig
    return ob

def build_all(chefs, origin_of, coll_of, only=None):
    made = []
    for chef in chefs:
        rig = bpy.data.objects[chef + "_New_Rig"]; H = HEAD[chef]; origin = origin_of(rig); coll = coll_of(chef)
        jobs = []
        for n, fn in BOOTS.items():  jobs.append((n, lambda b, fn=fn: [fn(b, s * FOOT_X, s) for s in (-1, 1)], "boot"))
        for n, fn in HATS.items():   jobs.append((n, lambda b, fn=fn: fn(b, H), "Head"))
        for n, fn in GLASSES.items(): jobs.append((n, lambda b, fn=fn: fn(b, H), "Head"))
        for n, (fn, kind) in OTHER.items(): jobs.append((n, lambda b, fn=fn: fn(b, H), kind))
        for n, fn, kind in jobs:
            if only and n not in only: continue
            full = chef + "_New_" + n
            old = bpy.data.objects.get(full)
            if old: bpy.data.objects.remove(old, do_unlink=True)
            b = B(); fn(b)
            me = b.mesh(full)
            for m in b.mats: me.materials.append(mat(m) if m in MATS else bpy.data.materials.get(m) or mat_fallback(m))
            made.append(place(full, me, rig, origin, coll, kind))
    return made

def mat_fallback(name):
    m = bpy.data.materials.new(name); m.diffuse_color = (0.8, 0.8, 0.8, 1); return m
