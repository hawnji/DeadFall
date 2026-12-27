"""DeadFall | field engineering. Local Blender 5.2 review, metre units."""
import bpy,bmesh,math,random,sys
from pathlib import Path
from math import sin,cos,pi,tau,radians as rad
from mathutils import Vector as V,Matrix as M
assets=Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/Models'
out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
X,Y,Z=map(V,[(1,0,0),(0,1,0),(0,0,1)])
F=-Y
olive='616746';sage='858965';deep='3C4638';black='191F23';rubber='101519';gun='30393C';gray='596368';silver='97A29D';light='E2DCC2';brass='C78D45';copper='A55732';amber='ECAA24';red='G_FF2912';blue='G_1AB3FF';ice='G_A5EDFF';led='G_9BE672';accent='Accent';cream='D7CFAB'
materials={}
def mat(c):
    if c in materials:return materials[c]
    v=c.split('_')[-1] if c!=accent else 'F6BE29'
    col=tuple((int(v[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
    a=bpy.data.materials.new(c if c==accent or '_' in c else 'C_'+c)
    a.use_nodes=True;a.diffuse_color=col
    tree=a.node_tree
    b=tree.nodes.get('Principled BSDF');b.inputs[0].default_value=col
    b.inputs['Metallic'].default_value=.7 if c in (silver,gun,brass,copper,gray) else .22
    b.inputs['Roughness'].default_value=.39 if c in (silver,gun,brass,copper) else .57
    if c.startswith('G_'):
        b.inputs['Emission Color'].default_value=col;b.inputs['Emission Strength'].default_value=3
    else:
        def node(t,x,y):
            n=tree.nodes.new('ShaderNode'+t);n.location=x,y;return n
        noise=node('TexNoise',-670,130);noise.inputs['Scale'].default_value=44;noise.inputs['Detail'].default_value=6
        ramp=node('ValToRGB',-350,260)
        for e,m,pos in zip(ramp.color_ramp.elements,[.69,1.19],[.31,.65]):
            e.position=pos;e.color=tuple(x*m for x in col[:3])+(1,)
        tree.links.new(noise.outputs[0],ramp.inputs[0]);tree.links.new(ramp.outputs[0],b.inputs[0])
        fine=node('TexNoise',-650,-250);fine.inputs['Scale'].default_value=285
        bump=node('Bump',-320,-170);bump.inputs['Strength'].default_value=.24;bump.inputs['Distance'].default_value=.00075
        tree.links.new(fine.outputs[0],bump.inputs['Height']);tree.links.new(bump.outputs[0],b.inputs['Normal'])
    materials[c]=a
    return a
def start():
    global verts,faces,cols
    verts=[];faces=[];cols=[]
def finish(name,pivot=(0,0,0),parent=None):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([v-V(pivot) for v in verts],[],faces);mesh.update()
    colors=list(dict.fromkeys(cols))
    for c in colors:mesh.materials.append(mat(c))
    for p,c in zip(mesh.polygons,cols):p.material_index=colors.index(c)
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if all(len(e.link_faces)>1 for e in f.edges)])
    bm.to_mesh(mesh);bm.free()
    o=bpy.data.objects.new(name,mesh);sc.collection.objects.link(o);o.parent=parent;o.location=pivot
    start();return o
def ringrow(ps):
    n=len(verts);verts.extend(ps);return list(range(n,len(verts)))
def face(v,c):faces.append(v);cols.append(c)
def loft(rows,c,caps=True):
    rows=[ringrow(row) for row in rows]
    if caps:face(rows[0][::-1],c);face(rows[-1],c)
    for a,b in zip(rows,rows[1:]):
        for i in range(len(a)):face([a[i-1],a[i],b[i],b[i-1]],c)
def frame(d):
    d=V(d).normalized();u=d.cross(X if abs(d.x)<.86 else Y).normalized()
    return u,d.cross(u)
def rod(a,b,r,c,n=10,r2=None):
    a,b=V(a),V(b);u,v=frame(b-a)
    if r<=.012:n=min(n,7)
    elif r<=.05:n=min(n,8)
    else:n=min(n,10 if headstage else 14)
    loft([[p+(u*cos(i*tau/n)+v*sin(i*tau/n))*s for i in range(n)] for p,s in [(a,r),(b,r if r2 is None else r2)]],c)
def cyl(p,r,l,c,d=Z,n=16):
    p=V(p);rod(p-d*l/2,p+d*l/2,r,c,n)
def tube(p,r,t,h,c,n=32,d=Z):
    u,v=frame(d);p=V(p)
    rows=[ringrow([p+d*z+(u*cos(i*tau/n)+v*sin(i*tau/n))*rr for i in range(n)]) for rr,z in [(r,-h/2),(r,h/2),(r-t,h/2),(r-t,-h/2)]]
    for j,a in enumerate(rows):
        b=rows[j-1]
        for i in range(n):face([a[i-1],a[i],b[i],b[i-1]],c)
def cable(path,r,c=black,n=7):
    ps=list(map(V,path));rows=[];u=frame(ps[1]-ps[0])[0]
    for i,p in enumerate(ps):
        d=(ps[min(i+1,len(ps)-1)]-ps[max(0,i-1)]).normalized()
        u=(u-d*d.dot(u)).normalized();v=d.cross(u)
        rows.append([p+r*(cos(tau*k/n)*u+sin(tau*k/n)*v) for k in range(n)])
    loft(rows,c)
def poly(p,u,v,points,h,c,b=0):
    p=V(p);d=u.cross(v).normalized()
    m=sum(x for x,y in points)/len(points);l=sum(y for x,y in points)/len(points)
    b=min(h*.44,b)
    def row(z,inset):
        return [p+u*(x+math.copysign(inset,m-x))+v*(y+math.copysign(inset,l-y))+d*z for x,y in points]
    loft([row(-h/2,b),row(-h/2+b,0),row(h/2-b,0),row(h/2,b)] if b else [row(-h/2,0),row(h/2,0)],c)
def plate(p,w,h,t,c,cut=0,u=X,v=Z,b=0):
    a=w*.5;l=h*.5;k=min(cut,a*.85,l*.85)
    pts=[(-a+k,-l),(a-k,-l),(a,-l+k),(a,l-k),(a-k,l),(-a+k,l),(-a,l-k),(-a,-l+k)] if k else [(-a,-l),(a,-l),(a,l),(-a,l)]
    if t<.007 and min(w,h)>.009:
        face(ringrow([V(p)+u*x+v*y+u.cross(v)*t*.5 for x,y in pts]),c)
    else:poly(p,u,v,pts,t,c,b if t>.02 else 0)
def box(p,w,d,h,c,k=0,b=0):plate(p,w,d,h,c,k,X,Y,b)
def beam(a,b,w,h,c,u=None):
    d=(V(b)-V(a)).normalized()
    u=frame(d)[0] if u==None else (u-d*u.dot(d)).normalized()
    plate((V(a)+V(b))/2,w,(V(a)-V(b)).length,h,c,0,u,d)
def bolt(p,d=F,r=.009,c=silver):
    u,v=frame(d)
    p=V(p)+d*(r*.31)
    if r<=.017:
        face(ringrow([p+r*(u*cos(i*pi/3)+v*sin(i*pi/3)) for i in range(6)]),c)
    else:cyl(p,r,r*.56,c,d,6)
def bolts(p,w,h,r=.009,u=X,v=Z):
    for i in (-1,1):
        for j in (-1,1):bolt(V(p)+u*w*i/2+v*h*j/2,u.cross(v),r)
def hazard(p,w,h,n,u=X,v=Z):
    p=V(p);d=u.cross(v);plate(p,w,h,.006,amber,0,u,v)
    k=w/n
    for i in range(n):
        face(ringrow([p+u*((i+.5)*k-w/2+x)+v*y+d*.004 for x,y in [(-k*.48,-h/2),(-.015*k,-h/2),(.48*k,h/2),(.015*k,h/2)]]),black)
def striped(z,r,h,n):
    cyl((0,0,z),r,h,amber,Z,2*n)
    for i in range(n):
        a=i*tau/n
        rows=[]
        for t in (0,1):
            rows.append([V((cos(a+(x+t*.37)*tau/n)*(r+.001),sin(a+(x+t*.37)*tau/n)*(r+.001),z+h*(t-.5))) for x in [0,.25,.5]])
        a1,a2=map(ringrow,rows)
        for k in [1,2]:face([a1[k-1],a1[k],a2[k],a2[k-1]],black)
def lens(p,d,r,c):
    p=V(p)
    for off,f,l,color in [(0,1,.47,gun),(.26,.92,.13,silver),(.39,.82,.24,black),(.52,.63,.05,c)]:cyl(p+d*r*off,r*f,l*r,color,d,16)
def angles(a):
    return V((sin(a),-cos(a),0)),V((cos(a),sin(a),0))
def export(o):
    bpy.ops.object.select_all(action='DESELECT')
    total=0
    for x in [o,*o.children_recursive]:
        x.select_set(True);total+=sum(len(p.vertices)-2 for p in x.data.polygons)
    bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=str(out/(o.name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',bake_anim=False,path_mode='STRIP',embed_textures=False)
    print('MODEL',o.name,total,flush=True)
start()
headstage=False
random.seed(36)
font=bpy.data.fonts.load('C:/Windows/Fonts/bahnschrift.ttf')
s=sc;S=(-1,1);teal='G_5AF2CE';orange='G_FF6815';chalk='F1E8CD';ochre='D99725';rust='B14920';navy='263741';mint='478B7B';bone='BEBDAE'
def label(txt,x,y,z,sz,c=chalk,parent=None):
    cv=bpy.data.curves.new(txt,'FONT');cv.body=txt;cv.font=font;cv.size=sz;cv.align_x='CENTER';cv.align_y='CENTER';cv.resolution_u=3;cv.extrude=.0006
    ob=bpy.data.objects.new(txt,cv);s.collection.objects.link(ob);ob.parent=parent or root;ob.location=x,y,z;ob.rotation_euler.x=pi/2;ob.data.materials.append(mat(c));return ob
def mount(name,p,size,par=None):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(assets/(name+'.fbx')))
    bits=list(bpy.context.selected_objects);bpy.context.view_layer.update()
    m=M.Rotation(pi/2,4,'Z')
    coords=[m@ob.matrix_world@V(q) for ob in bits if ob.type=='MESH' for q in ob.bound_box]
    lo,hi=[V([fn(q[i] for q in coords) for i in range(3)]) for fn in (min,max)]
    for ob in bits:
        if ob.parent in bits:continue
        w=ob.matrix_world.copy();ob.parent=par or root;ob.matrix_local=M.Translation(V(p))@M.Scale(size/max(hi-lo),4)@M.Translation(-(hi+lo)/2)@m@w
    for ob in bits:
        if ob.type=='MESH':
            for i,ma in enumerate(ob.data.materials):
                if ma and ma.name.startswith(('C_','G_')):ob.data.materials[i]=mat(ma.name.split('.')[0].removeprefix('C_'))
roots=[];motion=[];start()
def begin(n):
    global root
    root=bpy.data.objects.new(n,None);s.collection.objects.link(root);roots.append(root);root.location.x=(len(roots)-1)*8
def part(n,p=(0,0,0)):
    return finish(root.name+' • '+n,p,root)
def move(o,v,lo=.12,hi=.43,back=.72,end=.96,rot=(0,0,0)):
    motion.append((o,o.location.copy(),V(v),V(rot),lo,hi,back,end));return o
def vent(x,y,z,w,h,n=7):
    for i in range(n):
        plate((x,y,z+((i+.5)/n-.5)*h),w,h/n*.55,.004,rubber,.006)
def trim(x,y,z,w,h,c,cut=.03):
    plate((x,y,z),w,h,.042,c,cut,b=.006);bolts((x,y-.023,z),w-.053,h-.049,.007)
def rib(x,y,z,w,h,n=8):
    for j in range(n):box((x+w*((j+.5)/n-.5),y,z),w/n*.51,.032,h,gun,.005,.004)
def dial(x,y,z,r,c):
    p=V((x,y,z));cyl(p,r,.04,black,F);tube(p+F*.023,r,.012,.018,silver,28,F);cyl(p+F*.024,r*.87,.004,cream,F)
    for i in range(11):
        a=i*.43-2.15;beam(p+F*.028+(X*sin(a)+Z*cos(a))*r*.58,p+F*.028+(X*sin(a)+Z*cos(a))*r*.8,.006,.004,black if i<8 else rust,F)
    beam(p+F*.032,p+F*.032+(X*.45+Z*.52)*r,.009,.006,c,F)
def pad(x,y,z,c):
    trim(x,y,z,.172,.235,gun,.018);plate((x,y-.025,z+.065),.116,.039,.005,c)
    for i in range(3):
        for j in range(3):box((x+i*.037-.037,y-.03,z-.005-j*.033),.029,.023,.022,gray if j+i<4 else c,.004)
def rail(x,z,depth=.34):
    for k in S:rod((x+k*.11,-depth+.04,z),(x+k*.11,-depth-.03,z),.014,gun)
    cyl((x,-depth-.03,z),.014,.25,silver,X)
def bench(c,tag):
    box((0,0,.475),1.48,.68,.85,gun,.058,.023)
    box((0,0,.09),1.49,.67,.12,rubber,.052,.012)
    box((0,0,.91),1.56,.755,.092,black,.052,.01)
    box((0,0,.966),1.57,.76,.035,gray,.052,.006)
    trim(0,.305,1.46,1.51,1.02,navy,.065)
    for k in S:
        box((k*.722,.181,1.47),.09,.23,1.04,c,.023,.009)
        box((k*.70,-.332,.50),.073,.079,.72,c,.01)
        box((k*.62,-.357,.5),.082,.04,.68,black)
        for j in range(5):bolt((k*.62,-.38,.22+j*.14),F,.012)
        for i in range(3):box((k*.744,0,.29+i*.18),.029,.45,.10,black,.01)
    box((0,.18,1.953),1.53,.274,.105,gun,.04,.009)
    box((0,.136,1.892),1.18,.061,.018,ice)
    for i in range(3):
        h=.746-i*.218
        trim(-.282,-.356,h,.532,.194,c,.019)
        rail(-.287,h+.027,.39);plate((-.47,-.383,h-.035),.079,.032,.005,cream)
    trim(.283,-.356,.51,.524,.663,gray)
    vent(.28,-.381,.348,.393,.222)
    plate((.28,-.383,.663),.39,.129,.006,black);label(tag,.28,-.389,.663,.075)
    hazard((0,-.38,.911),.96,.037,20)
    for i in S:cyl((i*.64,-.39,.913),.024,.019,teal,F)
begin('01   MOD BENCH')
bench(mint,'M / 01')
for j in range(11):
    for i in range(24):plate(((i-11.5)*.053,.278,1.128+j*.059),.016,.014,.004,black,.004)
for j in range(2):
    box((-.11,.231,1.226+j*.31),1.07,.09,.034,gray,.01)
    for i in range(4):box((-.55+i*.27,.208,1.263+j*.31),.036,.119,.073,black,.01)
for name,x,z,w in [('sniper_scope',-.35,1.627,.482),('red_dot',.097,1.64,.162),('ext_mag_curved',.308,1.556,.37),('foregrip',-.59,1.39,.215),('compensator',-.315,1.309,.21),('holo',-.035,1.356,.21)]:
    mount('att_'+name,(x,.13,z),w)
for i in range(4):
    x=.476+.05*i
    cyl((x,.161,1.43),.012,.405-.027*i,silver)
    cyl((x,.161,1.58),.022,.189-i*.014,ochre if i%2 else rust)
box((.548,.134,1.418),.215,.073,.054,gray,.012)
box((-.09,-.10,.993),.941,.48,.019,'205646')
for i in range(21):box((-.512+i*.042,-.10,1.003),.0015,.414,.001,sage)
for i in range(10):box((-.091,-.294+i*.042,1.003),.852,.002,.001,sage)
box((-.109,-.086,1.032),.688,.181,.05,gun,.02)
for j in S:cyl((-.11,-.084+j*.066,1.078),.014,.769,silver,X)
mount('att_sniper_scope',(-.11,-.093,1.158),.434)
pad(.574,-.126,1.133,teal);box((.574,-.039,1.108),.19,.146,.24,black,.018)
label('MOD   /   BENCH',0,.034,1.955,.085,teal)
part('Tool wall')
for j in S:
    x=-.11+j*.353
    box((x,-.085,1.14),.105,.21,.147,mint,.012,.01);box((x,-.085,1.225),.109,.205,.033,silver,.01)
    hazard((x,-.193,1.159),.082,.042,3);bolts((x,-.193,1.124),.068,.012,.006)
    move(part('Jaw '+str(j)),(-j*.077,0,0))
box((-.53,.041,1.258),.052,.1,.535,gun,.01)
box((-.53,-.097,1.488),.078,.353,.082,mint,.016)
box((-.53,-.105,1.44),.058,.28,.015,teal)
move(part('Inspection carriage'),(.829,0,0),.32,.59,.64,.88)
begin('02   WEAPON FORGE')
bench(rust,'F / 02')
for j in S:
    x=-.137+j*.375
    cyl((x,0,1.414),.047,.872,silver)
    for z in (1.09,1.789):cyl((x,0,z),.071,.182,gun)
    for i in range(6):cyl((x,0,1.721+i*.025),.074,.013,copper)
    cable([(x,.05,1.08),(x+j*.076,.065,1.22),(x+j*.084,.078,1.72),(x,.105,1.878)],.023,copper)
box((-.137,0,1.79),.968,.46,.208,rust,.045,.015)
label('FORGE   /   02',-.137,-.234,1.80,.12)
hazard((-.137,-.234,1.724),.848,.043,17)
box((-.137,-.025,1.071),.665,.405,.174,gun,.045,.015)
box((-.137,-.025,1.17),.548,.364,.035,silver,.014)
box((-.137,-.04,1.211),.399,.174,.058,orange,.014)
for i in range(7):box((-.137+.049*(i-3),-.046,1.242),.02,.18,.014,brass)
for j in range(3):
    x=.395+.099*j
    cyl((x,.073,1.38),.041,.728,copper)
    for k in range(6):cyl((x,.073,1.225+k*.055),.044,.02,orange if k%2 else gun)
dial(.48,-.084,1.729,.126,rust);pad(.527,-.149,1.133,orange)
box((.504,.025,1.072),.339,.338,.163,black,.021)
part('Induction frame')
cyl((-.137,0,1.744),.116,.41,silver);box((-.137,0,1.577),.659,.356,.125,gray,.023,.012)
box((-.137,-.019,1.482),.44,.248,.069,black,.013)
hazard((-.137,-.181,1.57),.599,.073,11)
move(part('Hydraulic ram'),(0,0,-.201),.16,.46,.56,.86)

begin('03   AMMO')
trim(0,.12,1.499,.969,1.34,gun,.08)
box((0,.045,1.489),.886,.24,1.19,olive,.04,.02)
for j in S:
    h=1.496+j*.566
    box((0,0,h),.956,.331,.125,ochre,.046,.01)
    hazard((0,-.17,h),.79,.061,16)
    box((j*.41,-.111,1.49),.071,.10,.995,gray,.015)
trim(0,-.08,1.508,.748,.528,rubber)
label('AMMO',0,-.081,1.893,.163)
for i in range(10):
    x=(i-4.5)*.066
    cyl((x,-.11,1.491),.026,.25,brass)
    cyl((x,-.11,1.375),.027,.016,copper)
    rod((x,-.11,1.615),(x,-.11,1.649),.026,brass,10,.016)
    rod((x,-.11,1.649),(x,-.11,1.713),.016,copper,10,.002)
trim(0,-.099,1.132,.728,.195,gun)
for j in S:box((j*.292,-.125,1.133),.063,.021,.095,led)
part('Reserve')
box((0,-.109,1.136),.494,.21,.154,olive,.016)
rail(0,1.143,.215)
for i in range(12):cyl(((i-5.5)*.035,-.092,1.217),.014,.159,brass,Y)
move(part('Resupply drawer'),(0,-.229,0),.19,.44,.72,.93)
begin('04   SYRINGES')
box((0,.022,1.45),.28,.204,.62,bone,.03,.014)
trim(0,-.092,1.609,.261,.227,'903529')
for w,h in [(.058,.164),(.161,.057)]:plate((0,-.118,1.611),w,h,.005,ice)
trim(0,-.08,1.323,.238,.316,rubber)
part('Medic case')
for j in range(3):
    x=.056*(j-1)
    cyl((x,-.125,1.328),.018,.133,ice);cyl((x,-.125,1.393),.022,.035,rust)
    cyl((x,-.125,1.247),.012,.033,gray)
    cyl((x,-.125,1.224),.024,.014,cream)
box((0,-.125,1.244),.19,.088,.074,'97382C',.009)
label('REVIVE',0,-.173,1.244,.044)
move(part('Injector cradle'),(0,-.108,.026),.47,.64,.75,.87)
for j in S:
    plate((j*.052,-.159,1.347),.101,.252,.023,bone,.01,b=.004)
    vent(j*.052,-.174,1.37,.073,.097,4)
    move(part('Safeguard '+str(j)),(0,0,0),.33,.52,.975,1,rot=(0,0,j*1.57))
    o=motion[-1][0];p=V((j*.104,-.159,1.347));o.data.transform(M.Translation(-p));o.location=p;motion[-1]=(o,p,*motion[-1][2:4],.27,.45,.88,.995)
begin('05   GUN DISPENSER')
box((0,.187,1.153),1.497,.507,2.222,navy,.073,.031)
for k in S:
    box((k*.67,0,1.19),.16,.887,2.236,gun,.052,.023)
    for i in range(5):box((k*.749,.05,.344+i*.389),.042,.53,.277,gray,.033,.012)
    for z in [.38,2.027]:trim(k*.672,-.442,z,.134,.331,ochre,.019)
    box((k*.671,-.435,1.281),.044,.026,1.043,blue,.006)
    box((0,0,1.18+k*1.09),1.599,.962,.163,ochre,.036,.012)
    hazard((0,-.484,1.18+k*1.09),1.313,.074,23)
box((0,-.236,.532),1.235,.416,.765,gun,.018)
box((0,-.219,2.015),1.205,.414,.342,black,.022)
label('GUN   DISPENSER',0,-.431,2.024,.138,ice)
for j in S:vent(j*.428,-.45,.481,.264,.415,10)
trim(0,-.458,.445,.468,.297,black)
label('ROLL',-.084,-.482,.477,.101,ochre)
cyl((.108,-.498,.45),.091,.071,gray,F);cyl((.108,-.54,.45),.069,.027,orange,F)
for j in range(12):box((-.54+.098*j,-.452,.802),.077,.022,.031,blue)
trim(0,-.073,1.371,1.168,.895,black)
for j in range(6):box((0,-.101,1.069+.121*j),1.081,.018,.025,gray)
for j in S:box((j*.501,-.105,1.37),.018,.022,.726,ice)
part('Cabinet')
for j in S:
    for i in range(6):
        z=1.38+j*(.038+.076*i)
        plate((0,-.385,z),1.183,.074,.041,gray if i%2 else navy,.013,b=.006)
    hazard((0,-.411,1.38+j*.036),1.091,.043,22)
    move(part('Rolling door '+str(j)),(0,0,j*.463),.17,.384,.811,.99)
box((0,-.232,1.029),1.13,.201,.068,gray,.033,.01)
for x in [-.405,.19]:
    box((x,-.224,1.194),.053,.059,.319,ochre,.01)
    box((x,-.258,1.343),.064,.143,.032,gray,.01)
    if x>0:box((x,-.256,1.38),.065,.126,.068,black,.01)
    box((x,-.321,1.367),.061,.026,.063,black,.008)
    bolt((x,-.26,1.177),F,.014)

move(part('Lift'),(0,-.379,.021),.387,.539,.684,.81)
# The dispenser displays the actual randomized weapon in Unity.
for j,(title,tint,glow,code) in enumerate([('SWIFT HANDS','388459','G_8DFF95','SH'),('IRON HIDE','97362C','G_FF4434','IH'),('FIELD MEDIC','285C98','G_55BFFF','FM'),('FLEET FOOT','CF8817','G_FFCD32','FF')]):
    begin('0'+str(6+j)+'   '+title)
    box((0,.097,.975),.819,.422,1.835,tint,.061,.021)
    for k in S:
        box((k*.377,0,1.005),.092,.601,1.817,gun,.037,.017)
        box((k*.377,-.303,1.115),.042,.024,.818,tint,.008)
        for z in [.279,.57,1.571,1.844]:bolt((k*.375,-.311,z),F,.019)
        for i in range(6):box((k*.421,.024,.853+i*.116),.017,.331,.057,black,.007)
        box((0,0,.998+k*.918),.894,.626,.149,black,.059,.018)
        box((0,0,1+k*.859),.9,.643,.037,tint,.047,.007)
        box((k*.31,-.206,1.111),.016,.031,.713,glow)
    box((0,-.196,1.716),.689,.213,.266,tint,.039,.013)
    trim(0,-.304,1.708,.628,.192,black,.034)
    label(title,0,-.33,1.71,.087 if j==0 else .099,glow)
    box((0,-.191,.277),.694,.224,.282,tint,.023,.01)
    box((0,-.191,.669),.694,.224,.101,tint,.021,.009)
    box((.197,-.191,.504),.27,.217,.235,tint,.018)
    box((-.315,-.191,.504),.07,.217,.235,tint,.018)
    trim(-.082,-.203,.501,.393,.249,black)
    for k in S:box((-.082+k*.181,-.267,.50),.025,.138,.22,gun,.005)
    pad(.222,-.31,.502,glow)
    vent(0,-.306,.256,.533,.115,5)
    label('%02d  /  %s'%(6+j,code),0,-.119,1.512,.063)
    for k in S:
        for i in range(3):box((k*(.166+i*.039),-.119,1.515),.024,.011,.016,glow)
    for i in range(8):box((-.216+i*.062,-.318,.699),.05,.012,.017,glow)
    trim(0,-.126,1.119,.587,.691,black,.049)
    part('Housing')
    if j==0:
        for k in S:cyl((k*.232,-.188,1.123),.022,.619,silver)
        for i in range(2):
            x=.085*(-1+2*i)
            for t in range(4):box((x,-.179,.855+.165*t),.132,.066,.076,gun,.01)
        part('Feed rails')
        for k in S:
            x=k*.116
            box((x,-.232,1.112),.176,.115,.324,mint,.022,.013)
            for i in range(4):
                z=1.028+i*.059
                beam((x-.065,-.301,z+.034),(x,-.301,z),.018,.016,glow,F)
                beam((x,-.301,z),(x+.065,-.301,z+.034),.018,.016,glow,F)
            move(part('Speed feed '+str(k)),(0,0,k*.141),.09,.26,.32,.48)
    elif j==1:
        for k in S:
            cyl((k*.23,-.188,1.124),.022,.6,silver)
            for i in range(6):cyl((k*.23,-.188,.904+.088*i),.03,.044,copper)
        part('Support')
        for i in range(3):
            z=1.387-i*.111
            poly((0,-.18-i*.045,z),X,Z,[(-.199,.055),(-.17,.094),(.17,.094),(.199,.055),(.171,-.019),(0,-.122),(-.171,-.019)],.042,gray if i!=2 else tint,.006)
            for k in S:beam((0,-.207-i*.045,z-.09),(k*.155,-.207-i*.045,z+.001),.017,.012,glow,F)
            move(part('Armor '+str(i)),(0,0,-.064*i),.07,.35,.62,.94)
    elif j==2:
        for k in [-1,0,1]:
            x=k*.154
            cyl((x,-.222,1.125),.059,.351,'205272')
            for d in S:
                cyl((x,-.222,1.125+d*.192),.067,.08,silver)
                cyl((x,-.222,1.125+d*.158),.069,.014,ice)
            box((x,-.283,1.118),.023,.016,.274,glow)
            for i in range(6):box((x+.03,-.275,1.003+i*.045),.017,.009,.004,cream)
        part('Infusion cylinders')
        box((0,-.311,1.29),.497,.048,.039,gray,.011)
        box((0,-.337,1.29),.399,.009,.013,ice)
        for w,h in [(.148,.06),(.06,.148)]:box((0,-.354,1.29),w,.019,h,ice,.008)
        move(part('Sterilizer'),(0,0,-.321),.08,.40,.54,.83)
    else:
        p=V((0,-.229,1.116))
        tube(p,.27,.041,.131,gray,36,F);tube(p+F*.071,.249,.016,.015,glow,36,F)
        part('Fan shroud')
        for i in range(9):
            a=i*tau/9;u=X*cos(a)+Z*sin(a);v=Z*cos(a)-X*sin(a)
            poly(p,u,v,[(.052,-.012),(.169,-.064),(.211,-.056),(.215,-.009),(.093,.028)],.048,tint,.006)
        cyl(p,.087,.12,black,F);cyl(p+F*.061,.056,.018,ochre,F)
        move(part('Turbine',p),(0,0,0),.013,.891,1,1.01,rot=(0,6*tau,0))
    box((-.084,-.311,.414),.29,.166,.029,gray,.01)
    cyl((-.084,-.318,.492),.052,.122,gun)
    for k in S:cyl((-.084,-.318,.493+k*.061),.054,.016,silver)
    cyl((-.084,-.318,.492),.053,.075,tint)
    cyl((-.084,-.318,.539),.053,.014,glow)
    plate((-.084,-.402,.429),.271,.049,.031,navy,.015,b=.006)
    plate((-.084,-.419,.429),.156,.012,.005,glow)
    drawer=move(part('Dose drawer'),(0,-.175,0),.411,.556,.843,.992)
    drawer.data.transform(M.Translation((0,.07,0)))


# Export one static shell plus independent rigid parts. Unity drives the travel
# from purchase receipts and the dispenser state machine, not an idle clip.
def join(objects,active):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:ob.select_set(True)
    bpy.context.view_layer.objects.active=active
    bpy.ops.object.convert(target='MESH')
    if len(objects)>1:bpy.ops.object.join()
    return bpy.context.object

ids=['mod_bench','weapon_forge','ammo','syringe','gun_dispenser',
     'swift_hands','iron_hide','field_medic','fleet_foot']
for ix,root in enumerate(roots):
    root.location.x=0
    bpy.context.view_layer.update()
    moving=[item[0] for item in motion if item[0].parent==root]
    children=[o for o in root.children_recursive if o.type in ('MESH','FONT') and o not in moving]
    if ix==3:
        marker=next(o for o in children if o.name=='REVIVE')
        children.remove(marker)
        moving[0]=join([marker,moving[0]],moving[0])
    mesh=next(o for o in children if o.type=='MESH' and ' • ' in o.name)
    shell=join(children,mesh)
    shell.name='station_'+ids[ix]
    shell.parent=None
    for ob in moving:
        ob.name=ids[ix]+'_'+ob.name.split(' • ')[-1].replace(' ','').replace('-','Minus')
        ob.parent=shell
    export(shell)
