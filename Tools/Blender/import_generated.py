"""
Turns a generated, textured character mesh (a GLB from ComfyUI image-to-3D: Hunyuan3D, TRELLIS...) into a game-ready
rigged zombie that replaces one of the zm_* models, or (--name player_body) the teammate model: the same skeleton
with the arms posed holding a rifle and a WeaponMount empty under the Chest bone, no clips.

    blender -b --factory-startup --python Tools/Blender/import_generated.py -- \
        --glb path/to/zm_standard.glb --name zm_standard [--height 1.8] [--tris 12000] [--tex 2048] \
        [--brighten 1.0] [--preview out_folder]

What it does:
1. Imports the GLB (any scale or origin), stands it on the floor facing +Z (Unity) at --height metres.
2. Decimates a copy to about --tris triangles, unwraps it again and bakes the high mesh's colour and surface detail
   onto it (albedo + tangent-space normal map, --tex pixels square). --brighten lifts a dark generated texture.
3. Finds the joints on the A-posed mesh (torso and leg centres by height, arms by the gap beside the body), weights
   it to the zombie skeleton (build_models.weight_by_distance), then swings the arms forward to the zombie rest pose
   so every clip in build_models (Idle, Walk, Run, Attack, Hit, Spit, Convulse, Death) plays as on the built models.
4. Exports Resources/Models/<name>.fbx with one material "T_<name>" and writes
   Resources/Textures/Models/<name>_albedo.png and <name>_normal.png, which ModelLibrary loads for "T_" materials.

Expects one character in a rough A- or T-pose facing the front of the image, arms clear of the body.
"""
import math
import os
import sys

import bpy
import bmesh
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_models as bm  # noqa: E402  (its main() only runs as a script)

TEX_OUT = os.path.join(bm.ROOT, "Assets", "_Project", "Resources", "Textures", "Models")


def arg(name, default=None, cast=str):
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if name in argv:
        return cast(argv[argv.index(name) + 1])
    return default


def select_only(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


# ----------------------------------------------------------------------------------------------- import + normalise

def import_glb(path, height):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in meshes:  # drop the importer's empties, keep world transforms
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
    vs = [v.co for v in hi.data.vertices]
    zmin = min(v.z for v in vs)
    zmax = max(v.z for v in vs)
    s = height / (zmax - zmin)
    cx = (min(v.x for v in vs) + max(v.x for v in vs)) / 2
    cy = (min(v.y for v in vs) + max(v.y for v in vs)) / 2
    hi.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-cx, -cy, -zmin)))
    hi.data.update()
    print(f"[import] {len(hi.data.polygons)} faces, scaled x{s:.3f} to {height} m")
    return hi


def base_color_image(o):
    for m in o.data.materials:
        if m and m.use_nodes:
            for n in m.node_tree.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    link = n.inputs["Base Color"].links
                    if link and link[0].from_node.type == 'TEX_IMAGE':
                        return link[0].from_node.image
    return None


# ----------------------------------------------------------------------------------------------- low poly + bake

def make_low(hi, tris):
    lo = hi.copy()
    lo.data = hi.data.copy()
    lo.name = "Low"
    bpy.context.scene.collection.objects.link(lo)
    select_only(lo)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0002)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(f"[weld] {len(lo.data.vertices)} vertices after merging duplicates")
    have = sum(len(p.vertices) - 2 for p in lo.data.polygons)
    mod = lo.modifiers.new("dec", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = min(1.0, tris / max(1, have))
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in lo.data.polygons:
        p.use_smooth = True
    # Generated meshes often come as loose triangles: weld them so the unwrap finds real islands.
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.object.mode_set(mode='OBJECT')
    # Fresh UVs: the generated atlas is hundreds of tiny islands that decimation tears.
    while lo.data.uv_layers:
        lo.data.uv_layers.remove(lo.data.uv_layers[0])
    lo.data.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(85), island_margin=0.003, area_weight=1.0)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(f"[low] {sum(len(p.vertices) - 2 for p in lo.data.polygons)} triangles")
    return lo


