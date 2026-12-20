"""
Turns a generated, textured weapon mesh (a GLB from ComfyUI image-to-3D) into a game-ready weapon_* model laid out
like the built one, so the viewmodel, sights, muzzle point and attachments still line up.

    blender -b --factory-startup --python Tools/Blender/import_weapon.py -- \
        --glb path/to/weapon_halberd_ar.glb --name weapon_halberd_ar [--length 0.962] [--muzzle 0.65] [--bore 0.02] \
        [--tris 10000] [--tex 2048] [--brighten 1.0] [--preview out_folder]

What it does:
1. Imports the GLB, turns its long axis to +Z (Unity) with the muzzle (the thin end) forward and the magazine down,
   scales it to --length and puts the muzzle tip at z = --muzzle with the bore centre at y = --bore (WeaponViewmodel
   puts the muzzle point at (0, 0.02, MuzzleDistance)).
2. Decimates, re-unwraps and bakes albedo + normal maps (import_generated.make_low / bake), material "T_<name>".
3. Splits off the magazine and the stock as "Mag" / "Stock" children (WeaponDresser hides them when an extended mag
   or a stock attachment replaces them). Prints the measured rail height, iron sight line and mag well for
   WeaponSights / WeaponDresser.
4. Exports Resources/Models/<name>.fbx and Resources/Textures/Models/<name>_albedo.png / _normal.png.
"""
import math
import os
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_models as bm  # noqa: E402
import import_generated as ig  # noqa: E402

arg = ig.arg


def unity_np(o):
    P = np.empty(len(o.data.vertices) * 3, dtype=np.float32)
    o.data.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    return np.stack([-P[:, 0], P[:, 2], -P[:, 1]], axis=1)  # build_models.to_u


# Per weapon: "remove": [(z from, z to, above y)] cut off the high mesh (fixed rear sights that would block optics);
# "mag": (z from, z to, below y, mag well pivot (x, y, z)); "stock": (behind z, above y). Unity space,
# after the import's scaling and placement; read them off the --measure-only profile.
WEAPONS = {
    "weapon_halberd_ar": {"mag": (0.1, 0.225, -0.06, (0.0, -0.07, 0.16)), "stock": (-0.065, -0.095),
                          "remove": [(-0.015, 0.06, 0.07)]},
}


def import_weapon(path, length, muzzle_z, bore_y):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    hi = bpy.context.active_object
    hi.name = "High"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Long axis -> Unity +Z (Blender -Y). Blender Z stays up.
    P = np.array([v.co for v in hi.data.vertices], dtype=np.float32)
    ext = P.max(0) - P.min(0)
    if ext[0] >= ext[1]:
        hi.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'Z'))  # +X -> -Y
    U = unity_np(hi)
    # Muzzle forward: the end whose last 6% is thinner (smaller height range).
    zmin, zmax = U[:, 2].min(), U[:, 2].max()
    span = zmax - zmin
    front = U[U[:, 2] > zmax - 0.06 * span]
    back = U[U[:, 2] < zmin + 0.06 * span]
    if np.ptp(front[:, 1]) > np.ptp(back[:, 1]):
        hi.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
    # Magazine down: more geometry far below the bore line than above it.
    U = unity_np(hi)
    zmax = U[:, 2].max()
    tip = U[U[:, 2] > zmax - 0.015 * span]
    by = (tip[:, 1].min() + tip[:, 1].max()) / 2
    if (U[:, 1] - by).max() > -(U[:, 1] - by).min():
        hi.data.transform(Matrix.Rotation(math.pi, 4, 'Y'))
    U = unity_np(hi)
    s = length / np.ptp(U[:, 2])
    hi.data.transform(Matrix.Scale(s, 4))
    U = unity_np(hi)
    zmax = U[:, 2].max()
    tip = U[U[:, 2] > zmax - 0.015]
    by = (tip[:, 1].min() + tip[:, 1].max()) / 2
    bx = (tip[:, 0].min() + tip[:, 0].max()) / 2
    hi.data.transform(Matrix.Translation(bm.to_b((-bx, bore_y - by, muzzle_z - zmax))))
    hi.data.update()
    print(f"[import] {len(hi.data.polygons)} faces, scaled x{s:.3f} to {length} m")
    return hi


def profile(o, step=0.02):
    """Per z slice: lowest and highest point (Unity space), for finding the grip, magazine, stock and rail."""
    U = unity_np(o)
    rows = []
    for z in np.arange(U[:, 2].min(), U[:, 2].max(), step):
        m = (U[:, 2] >= z) & (U[:, 2] < z + step)
        if m.any():
            rows.append((float(z), float(U[m, 1].min()), float(U[m, 1].max())))
    return rows


def remove_parts(hi, boxes):
    """Deletes high-mesh faces inside boxes [(z from, z to, above y)] (Unity space), e.g. fixed iron sights that would
    block an optic, and caps the hole; the cap borrows the UVs of the hole's rim so it bakes in the nearby colour."""
    if not boxes:
        return
    ig.select_only(hi)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0002)
    bpy.ops.object.mode_set(mode='OBJECT')
    bmsh = bmesh.new()
    bmsh.from_mesh(hi.data)
    uv = bmsh.loops.layers.uv.active
    gone = []
    for f in bmsh.faces:
        c = bm.to_u(f.calc_center_median())
        if any(z0 < c.z < z1 and c.y > y0 for z0, z1, y0 in boxes):
            gone.append(f)
    bmesh.ops.delete(bmsh, geom=gone, context='FACES')
    rim_uv = {}
    for f in bmsh.faces:
        for l in f.loops:
            rim_uv.setdefault(l.vert.index, l[uv].uv.copy() if uv else None)
    rim = [e for e in bmsh.edges if e.is_boundary]
    before = set(bmsh.faces)
    bmesh.ops.holes_fill(bmsh, edges=rim, sides=0)
    new = [f for f in bmsh.faces if f not in before]
    bmesh.ops.triangulate(bmsh, faces=new)
    if uv:
        for f in bmsh.faces:
            for l in f.loops:
                if l.vert.index in rim_uv and f not in before and rim_uv[l.vert.index] is not None:
                    l[uv].uv = rim_uv[l.vert.index]
    bmsh.to_mesh(hi.data)
    bmsh.free()
    hi.data.update()
    print(f"[remove] {len(gone)} faces, capped with {len(new)}")


