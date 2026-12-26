r"""Headless Blender 5.3.1 procedural 3D-to-pixel renderer for Area03_Nexus_BackWall raw concept.

Generates a hyper-detailed, front-facing 1-point perspective interior Vector Relay & Kinetic Prism
Hall inside Xevyra Station, architecturally distinct from Area 1 LAB and Area 2 REACTOR:
  - Sleek diamond/hexagonal teal-lit relay tunnel ribs with cyan laser gate channels
  - Receding 45-degree triangular kinetic prism deflector pylons along both walls
  - Recessed vertical teal energy-gate conduits & gold vector alignment rails
  - Massive recessed Hexagonal Kinetic Relay Portal Gate at the far back wall
  - Dark kinetic slide-track floor deck (calm foreground for "Nexus" label legibility)

Run via:
  "D:\Blender 5.1\blender.exe" --background --python "ArtSource/WorldAreas/_builders/render_nexus_backwall_3d.py"
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Tuple

import bpy
import bmesh
from mathutils import Euler, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
RAW_OUT = SCRIPT_DIR.parent / "area03_nexus" / "raw_concept" / "nexus_backwall_raw.png"


def hex_to_linear(hex_str: str) -> Tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r, g, b = int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0

    def to_lin(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (to_lin(r), to_lin(g), to_lin(b), 1.0)


def make_steel_mat(name: str, hex_col: str, metallic: float = 0.72, roughness: float = 0.34) -> bpy.types.Material:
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
    segs: int = 6,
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


def build_nexus_chamber() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    world = bpy.data.worlds.new("NexusWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_to_linear("#111b2b")
    bg.inputs["Strength"].default_value = 0.20

    # Exact NEXUS_PALETTE_7 materials (#111b2b, #253449, #3c536b, #a9b8c5, #174d59, #42c6d9, #ffad52)
    m_void = make_steel_mat("M_Void", "#111b2b", metallic=0.28, roughness=0.70)
    m_dark = make_steel_mat("M_Dark", "#253449", metallic=0.60, roughness=0.44)
    m_mid = make_steel_mat("M_Mid", "#3c536b", metallic=0.72, roughness=0.34)
    m_silver = make_steel_mat("M_Silver", "#a9b8c5", metallic=0.86, roughness=0.20)
    m_teal_mat = make_steel_mat("M_TealSteel", "#174d59", metallic=0.55, roughness=0.38)
    m_teal_glow = make_emissive_mat("M_TealGlow", "#174d59", strength=2.2)
    m_cyan_glow = make_emissive_mat("M_CyanGlow", "#42c6d9", strength=3.4)
    m_gold_glow = make_emissive_mat("M_GoldGlow", "#ffad52", strength=3.5)

    half_w = 3.35
    y_front, y_back = -5.5, 9.5
    ceil_z = 6.4

    # 1. OUTER ENCLOSURE SHELL
    add_box("Shell_L", (-half_w - 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_R", (half_w + 0.35, 2.0, ceil_z * 0.5), (0.5, 16.5, ceil_z + 1.4), m_void, bevel=0.0)
    add_box("Shell_Ceil", (0.0, 2.0, ceil_z + 0.35), (half_w * 2 + 1.2, 16.5, 0.5), m_void, bevel=0.0)
    add_box("Shell_SubFloor", (0.0, 2.0, -0.78), (half_w * 2 + 1.2, 16.5, 0.4), m_void, bevel=0.0)
    add_box("Shell_Back", (0.0, y_back + 0.35, ceil_z * 0.5), (half_w * 2 + 1.2, 0.6, ceil_z + 1.4), m_void, bevel=0.0)

    # 2. SLEEK ANGLED HEXAGONAL RELAY ARCH GATES (6 receding gates with luminous cyan/gold vector strips!)
    rib_ys = [-3.6, -1.1, 1.4, 3.9, 6.4, 8.6]
    for idx, ry in enumerate(rib_ys):
        for side in (-1, 1):
            # Angled sleek faceted wall ribs with glowing inner teal/cyan relay line
            add_box(f"Gate_Col_{idx}_{side}", (side * (half_w - 0.25), ry, 3.0), (0.48, 0.34, 5.8), m_mid, bevel=0.03)
            add_box(f"Gate_TealIn_{idx}_{side}", (side * (half_w - 0.48), ry, 3.0), (0.14, 0.22, 5.2), m_teal_mat, bevel=0.015)
            add_box(f"Gate_CyanEdge_{idx}_{side}", (side * (half_w - 0.56), ry, 3.0), (0.05, 0.08, 4.4), m_cyan_glow, bevel=0.0)
            # Sleek 45-degree upper & lower diamond corner chamfers
            add_box(
                f"Gate_UpChamf_{idx}_{side}",
                (side * (half_w - 0.96), ry, ceil_z - 0.96),
                (1.75, 0.38, 0.44),
                m_mid,
                bevel=0.025,
                rot=(0.0, side * math.radians(45.0), 0.0),
            )
            add_box(
                f"Gate_UpStrip_{idx}_{side}",
                (side * (half_w - 1.05), ry - 0.19, ceil_z - 1.05),
                (1.45, 0.06, 0.10),
                m_gold_glow if (idx % 2 == 1) else m_cyan_glow,
                bevel=0.0,
                rot=(0.0, side * math.radians(45.0), 0.0),
            )
            # 45-degree triangular kinetic prism deflector mounted mid-height on alternating ribs!
            if idx in (1, 2, 3, 4):
                add_box(
                    f"WallPrism_{idx}_{side}",
                    (side * (half_w - 0.72), ry, 2.55 if idx % 2 == 1 else 3.55),
                    (0.55, 0.36, 0.55),
                    m_silver if idx % 2 == 1 else m_mid,
                    bevel=0.02,
                    rot=(0.0, math.radians(45.0), 0.0),
                )
                add_box(
                    f"WallPrismCore_{idx}_{side}",
                    (side * (half_w - 0.84), ry - 0.18, 2.55 if idx % 2 == 1 else 3.55),
                    (0.24, 0.06, 0.24),
                    m_gold_glow,
                    bevel=0.0,
                    rot=(0.0, math.radians(45.0), 0.0),
                )
        # Sleek notched ceiling relay arch header
        add_box(f"Gate_Top_{idx}", (0.0, ry, ceil_z - 0.24), (half_w * 2 - 1.4, 0.40, 0.46), m_dark, bevel=0.03)
        add_box(f"Gate_TopGlow_{idx}", (0.0, ry, ceil_z - 0.48), (half_w * 2 - 2.6, 0.12, 0.08), m_cyan_glow, bevel=0.0)

    # 3. RECEDING SIDE WALL BAYS: DEEP TEAL HEX-PANELS, GOLD VECTOR TRACKS & ENERGY GATES
    for bi in range(len(rib_ys) - 1):
        ya, yb = rib_ys[bi] + 0.22, rib_ys[bi + 1] - 0.22
        ym = 0.5 * (ya + yb)
        span = yb - ya
        for side in (-1, 1):
            wx = side * (half_w - 0.08)
            inward = -side

            # Lower wall sleek teal-tinted relay rail panel (Z=0.2..1.75)
            add_box(f"Dado_{bi}_{side}", (wx, ym, 0.98), (0.24, span - 0.06, 1.55), m_dark, bevel=0.02)
            add_box(f"DadoTeal_{bi}_{side}", (wx + inward * 0.12, ym, 1.05), (0.10, span * 0.72, 0.76), m_teal_mat, bevel=0.015)
            # Horizontal gold vector alignment guide rail
            add_box(f"GoldRail_{bi}_{side}", (wx + inward * 0.22, ym, 1.62), (0.08, span - 0.12, 0.09), m_gold_glow if bi >= 1 else m_teal_mat, bevel=0.0)

            # Mid-wall recessed Hexagonal Vector Relay Node Bank (Z=1.9..4.6)
            add_box(f"RelayFrame_{bi}_{side}", (wx + inward * 0.06, ym, 3.25), (0.22, span - 0.08, 2.55), m_teal_mat, bevel=0.025)
            add_box(f"RelayCav_{bi}_{side}", (wx + inward * 0.14, ym, 3.25), (0.14, span - 0.26, 2.26), m_void, bevel=0.01)
            # Vertical glowing teal/cyan kinetic capacitor strips inside alcove
            for vc in range(3):
                vy = ya + 0.42 + vc * ((span - 0.84) / 2.0)
                add_box(f"CapBar_{bi}_{side}_{vc}", (wx + inward * 0.22, vy, 3.25), (0.08, 0.16, 1.92), m_teal_glow, bevel=0.01)
                add_box(f"CapCore_{bi}_{side}_{vc}", (wx + inward * 0.26, vy, 3.25), (0.03, 0.06, 1.68), m_cyan_glow, bevel=0.0)
            # Angled diagonal vector deflector chevron bars crossing the alcove
            for dz in (2.55, 3.25, 3.95):
                add_box(
                    f"Chev_{bi}_{side}_{dz}",
                    (wx + inward * 0.30, ym, dz),
                    (0.10, span * 0.56, 0.08),
                    m_mid,
                    bevel=0.01,
                    rot=(math.radians(12.0 if dz > 3.2 else -12.0), 0.0, 0.0),
                )

            # Upper wall kinetic busbar duct (Z=4.75..5.55)
            add_box(f"UpBus_{bi}_{side}", (wx + inward * 0.12, ym, 5.15), (0.30, span - 0.18, 0.68), m_dark, bevel=0.02)
            add_box(f"UpBusStrip_{bi}_{side}", (wx + inward * 0.28, ym, 5.15), (0.05, span - 0.38, 0.14), m_cyan_glow, bevel=0.0)

    # 4. LONGITUDINAL HIGH-SPEED VECTOR LASER RAILS (Both Walls)
    for side in (-1, 1):
        px = side * (half_w - 0.42)
        add_cyl(f"LaserRailLow_{side}", (px, y_front, 1.92), (px, y_back, 1.92), 0.075, m_silver, segs=6)
        add_cyl(f"LaserRailGlow_{side}", (px, y_front, 2.08), (px, y_back, 2.08), 0.045, m_cyan_glow, segs=6)
        add_cyl(f"LaserRailTop_{side}", (px, y_front, 4.66), (px, y_back, 4.66), 0.070, m_gold_glow, segs=6)

    # 5. CEILING VAULT: CENTRAL HEXAGONAL RELAY BUS & TWIN DIAGONAL ENERGY CONDUITS
    add_box("Ceil_Spine", (0.0, 2.0, ceil_z - 0.54), (0.66, 15.0, 0.24), m_dark, bevel=0.025)
    add_box("Ceil_GoldTrack", (0.0, 2.0, ceil_z - 0.68), (0.24, 15.0, 0.08), m_gold_glow, bevel=0.0)
    for side in (-1, 1):
        add_cyl(f"CeilHexConduit_{side}", (side * 1.38, y_front, ceil_z - 0.38), (side * 1.38, y_back, ceil_z - 0.38), 0.18, m_teal_mat, segs=6)
        add_box(f"CeilCyanRail_{side}", (side * 0.78, 2.0, ceil_z - 0.46), (0.12, 15.0, 0.12), m_cyan_glow, bevel=0.0)

    # 6. FAR BACK WALL (Y = 9.2): MASSIVE RECESSED HEXAGONAL KINETIC RELAY PORTAL GATE!
    by = y_back - 0.25
    add_box("Back_WallBase", (0.0, by + 0.08, 3.1), (6.5, 0.46, 6.4), m_void, bevel=0.02)
    # Flanking back-wall teal armor pylons with gold targeting chevrons
    for side in (-1, 1):
        px = side * 2.40
        add_box(f"Back_Pylon_{side}", (px, by - 0.06, 2.75), (1.68, 0.44, 5.2), m_dark, bevel=0.03)
        for zi, pz in enumerate((0.85, 1.85, 2.85, 3.85, 4.85)):
            add_box(f"Back_HexTile_{side}_{zi}", (px, by - 0.28, pz), (1.36, 0.12, 0.76), m_teal_mat if zi % 2 == 0 else m_mid, bevel=0.02)
            if zi in (1, 3):
                add_box(f"Back_GoldTick_{side}_{zi}", (px - side * 0.18, by - 0.35, pz), (0.68, 0.05, 0.14), m_gold_glow, bevel=0.0)
            elif zi == 2:
                add_box(f"Back_CyanTick_{side}_{zi}", (px - side * 0.18, by - 0.35, pz), (0.82, 0.05, 0.22), m_cyan_glow, bevel=0.0)
        # Vertical glowing teal framing conduit on outer edge
        add_cyl(f"Back_VConduit_{side}", (side * 2.94, by - 0.36, 0.0), (side * 2.94, by - 0.36, 5.8), 0.12, m_silver, segs=6)

    # Massive Concentric Hexagonal Kinetic Relay Portal Gate (Center Y=9.2, Z=2.65)
    hz = 2.68
    add_cyl("HexGate_OuterFrame", (0.0, by + 0.02, hz), (0.0, by - 0.24, hz), 1.88, m_mid, segs=6)
    add_cyl("HexGate_TealRing", (0.0, by - 0.16, hz), (0.0, by - 0.28, hz), 1.56, m_teal_glow, segs=6)
    add_cyl("HexGate_CyanRing", (0.0, by - 0.22, hz), (0.0, by - 0.31, hz), 1.38, m_cyan_glow, segs=6)
    add_cyl("HexGate_InnerDark", (0.0, by - 0.26, hz), (0.0, by - 0.34, hz), 1.18, m_void, segs=6)
    add_cyl("HexGate_MidRing", (0.0, by - 0.30, hz), (0.0, by - 0.37, hz), 0.78, m_teal_mat, segs=6)
    add_cyl("HexGate_CoreGold", (0.0, by - 0.34, hz), (0.0, by - 0.40, hz), 0.42, m_gold_glow, segs=6)
    # 6 angled silver/gold kinetic vector stabilizer struts pointing inward along hex vertices!
    for hi in range(6):
        ang = hi * (math.pi / 3.0)
        rx = math.cos(ang) * 1.28
        rz = hz + math.sin(ang) * 1.28
        add_box(
            f"HexStrut_{hi}",
            (rx, by - 0.35, rz),
            (0.76, 0.14, 0.18),
            m_silver if hi % 2 == 0 else m_mid,
            bevel=0.015,
            rot=(0.0, -ang, 0.0),
        )

    # 7. SLEEK DARK KINETIC SLIDE-TRACK FLOOR (Teal recessed rails deep in rear, calm dark slate foreground!)
    for side in (-1, 1):
        add_box(f"TrackWing_{side}", (side * 2.52, 2.0, 0.06), (1.62, 15.2, 0.22), m_dark, bevel=0.025)
        add_box(f"TrackCurb_{side}", (side * 1.66, 2.0, 0.16), (0.18, 15.2, 0.18), m_teal_mat, bevel=0.02)
        add_box(f"TrackLine_{side}", (side * 1.72, 5.6, 0.26), (0.06, 7.0, 0.03), m_cyan_glow, bevel=0.0)
        for sy in range(-4, 9, 1):
            add_box(f"TrackSeam_{side}_{sy}", (side * 2.52, sy + 0.5, 0.18), (1.44, 0.05, 0.03), m_void, bevel=0.0)

    # Recessed dark kinetic floor grid panels (distinct smooth modular slide tiles instead of Lab/Reactor grates!)
    add_box("Floor_SubPlate", (0.0, 2.0, -0.04), (3.16, 15.0, 0.12), m_void, bevel=0.0)
    add_box("Floor_CenterRailL", (-0.62, 2.0, 0.03), (0.14, 15.0, 0.08), m_dark, bevel=0.015)
    add_box("Floor_CenterRailR", (0.62, 2.0, 0.03), (0.14, 15.0, 0.08), m_dark, bevel=0.015)
    y_cur = -4.6
    ti = 0
    while y_cur < 8.8:
        add_box(f"SlideTile_{ti}", (0.0, y_cur, 0.02), (3.04, 0.42, 0.06), m_dark, bevel=0.015)
        y_cur += 0.54
        ti += 1

    # 8. CAMERA (Matches Lab & Reactor 21.5mm 1-Point Perspective for unified WorldScrollView card alignment!)
    cam_data = bpy.data.cameras.new("NexusCam")
    cam_data.lens = 21.5
    cam_data.sensor_fit = "VERTICAL"
    cam_data.sensor_height = 24.0
    cam_obj = bpy.data.objects.new("NexusCam", cam_data)
    cam_obj.location = Vector((0.0, -4.70, 2.42))
    cam_obj.rotation_euler = Euler((math.radians(87.0), 0.0, 0.0), "XYZ")
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # 9. LIGHTING (Crisp silver top-left key + rich deep teal/cyan chamber wash + subtle gold back rim)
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

    add_area_light("Key_TopLeft", (-1.8, -1.5, 5.4), (math.radians(22), math.radians(-38), 0), 340.0, "#a9b8c5", 2.2, 4.5)
    add_area_light("Teal_Wash_Mid", (0.0, 3.2, 4.6), (math.radians(14), 0, 0), 380.0, "#42c6d9", 2.6, 5.0)
    add_area_light("Gold_Rim_Back", (0.0, 7.6, 3.2), (math.radians(-68), 0, 0), 260.0, "#ffad52", 2.4, 3.0)
    add_area_light("Fill_Right", (2.1, 2.2, 4.4), (math.radians(15), math.radians(52), 0), 160.0, "#174d59", 2.0, 6.0)

    # 10. CYCLES CPU CRISP RENDER CONFIG (464x770)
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
    build_nexus_chamber()