def bake(hi, lo, size, name, cage=0.02):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 1
    scene.cycles.use_denoising = False  # the denoiser isn't built in headless Blender; it blanks colour bakes
    bake_set = scene.render.bake
    bake_set.use_selected_to_active = True
    bake_set.cage_extrusion = cage
    bake_set.max_ray_distance = 0.0
    bake_set.margin = 8

    # Generated materials often come out metallic, which leaves no diffuse colour to bake (and reads dark in game,
    # where the material is plain lit): bake them as non-metals.
    for m in hi.data.materials:
        for n in (m.node_tree.nodes if m and m.use_nodes else []):
            if n.type == 'BSDF_PRINCIPLED':
                for l in list(n.inputs["Metallic"].links):
                    m.node_tree.links.remove(l)
                n.inputs["Metallic"].default_value = 0.0

    mat = bpy.data.materials.new("T_" + name)
    mat.use_nodes = True
    lo.data.materials.clear()
    lo.data.materials.append(mat)
    albedo = bpy.data.images.new(name + "_albedo", size, size, alpha=False)
    normal = bpy.data.images.new(name + "_normal", size, size, alpha=False, is_data=True)
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    mat.node_tree.nodes.active = node

    bpy.ops.object.select_all(action='DESELECT')
    hi.select_set(True)
    lo.select_set(True)
    bpy.context.view_layer.objects.active = lo

    # Albedo: the diffuse colour pass only (no lighting). Normals include the high mesh's own normal map.
    node.image = albedo
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
    print("[bake] albedo")
    node.image = normal
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    print("[bake] normal")
    # Leave the low mesh's material plain: the game builds it from the name.
    mat.node_tree.nodes.remove(node)
    return albedo, normal


