r"""Headless Blender 5.3.1 procedural 3D-to-pixel renderer for Area04_Breach_BackWall raw concept.

Generates a dramatic, front-facing 1-point perspective interior Ruptured Core Deck inside Xevyra
Station, architecturally distinct from Areas 1..3:
  - Asymmetric torn-open station bulkhead ribs tilted/bent by structural hull breach
  - Pitch-black #080c14 singularity abyss gaping through the shattered far back wall
  - Snapped jagged pressurized conduits & hanging severed cables protruding from both walls
  - Levitating broken steel hull plates & angled debris chunks suspended in zero gravity
  - Emergency gold (#ffad52) warning beacons & cyan (#42c6d9) containment breach arcs
  - Cracked dark-steel deck floor (calm dark foreground for "Breach" label legibility)

Run via:
  "D:\Blender 5.1\blender.exe" --background --python "ArtSource/WorldAreas/_builders/render_breach_backwall_3d.py"
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Tuple

import bpy
import bmesh
from mathutils import Euler, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
RAW_OUT = SCRIPT_DIR.parent / "area04_breach" / "raw_concept" / "breach_backwall_raw.png"


def hex_to_linear(hex_str: str) -> Tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r, g, b = int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0

    def to_lin(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (to_lin(r), to_lin(g), to_lin(b), 1.0)


def make_steel_mat(name: str, hex_col: str, metallic: float = 0.65, roughness: float = 0.44) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear(hex_col)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_emissive_mat(name: str, hex_col: str, strength: float = 3.2) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = hex_to_linear(hex_col)
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def add_box(
    name: str,
    loc: Tuple[float, float, float],
    size: Tuple[float, float, float],
    mat: bpy.types.Material,
    bevel: float = 0.02,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, "XYZ")
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def add_cyl(
    name: str,
    p0: Tuple[float, float, float],
    p1: Tuple[float, float, float],
    radius: float,
    mat: bpy.types.Material,
    segs: int = 10,
) -> bpy.types.Object:
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-5:
        return add_box(name, p0, (radius * 2, radius * 2, radius * 2), mat, bevel=0.0)
    mid = (v0 + v1) * 0.5
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=radius, depth=length)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = mid
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0.0, 0.0, 1.0)).rotation_difference(diff.normalized())
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def add_catenary_cable(
    name: str,
    p0: Tuple[float, float, float],
    p1: Tuple[float, float, float],
    sag: float,
    radius: float,
    mat: bpy.types.Material,
    steps: int = 10,
) -> None:
    v0, v1 = Vector(p0), Vector(p1)
    pts = []
    for i in range(steps + 1):
        t = i / steps
        p = v0.lerp(v1, t)
        p.z -= 4.0 * sag * t * (1.0 - t)
        pts.append(p)
    for i in range(steps):
        add_cyl(f"{name}_{i}", tuple(pts[i]), tuple(pts[i + 1]), radius, mat, segs=6)


def build_breach_chamber() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # Pitch-black #080c14 singularity abyss background!
    world = bpy.data.worlds.new("BreachWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_to_linear("#080c14")
    bg.inputs["Strength"].default_value = 0.08

    # Exact BREACH_PALETTE_7 (#080c14, #253449, #3c536b, #71869a, #a9b8c5, #42c6d9, #ffad52)
    m_abyss = make_emissive_mat("M_AbyssPure", "#080c14", strength=0.05)
    m_dark = make_steel_mat("M_Dark", "#253449", metallic=0.58, roughness=0.50)
    m_mid = make_steel_mat("M_Mid", "#3c536b", metallic=0.68, roughness=0.40)
    m_light = make_steel_mat("M_Light", "#71869a", metallic=0.76, roughness=0.30)
    m_silver = make_steel_mat("M_Silver", "#a9b8c5", metallic=0.84, roughness=0.22)
    m_cyan_glow = make_emissive_mat("M_CyanGlow", "#42c6d9", strength=3.6)
    m_gold_glow = make_emissive_mat("M_GoldGlow", "#ffad52", strength=3.4)

    half_w = 3.35
    y_front, y_back = -5.5, 9.5
    ceil_z = 6.4

    # 1. OUTER VOID SHELL (Pure pitch-black #080c14 abyss behind all torn hull plates!)
    add_box("Abyss_Back", (0.0, y_back + 1.4, ceil_z * 0.5), (12.0, 0.6, 12.0), m_abyss, bevel=0.0)
    add_box("Abyss_L", (-half_w - 0.8, 2.0, ceil_z * 0.5), (0.5, 18.0, 12.0), m_abyss, bevel=0.0)
    add_box("Abyss_R", (half_w + 0.8, 2.0, ceil_z * 0.5), (0.5, 18.0, 12.0), m_abyss, bevel=0.0)
    add_box("Abyss_Top", (0.0, 2.0, ceil_z + 1.1), (12.0, 18.0, 0.5), m_abyss, bevel=0.0)
    add_box("Abyss_Bot", (0.0, 2.0, -1.2), (12.0, 18.0, 0.5), m_abyss, bevel=0.0)

    # 2. TORN / WARPED STRUCTURAL BULKHEAD RIBS (Asymmetrically sheared open in rear bays!)
    rib_ys = [-3.6, -1.1, 1.4, 3.9, 6.4, 8.6]
    for idx, ry in enumerate(rib_ys):
        for side in (-1, 1):
            # Rear right ribs are violently snapped/tilted to create authentic hull breach asymmetry!
            snapped = (idx >= 3 and side == 1) or (idx == 4 and side == -1)
            col_h = 3.2 if snapped else 5.8
            col_z = 1.6 if snapped else 2.95
            tilt_y = side * math.radians(11.0 if snapped else 0.0)
            add_box(f"Rib_Col_{idx}_{side}", (side * (half_w - 0.25), ry, col_z), (0.56, 0.44, col_h), m_dark if snapped else m_mid, bevel=0.03, rot=(0.0, tilt_y, 0.0))
            add_box(f"Rib_Trim_{idx}_{side}", (side * (half_w - 0.54), ry, col_z), (0.14, 0.26, col_h - 0.3), m_light, bevel=0.02, rot=(0.0, tilt_y, 0.0))

            # Upper jagged torn beam stub on snapped ribs, or intact haunch on front ribs
            if not snapped:
                add_box(
                    f"Rib_Haunch_{idx}_{side}",
                    (side * (half_w - 0.86), ry, ceil_z - 0.86),
                    (1.48, 0.46, 0.56),
                    m_mid,
                    bevel=0.03,
                    rot=(0.0, side * math.radians(42.0), 0.0),
                )
            else:
                # Broken jagged upper ceiling girder hanging crooked into the abyss!
                add_box(
                    f"Rib_BrokenTop_{idx}_{side}",
                    (side * (half_w - 1.15), ry, ceil_z - 0.68),
                    (1.25, 0.40, 0.42),
                    m_dark,
                    bevel=0.02,
                    rot=(math.radians(8.0), side * math.radians(24.0), math.radians(-10.0)),
                )
            # Flickering gold/cyan breach alert beacons along intact columns
            if idx in (1, 2, 3):
                bmat = m_gold_glow if (idx + side) % 2 == 0 else m_cyan_glow
                add_box(f"Rib_Alert_{idx}_{side}", (side * (half_w - 0.60), ry - 0.14, 2.25 if idx % 2 else 3.85), (0.10, 0.14, 0.28), bmat, bevel=0.0)

        # Ceiling header intact on front bays (0, 1, 2), ripped in half on rear bays (3, 4, 5)!
        if idx <= 2:
            add_box(f"Rib_Top_{idx}", (0.0, ry, ceil_z - 0.24), (half_w * 2 - 1.2, 0.46, 0.50), m_dark, bevel=0.03)
            add_box(f"Rib_TopGlow_{idx}", (0.0, ry, ceil_z - 0.52), (1.8, 0.14, 0.08), m_gold_glow if idx == 1 else m_cyan_glow, bevel=0.0)
        else:
            # Left torn stub sticking into the open void
            add_box(f"Rib_TopStubL_{idx}", (-1.65, ry, ceil_z - 0.26), (2.2, 0.44, 0.46), m_mid, bevel=0.025, rot=(0.0, math.radians(-14.0), 0.0))

    # 3. RECEDING DAMAGED SIDE WALLS: CRACKED BULKHEADS, SNAPPED PIPES & EXPOSED VOID GAPS
    for bi in range(len(rib_ys) - 1):
        ya, yb = rib_ys[bi] + 0.26, rib_ys[bi + 1] - 0.26
        ym = 0.5 * (ya + yb)
        span = yb - ya
        for side in (-1, 1):
            wx = side * (half_w - 0.06)
            inward = -side
            # Lower dado panels mostly intact with fractured seams
            add_box(f"Dado_{bi}_{side}", (wx, ym, 1.0), (0.24, span - 0.10, 1.65), m_dark, bevel=0.02)
            # Mid-wall: richly greebled armored conduit & server bulkhead bays in front, torn raggedly open in rear!
            if bi <= 2 or (bi == 3 and side == -1):
                add_box(f"WallFrame_{bi}_{side}", (wx + inward * 0.06, ym, 3.25), (0.20, span - 0.10, 2.50), m_mid if bi % 2 == 0 else m_dark, bevel=0.025)
                add_box(f"WallCav_{bi}_{side}", (wx + inward * 0.13, ym, 3.25), (0.14, span - 0.28, 2.18), m_abyss, bevel=0.01)
                # Horizontal armored server/vent louvers & ribs breaking flat wall surfaces into World.png density!
                for sl in range(6):
                    sz = 2.34 + sl * 0.34
                    add_box(f"WallBlade_{bi}_{side}_{sl}", (wx + inward * 0.20, ym, sz), (0.14, span - 0.38, 0.18), m_dark if sl % 2 else m_mid, bevel=0.015)
                    add_box(f"WallLip_{bi}_{side}_{sl}", (wx + inward * 0.27, ym, sz + 0.05), (0.03, span - 0.44, 0.03), m_light, bevel=0.0)
                    if (sl + bi) % 3 == 0:
                        add_box(
                            f"WallLED_{bi}_{side}_{sl}",
                            (wx + inward * 0.28, ym + 0.22 * side, sz - 0.02),
                            (0.03, span * 0.34, 0.055),
                            m_cyan_glow if (bi + side) % 2 == 0 else m_gold_glow,
                            bevel=0.0,
                        )
            else:
                # Jagged torn lower wall framing open pitch-black rift with exposed rebar girders!
                add_box(
                    f"TornShard_{bi}_{side}",
                    (wx + inward * 0.18, ym, 2.15),
                    (0.24, span * 0.62, 0.72),
                    m_mid,
                    bevel=0.02,
                    rot=(math.radians(-16.0), side * math.radians(14.0), 0.0),
                )
                for rb in range(3):
                    add_cyl(
                        f"Rebar_{bi}_{side}_{rb}",
                        (wx + inward * 0.14, ya + 0.28 + rb * 0.55, 2.40 + rb * 0.25),
                        (wx + inward * 0.82, ya + 0.38 + rb * 0.50, 2.75 + rb * 0.22),
                        0.045,
                        m_light if rb % 2 == 0 else m_mid,
                        segs=6,
                    )

            # Clustered snapped pressurized wall pipes with flange collars jutting into corridor!
            for pi, (pz, rad, pmat) in enumerate([(1.54, 0.095, m_light), (1.80, 0.068, m_mid), (4.42, 0.085, m_mid), (4.68, 0.058, m_light)]):
                end_y = ym + (0.55 if bi < 3 else -0.05) if pi < 2 else yb
                start_y = ya if pi < 2 else ym - 0.15
                add_cyl(
                    f"PipeStub_{bi}_{side}_{pi}",
                    (wx + inward * (0.36 + 0.04 * (pi % 2)), start_y, pz),
                    (wx + inward * (0.36 + 0.04 * (pi % 2)), end_y, pz + (0.0 if bi < 3 else (0.14 if pi < 2 else -0.22))),
                    rad,
                    pmat,
                    segs=8,
                )
                # Bolted collar ring on snapped pipe
                add_cyl(
                    f"PipeCol_{bi}_{side}_{pi}",
                    (wx + inward * (0.36 + 0.04 * (pi % 2)), start_y + 0.24, pz),
                    (wx + inward * (0.36 + 0.04 * (pi % 2)), start_y + 0.38, pz),
                    rad * 1.4,
                    m_silver if pi == 0 else m_light,
                    segs=8,
                )

    # Snapped dangling catenary cables hanging down across upper breached bays!
    add_catenary_cable("SnapCab_1", (-2.6, -0.8, 5.4), (-1.1, 1.4, 5.1), 0.75, 0.045, m_dark)
    add_catenary_cable("SnapCab_2", (2.6, -1.0, 5.3), (1.3, 1.6, 4.4), 0.85, 0.045, m_mid)
    add_catenary_cable("SnapCab_3", (-2.4, 1.6, 5.2), (-0.8, 4.1, 4.6), 0.70, 0.04, m_light)

    # 4. SHATTERED FAR BACK WALL (Y = 9.2): GREEBLED TORN HULL JAWS, EXPOSED GIRDERS & #080c14 SINGULARITY!
    by = y_back - 0.25
    jagged_jaws = [
        ((-2.35, by, 4.85), (2.25, 0.46, 1.85), (0.0, math.radians(-18.0), 0.0), m_dark),
        ((2.45, by, 4.95), (2.05, 0.46, 1.55), (0.0, math.radians(24.0), 0.0), m_dark),
        ((-2.50, by, 1.25), (2.10, 0.46, 2.25), (0.0, math.radians(12.0), 0.0), m_dark),
        ((2.40, by, 1.35), (2.25, 0.46, 2.15), (0.0, math.radians(-15.0), 0.0), m_dark),
        ((-2.05, by - 0.22, 3.10), (1.10, 0.24, 1.30), (0.0, math.radians(-22.0), math.radians(6.0)), m_mid),
        ((2.10, by - 0.24, 2.88), (1.02, 0.24, 1.22), (0.0, math.radians(24.0), math.radians(-6.0)), m_mid),
    ]
    for ji, (loc, sz, rot, mat) in enumerate(jagged_jaws):
        add_box(f"BreachJaw_{ji}", loc, sz, mat, bevel=0.025, rot=rot)
        # Add bolted cross-ribs, recessed dark vent channels & rivets directly onto every torn jaw plate!
        lx, ly, lz = loc
        for ri, rz_off in enumerate((-0.42, 0.0, 0.42)):
            add_box(
                f"JawRib_{ji}_{ri}",
                (lx, ly - 0.22, lz + rz_off),
                (sz[0] * 0.82, 0.14, 0.16),
                m_light if ri == 1 else m_mid,
                bevel=0.015,
                rot=rot,
            )
            add_box(
                f"JawGroove_{ji}_{ri}",
                (lx, ly - 0.26, lz + rz_off - 0.12),
                (sz[0] * 0.72, 0.06, 0.06),
                m_abyss,
                bevel=0.0,
                rot=rot,
            )

    # Exposed jagged steel I-beam fingers & snapped pipes jutting inward from torn hull edges into the abyss!
    for side in (-1, 1):
        for bi_z in (1.35, 2.15, 3.85, 4.75):
            add_cyl(
                f"AbyssPipe_{side}_{bi_z}",
                (side * 2.85, by - 0.34, bi_z),
                (side * 1.42, by - 0.38, bi_z + (0.28 if bi_z > 3.0 else -0.22)),
                0.085,
                m_light if bi_z in (2.15, 4.75) else m_mid,
                segs=8,
            )
        # Twin vertical ruptured bulkhead conduit stacks on far outer flanks
        add_cyl(f"BackStackA_{side}", (side * 2.90, by - 0.36, 0.0), (side * 2.90, by - 0.36, 5.4), 0.14, m_light, segs=10)
        add_cyl(f"BackStackB_{side}", (side * 2.58, by - 0.38, 0.0), (side * 2.58, by - 0.38, 4.9), 0.10, m_mid, segs=10)
        for cz in (0.9, 2.0, 3.1, 4.2):
            add_cyl(f"BackSCol_{side}_{cz}", (side * 2.90, by - 0.36, cz - 0.08), (side * 2.90, by - 0.36, cz + 0.08), 0.19, m_silver, segs=10)

    # Crisp thin glowing singularity breach fracture seams (never big flat color blobs!)
    rift_shards = [
        ((-1.42, by - 0.36, 3.78), (0.76, 0.06, 0.09), (0.0, math.radians(-42.0), 0.0), m_cyan_glow),
        ((1.36, by - 0.36, 3.84), (0.84, 0.06, 0.09), (0.0, math.radians(38.0), 0.0), m_gold_glow),
        ((-1.48, by - 0.36, 1.85), (0.80, 0.06, 0.09), (0.0, math.radians(34.0), 0.0), m_gold_glow),
        ((1.44, by - 0.36, 1.72), (0.88, 0.06, 0.09), (0.0, math.radians(-36.0), 0.0), m_cyan_glow),
        ((0.0, by - 0.32, 4.68), (1.55, 0.06, 0.08), (0.0, math.radians(6.0), 0.0), m_cyan_glow),
        ((0.0, by - 0.32, 0.92), (1.65, 0.06, 0.08), (0.0, math.radians(-8.0), 0.0), m_gold_glow),
    ]
    for ri, (loc, sz, rot, mat) in enumerate(rift_shards):
        add_box(f"RiftEdge_{ri}", loc, sz, mat, bevel=0.0, rot=rot)

    # Detailed multi-piece levitating steel debris chunks with bolted cross-ribs (zero flat slabs!)
    float_debris = [
        ((-1.85, 6.2, 4.25), (0.64, 0.42, 0.18), (0.35, -0.45, 0.25), m_dark),
        ((1.95, 5.6, 3.95), (0.74, 0.38, 0.20), (-0.28, 0.52, -0.30), m_dark),
        ((-1.72, 7.4, 2.25), (0.56, 0.46, 0.16), (0.42, 0.28, -0.18), m_mid),
        ((1.82, 7.1, 1.92), (0.68, 0.40, 0.18), (-0.32, -0.40, 0.22), m_mid),
        ((0.85, 7.8, 4.85), (0.52, 0.34, 0.14), (0.25, 0.48, 0.35), m_dark),
    ]
    for fi, (loc, sz, rot, mat) in enumerate(float_debris):
        add_box(f"FloatDebris_{fi}", loc, sz, mat, bevel=0.02, rot=rot)
        add_box(f"FloatDebrisRib_{fi}", (loc[0], loc[1] - 0.14, loc[2]), (sz[0] * 0.78, 0.10, sz[2] * 0.5), m_light, bevel=0.01, rot=rot)

    # 5. FRACTURED DARK-STEEL CORE DECK FLOOR (Broken gaps far back, calm dark fractured plates in foreground!)
    for side in (-1, 1):
        add_box(f"DeckSide_{side}", (side * 2.52, 1.2, 0.06), (1.58, 13.4, 0.22), m_dark, bevel=0.025)
        add_box(f"DeckCurb_{side}", (side * 1.66, 1.2, 0.16), (0.18, 13.4, 0.18), m_mid, bevel=0.02)
        for sy in range(-4, 7, 1):
            add_box(f"DeckSeam_{side}_{sy}", (side * 2.52, sy + 0.5, 0.18), (1.42, 0.06, 0.03), m_abyss, bevel=0.0)

    # Foreground dark fractured catwalk slabs (Y = -4.8..+5.8; rips off completely into abyss past Y=6.2!)
    y_cur = -4.6
    si = 0
    while y_cur < 6.0:
        # Slight alternating micro-tilt on far rear slabs as they lift off into zero-G
        lift = 0.0 if y_cur < 3.6 else (y_cur - 3.6) * 0.10
        tilt = 0.0 if y_cur < 3.6 else (0.08 if si % 2 == 0 else -0.07)
        slab_w = 3.06 if y_cur < 4.2 else 2.45
        add_box(f"DeckSlab_{si}", (0.0, y_cur, 0.02 + lift), (slab_w, 0.38, 0.09), m_dark, bevel=0.015, rot=(tilt, tilt * 0.6, 0.0))
        y_cur += 0.46
        si += 1

    # Central ceiling gantry spine front half (snapped clean mid-corridor!)
    add_box("Ceil_SpineFront", (0.0, -0.6, ceil_z - 0.56), (0.70, 9.2, 0.24), m_dark, bevel=0.025)
    add_box("Ceil_RailFrontL", (-0.42, -0.6, ceil_z - 0.68), (0.14, 9.0, 0.16), m_light, bevel=0.02)
    add_box("Ceil_RailFrontR", (0.42, -0.6, ceil_z - 0.68), (0.14, 9.0, 0.16), m_light, bevel=0.02)

    # 6. CAMERA (Unified 21.5mm 1-Point Perspective matching Areas 1..3!)
    cam_data = bpy.data.cameras.new("BreachCam")
    cam_data.lens = 21.5
    cam_data.sensor_fit = "VERTICAL"
    cam_data.sensor_height = 24.0
    cam_obj = bpy.data.objects.new("BreachCam", cam_data)
    cam_obj.location = Vector((0.0, -4.70, 2.42))
    cam_obj.rotation_euler = Euler((math.radians(87.0), 0.0, 0.0), "XYZ")
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # 7. DRAMATIC SPLIT CYAN/GOLD BREACH LIGHTING (Top-left cyan arc + lower-right emergency gold strobe!)
    def add_area_light(name: str, loc, rot, energy: float, color_hex: str, size_x: float, size_y: float):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.shape = "RECTANGLE"
        ld.size = size_x
        ld.size_y = size_y
        ld.energy = energy
        ld.color = hex_to_linear(color_hex)[:3]
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = Euler(rot, "XYZ")
        bpy.context.collection.objects.link(lo)

    add_area_light("Key_TopLeft", (-1.8, -1.6, 5.4), (math.radians(24), math.radians(-38), 0), 350.0, "#a9b8c5", 2.2, 4.5)
    add_area_light("Fill_CoolMid", (1.8, 1.2, 4.8), (math.radians(16), math.radians(42), 0), 175.0, "#71869a", 2.0, 5.0)
    # Restrained directional cyan/gold accents so torn hull steel keeps rich 4-tone metallic shading (no flat cyan/gold blowouts!)
    add_area_light("Breach_CyanArc", (-1.6, 5.0, 4.6), (math.radians(18), math.radians(-42), 0), 170.0, "#42c6d9", 2.2, 3.8)
    add_area_light("Breach_GoldAlarm", (1.9, 4.6, 3.2), (math.radians(12), math.radians(48), 0), 150.0, "#ffad52", 2.0, 3.8)

    # 8. CYCLES CPU CRISP RENDER CONFIG (464x770)
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 40
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.pixel_filter_type = "GAUSSIAN"
    scene.cycles.filter_width = 0.75

    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.15
    scene.view_settings.gamma = 1.0

    scene.render.resolution_x = 464
    scene.render.resolution_y = 770
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"

    RAW_OUT.parent.mkdir(parents=True, exist_ok=True)
    scene.render.filepath = str(RAW_OUT)
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED_OK: {RAW_OUT}")


if __name__ == "__main__":
    build_breach_chamber()