def split_parts(lo, name, parts):
    """parts: [(child name, pivot (Unity), test(centroid) -> bool)]. Moves matching faces into child objects."""
    children = []
    for child, pivot, test in parts:
        bmsh = bmesh.new()
        bmsh.from_mesh(lo.data)
        keep = [f for f in bmsh.faces if not test(bm.to_u(f.calc_center_median()))]
        bmesh.ops.delete(bmsh, geom=keep, context='FACES')
        if not bmsh.faces:
            bmsh.free()
            print(f"[split] no faces for {child}")
            continue
        me = bpy.data.meshes.new(child)
        bmsh.to_mesh(me)
        bmsh.free()
        me.transform(Matrix.Translation(-bm.to_b(pivot)))
        for mat in lo.data.materials:
            me.materials.append(mat)
        o = bpy.data.objects.new(child, me)
        bpy.context.scene.collection.objects.link(o)
        o.parent = lo
        o.location = bm.to_b(pivot)
        children.append(o)
        # Remove those faces from the main mesh.
        bmsh = bmesh.new()
        bmsh.from_mesh(lo.data)
        gone = [f for f in bmsh.faces if test(bm.to_u(f.calc_center_median()))]
        bmesh.ops.delete(bmsh, geom=gone, context='FACES')
        bmsh.to_mesh(lo.data)
        bmsh.free()
        print(f"[split] {child}: {len(me.polygons)} faces, pivot {tuple(round(c, 3) for c in pivot)}")
    lo.data.update()
    return children


def preview(lo, out_dir, albedo):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    mat = lo.data.materials[0]
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = albedo
    mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    paths = []
    for nm, loc, rot, sc in (("side", (-3, 0, 0), (90, 0, -90), 1.1), ("other_side", (3, 0, 0), (90, 0, 90), 1.1),
                             ("top", (0, 0, 3), (0, 0, 90), 1.1), ("no_mag_stock", (-3, 0, 0), (90, 0, -90), 1.1)):
        for c in lo.children:  # the last view shows what an extended mag or stock attachment replaces
            c.hide_render = nm == "no_mag_stock"
        bpy.ops.object.camera_add()
        cam = bpy.context.active_object
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = sc
        cam.location = Vector(loc) + bm.to_b((0, 0, 0.17))
        cam.rotation_euler = tuple(math.radians(a) for a in rot)
        scene.camera = cam
        scene.render.resolution_x = 1400
        scene.render.resolution_y = 700
        scene.render.filepath = os.path.join(out_dir, f"{lo.name}_{nm}.png")
        bpy.ops.render.render(write_still=True)
        paths.append(scene.render.filepath)
        bpy.data.objects.remove(cam, do_unlink=True)
    mat.node_tree.nodes.remove(tex)
    return paths


def main():
    glb, name = arg("--glb"), arg("--name")
    length = arg("--length", 0.962, float)
    muzzle_z = arg("--muzzle", 0.65, float)
    bore_y = arg("--bore", 0.02, float)
    hi = import_weapon(os.path.abspath(glb), length, muzzle_z, bore_y)
    for z, lo_y, hi_y in profile(hi):
        print(f"[profile] z {z:+.3f}  y {lo_y:+.3f} .. {hi_y:+.3f}")
    if arg("--measure-only"):
        return
    cuts = WEAPONS.get(name, {})
    remove_parts(hi, cuts.get("remove"))
    lo = ig.make_low(hi, arg("--tris", 10000, int))
    albedo, normal = ig.bake(hi, lo, arg("--tex", 2048, int), name, cage=0.004)
    ig.brighten(albedo, arg("--brighten", 1.0, float))
    bpy.data.objects.remove(hi, do_unlink=True)
    lo.name = name
    # Magazine and stock (z / y limits in Unity space, measured from the profile; per weapon).
    parts = []
    if "mag" in cuts:
        z0, z1, ytop, well = cuts["mag"]
        parts.append(("Mag", well, lambda c, z0=z0, z1=z1, ytop=ytop: z0 < c.z < z1 and c.y < ytop))
    if "stock" in cuts:
        zs, ylow = cuts["stock"]
        parts.append(("Stock", (0.0, 0.0, 0.0), lambda c, zs=zs, ylow=ylow: c.z < zs and c.y > ylow))
    split_parts(lo, name, parts)
    os.makedirs(ig.TEX_OUT, exist_ok=True)
    for img in (albedo, normal):
        img.filepath_raw = os.path.join(ig.TEX_OUT, img.name + ".png")
        img.file_format = 'PNG'
        img.save()
        print("[texture]", img.filepath_raw)
    print("[export]", bm.export(lo))
    out_dir = arg("--preview")
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)
        for p in preview(lo, os.path.abspath(out_dir), albedo):
            print("[preview]", p)


if __name__ == "__main__":
    main()