def brighten(img, gain):
    """Lifts a dark generated albedo: gain on linear values with a soft shoulder, plus a little saturation."""
    if gain <= 1.0:
        return
    import numpy as np
    px = np.empty(len(img.pixels), dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    rgb = px[:, :3]
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    rgb = lum[:, None] + (rgb - lum[:, None]) * 1.15
    rgb = 1.0 - np.exp(-rgb * gain * 1.2)  # soft shoulder so highlights don't clip
    rgb /= (1.0 - math.exp(-gain * 1.2))
    px[:, :3] = np.clip(rgb, 0.0, 1.0)
    img.pixels.foreach_set(px.ravel())


# ----------------------------------------------------------------------------------------------- joints

def unity_points(o):
    return [bm.to_u(v.co) for v in o.data.vertices]


def _components(P, y, band, cell):
    """Cross-section of the dense point cloud P (N x 3, Unity) at height y: connected groups of occupied cells in the
    x-z plane. Returns [(cells set, point indices, centre x, centre z)]."""
    import numpy as np
    idx = np.nonzero(np.abs(P[:, 1] - y) < band)[0]
    if len(idx) == 0:
        return []
    cells = {}
    for i, (cx, cz) in zip(idx, np.floor(P[idx][:, [0, 2]] / cell).astype(int)):
        cells.setdefault((int(cx), int(cz)), []).append(int(i))
    seen, out = set(), []
    for start in cells:
        if start in seen:
            continue
        stack, group = [start], []
        seen.add(start)
        while stack:
            c = stack.pop()
            group.append(c)
            for dx in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    n = (c[0] + dx, c[1] + dz)
                    if n in cells and n not in seen:
                        seen.add(n)
                        stack.append(n)
        ids = [i for c in group for i in cells[c]]
        pts = P[ids]
        out.append((set(group), ids, float(pts[:, 0].mean()), float(pts[:, 2].mean()), {c: cells[c] for c in group}))
    return out


def find_joints(hi, lo, height):
    """Joints from the shape itself, so builds far from the standard one (a 2.3 m brute with arms hanging close to the
    body, a hunched runner) still rig. Arms are traced through cross-sections of the dense mesh: in each slice the
    x-z outline splits into separate loops (torso, arms, legs); an arm is the loop beside the body that continues from
    the slice above, from the armpit down to the fingertips. Returns joints, the reference rest pose and the low mesh's
    arm vertices per side."""
    import numpy as np
    from mathutils import kdtree
    k = height / 1.8
    ref = bm.Zombie("_ref", height).J
    P = np.array([tuple(bm.to_u(v.co)) for v in hi.data.vertices], dtype=np.float32)
    band, cell = 0.006 * k, 0.018 * k
    top = float(P[:, 1].max())

    def is_torso(c):
        cells = c[0]
        return any(abs(x * cell + cell / 2) < 0.04 * k for x, _ in cells)

    arm_ids, arm_top = {"L": set(), "R": set()}, {}
    for side, s in (("L", -1), ("R", 1)):
        # Seed: the height between 50% and 75% where the biggest loop wholly on this side, apart from the torso, is.
        best = None
        for y in np.arange(0.5 * height, 0.75 * height, 0.01 * k):
            for c in _components(P, float(y), band, cell):
                if is_torso(c) or s * c[2] < 0.1 * k:
                    continue
                if best is None or len(c[1]) > len(best[1][1]):
                    best = (float(y), c)
        if best is None:
            raise RuntimeError(f"Could not find the {side} arm: are the arms clear of the body?")
        y0, c0 = best
        arm_ids[side].update(c0[1])
        arm_top[side] = (y0, c0)
        for step in (0.008 * k, -0.008 * k):
            prev, y = c0, y0 + step
            while 0.1 * height < y < top:
                grown = {(a + dx, b + dz) for a, b in prev[0] for dx in (-1, 0, 1) for dz in (-1, 0, 1)}
                nxt = [c for c in _components(P, y, band, cell) if c[0] & grown]
                if not nxt:
                    break  # past the fingertips
                c = max(nxt, key=lambda c: len(c[0] & grown))
                if is_torso(c) or len(c[0]) > 3 * len(prev[0]) + 4:
                    if step > 0 or y < y0 - 0.55 * k:
                        break  # merged into the body (armpit), or far enough down to be past the hand
                    # Going down, the forearm or hand touches a hip, holster or thigh: keep following just the arm's
                    # own footprint through the merge.
                    keep = c[0] & grown
                    if not keep:
                        break
                    ids = [i for cl in keep for i in c[4][cl]]
                    pts = P[ids]
                    c = (keep, ids, float(pts[:, 0].mean()), float(pts[:, 2].mean()), {cl: c[4][cl] for cl in keep})
                arm_ids[side].update(c[1])
                if step > 0:
                    arm_top[side] = (y, c)
                prev, y = c, y + step

    J = {}
    # Legs split below the crotch: the first height going up where the centre line has surface.
    crotch = 0.45 * height
    for y in np.arange(0.25 * height, 0.65 * height, 0.005 * k):
        m = (np.abs(P[:, 1] - y) < band) & (np.abs(P[:, 0]) < 0.02 * k)
        if m.any():
            crotch = float(y)
            break
    # Shoulders: the widest slice between the top of the traced arms and the head (deltoids or shoulder pads).
    armpit = max(arm_top[sd][0] for sd in arm_top)
    sh_y, widest = armpit + 0.12 * k, 0.0
    for y in np.arange(armpit, top - 0.3 * k, 0.01 * k):
        m = np.abs(P[:, 1] - y) < band
        if m.any():
            w = float(np.abs(P[m, 0]).max())
            if w > widest:
                sh_y, widest = float(y), w
    sh_y = min(max(sh_y, armpit + 0.05 * k), top - 0.3 * k)
    hips_y = crotch + 0.08 * k

    def torso_z(y):
        m = (np.abs(P[:, 1] - y) < band * 2) & (np.abs(P[:, 0]) < 0.08 * k)
        return float((P[m, 2].min() + P[m, 2].max()) / 2) if m.any() else 0.0

    for name, f in (("hips", 0.0), ("spine", 0.36), ("chest", 0.72), ("uchest", 1.0)):
        y = hips_y + (sh_y - hips_y) * f
        J[name] = Vector((0.0, y, torso_z(y)))
    J["head"] = Vector((0.0, sh_y + 0.12 * k, torso_z(sh_y + 0.12 * k)))
    J["head_top"] = Vector((0.0, top, J["head"].z))

    arm_all = arm_ids["L"] | arm_ids["R"]
    body = np.ones(len(P), dtype=bool)
    body[list(arm_all)] = False
    for side, s in (("L", -1), ("R", 1)):
        def leg_at(y):
            m = body & (np.abs(P[:, 1] - y) < band * 2) & (s * P[:, 0] > 0.01 * k)
            q = P[m]
            return Vector((float((q[:, 0].min() + q[:, 0].max()) / 2), y, float((q[:, 2].min() + q[:, 2].max()) / 2)))
        ank_y = 0.09 * k
        hip_y = crotch + 0.03 * k
        J["hip" + side] = leg_at(hip_y - 0.03 * k)
        J["hip" + side].y = hip_y
        J["knee" + side] = leg_at((hip_y + ank_y) / 2)
        J["ankle" + side] = leg_at(ank_y)
        m = body & (P[:, 1] < 0.12 * k) & (s * P[:, 0] > 0.01 * k)
        J["toe" + side] = Vector((J["ankle" + side].x, 0.02 * k, float(P[m, 2].max()) - 0.03 * k))

        ty, tc = arm_top[side]
        J["shoulder" + side] = Vector((tc[2] * 0.85, sh_y, J["uchest"].z))
        ap = P[sorted(arm_ids[side])]
        sh = np.array(tuple(J["shoulder" + side]), dtype=np.float32)
        d = np.linalg.norm(ap - sh, axis=1)
        tip = ap[int(d.argmax())]
        axis = tip - sh
        length = float(np.linalg.norm(axis))
        axis /= length
        t = (ap - sh) @ axis / length

        def along(t0, t1):
            m = (t >= t0) & (t <= t1)
            return Vector(tuple(ap[m].mean(axis=0))) if m.any() else Vector(tuple(sh + axis * length * (t0 + t1) / 2))
        J["elbow" + side] = along(0.42, 0.48)
        J["wrist" + side] = along(0.76, 0.8)
        J["hand" + side] = along(0.9, 0.94)

    # Low-poly arm vertices: those whose nearest dense point is on an arm.
    tree = kdtree.KDTree(len(P))
    for i, p in enumerate(P):
        tree.insert(tuple(p), i)
    tree.balance()
    arms = {"L": set(), "R": set()}
    for v in lo.data.vertices:
        _, i, _ = tree.find(tuple(bm.to_u(v.co)))
        for side in ("L", "R"):
            if i in arm_ids[side]:
                arms[side].add(v.index)
    return J, ref, arms


def weight(o, J, arms, height):
    """Nearest-bone weights (blended with the parent or child near joints, as build_models.weight_by_distance), but
    the arms found beside the body only take their own arm's bones and the body never takes forearm or hand bones,
    so a hand hanging by the thigh doesn't drag the leg (or the other way round)."""
    k = height / 1.8
    segs = {b: (bm.to_b(J[a]), bm.to_b(J[t])) for b, _, a, t in bm.ZM_BONES}
    groups = {b: o.vertex_groups.new(name=b) for b in segs}
    arm_side = {}
    for side, ids in arms.items():
        for i in ids:
            arm_side[i] = side
    body_bones = [b for b in segs if not b.startswith(("LowerArm", "Hand"))]
    side_bones = {side: ["UpperArm." + side, "LowerArm." + side, "Hand." + side] for side in ("L", "R")}

    def dist(b, p):
        a, t = segs[b]
        ab = t - a
        u = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
        return (a + ab * u - p).length

    for v in o.data.vertices:
        p = v.co
        side = arm_side.get(v.index)
        if not side:
            # Far out beside the legs (fingertips and claws the trace lost): still that side's arm.
            u = bm.to_u(p)
            for sd in ("L", "R"):
                hx = J["hip" + sd].x
                if u.x * hx > 0 and abs(u.x) > abs(hx) + 0.13 * k and 0.45 * k < u.y < 1.3 * k:
                    side = sd
        if side:
            allowed = side_bones[side]
        else:
            u = bm.to_u(p)
            allowed = [b for b in body_bones if not b.startswith("UpperArm")]
            for sd in ("L", "R"):  # the upper arm where it joins the body, or a sleeve the arm scan missed
                if u.y > 1.25 * k or (u.x * J["elbow" + sd].x > 0 and abs(u.x) > abs(J["elbow" + sd].x) - 0.06 * k):
                    allowed.append("UpperArm." + sd)
        b0 = min(allowed, key=lambda b: dist(b, p))
        d0 = max(dist(b0, p), 1e-4)
        neigh = [n for n in ([bm.ZM_PARENT[b0]] if bm.ZM_PARENT[b0] else []) + bm.ZM_CHILDREN[b0] if n in allowed]
        best = min(((n, dist(n, p)) for n in neigh), key=lambda x: x[1], default=None)
        if best is None or best[1] > d0 * 2.2:
            groups[b0].add([v.index], 1.0, 'REPLACE')
            continue
        w0 = 1.0 / d0 ** 4
        w1 = 1.0 / max(best[1], 1e-4) ** 4 * max(0.0, min(1.0, (2.2 - best[1] / d0) / 1.2))
        groups[b0].add([v.index], w0 / (w0 + w1), 'REPLACE')
        if w1 > 0:
            groups[best[0]].add([v.index], w1 / (w0 + w1), 'REPLACE')


def smooth_shoulders(o, J, height):
    """Shoulder weights by position along the upper arm: Chest behind the joint fading to UpperArm past it, so the
    vest and sleeve bend together instead of tearing where the traced arm meets the body. Then a few smoothing passes
    over the arm groups. Only vertices that follow the chest, neck or upper arm are touched."""
    k = height / 1.8
    names = {g.index: g.name for g in o.vertex_groups}
    for side in ("L", "R"):
        S = bm.to_b(J["shoulder" + side])
        axis = (bm.to_b(J["elbow" + side]) - S).normalized()
        ua, chest = o.vertex_groups["UpperArm." + side], o.vertex_groups["Chest"]
        for v in o.data.vertices:
            if (v.co - S).length > 0.22 * k or not v.groups:
                continue
            g = max(v.groups, key=lambda g: g.weight)
            if names[g.group] not in ("Chest", "Neck", "Spine", "UpperArm." + side):
                continue
            t = (v.co - S).dot(axis)
            w = max(0.0, min(1.0, (t + 0.05 * k) / (0.15 * k)))
            w = w * w * (3 - 2 * w)
            for gg in list(v.groups):
                o.vertex_groups[gg.group].remove([v.index])
            if w > 0:
                ua.add([v.index], w, 'REPLACE')
            if w < 1:
                chest.add([v.index], 1 - w, 'REPLACE')
    select_only(o)
    for name in ("UpperArm.L", "UpperArm.R", "Chest"):
        o.vertex_groups.active_index = o.vertex_groups[name].index
        bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
        bpy.ops.object.vertex_group_smooth(group_select_mode='ACTIVE', factor=0.5, repeat=3)
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)


