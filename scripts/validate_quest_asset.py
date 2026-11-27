#!/usr/bin/env python3
"""
VR Game Factory — Universal Meta Quest Asset Validator, 4-Angle Critique Renderer & GLB Exporter.

Supports mobs, bosses, weapons, items, forest props, and village structures!

Run from CLI:
    blender -b work/moss_boar.blend --python scripts/validate_quest_asset.py -- \
        --id moss_boar --tier mob --height 1.3 \
        --out unity-vr-game/Assets/Models/Creatures/moss_boar.glb

    blender -b work/fang_blade.blend --python scripts/validate_quest_asset.py -- \
        --id fang_blade --tier weapon --height 0.95 \
        --out unity-vr-game/Assets/Models/Tools/fang_blade.glb
"""

import argparse
import json
import math
import sys
from pathlib import Path

try:
    import bpy
    from mathutils import Vector
except ImportError as exc:
    raise SystemExit(
        "validate_quest_asset.py must be executed inside Blender's Python environment."
    ) from exc

try:
    import numpy as np
except ImportError:
    np = None


BUDGETS = {
    "mob":       {"max_tris": 3500, "max_materials": 2, "max_bones": 40, "require_rig": True,  "require_ground": True},
    "boss":      {"max_tris": 6500, "max_materials": 2, "max_bones": 60, "require_rig": True,  "require_ground": True},
    "weapon":    {"max_tris": 1200, "max_materials": 2, "max_bones": 0,  "require_rig": False, "require_ground": False},
    "item":      {"max_tris": 600,  "max_materials": 2, "max_bones": 0,  "require_rig": False, "require_ground": False},
    "prop":      {"max_tris": 800,  "max_materials": 2, "max_bones": 0,  "require_rig": False, "require_ground": True},
    "structure": {"max_tris": 4500, "max_materials": 3, "max_bones": 0,  "require_rig": False, "require_ground": True},
}

REQUIRED_MOB_ANIMATIONS = [
    "Idle_Bounce",
    "Run_Loop",
    "Attack_Telegraph",
    "Defeat_Pop",
]

STANDARD_MATERIAL_NAMES = {
    "M_ToonBody", "M_ToonEmissive", "M_HunterBody", "M_HunterEmissive",
    "M_MobBody", "M_MobEmissive",
}


def _is_temp_object(obj) -> bool:
    return obj.name.startswith("_HT_Validate_")


def _get_asset_objects():
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not _is_temp_object(o)]
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE" and not _is_temp_object(o)]
    empties = sorted(
        [o for o in bpy.data.objects if o.type == "EMPTY" and not _is_temp_object(o)],
        key=lambda o: o.name,
    )
    return meshes, armatures, empties


def _evaluate_geometry_and_bounds(meshes):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    total_tris = 0
    mesh_tris = {}
    materials = set()

    min_co = Vector((float("inf"), float("inf"), float("inf")))
    max_co = Vector((float("-inf"), float("-inf"), float("-inf")))
    has_verts = False

    for obj in meshes:
        eval_obj = obj.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        try:
            eval_mesh.calc_loop_triangles()
            tri_count = len(eval_mesh.loop_triangles)
            total_tris += tri_count
            mesh_tris[obj.name] = tri_count

            mat_world = eval_obj.matrix_world
            for v in eval_mesh.vertices:
                has_verts = True
                wco = mat_world @ v.co
                min_co.x = min(min_co.x, wco.x)
                min_co.y = min(min_co.y, wco.y)
                min_co.z = min(min_co.z, wco.z)
                max_co.x = max(max_co.x, wco.x)
                max_co.y = max(max_co.y, wco.y)
                max_co.z = max(max_co.z, wco.z)
        finally:
            eval_obj.to_mesh_clear()

        for slot in obj.material_slots:
            if slot.material is not None:
                materials.add(slot.material.name)

    if not has_verts:
        min_co = Vector((0.0, 0.0, 0.0))
        max_co = Vector((0.0, 0.0, 0.0))

    return total_tris, mesh_tris, min_co, max_co, sorted(materials)


def _check_transforms(objects):
    issues = []
    for obj in objects:
        sx, sy, sz = obj.scale
        if abs(sx - 1.0) > 1e-3 or abs(sy - 1.0) > 1e-3 or abs(sz - 1.0) > 1e-3:
            issues.append(f"{obj.name}: unapplied scale ({sx:.3f}, {sy:.3f}, {sz:.3f})")
        rx, ry, rz = obj.rotation_euler
        if abs(rx) > 1e-3 or abs(ry) > 1e-3 or abs(rz) > 1e-3:
            issues.append(
                f"{obj.name}: unapplied rotation ({math.degrees(rx):.1f}, {math.degrees(ry):.1f}, {math.degrees(rz):.1f}) deg"
            )
    return issues


