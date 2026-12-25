"""Tailored relief for the four v0.1.7 infected. Run in Blender 5.2.
Pass -- <directory of original FBXs> <output directory>. See README.md.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector, geometry
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models as models
import character_motion

# Orthographic fitting guides (640 units across, origin at upper left).
WIDTH = dict(zm_standard=.78, zm_lean=.64, zm_stalker=.76, zm_plated=1.5)
INK, IRON, STEEL, SILVER, BRASS, LEATHER, KHAKI, THREAD, CLOT, SCAR, BONE, IRIS, GLASS, BLUE, RUST, PAINT = range(16)
GLOW = 16


def make_palette(folder):
    """One shared Blender material atlas. Keep generous gutters for Unity mipmaps."""
    import numpy as np
    colors = ['100f14','25272b','494f50','99a2a0','b28a52','443528','796344','b8a17c',
              '593038','92655d','d5bf99','d4b872','112431','5b949f','874326','db953e']
    img = bpy.data.images.new('character_trim', width=512, height=512, alpha=False, float_buffer=True)
    rng = np.random.default_rng(27)
    rgba = np.ones((512,512,4), dtype=np.float32)
    y,x = np.indices((128,128))
    for i, color in enumerate(colors):
        a,b = i//4*128,i%4*128
        base = np.array(list(bytes.fromhex(color)))/255
        grain = rng.normal(0,.08,(128,128)) + .05*np.sin(.26*x+.17*y)
        if i in (5,6,7):
            grain += .1*np.sin(1.57*x)*np.sin(1.57*y)
        if i in (1,2,3,4,14,15):
            grain += rng.normal(0,.06,(128,1))
            grain[rng.random((128,128))<.023] += .5
        if i==GLASS:
            grain = .45*np.cos(.05*y+.014*x)+1.7*np.exp(-((y+x*.26-104)/9)**2)
        rgba[a:a+128,b:b+128,:3] = np.clip(base*(1+grain[...,None]),0,1)**2.2
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = os.path.join(folder,'character_trim_albedo.png')
    img.file_format = 'PNG'
    img.save()


class Relief:
    """Project fitted strips and convex patches onto the rest mesh, transferring its skin weights."""
    def __init__(self, body, width):
        self.body = body
        self.mesh = body.data
        self.scale = width/640
        self.top = max(v.co.z for v in self.mesh.vertices)+32*self.scale
        self.tree = BVHTree.FromPolygons([v.co for v in self.mesh.vertices],
                                        [p.vertices[:] for p in self.mesh.polygons], all_triangles=True)
        self.points, self.weights, self.faces, self.uv, self.slots = [], [], [], [], []

    def vertex(self, x, y, lift, u, v, color):
        loc, _, face, _ = self.tree.ray_cast(Vector(((x-320)*self.scale,-2,self.top-y*self.scale)), (0,1,0))
        if loc is None:
            return None
        tri = [self.mesh.vertices[i] for i in self.mesh.polygons[face].vertices]
        bary = geometry.barycentric_transform(loc, *(p.co for p in tri), Vector((1,0,0)), Vector((0,1,0)), Vector((0,0,1)))
        weights = {}
        for p,w in zip(tri,bary):
            for g in p.groups:
                weights[g.group] = weights.get(g.group,0)+g.weight*max(0,w)
        weights = sorted(weights.items(),key=lambda t:-t[1])[:4]
        total = sum(w for _,w in weights)
        self.weights.append([(i,w/total) for i,w in weights if w>0])
        loc.y -= self.scale*lift
        self.points.append(loc)
        tile = color%16
        self.uv.append(((tile%4+.16+.68*u)/4,(tile//4+.16+.68*v)/4))
        return len(self.points)-1

    def connect(self, prev, row, color):
        if not prev:
            return
        for i in range(1,len(row)):
            face = [prev[i-1],prev[i],row[i],row[i-1]]
            if None in face:
                continue
            a,b,c,d = [self.points[j] for j in face]
            if max(abs(a.y-c.y),abs(b.y-d.y)) > self.scale*29:
                continue  # don't bridge gaps between the hood and face, or between limbs
            if (b-a).cross(c-a).y > 0:
                face.reverse()
            self.faces.append(face)
            self.slots.append(int(color==GLOW))

    def strip(self, path, width, color, lift=1, crown=.6, step=5):
        path = [Vector(p) for p in path]
        pts = []
        for a,b in zip(path,path[1:]):
            count = math.ceil((b-a).length/step)
            pts.extend(a.lerp(b,j/count) for j in range(count))
        pts.append(path[-1])
        prev = None
        for j,p in enumerate(pts):
            axis = (pts[min(j+1,len(pts)-1)]-pts[max(j-1,0)]).normalized()
            side = Vector((-axis.y,axis.x))
            row = []
            for k in (-1,0,1):
                q = p+side*(width*.5*k)
                row.append(self.vertex(q.x,q.y,lift+crown*(1-abs(k)),j/(len(pts)-1),(k+1)/2,color))
            self.connect(prev,row,color)
            prev = row

    def patch(self,x,y,w,h,color,lift=1,depth=1,angle=0,power=1,n=16):
        prev = None
        rings = max(3, math.ceil(max(w,h)/12))
        for j in range(rings+1):
            r = max(.001,j/rings)
            row = []
            for i in range(n):
                a = math.tau*i/n
                u,v = [math.copysign(abs(t)**power,t)*r for t in (math.cos(a),math.sin(a))]
                px,py = w*u*.5,h*v*.5
                row.append(self.vertex(x+px*math.cos(angle)-py*math.sin(angle),
                                       y+py*math.cos(angle)+px*math.sin(angle),
                                       lift+depth*(1-r**6),.5+u/2,.5-v/2,color))
            row.append(row[0])
            self.connect(prev,row,color)
            prev = row

    def finish(self):
        me = bpy.data.meshes.new("Trim")
        me.from_pydata(self.points, [], self.faces)
        me.update()
        obj = bpy.data.objects.new("Trim",me)
        bpy.context.scene.collection.objects.link(obj)
        for mat in ["T_character_trim","G_9E3608"][:max(self.slots)+1]:
            me.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
        uv = me.uv_layers.new(name=self.mesh.uv_layers.active.name)
        for p,slot in zip(me.polygons,self.slots):
            p.material_index = slot
            p.use_smooth = True
            for i in p.loop_indices:
                uv.data[i].uv = self.uv[me.loops[i].vertex_index]
        groups = [obj.vertex_groups.new(name=g.name) for g in self.body.vertex_groups]
        for i,weights in enumerate(self.weights):
            for group,w in weights:
                groups[group].add([i],w,'REPLACE')
        bpy.ops.object.select_all(action='DESELECT')
        self.body.select_set(True)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = self.body
        bpy.ops.object.join()
        print(self.body.parent.name, len(self.points),'trim vertices',len(self.faces),'quads')


def eye(d,x,y,s,size=1):
    tilt = -.21*s
    def lens(w,h,mat,lift,depth):
        d.patch(x,y,w*size,h*size,mat,lift,depth,tilt,1.28)
    lens(28,12,CLOT,.7,1.3)
    lens(23,9,BONE,2,1.6)
    d.patch(x,y,8*size,9*size,CLOT,3.7,.6)
    d.patch(x,y,5*size,6*size,GLOW,4.4,.5)
    d.patch(x,y,2*size,4*size,INK,5,.4,n=8)
    d.strip([(x-14*s,y+6),(x-6*s,y+8),(x+5*s,y+6),(x+14*s,y+1)],1.15,SCAR)
    for path in [[(9,6),(13,14),(11,21),(16,29),(14,37)],
                 [(11,21),(6,25),(5,30)],[(14,1),(21,4),(25,1)]]:
        d.strip([(x+a*s,y+b) for a,b in path],.85,SCAR,.48,.08)


def studs(d,points,r):
    for x,y in points:
        d.patch(x,y,r,r,INK,.9,1,n=10)
        d.patch(x,y,r*.76,r*.76,STEEL,2,1.6,n=8)
        d.patch(x,y,r*.37,r*.36,IRON,3.7,.2,n=6)
        d.strip([(x-r*.25,y-r*.26),(x+r*.17,y-r*.3)],1,SILVER,3.4,.3)


def zm_standard(d):
    for s in (-1,1):
        eye(d,319+s*30,170,s)
    d.strip([(298,226),(309,223),(319,225),(326,223),(341,226)],1.6,CLOT)
    d.strip([(337,226),(336,237),(332,245),(332,250)],2,CLOT)
    # Torn cheek closed by staples and a worn utility shirt.
    d.strip([(271,182),(282,196),(283,203),(295,218),(296,228)],2.1,CLOT)
    for x,y in [(279,192),(284,203),(291,214)]:
        d.strip([(x-4,y+3),(x+5,y-3)],1.1,STEEL,2,.8)
    for x,y in [(242,441),(403,441),(315,433),(311,491),(316,550),(318,611)]:
        d.patch(x,y,13,13,LEATHER,1,1)
        d.patch(x,y,10,10,KHAKI,2.4,1)
        for s in (-1,1):
            d.patch(x+2*s,y,2,2,INK,3.6,.2,n=6)
    for start,end in [((217,416),(269,414)),((374,414),(459,413)),((306,431),(310,617))]:
        a,b = Vector(start),Vector(end)
        for j in range(int((b-a).length/7)):
            t = a+(b-a).normalized()*7*j
            d.strip([t,t+(b-a).normalized()*3.7],1.2,THREAD,.9,.2)
    d.patch(404,384,67,20,LEATHER,2,1,.05,.28)
    for x in (379,430):
        d.patch(x,384,5,5,BRASS,3.5,.8,n=8)
    for i in range(4):
        d.strip([(389+9*i,378),(394+9*i,390)],3,KHAKI,3.6,.6)


def zm_lean(d):
    for s in (-1,1):
        eye(d,322+s*34,144,s,1.05)
        d.strip([(321+s*23,199),(321+s*29,208),(321+s*31,230),(321+s*24,255)],2,CLOT)
    rng = random.Random(107)
    for s in (-1,1):
        for i in range(-3,4):
            x = 322+i*6.5
            y = (208 if s==-1 else 253)+s*abs(i)*.85
            h = rng.uniform(7,12)
            d.patch(x,y,6.2,h,THREAD,1,1.8,i*.08,.57,10)
            d.patch(x,y-s,4.6,h*.69,BONE,3,.7,i*.08,.58,10)
    # Branching discolouration and frayed jersey piping.
    for s in (-1,1):
        for j in range(3):
            p = Vector((321+s*(66+j*10),249+j*10))
            path = [p]
            for i in range(7):
                path.append(path[-1]+Vector((s*rng.uniform(1,11),rng.uniform(4,10))))
            d.strip(path,1,SCAR,.5,.12)
        for i in range(9):
            x = 322+s*(25+i*4.5)
            y = 348-i*7
            d.strip([(x,y),(x+s*2,y-4)],1.5,SCAR)
    for x,y in [(223,431),(236,452),(257,467),(272,479),(310,455),(422,452)]:
        d.strip([(x,y),(x-3,y+9),(x+1,y+20)],1.8,CLOT)


def zm_stalker(d):
    # Hand-laced hood, loose threads, asymmetric fastener, two glints deep inside.
    for s in (-1,1):
        d.patch(319+s*15,203,12,3.8,GLOW,2,1,-.28*s,1.3)
        path = [(319+s*x,y) for x,y in [(7,118),(22,137),(39,159),(58,180),(72,210),(79,239),(72,263),(57,280)]]
        d.strip(path,5.5,LEATHER,1.6,1.3)
        for a,b in zip(path,path[1:]):
            for i in range(3):
                x,y = Vector(a).lerp(Vector(b),i/3)
                d.strip([(x-4,y+3*s),(x+4,y-3*s)],2,KHAKI,3.3,.6)
        for j in range(4):
            x=320+s*(117+j*18)
            y=277+j*13
            d.strip([(x,y),(x+9*s,y+22),(x+s*6,y+38),(x+14*s,y+62+j*5)],2,LEATHER)
    # Mended diagonal seam across the mantle.
    d.strip([(222,452),(242,480),(269,482),(301,461),(335,438),(364,423)],4,LEATHER,1.5,.7)
    for j in range(8):
        x,y = 267+j*12,482-j*7.8
        d.strip([(x-4,y-6),(x+4,y+6)],2.5,KHAKI,2.4,.8)


def zm_plated(d):
    # Broken helmet edge, steel fixings and abraded unit stripes.
    d.strip([(261,111),(278,93),(290,66),(303,54),(321,56),(333,83),(335,111),(325,125)],4,STEEL)
    d.patch(301,111,21,8,INK,2,1,.18)
    d.patch(302,111,8,5,GLOW,3.5,1,.18)
    for s in (-1,1):
        studs(d,[(320+s*x,y) for x,y in [(105,269),(141,314),(158,392),(135,480),(65,501),(27,500),(254,263),(294,284)]],13)
        for i in range(3):
            x = 320+s*(224+i*25)
            d.strip([(x,194-i*6),(x+s*31,248-i*4)],9,RUST,.9,.4)
            d.strip([(x,194-i*6),(x+s*18,225-i*5)],7,PAINT,1.4,.4)
        d.strip([(320+19*s,268),(320+81*s,272),(320+112*s,288)],3,STEEL)
        for j in range(5):
            d.strip([(320+s*(129-j*6),155+j*19),(320+s*(152-j*6),164+j*19)],2,IRON)
    rng = random.Random(30)
    for i in range(16):
        x,y = rng.choice((rng.uniform(180,279),rng.uniform(363,453))),rng.uniform(301,467)
        length = rng.uniform(4,24)
        d.strip([(x,y),(x+length*.6,y-length*.2),(x+length,y-length*.48)],.85,IRON,.5,.15)
        d.strip([(x,y+1.5),(x+length*.6,y-length*.2+1.5)],.68,SILVER,.85,.1)
    for path in [[(312,307),(296,314),(278,311),(249,320)],[(350,343),(375,355),(379,366),(406,373)],[(316,391),(282,418),(259,419),(244,439)]]:
        d.strip(path,2,IRON)
        d.strip([(x,y+1) for x,y in path],1,STEEL,1.4)


def repair_plated(body):
    """Replace disconnected trouser scraps bound to the hands with inset side panels."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(body.data)
    deform = bm.verts.layers.deform.active
    uv = bm.loops.layers.uv.active
    remaining = set(bm.verts)
    islands = []
    while remaining:
        stack = [remaining.pop()]
        part = []
        while stack:
            v = stack.pop()
            part.append(v)
            for edge in v.link_edges:
                other = edge.other_vert(v)
                if other in remaining:
                    remaining.remove(other)
                    stack.append(other)
        islands.append(part)
    if len(islands)!=7:
        raise ValueError('Unexpected Plated topology')
    scraps = [v for part in islands if len(part)<200 for v in part]
    bmesh.ops.delete(bm,geom=scraps,context='VERTS')
    body.data.materials.append(bpy.data.materials.new("T_character_trim"))
    # Trace the original cut along each outer thigh. All new vertices follow the leg.
    edges = [e for e in bm.edges if e.is_boundary and all(.42<v.co.z<1.25 and abs(v.co.x)>.32 for v in e.verts)]
    caps = bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
    panels = bmesh.ops.triangulate(bm,faces=caps)['faces']
    for f in panels:
        f.material_index = 1
        f.smooth = False
        for loop in f.loops:
            p = loop.vert.co
            loop[uv].uv = (.375+.18*p.y,.125+.17*(p.z-.85))
    for v in bm.verts:
        if not (.47<v.co.z<1.35 and .11<abs(v.co.x)<.55):
            continue
        weights = v[deform]
        leg = body.vertex_groups['UpperLeg.'+('L' if v.co.x>0 else 'R')].index
        hips = body.vertex_groups['Hips'].index
        if leg not in weights and hips not in weights:
            continue
        t = min(1,max(0,(1.24-v.co.z)/.35))
        total = weights.get(leg,0)+weights.get(hips,0)
        weights[leg] = total*t
        weights[hips] = total*(1-t)
    bm.to_mesh(body.data)
    bm.free()
    body.data.update()