def cut_bridges(o):
    """Generated meshes sometimes fuse a hand to the thigh or a holster. Faces joining a vertex that follows an arm to
    one that follows the legs or hips would stretch like a sheet once the arm moves: delete them."""
    names = {g.index: g.name for g in o.vertex_groups}

    def kind(v):
        if not v.groups:
            return None
        g = max(v.groups, key=lambda g: g.weight)
        n = names[g.group]
        if n.startswith(("UpperArm", "LowerArm", "Hand")):
            return "arm"
        if n.startswith(("UpperLeg", "LowerLeg", "Foot")) or n == "Hips":
            return "leg"
        return None

    kinds = [kind(v) for v in o.data.vertices]
    bmsh = bmesh.new()
    bmsh.from_mesh(o.data)
    bad = [f for f in bmsh.faces if {kinds[v.index] for v in f.verts} >= {"arm", "leg"}]
    bmesh.ops.delete(bmsh, geom=bad, context='FACES')
    bmsh.to_mesh(o.data)
    bmsh.free()
    o.data.update()
    print(f"[bridges] removed {len(bad)} faces joining arms to legs")


def bone_segments(J):
    return [(b, bm.to_b(J[a]), bm.to_b(J[t])) for b, _, a, t in bm.ZM_BONES]


def swing_arms(o, J, ref, move_shoulders=False):
    """Linear-blend the arm chain from the scanned A-pose to the zombie rest pose (or the player's hold; with
    move_shoulders the shoulder joints also move to ref's, reaching forward). Returns the new joints."""
    new = {k: v.copy() for k, v in J.items()}
    if move_shoulders:
        for side in ("L", "R"):
            new["shoulder" + side] = Vector(ref["shoulder" + side])
    rot = {}
    for side in ("L", "R"):
        chain = [("UpperArm." + side, "shoulder", "elbow"), ("LowerArm." + side, "elbow", "wrist"),
                 ("Hand." + side, "wrist", "hand")]
        for b, a, t in chain:
            d0 = (J[t + side] - J[a + side]).normalized()
            d1 = (Vector(ref[t + side]) - Vector(ref[a + side])).normalized()
            q = d0.rotation_difference(d1)
            new[t + side] = new[a + side] + q @ (J[t + side] - J[a + side])
            rot[b] = (q, J[a + side], new[a + side])
    idx = {g.index: g.name for g in o.vertex_groups}
    for v in o.data.vertices:
        p = bm.to_u(v.co)
        acc, wsum = Vector(), 0.0
        for g in v.groups:
            name = idx[g.group]
            if name in rot:
                q, a0, a1 = rot[name]
                acc += (a1 + q @ (p - a0)) * g.weight
            else:
                acc += p * g.weight
            wsum += g.weight
        if wsum > 0:
            v.co = bm.to_b(acc / wsum)
    o.data.update()
    return new