def _check_skinning(meshes, armature):
    issues = []
    if armature is None:
        return ["No armature available for skinning check."]

    bone_names = {b.name for b in armature.data.bones}
    for obj in meshes:
        has_arm_mod = any(m.type == "ARMATURE" and m.object == armature for m in obj.modifiers)
        parented_to_arm = obj.parent == armature
        if not (has_arm_mod or parented_to_arm):
            issues.append(f"{obj.name}: not parented to or deformed by {armature.name}")
            continue
        if obj.parent == armature and obj.parent_type == "BONE" and obj.parent_bone in bone_names:
            continue

        bone_group_indices = {vg.index for vg in obj.vertex_groups if vg.name in bone_names}
        if not bone_group_indices:
            issues.append(f"{obj.name}: no vertex groups matching bones in {armature.name}")
            continue

        orphan_count = sum(
            1 for v in obj.data.vertices
            if sum(g.weight for g in v.groups if g.group in bone_group_indices) <= 1e-4
        )
        if orphan_count > 0:
            issues.append(f"{obj.name}: {orphan_count} orphan (unweighted) vertices")

    return issues


def _select_render_engine(cpu_render: bool = False):
    if cpu_render:
        return "CYCLES"
    engines = {item.identifier for item in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    for preferred in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH", "CYCLES"):
        if preferred in engines:
            return preferred
    return bpy.context.scene.render.engine


def _stitch_2x2(tile_paths, out_path: Path, tile_size: int):
    full_w = tile_size * 2
    full_h = tile_size * 2
    loaded = [bpy.data.images.load(str(p), check_existing=False) for p in tile_paths]
    try:
        placements = [(tile_size, 0), (tile_size, tile_size), (0, 0), (0, tile_size)]
        if np is not None:
            canvas = np.zeros((full_h, full_w, 4), dtype=np.float32)
            for img, (row_off, col_off) in zip(loaded, placements):
                arr = np.empty(tile_size * tile_size * 4, dtype=np.float32)
                img.pixels.foreach_get(arr)
                canvas[row_off : row_off + tile_size, col_off : col_off + tile_size, :] = arr.reshape((tile_size, tile_size, 4))
            flat_pixels = canvas.ravel()
        else:
            flat_pixels = [0.0] * (full_w * full_h * 4)
            for img, (row_off, col_off) in zip(loaded, placements):
                src = list(img.pixels)
                for r in range(tile_size):
                    src_start = r * tile_size * 4
                    dst_start = ((row_off + r) * full_w + col_off) * 4
                    flat_pixels[dst_start : dst_start + tile_size * 4] = src[src_start : src_start + tile_size * 4]

        out_img = bpy.data.images.new(name="_HT_Validate_Sheet", width=full_w, height=full_h, alpha=True)
        try:
            out_img.pixels.foreach_set(flat_pixels)
            out_img.filepath_raw = str(out_path)
            out_img.file_format = "PNG"
            out_img.save()
        finally:
            bpy.data.images.remove(out_img)
    finally:
        for img in loaded:
            bpy.data.images.remove(img)


def _render_4_angle_sheet(min_co: Vector, max_co: Vector, sheet_path: Path, tile_size: int = 512, cpu_render: bool = False):
    scene = bpy.context.scene
    orig = (
        scene.camera, scene.render.engine, scene.render.resolution_x, scene.render.resolution_y,
        scene.render.resolution_percentage, scene.render.filepath,
        scene.render.image_settings.file_format, scene.render.film_transparent,
    )
    created_objs, created_data, temp_tiles = [], [], []
    try:
        center = (min_co + max_co) * 0.5
        size = max_co - min_co
        radius = max(size.length * 0.5, 0.25)
        dist = radius * 2.6

        cam_data = bpy.data.cameras.new("_HT_Validate_Cam")
        cam_data.lens = 50.0
        cam_obj = bpy.data.objects.new("_HT_Validate_Cam", cam_data)
        scene.collection.objects.link(cam_obj)
        created_objs.append(cam_obj)
        created_data.append(cam_data)

        light_specs = [
            ("_HT_Validate_Key", "SUN", 2.8, (dist, dist, dist * 1.4)),
            ("_HT_Validate_Fill", "AREA", 40.0 * radius, (-dist * 1.2, dist * 0.8, dist * 0.6)),
            ("_HT_Validate_Rim", "AREA", 55.0 * radius, (0.0, -dist * 1.4, dist * 0.9)),
        ]
        for lname, ltype, energy, pos in light_specs:
            ldata = bpy.data.lights.new(lname, type=ltype)
            ldata.energy = energy
            if ltype == "AREA":
                ldata.size = radius * 1.5
            lobj = bpy.data.objects.new(lname, ldata)
            lobj.location = center + Vector(pos)
            lobj.rotation_euler = (center - lobj.location).to_track_quat("-Z", "Y").to_euler()
            scene.collection.objects.link(lobj)
            created_objs.append(lobj)
            created_data.append(ldata)

        scene.camera = cam_obj
        scene.render.engine = _select_render_engine(cpu_render=cpu_render)
        if scene.render.engine == "CYCLES":
            scene.cycles.device = "CPU"
            scene.cycles.samples = 16
        scene.render.resolution_x = tile_size
        scene.render.resolution_y = tile_size
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.render.film_transparent = False

        angles = [
            ("front", Vector((0.0, dist, 0.05 * radius))),
            ("hero", Vector((dist * 0.72, dist * 0.72, dist * 0.35))),
            ("side", Vector((dist, 0.0, 0.05 * radius))),
            ("back", Vector((0.0, -dist, 0.05 * radius))),
        ]

        sheet_path.parent.mkdir(parents=True, exist_ok=True)
        for label, offset in angles:
            cam_obj.location = center + offset
            cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
            tile_path = sheet_path.parent / f"._{sheet_path.stem}_{label}.png"
            temp_tiles.append(tile_path)
            scene.render.filepath = str(tile_path)
            bpy.ops.render.render(write_still=True)

        _stitch_2x2(temp_tiles, sheet_path, tile_size)
    finally:
        for t in temp_tiles:
            if t.exists():
                t.unlink()
        (
            scene.camera, scene.render.engine, scene.render.resolution_x, scene.render.resolution_y,
            scene.render.resolution_percentage, scene.render.filepath,
            scene.render.image_settings.file_format, scene.render.film_transparent,
        ) = orig
        for obj in created_objs:
            bpy.data.objects.remove(obj, do_unlink=True)
        for data in created_data:
            if isinstance(data, bpy.types.Camera):
                bpy.data.cameras.remove(data)
            elif isinstance(data, bpy.types.Light):
                bpy.data.lights.remove(data)


def _export_glb(meshes, armatures, empties, out_path: Path):
    out_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [*meshes, *armatures, *empties]:
        obj.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_animations=bool(armatures),
        export_skins=bool(armatures),
        export_extras=True,
    )


