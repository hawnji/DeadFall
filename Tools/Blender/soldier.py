"""Build the DeadFall co-op soldier from scratch. Blender 5.2, metres, Unity axes.
blender -b --factory-startup -P Tools/Blender/soldier.py -- <output directory>
"""
import math
import os
import sys
from pathlib import Path

import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models as bm

V = Vector
X, Y, Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
HEAD, NECK, CHEST, SPINE, HIPS = 'Head','Neck','Chest','Spine','Hips'
CAMO, DRAB, CANVAS, WEB, RUBBER, BLACK, STEEL, SAND, GLASS, TRIM, PAINT, IVORY, BOOT, CLOTH, BRASS, EDGE = range(16)
COLORS = ['586049','535a46','826e4e','574d39','1c2020','303433','555b58','a48e67',
          'bd6829','272d2c','ec742c','ded4b9','403d32','414839','b7975d','798072']


def atlas(out):
    """A single matched set of swatches with fabric weave, grain, enamel wear and optical tint."""
    size = 512
    rng = np.random.default_rng(713)
    maps = [np.ones((4*size,4*size,4),np.float32) for _ in range(2)]
    y,x = np.indices((size,size),dtype=np.float32)
    u,v = x/size,y/size
    def noise(n):
        field = rng.normal(size=(n+1,n+1))
        a,b = (u*n).astype(int),(v*n).astype(int)
        fx,fy = u*n-a,v*n-b
        fx,fy = fx*fx*(3-2*fx),fy*fy*(3-2*fy)
        return ((1-fx)*field[a,b]+fx*field[a+1,b])*(1-fy)+((1-fx)*field[a,b+1]+fx*field[a+1,b+1])*fy
    for index,hexcode in enumerate(COLORS):
        base = np.array(list(bytes.fromhex(hexcode)))/255
        fine = rng.normal(0,1,x.shape)
        patina = noise(6)*.046+noise(19)*.038+noise(80)*.032
        weave = np.sin((x+y)*1.55)*np.cos((x-y)*.98)
        height = fine*.035
        dye = patina+fine*.05
        if index in (CAMO,DRAB,CANVAS,WEB,SAND,CLOTH):
            height += weave*.135+noise(32)*.055
            dye += weave*.067
            if index == CAMO:
                mask = noise(8)+.52*noise(21)+.24*noise(49)+.08*fine
                dye += np.select([mask<-.84,mask<-.23,mask>.92,mask>.44],[-.36,-.14,.23,.11])
            if index == WEB:
                dye += np.sin(y*.6)*.1
        elif index == GLASS:
            dye = -.46+.93*np.exp(-((v-.64+.1*u)/.22)**2)+.46*np.exp(-((v-.67+.14*u)/.026)**2)
            dye += .18*np.exp(-((u-.22)/.17)**2)-.29*np.cos(u*math.tau)
            height = fine*.001
        else:
            dye += np.where(noise(82)>1.8,.17,0)
            height += noise(24)*.023
        shade = np.clip(1.0+dye,.1,1.9)
        rgb = np.clip(base*shade[...,None],0,1)
        if index==GLASS:
            rgb[:,:,2] += .16*(1-v)
        dy,dx = np.gradient(height)
        normals = np.stack((-dx,-dy,np.ones_like(dx)),axis=2)
        normals /= np.linalg.norm(normals,axis=2,keepdims=True)
        a,b = (index//4)*size,(index%4)*size
        maps[0][a:a+size,b:b+size,:3] = rgb**2.2
        maps[1][a:a+size,b:b+size,:3] = normals*.5+.5
    for pixels,kind in zip(maps,['albedo','normal']):
        name = 'player_body_'+kind
        img = bpy.data.images.new(name,width=4*size,height=4*size,alpha=False,float_buffer=True)
        if kind=='normal':
            img.colorspace_settings.name = 'Non-Color'
        img.pixels.foreach_set(pixels.ravel())
        img.file_format = 'PNG'
        img.filepath_raw = str(out/(name+'.png'))
        img.save()
        bpy.data.images.remove(img)


class Suit:
    """Continuous cross sections and tapered, skinned sweeps. UV seams share geometry."""
    def __init__(self):
        self.lens = set()
        self.points,self.weights,self.faces,self.coords = [],[],[],[]

    def vertex(self,p,bone):
        self.points.append(bm.to_b(p))
        self.weights.append({bone:1} if isinstance(bone,str) else bone)
        return len(self.points)-1

    def face(self,indices,tile,uv):
        self.faces.append(indices)
        self.coords.append([((tile%4+.044+.912*u)/4,(tile//4+.044+.912*v)/4) for u,v in uv])

    def surface(self,rows,tile,closed=True,caps=True):
        if not closed:
            self.lens = getattr(self,"lens",set()) | {v for row in rows for v in row}
        n = len(rows[0])
        count = n if closed else n-1
        for j in range(1,len(rows)):
            lo,hi = rows[j-1],rows[j]
            for i in range(count):
                k = (i+1)%n
                u0,u1 = i/count,(i+1)/count
                v0,v1 = (j-1)/(len(rows)-1),j/(len(rows)-1)
                color = tile[j-1] if isinstance(tile,list) else tile
                self.face([lo[i],lo[k],hi[k],hi[i]],color,[(u0,v0),(u1,v0),(u1,v1),(u0,v1)])
        if closed and caps:
            for row,j in ((rows[0],0),(rows[-1],-1)):
                self.face(row,tile[j] if isinstance(tile,list) else tile,
                          [(.5+.42*math.cos(math.tau*i/n),.5+.42*math.sin(math.tau*i/n)) for i in range(n)])

    def loft(self,bone,profile,tile,n=20,power=1,cloth=0,form=None):
        # Rings are (centre, width radius, depth radius). Start UV seam on the back.
        rows = []
        for j,(p,rx,rz) in enumerate(profile):
            p = V(p)
            axis = (V(profile[min(j+1,len(profile)-1)][0])-V(profile[max(0,j-1)][0])).normalized()
            if form is not None:
                a,b = form
            else:
                guide = X if abs(axis.x)<.91 else Z
                a = (guide-axis*guide.dot(axis)).normalized()
                b = a.cross(axis)
            row = []
            for i in range(n):
                t = math.tau*i/n
                px,pz = (math.copysign(abs(k)**power,k) for k in (math.sin(t),-math.cos(t)))
                ripple = cloth*(.6*math.sin(5*t+j*.83)+.32*math.cos(3*t-j*1.8)+.27*math.sin(8*t+j*2.5))
                pos = p+(a*rx*px+b*rz*pz)*(1+ripple)
                row.append(self.vertex(pos,bone[j] if isinstance(bone,list) else bone))
            rows.append(row)
        self.surface(rows,tile)

    def shell(self,bone,profile,tile,n=20,power=.78,cloth=0):
        self.loft(bone, [((x,y,z),w,d) for y,w,d,z,x in profile],tile,n,power,cloth,(X,Z))

    def band(self,bone,p,q,r,tile,n=10):
        self.loft(bone,[(p,r,r),(q,r,r)],tile,n)

    def pipe(self,bone,path,r,tile,n=8):
        self.loft(bone,[(p,r,r) for p in path],tile,n)

    def panel(self,bone,p,size,tile,frame=None,bevel=.003,n=12,power=.32):
        # Rounded, bevelled equipment panel. Local z is the visible face.
        a,b,c = frame or (X,Y,Z)
        w,h,d = (s*.5 for s in size)
        r = min(bevel,w*.65,h*.65,d*.8)
        self.loft(bone,[(V(p)+c*z,w-cut,h-cut) for z,cut in
                       [(-d,r),(-d+r,0),(d-r,0),(d,r)]],tile,n,power,form=(a,b))

    def create(self,arm):
        mesh = bpy.data.meshes.new('Field uniform')
        mesh.from_pydata(self.points,[],self.faces)
        mesh.update()
        obj = bpy.data.objects.new('Body',mesh)
        bpy.context.scene.collection.objects.link(obj)
        layer = mesh.uv_layers.new(name='Uniform')
        for poly,uv in zip(mesh.polygons,self.coords):
            poly.use_smooth = len(uv)==4
            for loop,pair in zip(poly.loop_indices,uv):
                layer.data[loop].uv = pair
        data = bmesh.new()
        data.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(data,faces=data.faces[:])
        data.normal_update()
        for f in data.faces:
            if f.verts[0].index in self.lens and f.normal.y>0:
                f.normal_flip()
        bmesh.ops.triangulate(data,faces=[f for f in data.faces if len(f.verts)>4])
        data.to_mesh(mesh)
        data.free()
        mesh.update()
        if arm is None:
            mesh.materials.append(bpy.data.materials.get('T_player_body') or bpy.data.materials.new('T_player_body'))
            return obj
        for b in arm.data.bones:
            group = obj.vertex_groups.new(name=b.name)
            for i,w in enumerate(self.weights):
                if w.get(b.name,0)>0:
                    group.add([i],w[b.name],'REPLACE')
        assert all(abs(sum(g.weight for g in v.groups)-1)<.001 for v in mesh.vertices)
        obj.parent = arm
        obj.modifiers.new('Skeleton','ARMATURE').object = arm
        mesh.materials.append(bpy.data.materials.new('T_player_body'))
        print('Soldier:',len(mesh.vertices),'vertices,',sum(len(f.vertices)-2 for f in mesh.polygons),'triangles')
        return obj


def blend(a,b,t):
    return {a:1-t,b:t}


def rig():
    # Anchor the rifle butt in the right shoulder at low ready.
    yaw,pitch = math.radians(22),math.radians(25)
    forward = V((-math.sin(yaw)*math.cos(pitch),-math.sin(pitch),math.cos(yaw)*math.cos(pitch)))
    right = V((math.cos(yaw),0,math.sin(yaw)))
    up = forward.cross(right)
    origin = V((.19,1.444,.105))+forward*.292
    def gun(x,y,z):
        return origin+right*x+up*y+forward*z
    j = dict(hips=(0,.86,0),spine=(0,1.022,0),chest=(0,1.184,.018),
             uchest=(0,1.406,.025),head=(0,1.535,.038),head_top=(0,1.805,.038),
             shoulderL=(-.206,1.402,.096),elbowL=(-.262,1.15,.305),
             shoulderR=(.209,1.411,.014),elbowR=(.312,1.125,.086),
             wristL=gun(-.057,-.043,.249),handL=gun(.007,-.027,.331),
             wristR=gun(.031,-.078,-.024),handR=gun(.027,-.09,.055))
    for side,s in [('L',-1),('R',1)]:
        j['hip'+side] = (s*.101,.81,.009)
        j['knee'+side] = (s*.137,.45,-.067)
        j['ankle'+side] = (s*.168,.09,-.016)
        j['toe'+side] = (s*.18,.04,.156)
    j = {k:V(v) for k,v in j.items()}
    arm = bpy.data.objects.new('player_body',bpy.data.armatures.new('Operator'))
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for key,parent,start,end in bm.ZM_BONES:
        bone = arm.data.edit_bones.new(key)
        bone.head,bone.tail = bm.to_b(j[start]),bm.to_b(j[end])
        if parent:
            bone.parent = arm.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for name,bone,pos,scale in [('WeaponMount',CHEST,origin,1),('HeadMarker',HEAD,(0,1.65,.036),.28)]:
        empty = bpy.data.objects.new(name,None)
        bpy.context.scene.collection.objects.link(empty)
        empty.parent,empty.parent_type,empty.parent_bone = arm,'BONE',bone
        empty.empty_display_size = .045
        bpy.context.view_layer.update()
        empty.matrix_world = Matrix.Translation(bm.to_b(pos)) @ Matrix.Scale(scale,4)
    return arm,j,gun

def helmet(m):
    # Balaclava and a separate padded neck seal.
    m.shell(NECK,[(1.36,.087,.083,.02,0),(1.438,.104,.089,.021,0),
                  (1.473,.098,.092,.027,0),(1.491,.11,.097,.03,0),
                  (1.511,.097,.087,.033,0),(1.566,.079,.079,.039,0)],BLACK,24,.87,.045)
    m.shell(HEAD,[(1.507,.055,.055,.055,0),(1.526,.069,.08,.056,0),
                  (1.571,.083,.097,.046,0),(1.63,.094,.103,.039,0),
                  (1.7,.094,.098,.037,0),(1.755,.06,.074,.029,0)],TRIM,24,.87)
    # Ballistic shell with a swept lower rim, rubber edging and a raised crown.
    rows = []
    for j,(y,w,d,sweep) in enumerate([(1.638,.109,.134,1),(1.646,.119,.144,1),
            (1.658,.12,.143,.95),(1.675,.118,.136,.78),(1.726,.11,.125,.25),
            (1.762,.094,.103,.1),(1.784,.062,.072,0),(1.797,.022,.034,0)]):
        row=[]
        for i in range(32):
            a = i*math.tau/32
            f = -math.cos(a)
            row.append(m.vertex((w*math.sin(a),y+sweep*(.032*f+.009*abs(math.sin(a))),
                                 .027+d*f),HEAD))
        rows.append(row)
    m.surface(rows,[RUBBER,BLACK,DRAB,DRAB,DRAB,DRAB,DRAB])
    # Bent visor with a nose notch and recessed bronze lens.
    def visor(width,height,z,tile):
        rows=[]
        for k in range(7):
            t = k/6
            row=[]
            for i in range(29):
                x = i/14-1
                notch = .011*max(0,1-abs(x)*4.2)**1.25
                y = 1.646+(t-.5)*height*(1-.24*abs(x)**4)+notch*(1-t)+.006*x*x
                depth = z-.045*x*x-.009*abs(2*t-1)**2
                row.append(m.vertex((x*width,y,depth),HEAD))
            rows.append(row)
        m.surface(rows,tile,closed=False,caps=False)
    visor(.105,.078,.171,RUBBER)
    visor(.098,.066,.175,STEEL)
    visor(.094,.058,.18,GLASS)
    # Angular breathing mask with a reinforced central grille.
    m.shell(HEAD,[(1.51,.037,.039,.103,0),(1.524,.057,.042,.113,0),
                  (1.566,.074,.044,.119,0),(1.594,.07,.038,.122,0),
                  (1.613,.033,.027,.129,0),(1.628,.015,.016,.14,0)],BLACK,16,.64)
    m.panel(HEAD,(0,1.564,.162),(.067,.063,.019),RUBBER,bevel=.007,power=.64)
    for k in range(5):
        y = 1.544+k*.0095
        w = .018+.008*math.sin(k*.65)
        m.pipe(HEAD,[(-w,y+.003,.171),(0,y,.175),(w,y+.003,.171)],.002,STEEL,6)
    for side in (-1,1):
        # Filter cartridges, headset cups and segmented helmet rails.
        f = V((side*.73,-.12,.67)).normalized()
        p = V((side*.059,1.557,.134))
        for a,b,r,tile in [(0,.013,.031,TRIM),(.013,.016,.03,STEEL),(.016,.022,.026,RUBBER),
                           (.022,.024,.018,BLACK),(.024,.025,.009,TRIM)]:
            m.band(HEAD,p+f*a,p+f*b,r,tile,16)
        frame = (Z,Y,X*side)
        for x,w,h,d,tile in [(.097,.091,.118,.022,RUBBER),(.111,.077,.101,.018,DRAB),
                             (.123,.052,.075,.01,BLACK)]:
            m.panel(HEAD,(x*side,1.602,.034),(w,h,d),tile,frame,.006,16,.68)
        m.panel(HEAD,(side*.114,1.686,.026),(.139,.029,.016),BLACK,frame)
        for k in range(6):
            m.panel(HEAD,(side*.124,1.687,-.023+k*.019),(.011,.021,.006),STEEL,frame,.001,8)
        for z in (-.013,.071):
            m.band(HEAD,(side*.126,1.621,z),(side*.13,1.621,z),.007,EDGE,8)
        m.pipe(HEAD,[(side*.085,1.68,.125),(side*.081,1.728,.121),
                     (side*.067,1.765,.104),(side*.056,1.789,.035),
                     (side*.057,1.783,-.018),(side*.07,1.747,-.062)],.004,WEB)
        m.panel(HEAD,(side*.106,1.653,.109),(.04,.04,.013),BLACK,frame)
    # Night vision bracket and rear battery pack.
    m.panel(HEAD,(0,1.716,.158),(.076,.066,.015),TRIM,bevel=.005)
    m.panel(HEAD,(0,1.718,.168),(.053,.049,.011),STEEL)
    m.panel(HEAD,(0,1.718,.175),(.033,.033,.008),RUBBER)
    m.panel(HEAD,(0,1.704,.18),(.037,.006,.005),EDGE)
    for x in (-.027,.027):
        m.band(HEAD,(x,1.694,.165),(x,1.694,.17),.0036,EDGE,8)
    m.panel(HEAD,(0,1.669,-.115),(.122,.07,.044),BLACK)
    m.panel(HEAD,(0,1.67,-.139),(.077,.026,.007),WEB)
    m.panel(HEAD,(0,1.67,-.144),(.052,.009,.004),PAINT)
    m.pipe(HEAD,[(-.124,1.584,.04),(-.123,1.547,.093),(-.094,1.529,.153),(-.047,1.53,.178)],.004,RUBBER)
    m.panel(HEAD,(-.04,1.53,.179),(.034,.017,.019),TRIM,power=.7)


def pouch(m,bone,centre,frame,width,height,color=CANVAS):
    x,y,z=frame
    p=V(centre)
    m.panel(bone,p,(width,height,.054),color,frame,.009,12,.38)
    m.panel(bone,p+z*.026+y*(height*.21),(width+.002,height*.48,.013),WEB,frame,.005)
    m.panel(bone,p+z*.033+y*(height*.04),(.019,height*.48,.006),SAND,frame,.002,8)
    m.band(bone,p+z*.036-y*.008,p+z*.04-y*.008,.006,RUBBER,8)


def torso(m):
    m.shell([HIPS,HIPS,blend(HIPS,SPINE,.5),SPINE,SPINE,CHEST,CHEST,CHEST,CHEST],
            [(.76,.127,.091,.005,0),(.846,.172,.121,.008,0),(.94,.157,.107,0,0),
             (1.008,.145,.107,.005,0),(1.11,.155,.107,.012,0),(1.234,.179,.118,.023,0),
             (1.363,.201,.115,.031,0),(1.445,.178,.106,.031,0),(1.492,.085,.082,.028,0)],
            CAMO,24,.8,.052)
    # Quilted cummerbund and webbing. The waist overlaps the hips during crouching.
    m.shell([SPINE,SPINE,CHEST,CHEST,CHEST,CHEST],
            [(1.022,.151,.114,.005,0),(1.055,.17,.129,.01,0),
             (1.186,.174,.128,.016,0),(1.265,.182,.129,.021,0),
             (1.39,.173,.119,.031,0),(1.438,.138,.108,.035,0)],WEB,24,.65)
    for i in range(3):
        y=1.062+i*.041
        m.shell(SPINE if i==0 else CHEST,[(y,.174,.133,.012,0),(y+.022,.177,.134,.012,0)],CANVAS,24,.63)
    # Front ceramic plate, bound edges and stitched carrier.
    for offset,tile in [(0,TRIM),(.008,CANVAS)]:
        m.shell(CHEST,[(1.071,.128,.024,.133+offset,0),(1.088,.148,.033,.134+offset,0),
                       (1.292,.146,.035,.139+offset,0),(1.398,.103,.024,.144+offset,0),
                       (1.41,.091,.022,.144+offset,0)],tile,16,.35)
    for j in range(3):
        for i in range(6):
            m.panel(CHEST,((i-2.5)*.043,1.224+j*.035,.183),(.04,.02,.009),WEB,bevel=.002,n=8)
    # Front magazine shingles with retention straps, exposed feed lips and pull tabs.
    for i in (-1,0,1):
        x = i*.089
        m.panel(CHEST,(x,1.191,.202),(.071,.133,.036),BLACK)
        for k in range(3):
            m.panel(CHEST,(x+(k-1)*.018,1.23,.222),(.006,.045,.004),STEEL,n=8)
        m.panel(CHEST,(x,1.143,.202),(.085,.132,.062),CANVAS,bevel=.009)
        for y in (1.109,1.165):
            m.panel(CHEST,(x,y,.234),(.084,.021,.007),WEB)
        m.pipe(CHEST,[(x,1.184,.24),(x,1.248,.227),(x,1.264,.213),(x,1.264,.177)],.004,TRIM)
        m.panel(CHEST,(x,1.249,.23),(.023,.031,.009),SAND,bevel=.003)
    # Chest tape and three bars match the Halberd receiver markings.
    m.panel(CHEST,(0,1.35,.176),(.175,.057,.012),TRIM)
    for i in range(3):
        x=-.065+i*.015
        m.pipe(CHEST,[(x,1.364,.184),(x+.014,1.337,.184)],.004,PAINT,6)
    for x1,y1,x2,y2 in [(0,0,0,.029),(0,.029,.018,.029),(.018,.029,.018,0),(0,0,.018,0),
                          (.03,.029,.05,.029),(.05,.029,.036,0)]:
        m.pipe(CHEST,[(x1+.014,1.336+y1,.184),(x2+.014,1.336+y2,.184)],.0028,IVORY,6)
    for s in (-1,1):
        frame = (Z,Y,X*s)
        m.loft(CHEST,[((s*x,y,z),.035,.013) for x,y,z in
                [(.116,1.296,.163),(.133,1.39,.137),(.138,1.45,.108),(.134,1.47,.035),
                 (.126,1.461,-.037),(.119,1.409,-.094),(.108,1.275,-.122)]],CANVAS,12,.36)
        for y,z in [(1.36,.153),(1.382,.15)]:
            m.panel(CHEST,(s*.127,y,z),(.064,.014,.021),BLACK)
        m.panel(CHEST,(s*.177,1.184,.016),(.111,.18,.017),WEB,frame)
        for j in range(3):
            m.panel(CHEST,(s*.188,1.135+j*.046,.018),(.116,.02,.012),SAND,frame)
        pouch(m,HIPS,(s*.173,.92,.024),frame,.105,.126)
        pouch(m,HIPS,(s*.093,.924,.126),(X,Y,Z),.071,.093,WEB)
    m.shell(HIPS,[(.9,.177,.129,0,0),(.961,.176,.126,.003,0)],BLACK,24,.63)
    m.panel(HIPS,(0,.936,.137),(.09,.054,.02),STEEL)
    m.panel(HIPS,(0,.936,.148),(.063,.035,.008),RUBBER)
    # Hydration pack with rear panel, safety tape, external comms unit and antenna.
    m.panel(CHEST,(0,1.239,-.137),(.304,.384,.107),WEB,bevel=.025,n=20,power=.5)
    m.panel(CHEST,(0,1.238,-.194),(.259,.314,.062),CANVAS,bevel=.02,n=16)
    for y in (1.15,1.19,1.23,1.27):
        for i in range(5):
            m.panel(CHEST,((i-2)*.045,y,-.228),(.041,.024,.009),WEB,n=8)
    m.panel(CHEST,(0,1.335,-.225),(.17,.052,.015),TRIM)
    for i in range(3):
        m.panel(CHEST,((i-1)*.038,1.335,-.236),(.029,.014,.006),PAINT,n=8)
    m.panel(CHEST,(-.157,1.316,-.112),(.057,.19,.078),BLACK)
    m.band(CHEST,(-.161,1.4,-.112),(-.168,1.46,-.117),.011,RUBBER)
    m.band(CHEST,(-.168,1.46,-.117),(-.205,1.679,-.153),.004,TRIM)

def legs(m,j,side,s):
    a,b,c = [k+'.'+side for k in ('UpperLeg','LowerLeg','Foot')]
    hip,knee,foot = [j[k+side] for k in ('hip','knee','ankle')]
    def at(t):
        return hip.lerp(knee,t) if t<=1 else knee.lerp(foot,t-1)
    profile = [(-.16,.065),(-.06,.091),(.12,.096),(.32,.092),(.56,.086),
               (.65,.079),(.69,.085),(.74,.076),(.82,.074),(.87,.08),
               (.93,.073),(1,.069),(1.09,.072),(1.16,.069),(1.29,.078),
               (1.43,.076),(1.51,.068),(1.55,.074),(1.6,.067),(1.65,.072),(1.71,.053)]
    weights = [blend(HIPS,a,max(.08,(t+.16)/.36)) if t<.2 else
               blend(a,b,min(1,max(0,(t-.83)/.34))) for t,r in profile]
    m.loft(weights,[(at(t),r,r*1.12) for t,r in profile],CAMO,18,.93,.074,(X,Z))
    for t,r,bone in [(.53,.093,a),(.795,.082,a),(1.22,.081,b)]:
        m.loft(bone,[(at(t+i),r,r*1.12) for i in [-.046,.046]],WEB,16,.91)
    pouch(m,a,at(.46)+X*s*.098,(-s*Z,Y,s*X),.132,.154)
    joint=blend(a,b,.5)
    for depth,w,h,tile in [(.068,.127,.166,WEB),(.084,.112,.14,RUBBER),(.099,.097,.11,DRAB)]:
        m.panel(joint,knee+Z*depth,(w,h,.031),tile,bevel=.012,n=16,power=.65)
    for i in [-1,0,1]:
        m.panel(joint,knee+Z*.115+Y*i*.021,(.057-abs(i)*.013,.006,.004),BLACK,n=8)
    x=foot.x
    # Bend the leather shaft with the shin while the sole stays planted.
    def boot_weight(y):
        return blend(c,b,min(1,max(0,(y-.075)/.095)))
    boot=[(y,w,d,z,x+(y-.09)*(-.086*s if y>.09 else 0)) for y,w,d,z in [
        (-.005,.058,.14,.045),(.012,.066,.151,.045),(.032,.066,.151,.045),
        (.04,.063,.148,.045),(.066,.062,.145,.043),(.085,.059,.124,.025),
        (.102,.057,.095,0),(.136,.055,.076,-.012),(.184,.059,.074,-.014),
        (.205,.065,.078,-.014),(.217,.06,.073,-.014)]]
    m.shell([boot_weight(row[0]) for row in boot],boot,
        [RUBBER,RUBBER,BLACK,BOOT,BOOT,BOOT,BOOT,BOOT,WEB,BOOT],20,.58)
    for i,z in enumerate([.117,.091,.073,.066,.063]):
        for sign in [-1,1]:
            y=.084+i*.021
            m.loft([boot_weight(y),boot_weight(y+.02)],
                   [((x+.031*sign,y,z-.008),.004,.004),
                    ((x-.031*sign,y+.02,z+.002),.004,.004)],BLACK,6)


def arms(m,j,gun,side,s):
    a,b,c = [k+'.'+side for k in ('UpperArm','LowerArm','Hand')]
    p,q,r = [j[k+side] for k in ('shoulder','elbow','wrist')]
    def sleeve(bone,start,end,profile,tile):
        m.loft(bone,[(start.lerp(end,t),w,w*1.06) for t,w in profile],tile,16,.95,.061)
    sleeve(a,p,q,[(-.22,.029),(-.16,.064),(-.05,.084),(.12,.087),(.24,.082),(.42,.074),
                  (.52,.071),(.56,.075),(.62,.068),(.7,.069),(.76,.063),(.83,.071),(.95,.063),
                  (1.05,.059),(1.13,.043),(1.18,.019)],CAMO)
    up=(p-q).normalized()
    front=(s*X).cross(up).normalized()
    out=up.cross(front)
    pad=p.lerp(q,.29)+out*.078
    for d,w,h,tile in [(0,.11,.123,DRAB),(.01,.086,.065,WEB),(.014,.071,.048,BLACK)]:
        m.panel(a,pad+out*d,(w,h,.012),tile,(front,up,out),.004)
    for i in [-1,1]:
        m.band(a,pad+out*.021+front*i*.023-up*.01,pad+out*.021+up*.008,.005,SAND)
    sleeve(b,q,r,[(-.15,.027),(-.09,.054),(.02,.064),(.14,.064),(.24,.071),(.31,.066),
                   (.36,.071),(.45,.062),(.52,.064),(.68,.053),(.71,.058),(.79,.051),(.85,.046)],CAMO)
    sleeve(b,q,r,[(.79,.048),(.82,.051),(.92,.046),(.96,.041)],WEB)
    sleeve(b,q,r,[(.92,.041),(.95,.044),(1.06,.037)],BLACK)
    glove(m,side,gun,r)


def glove(m,side,gun,r,closeup=False):
    c='Hand.'+side
    if side=='L':
        palm=[(r,.036,.033),(gun(-.044,-.036,.282),.039,.031),
              (gun(-.022,-.028,.313),.042,.022),(gun(.009,-.026,.328),.034,.011)]
    else:
        palm=[(r,.035,.034),(gun(.031,-.081,.005),.03,.041),
              (gun(.03,-.085,.036),.021,.042),(gun(.03,-.086,.062),.012,.038)]
    if closeup and side=='L':
        palm[1]=(gun(-.046,-.032,.282),.04,.034)
    m.loft(c,palm,BLACK,22 if closeup else 14,.83)
    def digit(points):
        path=[gun(*pt) for pt in points]
        radii=[.013,.012,.011,.0105,.01,.006] if closeup else [.012,.011,.0105,.01,.009,.005]
        m.loft(c,[(pt,w,w) for pt,w in zip(path,radii)],RUBBER,12 if closeup else 8)
    for i in range(4):
        if side=='R':
            y,z=-.058-i*.019,.088-.004*i
            if closeup:
                if i==0:
                    digit([(.03,-.059,.042),(.03,-.05,.075),(.022,-.048,.095),
                           (.005,-.048,.102),(-.012,-.049,.098),(-.018,-.05,.089)])
                    continue
                y,z=-.063-i*.019,.082-.004*i
            digit([(.029,y,z-.045),(.032,y,z-.013),(.019,y,z),(-.009,y,z+.001),
                   (-.024,y,z-.008),(-.025,y,z-.021)])
        else:
            z=.354-.019*i
            digit([(-.021,-.028,z),(.008,-.024,z),(.032,-.012,z),(.038,.007,z),
                   (.037,.022,z),(.03,.031,z)])
    if side=='R':
        digit([(.024,-.063,.013),(.007,-.052,.017),(-.02,-.051,.028),
               (-.03,-.057,.042),(-.03,-.064,.057),(-.024,-.067,.062)])
    elif closeup:
        digit([(-.056,-.039,.264),(-.052,-.02,.275),(-.044,-.002,.29),
               (-.038,.011,.31),(-.036,.017,.329),(-.032,.018,.341)])
    else:
        digit([(-.049,-.035,.272),(-.046,-.012,.28),(-.041,.01,.295),
               (-.041,.028,.31),(-.037,.036,.329),(-.034,.035,.34)])


def preview(obj, out):
    mat=obj.data.materials[0]
    mat.use_nodes=True
    tree=mat.node_tree
    bs=tree.nodes.get('Principled BSDF')
    for i,kind in enumerate(['albedo','normal']):
        tex=tree.nodes.new('ShaderNodeTexImage')
        tex.location=(-660,260-360*i)
        tex.image=bpy.data.images.load(str(out/('player_body_'+kind+'.png')))
        if i:
            tex.image.colorspace_settings.name='Non-Color'
            normal=tree.nodes.new('ShaderNodeNormalMap')
            normal.location=(-300,-100)
            tree.links.new(tex.outputs[0],normal.inputs['Color'])
            tree.links.new(normal.outputs[0],bs.inputs['Normal'])
        else:
            tree.links.new(tex.outputs[0],bs.inputs[0])
    bpy.ops.import_scene.fbx(filepath=os.path.join(bm.ROOT,'Assets/_Project/Resources/Models/weapon_halberd_ar.fbx'))
    gun=bpy.data.objects['weapon_halberd_ar']
    bpy.context.view_layer.update()
    gun.parent=bpy.data.objects['WeaponMount']
    gun.matrix_world=Matrix.Translation(gun.parent.matrix_world.translation) @ Matrix.Rotation(math.radians(22),4,'Z') @ Matrix.Rotation(math.radians(25),4,'X')
    for part in [gun]+list(gun.children):
        for mat in part.data.materials:
            if mat.name[:2] in ['C_','G_']:
                mat.use_nodes=True
                bs=mat.node_tree.nodes.get('Principled BSDF')
                bs.inputs[0].default_value=tuple((int(mat.name[i:i+2],16)/255)**2.2 for i in (2,4,6))+(1,)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.overlay.show_overlays=False
            view.shading.type='MATERIAL'
            view.region_3d.view_location=(0,-.1,.92)
            view.region_3d.view_distance=3.1
            view.region_3d.view_rotation=V((2,4,-.7)).to_track_quat('-Z','Y')
    bpy.ops.file.pack_all()
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'Field-07.blend'),compress=True)


if __name__=='__main__':
    out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
    out.mkdir(parents=True,exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    atlas(out)
    arm,j,gun=rig()
    m=Suit()
    torso(m)
    helmet(m)
    for side,s in [('L',-1),('R',1)]:
        legs(m,j,side,s)
        arms(m,j,gun,side,s)
    obj=m.create(arm)
    bm.OUT=str(out)
    bm.export_zombie(arm)
    preview(obj,out)