def rig(o, J, name, height):
    ad = bpy.data.armatures.new(name + "_rig")
    arm = bpy.data.objects.new(name, ad)
    bpy.context.scene.collection.objects.link(arm)
    select_only(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    for b, parent, a, t in bm.ZM_BONES:
        eb = ad.edit_bones.new(b)
        eb.head = bm.to_b(J[a])
        eb.tail = bm.to_b(J[t])
        eb.roll = 0.0
        if parent:
            eb.parent = ad.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    o.name = "Body"
    o.parent = arm
    mod = o.modifiers.new("rig", 'ARMATURE')
    mod.object = arm
    arm["zm_k"] = height / 1.8
    # Head hurtbox marker for the game (Enemy.FitHeadToModel): an empty under the Head bone at the centre of the
    # vertices that mostly follow the head, scaled to their largest extent.
    # The head: the top 0.3 m (scaled) of the model, within a head's reach of its highest point.
    kk = height / 1.8
    us = [bm.to_u(v.co) for v in o.data.vertices]
    peak = max(us, key=lambda u: u.y)
    pts = [o.data.vertices[i].co.copy() for i, u in enumerate(us)
           if u.y > peak.y - 0.3 * kk and abs(u.x - peak.x) < 0.16 * kk and abs(u.z - peak.z) < 0.18 * kk]
    if pts:
        lo_c = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi_c = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        size = max(hi_c - lo_c)
        mk = bpy.data.objects.new("HeadMarker", None)
        mk.empty_display_size = 0.5
        bpy.context.scene.collection.objects.link(mk)
        mk.parent = arm
        mk.parent_type = 'BONE'
        mk.parent_bone = "Head"
        bpy.context.view_layer.update()
        mk.matrix_world = Matrix.Translation((lo_c + hi_c) / 2) @ Matrix.Scale(size, 4)
        print(f"[head] marker at {tuple(round(c, 3) for c in bm.to_u((lo_c + hi_c) / 2))}, size {size:.3f} m")
    return arm


# ----------------------------------------------------------------------------------------------- player

def two_bone(S, W, a, b, pole):
    """Elbow for a shoulder S reaching W with upper length a and forearm b, bending toward pole. Returns (elbow, W)."""
    d = W - S
    dist = min(d.length, (a + b) * 0.98)
    u = d.normalized()
    W = S + u * dist
    x = (a * a - b * b + dist * dist) / (2 * dist)
    h = math.sqrt(max(a * a - x * x, 0.0))
    perp = pole - u * pole.dot(u)
    return S + u * x + perp.normalized() * h, W


# Teammates hold their weapon at low ready: angled down HOLD_PITCH degrees and turned HOLD_YAW degrees to their left,
# stock up by the right shoulder, muzzle low across the body (RemotePlayerProxy.HoldPitch / HoldYaw).
HOLD_YAW = 30.0
HOLD_PITCH = 35.0
# Where the hands hold a rifle, in weapon model space (weapon_* models put the pistol grip just below the origin).
GRIP = Vector((-0.01, -0.124, 0.006))  # measured: puts the right glove around the Halberd grip


HOLD_TWIST = 35.0  # the upper body turns right this much (bladed stance), bringing the left shoulder forward


def twist_upper(o, J):
    """Turns the chest, arms and (half) the spine HOLD_TWIST degrees to the right about the spine's vertical axis,
    by their skin weights; the neck and head stay facing forward. Returns the moved joints."""
    t = math.radians(HOLD_TWIST)
    c, sn = math.cos(t), math.sin(t)
    ax = J["chest"]

    def turn(p, f):
        if f <= 0:
            return p
        x, z = p.x - ax.x, p.z - ax.z
        q = Vector((ax.x + x * c + z * sn, p.y, ax.z - x * sn + z * c))
        return p.lerp(q, f)

    idx = {g.index: g.name for g in o.vertex_groups}
    for v in o.data.vertices:
        f = 0.0
        for g in v.groups:
            n = idx[g.group]
            if n == "Chest" or n.startswith(("UpperArm", "LowerArm", "Hand")):
                f += g.weight
            elif n == "Spine":
                f += 0.5 * g.weight
        if f > 0:
            v.co = bm.to_b(turn(bm.to_u(v.co), min(f, 1.0)))
    o.data.update()
    new = {k: v.copy() for k, v in J.items()}
    for side in ("L", "R"):
        for j in ("shoulder", "elbow", "wrist", "hand"):
            new[j + side] = turn(J[j + side], 1.0)
    return new


def hold_basis():
    """The held weapon's right, up and forward axes in character (Unity) space."""
    yaw, pitch = math.radians(HOLD_YAW), math.radians(HOLD_PITCH)
    d = Vector((-math.sin(yaw) * math.cos(pitch), -math.sin(pitch), math.cos(yaw) * math.cos(pitch)))
    r = Vector((math.cos(yaw), 0.0, math.sin(yaw)))
    u = d.cross(r)  # Unity's Cross(forward, right) is up
    return r, u, d


def hold_pose(J, height):
    """Arm joints (Unity space) for the low ready: right palm on the pistol grip in front of the chest, left palm on
    the handguard as far forward as the arm reaches. Returns the target joints for swing_arms and the weapon origin
    (WeaponMount, where the game hangs the held weapon)."""
    k = height / 1.8
    r, u, d = hold_basis()
    palm_r = Vector((0.05, 1.12, 0.24)) * k
    ref = {}
    lengths = {}
    # Shoulders reach forward with the arms (protraction), the left one more.
    reach = {"L": Vector((0.03, -0.01, 0.09)) * k, "R": Vector((-0.01, 0.0, 0.03)) * k}
    shoulder = {side: J["shoulder" + side] + reach[side] for side in ("L", "R")}
    for side in ("L", "R"):
        S = shoulder[side]
        lengths[side] = ((J["elbow" + side] - J["shoulder" + side]).length, (J["wrist" + side] - J["elbow" + side]).length,
                         (J["hand" + side] - J["wrist" + side]).length)
    # Left palm: slides forward along the handguard (just under the bore) until the arm is almost straight.
    a, b, h = lengths["L"]
    along_l = (r + d * 0.4 + u * 0.2).normalized()  # fingers wrap under the handguard toward the right
    under = u * (GRIP.y * -1 + 0.015) * k  # from the grip up to the handguard (the glove wraps around it)
    dist = 0.12
    for i in range(60):
        t = 0.12 + i * 0.005
        w = palm_r + d * t + under - along_l * h
        if (w - shoulder["L"]).length > (a + b) * 0.95:
            break
        dist = t
    palm_l = palm_r + d * dist + under
    for side, s, palm, along in (("L", -1, palm_l, along_l), ("R", 1, palm_r, (d - u * 0.8).normalized())):
        S = shoulder[side]
        a, b, h = lengths[side]
        E, W = two_bone(S, palm - along * h, a, b, Vector((s * 0.5, -1.0, -0.3)))
        print(f"[hold] {side}: palm {tuple(round(c, 3) for c in palm)}, miss {((W + along * h) - palm).length:.3f}")
        ref["shoulder" + side] = S
        ref["elbow" + side] = E
        ref["wrist" + side] = W
        ref["hand" + side] = W + along * h
    print(f"[hold] left palm {dist:.3f} m ahead of the grip")
    mount = palm_r - (r * GRIP.x + u * GRIP.y + d * GRIP.z)
    return ref, mount


def add_mount(arm, mount):
    """WeaponMount: an empty under the Chest bone at the held weapon's origin (the game hangs it there, turned by HOLD_YAW / HOLD_PITCH)."""
    mk = bpy.data.objects.new("WeaponMount", None)
    mk.empty_display_size = 0.1
    bpy.context.scene.collection.objects.link(mk)
    mk.parent = arm
    mk.parent_type = 'BONE'
    mk.parent_bone = "Chest"
    bpy.context.view_layer.update()
    mk.matrix_world = Matrix.Translation(bm.to_b(mount))
    print(f"[mount] weapon mount at {tuple(round(c, 3) for c in mount)}")


# ----------------------------------------------------------------------------------------------- preview

def preview(arm, out_dir, albedo):
    """Textured rest pose front / side / back plus a walk and attack frame: <name>_generated.png."""
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.show_cavity = True
    body = next(c for c in arm.children if c.type == 'MESH')
    mat = body.data.materials[0]
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = albedo
    mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    fns = {n: fn for n, _, fn, _ in bm.ZM_CLIPS}
    k = arm["zm_k"]
    temp = []
    views = [(0, None), (-90, None), (180, None), (-35, ("Walk", 0.3)), (-35, ("Attack", 0.56))]
    if not fns or not arm.animation_data:  # players have no clips: rest pose from more angles
        views = [(0, None), (-90, None), (180, None), (-35, None), (35, None)]
    for i, (yaw, clip) in enumerate(views):
        a = arm.copy()
        a.data = arm.data
        a.animation_data_clear()
        scene.collection.objects.link(a)
        b = body.copy()
        b.data = body.data
        b.parent = a
        b.modifiers["rig"].object = a
        scene.collection.objects.link(b)
        for pb in a.pose.bones:
            pb.rotation_mode = 'QUATERNION'
        if clip:
            bm.apply_pose(a, *fns[clip[0]](clip[1]))
        a.location = (i * 1.1 * k, 0, 0)
        a.rotation_euler = (0, 0, math.radians(yaw))
        temp += [a, b]
    arm.hide_render = body.hide_render = True
    bpy.ops.object.camera_add()
    cam = bpy.context.active_object
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 5 * 1.1 * k
    cam.location = (2 * 1.1 * k, -10, 0.9 * k)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam
    scene.render.resolution_x = 2000
    scene.render.resolution_y = 760
    path = os.path.join(out_dir, arm.name + "_generated.png")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in temp:
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    arm.hide_render = body.hide_render = False
    mat.node_tree.nodes.remove(tex)
    return path


def main():
    glb = arg("--glb")
    name = arg("--name")
    if not glb or not name:
        raise SystemExit("usage: -- --glb file.glb --name zm_standard [--height 1.8] [--tris 12000] [--tex 2048]")
    height = arg("--height", 1.8, float)
    tris = arg("--tris", 12000, int)
    size = arg("--tex", 2048, int)
    gain = arg("--brighten", 1.0, float)
    out_dir = arg("--preview")

    hi = import_glb(os.path.abspath(glb), height)
    lo = make_low(hi, tris)
    albedo, normal = bake(hi, lo, size, name)
    brighten(albedo, gain)

    J, ref, arms = find_joints(hi, lo, height)
    bpy.data.objects.remove(hi, do_unlink=True)
    print("[joints] arm vertices L/R:", len(arms["L"]), len(arms["R"]))
    weight(lo, J, arms, height)
    cut_bridges(lo)
    player = name.startswith("player")
    if player:
        smooth_shoulders(lo, J, height)
        J = twist_upper(lo, J)
    if player:  # teammates: arms posed holding a weapon, no clips (RemotePlayerProxy poses the bones itself)
        ref, mount = hold_pose(J, height)
    J = swing_arms(lo, J, ref, move_shoulders=player)
    arm = rig(lo, J, name, height)
    if player:
        add_mount(arm, mount)
        actions = []
    else:
        actions = bm.make_actions(arm)

    os.makedirs(TEX_OUT, exist_ok=True)
    for img in (albedo, normal):
        img.filepath_raw = os.path.join(TEX_OUT, img.name + ".png")
        img.file_format = 'PNG'
        img.save()
        print("[texture]", img.filepath_raw)
    print("[export]", bm.export_zombie(arm), len(lo.data.polygons), "faces,", len(actions), "clips")
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)
        print("[preview]", preview(arm, os.path.abspath(out_dir), albedo))


if __name__ == "__main__":
    main()