def validate_and_export(
    asset_id: str,
    tier: str = "mob",
    target_height_m: float = 1.4,
    out_path: str = "",
    work_dir: str = "work",
    sheet_path: str = "",
    skip_render: bool = False,
    force_export: bool = False,
    cpu_render: bool = False,
) -> dict:
    if tier not in BUDGETS:
        raise ValueError(f"Unknown tier '{tier}'. Expected one of: {list(BUDGETS.keys())}")
    limits = BUDGETS[tier]

    meshes, armatures, empties = _get_asset_objects()
    errors, warnings = [], []

    if not meshes:
        errors.append("No mesh objects found in scene.")

    total_tris, mesh_tris, min_co, max_co, materials = _evaluate_geometry_and_bounds(meshes)
    size = max_co - min_co
    actual_dim = max(size.x, size.y, size.z) if tier in ("weapon", "item") else size.z

    # 1. Poly budget
    if total_tris == 0:
        errors.append("Total triangle count is 0.")
    elif total_tris > limits["max_tris"]:
        errors.append(f"Triangle count {total_tris} exceeds {tier} budget of {limits['max_tris']}.")

    # 2. Materials
    if len(materials) == 0:
        errors.append("No materials assigned to meshes.")
    elif len(materials) > limits["max_materials"]:
        errors.append(f"Material count {len(materials)} exceeds max of {limits['max_materials']}: {materials}")

    # 3. Grounding, scale & transforms
    if limits["require_ground"] and abs(min_co.z) > 0.08:
        errors.append(f"Asset not grounded at Z=0 (min_z = {min_co.z:.3f}m, tolerance +-0.08m).")

    if target_height_m > 0:
        err_pct = abs(actual_dim - target_height_m) / target_height_m
        if err_pct > 0.15:
            errors.append(
                f"Primary dimension {actual_dim:.3f}m differs from target {target_height_m:.3f}m by {err_pct * 100:.1f}% (max +-15%)."
            )

    errors.extend(_check_transforms([*meshes, *armatures]))

    # 4. Rigging & animations (mobs/bosses only)
    bone_count = 0
    available_actions = sorted({a.name for a in bpy.data.actions})
    if limits["require_rig"]:
        expected_rig_name = f"Rig_{asset_id}"
        primary_arm = None
        if not armatures:
            errors.append(f"Missing Armature '{expected_rig_name}'.")
        else:
            if len(armatures) > 1:
                errors.append(f"Expected 1 Armature, found {len(armatures)}.")
            primary_arm = next((a for a in armatures if a.name == expected_rig_name), armatures[0])
            bone_count = len(primary_arm.data.bones)
            if bone_count > limits["max_bones"]:
                errors.append(f"Bone count {bone_count} exceeds {tier} limit of {limits['max_bones']}.")
            if primary_arm.data.bones.get("Root") is None:
                errors.append(f"Armature '{primary_arm.name}' is missing a 'Root' bone.")
        errors.extend(_check_skinning(meshes, primary_arm))

        missing_anims = [a for a in REQUIRED_MOB_ANIMATIONS if a not in available_actions]
        if missing_anims:
            errors.append(f"Missing required mob animations: {missing_anims}")

    # 5. Weapon socket check
    empty_names = [e.name for e in empties]
    if tier == "weapon" and "GripPoint" not in empty_names:
        warnings.append("Weapon has no 'GripPoint' Empty socket for VR hand alignment.")

    # 6. 4-angle critique sheet
    resolved_sheet = Path(sheet_path) if sheet_path else Path(work_dir) / f"{asset_id}_sheet.png"
    sheet_rendered = False
    if not skip_render and meshes:
        _render_4_angle_sheet(min_co, max_co, resolved_sheet, cpu_render=cpu_render)
        sheet_rendered = True

    status = "PASS" if not errors else "FAIL"
    exported_path = None
    if out_path and (status == "PASS" or force_export):
        resolved_out = Path(out_path)
        _export_glb(meshes, armatures, empties, resolved_out)
        exported_path = str(resolved_out)

    report = {
        "status": status,
        "id": asset_id,
        "tier": tier,
        "metrics": {
            "triangles": total_tris,
            "triangle_budget": limits["max_tris"],
            "mesh_triangles": mesh_tris,
            "material_count": len(materials),
            "materials": materials,
            "bone_count": bone_count,
            "sockets": empty_names,
            "animations_found": available_actions,
            "bounds_m": {
                "min": [round(min_co.x, 4), round(min_co.y, 4), round(min_co.z, 4)],
                "max": [round(max_co.x, 4), round(max_co.y, 4), round(max_co.z, 4)],
                "primary_dim": round(actual_dim, 4),
                "target_height": target_height_m,
            },
        },
        "sheet_path": str(resolved_sheet) if sheet_rendered else None,
        "export_path": exported_path,
        "errors": errors,
        "warnings": warnings,
    }

    report_path = Path(work_dir) / f"{asset_id}_validation.json"
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")

    print("HUNTER_VALIDATION_JSON_START")
    print(json.dumps(report, indent=2))
    print("HUNTER_VALIDATION_JSON_END")
    return report