def blend_shoulders(body, strength):
    """Keep high collars and pauldrons on the chest. Feather across the sleeve by mesh distance."""
    mesh = body.data
    groups = body.vertex_groups
    chest = groups['Chest'].index
    arms = [groups['UpperArm.'+s].index for s in 'LR']
    weights = [{g.group:g.weight for g in v.groups} for v in mesh.vertices]
    links = [[] for _ in weights]
    for e in mesh.edges:
        a,b = e.vertices
        links[a].append(b)
        links[b].append(a)
    for arm in arms:
        shoulder = body.parent.data.bones[groups[arm].name].head_local
        radius = abs(shoulder.x)
        field = {}
        for v,w in zip(mesh.vertices,weights):
            if not (arm in w or chest in w) or v.co.x*shoulder.x <= 0:
                continue
            height = v.co.z-shoulder.z
            if height < -.25*strength or abs(v.co.x)<.52*radius:
                continue
            t = min(1,max(0,(.065*strength-height)/(.19*strength)))
            u = min(1,max(0,(abs(v.co.x)/radius-.69)/.27))
            field[v.index] = w.get(arm,0)*t*t*(3-2*t)*u
        for _ in range(6):
            prev = field.copy()
            for i in field:
                adj = [prev[j] for j in links[i] if j in prev]
                if adj:
                    field[i] = .45*prev[i]+.55*sum(adj)/len(adj)
        for i,val in field.items():
            w = weights[i]
            total = w.get(chest,0)+w.get(arm,0)
            val = min(total,val)
            for k,f in [(arm,val),(chest,total-val)]:
                if f>1e-5:
                    groups[k].add([i],f,'REPLACE')
                elif k in w:
                    groups[k].remove([i])


def main():
    source, target = map(os.path.abspath,sys.argv[sys.argv.index('--')+1:])
    os.makedirs(target,exist_ok=True)
    models.OUT = target
    make_palette(target)
    for name,width in WIDTH.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(source,name+'.fbx'),anim_offset=0)
        arm = bpy.data.objects[name]
        body = bpy.data.objects['Body']
        if len(body.data.materials)!=1:
            raise ValueError('Use the original v0.1.7 FBXs as input')
        for action in bpy.data.actions:
            action.name = action.name.split('|')[-1]
        if arm.animation_data:
            arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.matrix_basis.identity()
        bpy.context.view_layer.update()
        if name=='zm_plated':
            repair_plated(body)
        if name in ('zm_plated','zm_standard','zm_stalker'):
            blend_shoulders(body,1.55 if name=='zm_plated' else 1)
        detail = Relief(body,width)
        globals()[name](detail)
        detail.finish()
        character_motion.animate(arm)
        models.export_zombie(arm)


if __name__ == '__main__':
    main()

