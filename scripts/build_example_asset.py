#!/usr/bin/env python3
"""
VR Game Factory — Example Headless Blender Procedural Asset Generator.
Demonstrates how to build BOTH:
  1. A rigged, 4-animation stylized creature (`example_slime`) for Meta Quest 3
  2. A held tool/wand (`example_wand`) with GripPoint + HitTip sockets

Run headlessly from CLI (or adapt inside Blender MCP):
    # macOS
    /Applications/Blender.app/Contents/MacOS/Blender -b --python scripts/build_example_asset.py
    # Linux / Windows (if blender is on PATH)
    blender -b --python scripts/build_example_asset.py
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORK_DIR = os.path.join(ROOT, "work")
sys.path.insert(0, os.path.join(ROOT, "scripts"))
import validate_quest_asset as vqa

os.makedirs(WORK_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)


def make_toon_materials():
    body = bpy.data.materials.new("M_ToonBody")
    body.use_nodes = True
    nt = body.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "COLOR_0"
    nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])

    emissive = bpy.data.materials.new("M_ToonEmissive")
    emissive.use_nodes = True
    ent = emissive.node_tree
    ebsdf = ent.nodes.get("Principled BSDF")
    ebsdf.inputs["Base Color"].default_value = (0.35, 0.95, 1.0, 1.0)
    ebsdf.inputs["Emission Color"].default_value = (0.35, 0.95, 1.0, 1.0)
    ebsdf.inputs["Emission Strength"].default_value = 2.5
    return body, emissive


def add_colored_part(bm, color_layer, prim_fn, loc, scale=(1, 1, 1), color=(0.5, 0.8, 0.5, 1.0)):
    before = set(bm.verts)
    prim_fn(bm)
    new_verts = [v for v in bm.verts if v not in before]
    mat = Matrix.Translation(Vector(loc)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    bmesh.ops.transform(bm, matrix=mat, verts=new_verts)
    new_vset = set(new_verts)
    for f in bm.faces:
        if all(v in new_vset for v in f.verts):
            for loop in f.loops:
                loop[color_layer] = color


def bake_standard_animations(arm_obj):
    """Creates the 4 required NLA clips (Idle_Bounce, Run_Loop, Attack_Telegraph, Defeat_Pop)."""
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    body_pb = arm_obj.pose.bones["Body"]
    body_pb.rotation_mode = "XYZ"

    clips = {
        "Idle_Bounce": [(1, (0, 0, 0), (1, 1, 1)), (12, (0, 0, 0.08), (0.95, 0.95, 1.08)), (24, (0, 0, 0), (1, 1, 1))],
        "Run_Loop": [(1, (0, 0, 0), (1, 1, 1)), (6, (0, 0, 0.22), (0.92, 0.92, 1.12)), (12, (0, 0, 0), (1.08, 1.08, 0.88)), (18, (0, 0, 0.22), (0.92, 0.92, 1.12)), (24, (0, 0, 0), (1, 1, 1))],
        "Attack_Telegraph": [(1, (0, 0, 0), (1, 1, 1)), (10, (0, -0.15, 0.05), (1.15, 0.85, 0.85)), (18, (0, 0.25, 0.18), (0.9, 1.2, 1.1)), (24, (0, 0, 0), (1, 1, 1))],
        "Defeat_Pop": [(1, (0, 0, 0), (1, 1, 1)), (10, (0, 0, 0.3), (1.25, 1.25, 1.25)), (20, (0, 0, 0.05), (0.05, 0.05, 0.05))],
    }

    arm_obj.animation_data_create()
    for name, keys in clips.items():
        act = bpy.data.actions.new(name)
        arm_obj.animation_data.action = act
        for frame, loc, scl in keys:
            body_pb.location = loc
            body_pb.scale = scl
            body_pb.keyframe_insert("location", frame=frame)
            body_pb.keyframe_insert("scale", frame=frame)
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = name
        track.strips.new(name, 1, act)

    body_pb.location = (0, 0, 0)
    body_pb.scale = (1, 1, 1)
    bpy.ops.object.mode_set(mode="OBJECT")


def build_example_slime():
    clear_scene()
    body_mat, emissive_mat = make_toon_materials()

    bm = bmesh.new()
    cl = bm.loops.layers.color.new("COLOR_0")
    # Chunky jelly body + cute ears/crest
    add_colored_part(bm, cl, lambda b: bmesh.ops.create_icosphere(b, subdivisions=2, radius=0.62), (0, 0, 0.56), (1.05, 1.0, 0.92), (0.24, 0.86, 0.52, 1.0))
    add_colored_part(bm, cl, lambda b: bmesh.ops.create_cone(b, segments=6, radius1=0.2, radius2=0.04, depth=0.35), (-0.32, 0.0, 1.12), (1, 1, 1), (0.18, 0.72, 0.44, 1.0))
    add_colored_part(bm, cl, lambda b: bmesh.ops.create_cone(b, segments=6, radius1=0.2, radius2=0.04, depth=0.35), (0.32, 0.0, 1.12), (1, 1, 1), (0.18, 0.72, 0.44, 1.0))

    # Ground precisely at Z=0
    min_z = min(v.co.z for v in bm.verts)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, -min_z))

    mesh = bpy.data.meshes.new("ExampleSlime_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("ExampleSlime", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(body_mat)

    # Glowing eyes mesh
    ebm = bmesh.new()
    bmesh.ops.create_icosphere(ebm, subdivisions=1, radius=0.11, matrix=Matrix.Translation((-0.22, 0.55, 0.70)))
    bmesh.ops.create_icosphere(ebm, subdivisions=1, radius=0.11, matrix=Matrix.Translation((0.22, 0.55, 0.70)))
    emesh = bpy.data.meshes.new("ExampleSlime_Eyes")
    ebm.to_mesh(emesh)
    ebm.free()
    eobj = bpy.data.objects.new("ExampleSlime_Eyes", emesh)
    bpy.context.collection.objects.link(eobj)
    eobj.data.materials.append(emissive_mat)

    # Simple 2-bone Armature (Root + Body)
    arm_data = bpy.data.armatures.new("Rig_example_slime")
    arm_obj = bpy.data.objects.new("Rig_example_slime", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    root_b = arm_data.edit_bones.new("Root")
    root_b.head = (0, 0, 0)
    root_b.tail = (0, 0, 0.25)
    body_b = arm_data.edit_bones.new("Body")
    body_b.head = (0, 0, 0.25)
    body_b.tail = (0, 0, 1.15)
    body_b.parent = root_b
    bpy.ops.object.mode_set(mode="OBJECT")

    # Bind meshes cleanly to Body bone
    for m_obj in (obj, eobj):
        vg = m_obj.vertex_groups.new(name="Body")
        vg.add(list(range(len(m_obj.data.vertices))), 1.0, "REPLACE")
        mod = m_obj.modifiers.new("Armature", "ARMATURE")
        mod.object = arm_obj
        m_obj.parent = arm_obj

    # WeakPoint_01 empty socket
    wp = bpy.data.objects.new("WeakPoint_01", None)
    wp.location = (0, 0.58, 0.72)
    bpy.context.collection.objects.link(wp)
    wp.parent = arm_obj

    bake_standard_animations(arm_obj)

    blend_path = os.path.join(WORK_DIR, "example_slime.blend")
    out_glb = os.path.join(ROOT, "unity-vr-game", "Assets", "Models", "Creatures", "example_slime.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Clear active action so rest pose is evaluated grounded at Z=0
    arm_obj.animation_data.action = None
    bpy.context.view_layer.update()

    rep = vqa.validate_and_export(
        asset_id="example_slime",
        tier="mob",
        target_height_m=1.3,
        out_path=out_glb,
        work_dir=WORK_DIR,
        sheet_path=os.path.join(WORK_DIR, "example_slime_sheet.png"),
        cpu_render=True,
    )
    print("EXAMPLE_SLIME_REPORT:", rep["status"], rep["metrics"]["triangles"], rep["errors"], rep["warnings"])
    if rep["status"] != "PASS":
        raise RuntimeError(f"Validation failed: {rep['errors']}")


if __name__ == "__main__":
    build_example_slime()
    print("Built & validated example_slime.glb!")