def _parse_cli_args(argv):
    argv = argv[argv.index("--") + 1 :] if "--" in argv else []
    parser = argparse.ArgumentParser(description="Validate a Hunter VR asset for Meta Quest and export GLB.")
    parser.add_argument("--id", required=True, help="Asset identifier (e.g. moss_boar, fang_blade)")
    parser.add_argument("--tier", default="mob", choices=list(BUDGETS.keys()), help="Asset budget tier")
    parser.add_argument("--height", type=float, default=1.4, help="Target height/length in meters")
    parser.add_argument("--work-dir", default="work", help="Directory for critique sheets & reports")
    parser.add_argument("--out", default="", help="Output .glb path (exported on PASS)")
    parser.add_argument("--sheet", default="", help="Output 4-angle critique sheet PNG path")
    parser.add_argument("--skip-render", action="store_true", help="Skip 4-angle sheet render")
    parser.add_argument("--cpu-render", action="store_true", help="Force Cycles CPU rendering for 4-angle sheet")
    parser.add_argument("--force-export", action="store_true", help="Export GLB even if validation fails")
    return parser.parse_args(argv)


if __name__ == "__main__":
    args = _parse_cli_args(sys.argv)
    result = validate_and_export(
        asset_id=args.id,
        tier=args.tier,
        target_height_m=args.height,
        out_path=args.out,
        work_dir=args.work_dir,
        sheet_path=args.sheet,
        skip_render=args.skip_render,
        force_export=args.force_export,
        cpu_render=args.cpu_render,
    )
    if result["status"] != "PASS":
        sys.exit(1)
