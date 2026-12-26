r"""Headless Blender 5.3.1 procedural 3D-to-pixel renderer for Area02_Reactor_BackWall raw concept.

Generates a hyper-detailed, front-facing 1-point perspective interior Thermal Smelting & Plasma
Corridor inside Xevyra Orbital Space Station, architecturally distinct from Area 1 LAB:
  - Heavy octagonal blast-furnace ribs with double diagonal heat-shield gussets
  - Glowing incandescent horizontal & vertical plasma coolant conduits braced by steel collars
  - Recessed molten-glowing radiator louver bays & circular pressure-valve handwheels
  - Overhead twin fume exhaust ducts & heavy draped insulated thermal hoses
  - Massive circular recessed Furnace Core Bulkhead Hatch with 8 radial hydraulic locking rams
  - Dark shadowed industrial bridge catwalk floor (calm foreground for "Reactor" label legibility)

Run via:
  "D:\Blender 5.1\blender.exe" --background --python "ArtSource/WorldAreas/_builders/render_reactor_backwall_3d.py"
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Tuple

import bpy
import bmesh
from mathutils import Euler, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
RAW_OUT = SCRIPT_DIR.parent / "area02_reactor" / "raw_concept" / "reactor_backwall_raw.png"


def hex_to_linear(hex_str: str) -> Tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r, g, b = int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0

    def to_lin(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (to_lin(r), to_lin(g), to_lin(b), 1.0)


def make_steel_mat(name: str, hex_col: str, metallic: float = 0.68, roughness: float = 0.40) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear(hex_col)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_emissive_mat(name: str, hex_col: str, strength: float = 3.0) -> bpy.types.Material:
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
    bevel: float = 0.025,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel,
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )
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
    segs: int = 12,
) -> bpy.types.Object:
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-5:
        return add_box(name, p0, (radius * 2, radius * 2, radius * 2), mat, bevel=0.0)
    mid = (v0 + v1) * 0.5
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=radius,
        radius2=radius,
        depth=length,
    )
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
    steps: int = 12,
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


def build_reactor_chamber() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    world = bpy.data.worlds.new("ReactorWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_to_linear("#111b2b")
    bg.inputs["Strength"].default_value = 0.20

    # Exact REACTOR_PALETTE_7 material ramp (ZERO cyan!)
    m_void = make_steel_mat("M_Void", "#111b2b", metallic=0.25, roughness=0.72)
    m_dark = make_steel_mat("M_Dark", "#253449", metallic=0.58, roughness=0.48)
    m_mid = make_steel_mat("M_Mid", "#3c536b", metallic=0.68, roughness=0.38)
    m_light = make_steel_mat("M_Light", "#71869a", metallic=0.76, roughness=0.30)
    m_silver = make_steel_mat("M_Silver", "#a9b8c5", metallic=0.84, roughness=0.22)
    m_amber_paint = make_steel_mat("M_AmberPaint", "#c77b3e", metallic=0.25, roughness=0.42)
    m_amber_glow = make_emissive_mat("M_AmberGlow", "#c77b3e", strength=2.5)
    m_gold_glow = make_emissive_mat("M_GoldGlow", "#ffad52", strength=3.6)
    m_gold_soft = make_emissive_mat("M_GoldSoft", "#ffad52", strength=1.8)

    half_w = 3.35
    y_front, y_back = -5.5, 9.5
    ceil_z = 6.4

    # 1. OUTER ENCLOSURE SHELL
    add_box("Shell_L", (-half_w - 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_R", (half_w + 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_Ceil", (0.0, 2.0, ceil_z + 0.35), (half_w * 2 + 1.2, 16.5, 0.5), m_void, bevel=0.0)
    add_box("Shell_SubFloor", (0.0, 2.0, -0.78), (half_w * 2 + 1.2, 16.5, 0.4), m_void, bevel=0.0)
    add_box("Shell_Back", (0.0, y_back + 0.35, ceil_z * 0.5), (half_w * 2 + 1.2, 0.6, ceil_z + 1.4), m_void, bevel=0.0)

    # 2. HEAVY OCTAGONAL BLAST-FURNACE ARCH RIBS (Chunkier, heavier armored profile than Lab!)
    rib_ys = [-3.6, -1.1, 1.4, 3.9, 6.4, 8.6]
    for idx, ry in enumerate(rib_ys):
        for side in (-1, 1):
            sx = side * (half_w - 0.28)
            add_box(f"Rib_Col_{idx}_{side}", (sx, ry, 2.95), (0.64, 0.52, 5.9), m_dark, bevel=0.04)
            add_box(f"Rib_Armor_{idx}_{side}", (side * (half_w - 0.58), ry, 2.95), (0.18, 0.34, 5.4), m_mid, bevel=0.025)
            # Heavy lower angled blast buttress knee (creates octagonal tunnel silhouette!)
            add_box(
                f"Rib_LowKnee_{idx}_{side}",
                (side * (half_w - 0.72), ry, 0.75),
                (1.15, 0.54, 0.62),
                m_mid,
                bevel=0.03,
                rot=(0.0, -side * math.radians(38.0), 0.0),
            )
            # Upper heavy chamfered furnace arch haunch
            add_box(
                f"Rib_UpKnee_{idx}_{side}",
                (side * (half_w - 0.92), ry, ceil_z - 0.92),
                (1.62, 0.54, 0.66),
                m_mid,
                bevel=0.03,
                rot=(0.0, side * math.radians(44.0), 0.0),
            )
            # Industrial amber/gold thermal clamp collars along rib face
            for bz in (1.65, 3.25, 4.65):
                add_box(f"Rib_Clamp_{idx}_{side}_{bz}", (side * (half_w - 0.64), ry, bz), (0.14, 0.42, 0.22), m_light, bevel=0.015)
            if idx in (1, 2, 4):
                add_box(f"Rib_Beacon_{idx}_{side}", (side * (half_w - 0.68), ry - 0.14, 3.92), (0.08, 0.16, 0.24), m_gold_glow, bevel=0.01)
                add_box(f"Rib_Haz_{idx}_{side}", (side * (half_w - 0.62), ry - 0.16, 1.32), (0.12, 0.20, 0.28), m_amber_paint, bevel=0.01)
        # Heavy overhead furnace girder
        add_box(f"Rib_Top_{idx}", (0.0, ry, ceil_z - 0.26), (half_w * 2 - 1.3, 0.56, 0.58), m_dark, bevel=0.04)
        add_box(f"Rib_TopTrim_{idx}", (0.0, ry, ceil_z - 0.56), (half_w * 2 - 2.2, 0.30, 0.14), m_light, bevel=0.02)

    # 3. RECEDING SIDE WALL BAYS: GLOWING PLASMA CONDUITS, HEAT-SINK RADIATORS & VALVES
    for bi in range(len(rib_ys) - 1):
        ya, yb = rib_ys[bi] + 0.30, rib_ys[bi + 1] - 0.30
        ym = 0.5 * (ya + yb)
        span = yb - ya
        for side in (-1, 1):
            wx = side * (half_w - 0.08)
            inward = -side

            # Lower wall armored heat-exchanger trough (Z=0.2..1.7)
            add_box(f"Dado_{bi}_{side}", (wx, ym, 0.95), (0.28, span - 0.06, 1.50), m_dark, bevel=0.025)
            # Glowing recessed molten heat-sink grate inside lower bay (mid-to-far bays only so front floor stays calm!)
            add_box(f"LowHeatCav_{bi}_{side}", (wx + inward * 0.12, ym, 1.05), (0.14, span * 0.72, 0.84), m_void, bevel=0.015)
            if bi >= 1:
                add_box(f"LowHeatGlow_{bi}_{side}", (wx + inward * 0.16, ym, 1.05), (0.05, span * 0.64, 0.66), m_amber_glow, bevel=0.0)
            for lv in range(5):
                add_box(
                    f"LowHeatFin_{bi}_{side}_{lv}",
                    (wx + inward * 0.22, ym, 0.75 + lv * 0.15),
                    (0.10, span * 0.68, 0.055),
                    m_mid,
                    bevel=0.008,
                )

            # Mid-wall Heavy Industrial Radiator Stack & Pressure Valve Alcove (Z=2.0..4.5)
            add_box(f"RadFrame_{bi}_{side}", (wx + inward * 0.08, ym, 3.25), (0.24, span - 0.08, 2.48), m_mid, bevel=0.025)
            add_box(f"RadCav_{bi}_{side}", (wx + inward * 0.15, ym, 3.25), (0.16, span - 0.28, 2.20), m_void, bevel=0.01)
            # Glowing incandescent furnace core backing behind vertical radiator cooling fins!
            add_box(
                f"RadCoreGlow_{bi}_{side}",
                (wx + inward * 0.19, ym, 3.25),
                (0.05, span - 0.44, 1.88),
                m_gold_glow if (bi % 2 == 1) else m_amber_glow,
                bevel=0.0,
            )
            # Thick horizontal armored radiator louver shutters crossing over the glowing furnace slot
            for rf in range(8):
                rz = 2.38 + rf * 0.25
                add_box(
                    f"RadFin_{bi}_{side}_{rf}",
                    (wx + inward * 0.26, ym, rz),
                    (0.16, span - 0.34, 0.11),
                    m_dark if rf % 2 == 0 else m_mid,
                    bevel=0.015,
                )
                add_box(
                    f"RadFinRim_{bi}_{side}_{rf}",
                    (wx + inward * 0.34, ym, rz + 0.03),
                    (0.03, span - 0.38, 0.03),
                    m_light,
                    bevel=0.0,
                )

            # Circular industrial valve housing protruding on front edge of every bay
            add_cyl(
                f"ValveHub_{bi}_{side}",
                (wx + inward * 0.26, ya + 0.32, 2.55),
                (wx + inward * 0.52, ya + 0.32, 2.55),
                0.24,
                m_light,
                segs=12,
            )
            add_cyl(
                f"ValveCore_{bi}_{side}",
                (wx + inward * 0.48, ya + 0.32, 2.55),
                (wx + inward * 0.56, ya + 0.32, 2.55),
                0.12,
                m_amber_paint,
                segs=10,
            )

            # Upper-wall angled exhaust duct box (Z=4.7..5.6)
            add_box(f"UpDuct_{bi}_{side}", (wx + inward * 0.14, ym, 5.15), (0.36, span - 0.20, 0.74), m_dark, bevel=0.025)
            for uv in range(4):
                add_box(
                    f"UpDuctSlat_{bi}_{side}_{uv}",
                    (wx + inward * 0.33, ym, 4.92 + uv * 0.15),
                    (0.06, span - 0.40, 0.06),
                    m_light,
                    bevel=0.008,
                )

    # 4. LONGITUDINAL INCANDESCENT PLASMA CONDUIT PIPES + HEAVY BOLTED RINGS (Both Walls)
    for side in (-1, 1):
        px = side * (half_w - 0.46)
        # Main glowing molten plasma tube (Z=1.84) + upper thermal steam line (Z=4.62)
        add_cyl(f"PlasmaPipe_Low_{side}", (px, y_front, 1.84), (px, y_back, 1.84), 0.11, m_gold_glow, segs=10)
        add_cyl(f"SteelPipe_Mid_{side}", (px, y_front, 2.08), (px, y_back, 2.08), 0.07, m_light, segs=10)
        add_cyl(f"PlasmaPipe_High_{side}", (px, y_front, 4.62), (px, y_back, 4.62), 0.095, m_amber_glow, segs=10)
        add_cyl(f"SteelPipe_Top_{side}", (px, y_front, 4.86), (px, y_back, 4.86), 0.065, m_mid, segs=10)
        # Periodic dark armored clamp collars breaking the glowing plasma pipes into crisp industrial segments!
        for fy in [-3.0, -1.8, -0.4, 0.8, 2.1, 3.3, 4.7, 5.9, 7.3]:
            add_cyl(f"PColL_{side}_{fy}", (px, fy - 0.11, 1.84), (px, fy + 0.11, 1.84), 0.16, m_dark, segs=10)
            add_cyl(f"PColLTrim_{side}_{fy}", (px, fy - 0.04, 1.84), (px, fy + 0.04, 1.84), 0.18, m_silver, segs=10)
            add_cyl(f"PColH_{side}_{fy}", (px, fy - 0.10, 4.62), (px, fy + 0.10, 4.62), 0.14, m_mid, segs=10)

        # Heavy vertical pressure riser stacks dropping down each bay
        for vy in (-2.3, 0.2, 2.7, 5.2, 7.5):
            vx = side * (half_w - 0.36)
            add_cyl(f"VRiserA_{side}_{vy}", (vx, vy, 0.0), (vx, vy, 5.2), 0.075, m_mid, segs=8)
            add_cyl(f"VRiserB_{side}_{vy}", (vx, vy + 0.22, 0.0), (vx, vy + 0.22, 4.9), 0.055, m_dark, segs=8)

    # 5. CEILING VAULT: TWIN HEAVY FUME EXHAUST DUCTS, CRANE RAIL & AMBER CAGE LIGHTS
    # Central steel gantry spine (visually supports Reactor_Hero's continuous ceiling beam!)
    add_box("Ceil_Spine", (0.0, 2.0, ceil_z - 0.56), (0.76, 15.0, 0.28), m_dark, bevel=0.025)
    add_box("Ceil_RailL", (-0.46, 2.0, ceil_z - 0.68), (0.16, 15.0, 0.18), m_light, bevel=0.02)
    add_box("Ceil_RailR", (0.46, 2.0, ceil_z - 0.68), (0.16, 15.0, 0.18), m_light, bevel=0.02)
    # Twin bulky octagonal ceiling fume exhaust pipes flanking the gantry
    for side in (-1, 1):
        add_cyl(f"ExhDuct_{side}", (side * 1.48, y_front, ceil_z - 0.42), (side * 1.48, y_back, ceil_z - 0.42), 0.26, m_mid, segs=8)
        for fy in rib_ys:
            add_cyl(f"ExhCollar_{side}_{fy}", (side * 1.48, fy - 0.14, ceil_z - 0.42), (side * 1.48, fy + 0.14, ceil_z - 0.42), 0.32, m_light, segs=8)
    for bi in range(len(rib_ys) - 1):
        ym = 0.5 * (rib_ys[bi] + rib_ys[bi + 1])
        for side in (-1, 1):
            add_box(f"CeilCage_{bi}_{side}", (side * 0.92, ym, ceil_z - 0.22), (0.42, 1.25, 0.22), m_dark, bevel=0.02)
            add_box(f"CeilLamp_{bi}_{side}", (side * 0.92, ym, ceil_z - 0.34), (0.22, 0.96, 0.06), m_gold_glow if bi >= 1 else m_amber_glow, bevel=0.0)

    # Heavy insulated draped overhead thermal hoses
    add_catenary_cable("Hose_L1", (-2.6, -1.0, 5.4), (-1.4, 1.3, 5.7), 0.58, 0.05, m_dark)
    add_catenary_cable("Hose_R1", (2.6, -1.0, 5.35), (1.4, 1.3, 5.65), 0.64, 0.05, m_dark)
    add_catenary_cable("Hose_L2", (-2.5, 1.5, 5.35), (-1.4, 3.8, 5.6), 0.50, 0.045, m_mid)
    add_catenary_cable("Hose_R2", (2.5, 4.0, 5.35), (1.4, 6.3, 5.6), 0.48, 0.045, m_mid)

    # 6. FAR BACK WALL (Y = 9.2): MASSIVE CIRCULAR FURNACE BULKHEAD HATCH + 8 RADIAL LOCKING RAMS!
    by = y_back - 0.25
    # Heavy bolted back header & stacked overhead cooling cylinders
    add_box("Back_TopWall", (0.0, by + 0.06, 5.45), (6.5, 0.50, 1.45), m_void, bevel=0.02)
    for hx in (-2.2, -1.1, 0.0, 1.1, 2.2):
        add_box(f"Back_HdrP_{hx}", (hx, by - 0.16, 5.48), (0.98, 0.20, 0.92), m_dark if abs(hx) > 0.5 else m_mid, bevel=0.025)
    add_cyl("Back_HeaderPipe1", (-3.1, by - 0.34, 5.60), (3.1, by - 0.34, 5.60), 0.12, m_amber_glow, segs=10)
    add_cyl("Back_HeaderPipe2", (-3.1, by - 0.38, 5.26), (3.1, by - 0.38, 5.26), 0.09, m_light, segs=10)
    for fx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        add_cyl(f"Back_HCol_{fx}", (fx - 0.09, by - 0.34, 5.60), (fx + 0.09, by - 0.34, 5.60), 0.16, m_silver, segs=10)

    # Flanking back-wall pressurized thermal silos, heat-sink vents & gauges
    for side in (-1, 1):
        px = side * 2.38
        add_box(f"Back_Pillar_{side}", (px, by + 0.04, 2.65), (1.76, 0.52, 5.0), m_dark, bevel=0.03)
        for zi, pz in enumerate((0.68, 1.56, 2.44, 3.36, 4.38)):
            add_box(f"Back_Plate_{side}_{zi}", (px, by - 0.22, pz), (1.48, 0.14, 0.72), m_mid if zi % 2 == 0 else m_dark, bevel=0.025)
        # Tall vertical glowing molten pressure tank embedded in back-wall flank!
        add_box(f"Back_TankCav_{side}", (px - side * 0.08, by - 0.26, 2.55), (0.86, 0.14, 1.72), m_void, bevel=0.015)
        add_cyl(f"Back_TankCore_{side}", (px - side * 0.08, by - 0.32, 1.82), (px - side * 0.08, by - 0.32, 3.28), 0.24, m_gold_glow, segs=12)
        for tz in (2.02, 2.38, 2.74, 3.10):
            add_box(f"Back_TankStrap_{side}_{tz}", (px - side * 0.08, by - 0.42, tz), (0.76, 0.16, 0.11), m_dark, bevel=0.015)
        # Upper louver stack & amber hazard warning strip
        add_box(f"Back_Vent_{side}", (px - side * 0.04, by - 0.28, 3.92), (0.98, 0.12, 0.76), m_void, bevel=0.01)
        for bv in range(4):
            add_box(f"Back_VSlat_{side}_{bv}", (px - side * 0.04, by - 0.34, 3.66 + bv * 0.17), (0.86, 0.06, 0.07), m_light, bevel=0.008)
        add_box(f"Back_Warn_{side}", (px - side * 0.04, by - 0.32, 4.64), (0.78, 0.08, 0.18), m_gold_glow, bevel=0.0)
        # Heavy vertical exterior furnace supply pipes
        add_cyl(f"Back_ColPipeA_{side}", (side * 2.94, by - 0.36, 0.0), (side * 2.94, by - 0.36, 5.8), 0.15, m_light, segs=10)
        add_cyl(f"Back_ColPipeB_{side}", (side * 2.64, by - 0.38, 0.0), (side * 2.64, by - 0.38, 5.6), 0.11, m_amber_paint, segs=10)

    # Massive Circular Armored Furnace Core Bulkhead Hatch (Center Y=9.2, Z=2.55 — completely distinct from Lab's flat door!)
    hz = 2.58
    add_box("Back_HatchWall", (0.0, by + 0.14, 2.55), (3.10, 0.24, 4.60), m_void, bevel=0.02)
    add_cyl("Hatch_OuterBezel", (0.0, by + 0.08, hz), (0.0, by - 0.22, hz), 1.72, m_mid, segs=16)
    add_cyl("Hatch_GlowRing", (0.0, by - 0.14, hz), (0.0, by - 0.24, hz), 1.46, m_gold_glow, segs=16)
    add_cyl("Hatch_DoorDisc", (0.0, by - 0.16, hz), (0.0, by - 0.30, hz), 1.32, m_dark, segs=16)
    add_cyl("Hatch_InnerRing", (0.0, by - 0.28, hz), (0.0, by - 0.38, hz), 0.78, m_mid, segs=16)
    add_cyl("Hatch_CoreRecess", (0.0, by - 0.36, hz), (0.0, by - 0.42, hz), 0.50, m_void, segs=16)
    add_cyl("Hatch_CoreAmber", (0.0, by - 0.40, hz), (0.0, by - 0.45, hz), 0.30, m_amber_glow, segs=16)
    # 8 radial heavy steel hydraulic locking rams around the circular hatch!
    for ri in range(8):
        ang = ri * (math.pi / 4.0) + math.pi / 8.0
        rx = math.cos(ang) * 1.15
        rz = hz + math.sin(ang) * 1.15
        add_box(
            f"Hatch_Ram_{ri}",
            (rx, by - 0.34, rz),
            (0.95, 0.18, 0.22),
            m_light if (ri % 2 == 0) else m_mid,
            bevel=0.02,
            rot=(0.0, -ang, 0.0),
        )

    # 7. DARK SHADOWED INDUSTRIAL CATWALK FLOOR (Subtle molten furnace glow ONLY far back, dark calm foreground!)
    for side in (-1, 1):
        add_box(f"Walkway_{side}", (side * 2.52, 2.0, 0.06), (1.62, 15.2, 0.22), m_dark, bevel=0.025)
        add_box(f"Curb_{side}", (side * 1.66, 2.0, 0.16), (0.20, 15.2, 0.20), m_mid, bevel=0.02)
        add_cyl(f"CurbPipe_{side}", (side * 1.88, -5.0, 0.24), (side * 1.88, 9.2, 0.24), 0.065, m_mid, segs=8)
        for sy in range(-4, 9, 1):
            add_box(f"WalkSeam_{side}_{sy}", (side * 2.52, sy + 0.5, 0.18), (1.46, 0.06, 0.03), m_void, bevel=0.0)
        add_cyl(f"SubPipe_{side}", (side * 0.86, -5.0, -0.36), (side * 0.86, 9.2, -0.36), 0.15, m_dark, segs=8)

    # Distant molten furnace trench glow strictly deep in the rear (Y = 5.2..9.0 — tucked well behind Hero!)
    add_box("FarMoltenTrench", (0.0, 7.2, -0.54), (2.4, 3.6, 0.08), m_amber_glow, bevel=0.0)

    # Heavy dark industrial catwalk slats leading forward
    add_box("CenterSpine_L", (-0.54, 2.0, -0.02), (0.14, 15.0, 0.14), m_dark, bevel=0.015)
    add_box("CenterSpine_R", (0.54, 2.0, -0.02), (0.14, 15.0, 0.14), m_dark, bevel=0.015)
    y_cursor = -4.8
    slat_idx = 0
    while y_cursor < 9.0:
        add_box(f"GrateSlat_{slat_idx}", (0.0, y_cursor, 0.02), (3.12, 0.18, 0.08), m_dark, bevel=0.01)
        y_cursor += 0.34
        slat_idx += 1

    # 8. CAMERA (Matches Lab's 21.5mm 1-Point Perspective for cohesive WorldScrollView card alignment!)
    cam_data = bpy.data.cameras.new("ReactorCam")
    cam_data.lens = 21.5
    cam_data.sensor_fit = "VERTICAL"
    cam_data.sensor_height = 24.0
    cam_obj = bpy.data.objects.new("ReactorCam", cam_data)
    cam_obj.location = Vector((0.0, -4.70, 2.42))
    cam_obj.rotation_euler = Euler((math.radians(87.0), 0.0, 0.0), "XYZ")
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # 9. LIGHTING (Cool top-left metallic rim matching World.png + warm molten amber/gold chamber bounce!)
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

    add_area_light("Key_TopLeft_Front", (-1.8, -1.8, 5.4), (math.radians(24), math.radians(-38), 0), 380.0, "#a9b8c5", 2.2, 4.5)
    add_area_light("Key_TopLeft_Mid", (-1.6, 3.2, 5.4), (math.radians(18), math.radians(-34), 0), 420.0, "#a9b8c5", 2.4, 5.0)
    add_area_light("Fill_Right", (2.1, 2.2, 4.4), (math.radians(15), math.radians(52), 0), 170.0, "#71869a", 2.0, 6.0)
    # Warm incandescent furnace bounce light inside mid-to-far chamber depth (zero cyan!)
    add_area_light("Thermal_Bounce_Mid", (0.0, 3.6, 4.2), (math.radians(14), 0, 0), 360.0, "#ffad52", 2.4, 4.0)
    add_area_light("Thermal_Bounce_Back", (0.0, 7.6, 3.0), (math.radians(-68), 0, 0), 320.0, "#c77b3e", 2.8, 3.4)

    # 10. CYCLES CPU CRISP RENDER CONFIG (464x770 = exact 2x of 232x385 aperture)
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
    build_reactor_chamber()
