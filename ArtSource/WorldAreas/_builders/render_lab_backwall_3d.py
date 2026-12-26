"""Headless Blender 5.3.1 procedural 3D-to-pixel renderer for Area01_Lab_BackWall raw concept.

Generates a hyper-detailed, front-facing 1-point perspective interior Calibration Chamber
inside Xevyra Orbital Space Station, matching World.png's weathered steel / cyan / amber
palette and industrial density, saving to:
  ArtSource/WorldAreas/area01_lab/raw_concept/lab_backwall_raw.png

Run via:
  "D:\Blender 5.1\blender.exe" --background --python "ArtSource/WorldAreas/_builders/render_lab_backwall_3d.py"
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Tuple

import bpy
import bmesh
from mathutils import Euler, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
RAW_OUT = SCRIPT_DIR.parent / "area01_lab" / "raw_concept" / "lab_backwall_raw.png"


def hex_to_linear(hex_str: str) -> Tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r, g, b = int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0

    def to_lin(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (to_lin(r), to_lin(g), to_lin(b), 1.0)


def make_steel_mat(name: str, hex_col: str, metallic: float = 0.65, roughness: float = 0.42) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear(hex_col)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_emissive_mat(name: str, hex_col: str, strength: float = 2.6) -> bpy.types.Material:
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


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_lab_chamber() -> None:
    clear_scene()
    scene = bpy.context.scene

    # World background: deep space-station cavity shadow
    world = bpy.data.worlds.new("LabWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_to_linear("#111b2b")
    bg.inputs["Strength"].default_value = 0.22

    # Exact World.png / Xevyra LAB material set
    m_void = make_steel_mat("M_Void", "#111b2b", metallic=0.25, roughness=0.72)
    m_dark = make_steel_mat("M_Dark", "#253449", metallic=0.55, roughness=0.48)
    m_mid = make_steel_mat("M_Mid", "#3c536b", metallic=0.68, roughness=0.38)
    m_light = make_steel_mat("M_Light", "#71869a", metallic=0.75, roughness=0.30)
    m_silver = make_steel_mat("M_Silver", "#a9b8c5", metallic=0.82, roughness=0.22)
    m_amber_paint = make_steel_mat("M_AmberPaint", "#c77b3e", metallic=0.20, roughness=0.45)
    m_cyan_glow = make_emissive_mat("M_CyanGlow", "#42c6d9", strength=3.4)
    m_cyan_soft = make_emissive_mat("M_CyanSoft", "#42c6d9", strength=1.5)
    m_amber_glow = make_emissive_mat("M_AmberGlow", "#c77b3e", strength=2.8)

    # Chamber dimensions: X = -3.3..+3.3, Y = -5.5..+9.6, Z = 0.0..6.5
    half_w = 3.3
    y_front, y_back = -5.5, 9.5
    ceil_z = 6.4

    # -------------------------------------------------------------------------
    # 1. OUTER ENCLOSURE SHELL (Zero gaps anywhere)
    # -------------------------------------------------------------------------
    add_box("Shell_Left", (-half_w - 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_Right", (half_w + 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_Ceil", (0.0, 2.0, ceil_z + 0.35), (half_w * 2 + 1.2, 16.5, 0.5), m_void, bevel=0.0)
    add_box("Shell_SubFloor", (0.0, 2.0, -0.75), (half_w * 2 + 1.2, 16.5, 0.4), m_void, bevel=0.0)
    add_box("Shell_Back", (0.0, y_back + 0.35, ceil_z * 0.5), (half_w * 2 + 1.2, 0.6, ceil_z + 1.4), m_void, bevel=0.0)

    # -------------------------------------------------------------------------
    # 2. HEAVY CHAMFERED STRUCTURAL ARCH RIBS (6 receding bays along Y)
    # -------------------------------------------------------------------------
    rib_ys = [-3.8, -1.3, 1.2, 3.7, 6.2, 8.5]
    for idx, ry in enumerate(rib_ys):
        # Side heavy stepped armor columns
        for side in (-1, 1):
            sx = side * (half_w - 0.24)
            add_box(f"Rib_Col_{idx}_{side}", (sx, ry, 2.95), (0.56, 0.44, 5.9), m_mid, bevel=0.04)
            add_box(f"Rib_ColTrim_{idx}_{side}", (side * (half_w - 0.52), ry, 2.95), (0.14, 0.28, 5.5), m_light, bevel=0.02)
            # Base armor shoe & knee brace
            add_box(f"Rib_Base_{idx}_{side}", (side * (half_w - 0.42), ry, 0.38), (0.85, 0.56, 0.76), m_dark, bevel=0.03)
            # Diagonal upper corner haunch (chamfered arch knee)
            add_box(
                f"Rib_Haunch_{idx}_{side}",
                (side * (half_w - 0.85), ry, ceil_z - 0.85),
                (1.45, 0.46, 0.58),
                m_mid,
                bevel=0.03,
                rot=(0.0, side * math.radians(42.0), 0.0),
            )
            # Recessed dark bolt pockets along column face
            for bz in (1.1, 2.3, 3.5, 4.7):
                add_box(f"Rib_Pocket_{idx}_{side}_{bz}", (side * (half_w - 0.55), ry, bz), (0.08, 0.16, 0.28), m_void, bevel=0.01)
                add_box(f"Rib_Bolt_{idx}_{side}_{bz}", (side * (half_w - 0.46), ry - 0.23, bz), (0.10, 0.06, 0.10), m_silver, bevel=0.01)
            # Subtle industrial amber hazard collar near lower column on alternate ribs
            if idx in (1, 3):
                for hz in range(3):
                    add_box(
                        f"Rib_Haz_{idx}_{side}_{hz}",
                        (side * (half_w - 0.55), ry - 0.18 + hz * 0.16, 1.48),
                        (0.10, 0.09, 0.18),
                        m_amber_paint,
                        bevel=0.005,
                    )
        # Overhead arch top beam
        add_box(f"Rib_Top_{idx}", (0.0, ry, ceil_z - 0.24), (half_w * 2 - 1.2, 0.48, 0.52), m_mid, bevel=0.04)
        add_box(f"Rib_TopLip_{idx}", (0.0, ry, ceil_z - 0.50), (half_w * 2 - 2.1, 0.26, 0.12), m_light, bevel=0.02)

    # -------------------------------------------------------------------------
    # 3. RECEDING SIDE WALL BAYS: SERVER RACKS, PIPES, VENTS & DIAGNOSTIC BARS
    # -------------------------------------------------------------------------
    for bi in range(len(rib_ys) - 1):
        ya, yb = rib_ys[bi] + 0.26, rib_ys[bi + 1] - 0.26
        ym = 0.5 * (ya + yb)
        span = yb - ya
        for side in (-1, 1):
            wx = side * (half_w - 0.08)
            inward = -side

            # Lower dado bolted steel plating (Z=0.15..1.85)
            add_box(f"Dado_{bi}_{side}", (wx, ym, 1.0), (0.24, span - 0.06, 1.65), m_dark, bevel=0.025)
            # Recessed louvered floor-level vent panel
            add_box(f"LowVent_{bi}_{side}", (wx + inward * 0.10, ym, 0.72), (0.12, span * 0.62, 0.72), m_void, bevel=0.015)
            for lv in range(5):
                add_box(
                    f"LowVentSlat_{bi}_{side}_{lv}",
                    (wx + inward * 0.15, ym, 0.46 + lv * 0.13),
                    (0.08, span * 0.56, 0.055),
                    m_mid,
                    bevel=0.008,
                )

            # Mid-wall recessed Server Rack / Calibration Alcove (Z=2.0..4.55)
            add_box(f"RackFrame_{bi}_{side}", (wx + inward * 0.06, ym, 3.28), (0.22, span - 0.10, 2.52), m_mid, bevel=0.025)
            add_box(f"RackCavity_{bi}_{side}", (wx + inward * 0.13, ym, 3.28), (0.14, span - 0.30, 2.24), m_void, bevel=0.01)

            # Stacked mainframe server blades + glowing cyan telemetry strips inside alcove
            for sb in range(7):
                sz = 2.34 + sb * 0.30
                blade_mat = m_dark if (sb % 2 == 0) else m_mid
                add_box(
                    f"Blade_{bi}_{side}_{sb}",
                    (wx + inward * 0.19, ym, sz),
                    (0.14, span - 0.42, 0.20),
                    blade_mat,
                    bevel=0.015,
                )
                # Edge specular faceplate strip
                add_box(
                    f"BladeLip_{bi}_{side}_{sb}",
                    (wx + inward * 0.26, ym, sz + 0.06),
                    (0.03, span - 0.48, 0.03),
                    m_light,
                    bevel=0.0,
                )
                # Glowing cyan data readout bars & tiny amber LED indicators
                if (sb + bi) % 2 == 0:
                    bar_len = span * (0.34 if sb % 3 == 0 else 0.52)
                    add_box(
                        f"CyanBar_{bi}_{side}_{sb}",
                        (wx + inward * 0.27, ym - 0.18 * side, sz - 0.02),
                        (0.03, bar_len, 0.055),
                        m_cyan_glow if bi >= 1 else m_cyan_soft,
                        bevel=0.0,
                    )
                if (sb + bi) % 3 == 1:
                    add_box(
                        f"AmberLED_{bi}_{side}_{sb}",
                        (wx + inward * 0.27, ym + 0.48 * side, sz - 0.01),
                        (0.03, 0.12, 0.055),
                        m_amber_glow,
                        bevel=0.0,
                    )

            # Vertical protective conduit rail across server alcove
            add_cyl(
                f"RackGuard_{bi}_{side}",
                (wx + inward * 0.38, ym - 0.38, 2.15),
                (wx + inward * 0.38, ym - 0.38, 4.45),
                0.045,
                m_light,
                segs=8,
            )

            # Upper wall ventilation fan box & armored cable manifold (Z=4.7..5.6)
            add_box(f"UpBox_{bi}_{side}", (wx + inward * 0.12, ym, 5.15), (0.32, span - 0.22, 0.72), m_dark, bevel=0.025)
            for uv in range(4):
                add_box(
                    f"UpLouver_{bi}_{side}_{uv}",
                    (wx + inward * 0.29, ym, 4.92 + uv * 0.15),
                    (0.05, span - 0.44, 0.06),
                    m_light,
                    bevel=0.008,
                )

    # -------------------------------------------------------------------------
    # 4. LONGITUDINAL PRESSURIZED PIPE MANIFOLDS + BOLTED COLLARS (Both Walls)
    # -------------------------------------------------------------------------
    pipe_specs = [
        (0.095, 1.56, m_light),
        (0.070, 1.80, m_mid),
        (0.055, 1.98, m_dark),
        (0.085, 4.62, m_mid),
        (0.060, 4.86, m_light),
    ]
    for side in (-1, 1):
        px = side * (half_w - 0.42)
        for pi, (rad, pz, pmat) in enumerate(pipe_specs):
            add_cyl(f"LongPipe_{side}_{pi}", (px, y_front, pz), (px, y_back, pz), rad, pmat, segs=10)
            # Periodic flange collars along pipe
            for fy in [-3.1, -0.5, 2.1, 4.7, 7.3]:
                add_cyl(
                    f"Collar_{side}_{pi}_{fy}",
                    (px, fy - 0.08, pz),
                    (px, fy + 0.08, pz),
                    rad * 1.38,
                    m_silver if pi == 0 else m_light,
                    segs=10,
                )
        # Vertical riser pipes dropping from upper manifold into floor trench
        for vy in (-2.5, 0.0, 2.5, 5.0, 7.4):
            vx = side * (half_w - 0.34)
            add_cyl(f"Riser_{side}_{vy}", (vx, vy, 0.0), (vx, vy, 5.2), 0.055, m_mid, segs=8)
            add_cyl(f"Riser2_{side}_{vy}", (vx, vy + 0.18, 0.0), (vx, vy + 0.18, 4.8), 0.04, m_dark, segs=8)

    # -------------------------------------------------------------------------
    # 5. CEILING VAULT: OVERHEAD GANTRY RAIL, COFFERS, CYAN STRIPS & CABLES
    # -------------------------------------------------------------------------
    # Central steel gantry track rail (connects visually to Hero's ceiling scanner arms!)
    add_box("Gantry_Spine", (0.0, 2.0, ceil_z - 0.56), (0.68, 15.0, 0.24), m_dark, bevel=0.025)
    add_box("Gantry_RailL", (-0.42, 2.0, ceil_z - 0.68), (0.14, 15.0, 0.18), m_light, bevel=0.02)
    add_box("Gantry_RailR", (0.42, 2.0, ceil_z - 0.68), (0.14, 15.0, 0.18), m_light, bevel=0.02)
    for bi in range(len(rib_ys) - 1):
        ym = 0.5 * (rib_ys[bi] + rib_ys[bi + 1])
        # Recessed twin ceiling cyan light fixtures flanking the gantry rail
        for side in (-1, 1):
            add_box(f"CeilHousing_{bi}_{side}", (side * 1.25, ym, ceil_z - 0.18), (0.52, 1.55, 0.22), m_dark, bevel=0.02)
            add_box(f"CeilLight_{bi}_{side}", (side * 1.25, ym, ceil_z - 0.30), (0.28, 1.28, 0.06), m_cyan_glow, bevel=0.0)
            # Overhead ceiling pipes
            add_cyl(f"CeilPipe_{bi}_{side}", (side * 1.95, rib_ys[bi], ceil_z - 0.38), (side * 1.95, rib_ys[bi + 1], ceil_z - 0.38), 0.075, m_mid, segs=8)

    # Draped overhead catenary cables curving between upper ribs & side walls
    add_catenary_cable("Cab_L1", (-2.6, -1.2, 5.4), (-1.4, 1.1, 5.7), 0.55, 0.04, m_dark)
    add_catenary_cable("Cab_R1", (2.6, -1.2, 5.3), (1.3, 1.1, 5.65), 0.62, 0.04, m_dark)
    add_catenary_cable("Cab_L2", (-2.5, 1.3, 5.35), (-1.3, 3.6, 5.6), 0.52, 0.038, m_mid)
    add_catenary_cable("Cab_R2", (2.5, 3.8, 5.35), (1.4, 6.1, 5.6), 0.48, 0.038, m_mid)

    # -------------------------------------------------------------------------
    # 6. FAR BACK WALL (Y = 9.2): ULTRA-DETAILED ARMORED BLAST DOOR, TERMINALS & MANIFOLDS
    # -------------------------------------------------------------------------
    by = y_back - 0.25
    # Heavy outer stepped bulkhead surround with bolted armor sub-plates (zero flat walls!)
    add_box("Back_TopHeader", (0.0, by + 0.06, 5.42), (6.4, 0.50, 1.40), m_void, bevel=0.02)
    for hx in (-2.2, -1.1, 0.0, 1.1, 2.2):
        add_box(f"Back_HdrPlate_{hx}", (hx, by - 0.16, 5.45), (0.96, 0.18, 0.92), m_dark if abs(hx) > 0.5 else m_mid, bevel=0.025)
        add_box(f"Back_HdrRib_{hx}", (hx, by - 0.26, 5.10), (0.86, 0.10, 0.14), m_light, bevel=0.015)
    # Overhead transverse coolant pipe manifold snaking across upper back header
    add_cyl("Back_TopPipe1", (-3.1, by - 0.34, 5.62), (3.1, by - 0.34, 5.62), 0.10, m_light, segs=10)
    add_cyl("Back_TopPipe2", (-3.1, by - 0.36, 5.34), (3.1, by - 0.36, 5.34), 0.075, m_mid, segs=10)
    for fx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        add_cyl(f"Back_TopCollar_{fx}", (fx - 0.08, by - 0.34, 5.62), (fx + 0.08, by - 0.34, 5.62), 0.14, m_silver, segs=10)

    # Flanking back-wall structural pillars packed with segmented panels, terminals, gauges & vents
    for side in (-1, 1):
        px = side * 2.28
        add_box(f"Back_PillarBase_{side}", (px, by + 0.04, 2.65), (1.68, 0.52, 5.0), m_dark, bevel=0.03)
        # Segmented horizontal armored wall plates with recessed dark panel grooves
        for zi, pz in enumerate((0.68, 1.56, 2.44, 3.32, 4.38)):
            ph = 0.72 if zi < 4 else 0.78
            add_box(f"Back_SubPlate_{side}_{zi}", (px, by - 0.22, pz), (1.42, 0.14, ph), m_mid if zi % 2 == 0 else m_dark, bevel=0.025)
            add_box(f"Back_BoltA_{side}_{zi}", (px - 0.56, by - 0.30, pz + ph * 0.32), (0.09, 0.05, 0.09), m_silver, bevel=0.01)
            add_box(f"Back_BoltB_{side}_{zi}", (px + 0.56, by - 0.30, pz + ph * 0.32), (0.09, 0.05, 0.09), m_light, bevel=0.01)

        # Mid-pillar recessed glowing diagnostic terminal & server status readout (Z=2.15..3.15)
        add_box(f"Back_TermCav_{side}", (px - side * 0.12, by - 0.26, 2.55), (0.86, 0.12, 1.05), m_void, bevel=0.015)
        for tb in range(4):
            tz = 2.18 + tb * 0.23
            add_box(f"Back_TermBlade_{side}_{tb}", (px - side * 0.12, by - 0.31, tz), (0.72, 0.06, 0.14), m_mid, bevel=0.01)
            if tb in (0, 2):
                add_box(f"Back_TermCyan_{side}_{tb}", (px - side * 0.16, by - 0.35, tz), (0.48, 0.03, 0.06), m_cyan_glow, bevel=0.0)
            else:
                add_box(f"Back_TermAmb_{side}_{tb}", (px + side * 0.08, by - 0.35, tz), (0.18, 0.03, 0.06), m_amber_glow, bevel=0.0)

        # Lower-pillar armored valve box & cross-braced pipe elbow (Z=0.8..1.75)
        add_box(f"Back_ValveBox_{side}", (px - side * 0.12, by - 0.28, 1.25), (0.78, 0.16, 0.72), m_mid, bevel=0.02)
        add_cyl(f"Back_ValveRing_{side}", (px - side * 0.12, by - 0.36, 1.25), (px - side * 0.12, by - 0.44, 1.25), 0.22, m_light, segs=12)
        add_cyl(f"Back_ValveCore_{side}", (px - side * 0.12, by - 0.42, 1.25), (px - side * 0.12, by - 0.47, 1.25), 0.10, m_void, segs=10)

        # Upper-pillar louvered vent & industrial amber hazard beacon (Z=3.55..4.82)
        add_box(f"Back_Vent_{side}", (px - side * 0.04, by - 0.28, 3.85), (0.98, 0.12, 0.88), m_void, bevel=0.01)
        for bv in range(5):
            add_box(f"Back_VentS_{side}_{bv}", (px - side * 0.04, by - 0.34, 3.52 + bv * 0.16), (0.86, 0.06, 0.07), m_light, bevel=0.008)
        add_box(f"Back_Amber_{side}", (px - side * 0.04, by - 0.32, 4.66), (0.72, 0.08, 0.16), m_amber_glow, bevel=0.0)
        # Diagonal corner gusset knee above pillars
        add_box(f"Back_CornerKnee_{side}", (side * 2.55, by - 0.30, 5.10), (0.95, 0.24, 0.34), m_light, bevel=0.02, rot=(0.0, side * math.radians(38.0), 0.0))

        # Back wall vertical glowing cyan framing channels & twin coolant pipes with collars
        add_box(f"Back_CyanStrip_{side}", (side * 1.48, by - 0.24, 2.65), (0.10, 0.08, 3.85), m_cyan_glow, bevel=0.0)
        add_cyl(f"Back_PipeA_{side}", (side * 2.92, by - 0.36, 0.0), (side * 2.92, by - 0.36, 5.8), 0.14, m_light, segs=10)
        add_cyl(f"Back_PipeB_{side}", (side * 2.62, by - 0.38, 0.0), (side * 2.62, by - 0.38, 5.6), 0.10, m_mid, segs=10)
        for cz in (1.0, 2.2, 3.4, 4.6):
            add_cyl(f"Back_PCol_{side}_{cz}", (side * 2.92, by - 0.36, cz - 0.08), (side * 2.92, by - 0.36, cz + 0.08), 0.19, m_silver, segs=10)

    # Recessed blast door cavity (richly paneled, cleanly framed behind Hero!)
    add_box("Back_DoorRecess", (0.0, by + 0.18, 2.55), (2.88, 0.25, 4.50), m_void, bevel=0.02)
    add_box("BlastDoor_L", (-0.70, by + 0.05, 2.50), (1.32, 0.28, 4.20), m_dark, bevel=0.03)
    add_box("BlastDoor_R", (0.70, by + 0.05, 2.50), (1.32, 0.28, 4.20), m_dark, bevel=0.03)
    # Recessed door panel pockets & diagonal bracing ribs
    for dz in (0.85, 1.75, 2.65, 3.55, 4.25):
        add_box(f"DoorRib_L_{dz}", (-0.72, by - 0.08, dz), (1.16, 0.16, 0.24), m_mid, bevel=0.02)
        add_box(f"DoorRib_R_{dz}", (0.72, by - 0.08, dz), (1.16, 0.16, 0.24), m_mid, bevel=0.02)
        add_box(f"DoorLug_{dz}", (0.0, by - 0.13, dz), (0.36, 0.14, 0.16), m_light, bevel=0.015)
    add_cyl("DoorHub_Outer", (0.0, by - 0.06, 2.45), (0.0, by - 0.24, 2.45), 0.62, m_mid, segs=16)
    add_cyl("DoorHub_Inner", (0.0, by - 0.22, 2.45), (0.0, by - 0.30, 2.45), 0.42, m_void, segs=16)
    add_cyl("DoorHub_Glow", (0.0, by - 0.28, 2.45), (0.0, by - 0.34, 2.45), 0.24, m_cyan_soft, segs=16)

    # -------------------------------------------------------------------------
    # 7. DARK GRATED INDUSTRIAL CATWALK FLOOR (Continuous 3D perspective, calm foreground!)
    # -------------------------------------------------------------------------
    for side in (-1, 1):
        add_box(f"Walkway_{side}", (side * 2.52, 2.0, 0.06), (1.58, 15.2, 0.22), m_dark, bevel=0.025)
        add_box(f"Curb_{side}", (side * 1.66, 2.0, 0.16), (0.18, 15.2, 0.18), m_mid, bevel=0.02)
        # Side deck utility cable pipe hugging the curb
        add_cyl(f"CurbPipe_{side}", (side * 1.84, -5.0, 0.22), (side * 1.84, 9.2, 0.22), 0.06, m_mid, segs=8)
        for sy in range(-4, 9, 1):
            add_box(f"WalkSeam_{side}_{sy}", (side * 2.52, sy + 0.5, 0.18), (1.42, 0.06, 0.03), m_void, bevel=0.0)
        add_cyl(f"SubPipe_{side}", (side * 0.82, -5.0, -0.35), (side * 0.82, 9.2, -0.35), 0.14, m_dark, segs=8)

    # Central dark grated catwalk slats (uninterrupted perspective leading straight under Hero's pedestal!)
    add_box("CenterSpine_L", (-0.52, 2.0, -0.02), (0.12, 15.0, 0.14), m_dark, bevel=0.015)
    add_box("CenterSpine_R", (0.52, 2.0, -0.02), (0.12, 15.0, 0.14), m_dark, bevel=0.015)
    y_cursor = -4.8
    slat_idx = 0
    while y_cursor < 9.0:
        add_box(f"GrateSlat_{slat_idx}", (0.0, y_cursor, 0.02), (3.12, 0.16, 0.08), m_dark, bevel=0.01)
        y_cursor += 0.34
        slat_idx += 1

    # -------------------------------------------------------------------------
    # 8. CAMERA (Wider 21.5mm 1-Point Perspective Showing Richer Receding Side Lab Walls!)
    # -------------------------------------------------------------------------
    cam_data = bpy.data.cameras.new("LabCam")
    cam_data.lens = 21.5
    cam_data.sensor_fit = "VERTICAL"
    cam_data.sensor_height = 24.0
    cam_obj = bpy.data.objects.new("LabCam", cam_data)
    cam_obj.location = Vector((0.0, -4.70, 2.42))
    cam_obj.rotation_euler = Euler((math.radians(87.0), 0.0, 0.0), "XYZ")
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # -------------------------------------------------------------------------
    # 9. LIGHTING (Top-Left Key matching World.png + Cool Lab Cyan Bounce + Dark Lower Floor)
    # -------------------------------------------------------------------------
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

    # Top-left directional metallic key (gives crisp #71869a / #a9b8c5 highlights on bevels & pipes)
    add_area_light("Key_TopLeft_Front", (-1.8, -1.8, 5.4), (math.radians(24), math.radians(-38), 0), 420.0, "#a9b8c5", 2.2, 4.5)
    add_area_light("Key_TopLeft_Mid", (-1.6, 3.2, 5.4), (math.radians(18), math.radians(-34), 0), 480.0, "#a9b8c5", 2.4, 5.0)
    # Right-side subtle cool fill so right walls show crisp layered steel detail without flattening
    add_area_light("Fill_Right", (2.1, 2.2, 4.4), (math.radians(15), math.radians(52), 0), 180.0, "#71869a", 2.0, 6.0)
    # Recessed cyan bounce lighting inside the chamber depth (mid-to-far, leaving near foreground floor dark!)
    add_area_light("Cyan_Bounce_Mid", (0.0, 3.8, 4.6), (math.radians(12), 0, 0), 340.0, "#42c6d9", 2.2, 4.0)
    add_area_light("Cyan_Bounce_Back", (0.0, 7.8, 3.2), (math.radians(-68), 0, 0), 260.0, "#42c6d9", 2.4, 3.2)

    # -------------------------------------------------------------------------
    # 10. CYCLES CPU CRISP RENDER CONFIG (464x770 = exact 2x of 232x385 aperture)
    # -------------------------------------------------------------------------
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
    build_lab_chamber()
