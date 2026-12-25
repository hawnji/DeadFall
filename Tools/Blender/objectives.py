"""DeadFall | mission objectives. Blender 5.2, metre units."""
import bpy,bmesh,math,random,sys
from pathlib import Path
from math import sin,cos,pi,tau,radians as rad
from mathutils import Vector as V,Matrix as M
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
navy='364854'; slate='526371';rust='994437'; scarlet='BC2B21';white='DBE1D8';gold='G_FFA31A';cyan='G_58DCF6';orange='EB5714'
S=(-1,1)
roots=[]
def root(n):
    o=finish('obj_'+n);roots.append(o);return o
def child(name,p):return finish(name,p,roots[-1])
def gauge(p,r):
    p=V(p)
    for a,b,c in [(1,.0,black),(.91,.18,silver),(.79,.3,cream)]:cyl(p+F*b*r,r*a,r*.22,c,F,12)
    for i in range(11):
        t=rad(-125+i*25);v=X*sin(t)+Z*cos(t)
        plate(p+F*.42*r+v*r*.62,.05*r,.18*r,.001,scarlet if i>7 else black,0,X*cos(t)-Z*sin(t),v)
    cyl(p+F*r*.46,r*.12,r*.08,black,F,8)
def needle(n,p,r):
    p=V(p)+F*.51*r
    beam(p-Z*r*.18,p+Z*r*.65,.068*r,.004,scarlet,X);child(n,p)
def vents(p,w,h,n,u=X,v=Z):
    for i in range(n):
        a=V(p)+v*((i+.5)/n-.5)*h
        plate(a,w,h/n*.54,.004,rubber,0,u,v)
        plate(a+v*h/n*.26+u.cross(v)*.002,w,h/n*.13,.004,gray,0,u,v)
def panel(p,w,h,c=navy):
    plate(p,w,h,.032,c,.025,b=.005);bolts(V(p)+F*.017,w-.044,h-.044,.006)
def pad(p,w,h):
    p=V(p);panel(p,w,h,gun)
    for i in range(12):plate(p+F*.024+X*(i%3-1)*w*.22+Z*(1.5-i//3)*h*.155,w*.176,h*.114,.012,silver if i!=11 else led,.003)
def grip(p,w,h,r,c):
    p=V(p);a=X*w/2
    cable([p-a,p-a+F*h*.77,p-a*.86+F*h,p+a*.86+F*h,p+a+F*h*.77,p+a],r,c,8)
# skids and tubular roll cage
for s in S:
    box((0,s*.345,.066),1.41,.13,.132,gun,.03,.012)
    for x in S:box((x*.53,s*.345,.155),.135,.12,.065,rubber,.016)
    cable([(s*.61,y,z) for y,z in [(-.364,.11),(-.364,1.028),(-.31,1.105),(.31,1.105),(.364,1.028),(.364,.11)]],.036,gray,6)
    cyl((0,s*.36,1.013),.025,1.22,gun,X)
hazard((0,-.414,.069),1.21,.073,13)
box((0,0,.223),1.23,.73,.085,deep,.035,.013)
box((.422,-.007,.588),.292,.53,.63,scarlet,.05,.023)
for z in [.38,.76]:
    box((.422,-.007,z),.303,.552,.064,black,.045)
    plate((.42,-.289,z),.072,.07,.014,silver,.009)
grip((.42,.105,.884),.17,.12,.022,scarlet)
cyl((.433,-.167,.919),.067,.043,gun)
for s in S:beam((.315,-.276,.458 if s==1 else .7),(.53,-.276,.7 if s==1 else .458),.019,.011,rust)
gpos=[(-.411,-.396,.747),(-.207,-.396,.747)]
box((-.291,-.317,.706),.508,.132,.388,olive,.036,.014)
panel((-.291,-.38,.706),.48,.352,gun)
for p in gpos:gauge(p,.083)
lens((-.423,-.402,.594),F,.049,red)
grip((-.21,-.4,.6),.122,.074,.014,black)
cable([(-.12,-.318,.57),(-.042,-.29,.452),(.058,-.23,.378),(.164,-.12,.43)],.017,black,5)
cable([(.11,.08,.78),(.11,.109,1.03),(.05,.109,1.094),(-.09,.109,1.094),(-.147,.109,1.18),(-.147,.109,1.45)],.048,gun,10)
for z,r,h,c in [(1.25,.081,.236,gray),(1.377,.085,.02,silver),(1.44,.054,.107,black)]:cyl((-.147,.109,z),r,h,c)
tube((-.147,.109,1.51),.055,.008,.04,black,16)
root('generator')
box((-.117,.02,.517),.687,.45,.5,deep,.05,.02)
for i in range(7):box((-.123,.025,.564+i*.047),.708,.479,.022,olive)
box((-.132,.02,.895),.708,.452,.091,olive,.045,.014)
for x in [-.4,-.17,.06]:cyl((x,.02,.946),.026,.018,silver,Z,6)
cyl((-.38,0,.474),.202,.361,gray,X)
tube((-.569,0,.474),.206,.026,.037,gun,16,X)
cyl((.095,-.231,.47),.136,.081,black,F)
child('Motor',(-.117,.02,.517))
for i in range(7):
    t=tau*i/7
    v=X*cos(t)+Z*sin(t);u=X*sin(t)-Z*cos(t)
    plate(V((.095,-.284,.47))+v*.071,.036,.103,.012,gray,.005,u,v)
cyl((.095,-.296,.47),.037,.022,brass,F)
child('Fan',(.095,-.284,.47))
for i,p in enumerate(gpos):needle('Meter'+str(i),p,.083)
# sloping CRT housings, raster graphics
def display(p,w,h,c,bg,tilt):
    p=V(p);v=Z*cos(tilt)+Y*sin(tilt);d=X.cross(v)
    for t,k,l,m in [(-.066,1,.16,navy),(.019,.945,.034,gray),(.041,.904,.026,rubber),(.054,.84,.006,bg)]:
        plate(p+d*t,w*k,h*k,l,m,.026,X,v,.006)
    def rect(x,z,a,b,m):plate(p+X*x*w+v*z*h+d*.06,w*a,h*b,.002,m,0,X,v)
    rect(0,.321,.745,.014,c)
    for i in range(4):rect(-.343+i*.042,.369,.03,.035,c)
    if c==gold:
        for i in range(24):
            a=tau*i/24
            plate(p-X*.167*w+v*.009+(X*sin(a)+v*cos(a))*.125+d*.061,.021,.032,.002,c if i<18 else gray,0,X*cos(a)-v*sin(a),X*sin(a)+v*cos(a))
        rect(-.167,0,.087,.118,c)
        for j in [-1,1]:rect(-.167+j*.026,.085,.01,.068,c)
        rect(-.167,.119,.061,.019,c)
    for i in range(15 if c!=gold else 0):
        size=.15+.2*(.5+.5*sin(i*1.07))+.135*i/15
        rect(-.35+i*.026,-.27+size*.5,.016,size,c)
    for i in range(5):rect(.121,.19-.09*i,.116+.115*sin(2*i)**2,.026,c)
    for i in range(7):rect(.327,.217-i*.078,.055,.049,c if i<5 else gray)
    return p+v*(-.342*h)+d*.062
box((0,0,.061),.68,.49,.122,gun,.061,.016)
box((0,.04,.47),.406,.34,.718,navy,.035,.016)
panel((0,-.135,.485),.35,.571)
vents((0,-.154,.32),.246,.149,7)
for s in S:
    cable([(s*x,y,z) for x,y,z in [(.225,.17,1.14),(.297,.237,.92),(.315,.225,.64),(.268,.14,.307),(.315,.203,.107),(.371,.265,.02),(.44,.34,.019)]],.018)
    box((s*.216,.01,.465),.035,.241,.667,gray,.01)
box((0,0,.829),.745,.462,.114,slate,.029,.01)
v=Y*.98+Z*.199
plate((0,-.228,.885),.75,.31,.06,gun,.02,X,v,.009)
for j in range(5):
    for i in range(14):
        if j==0 and 4<=i<=9:continue
        plate(V((0,-.228,.885))+v*((j-2)*.05)+X*((i-6.5)*.048)+X.cross(v)*.04,.04,.038,.021,gray if i<12 else amber,.004,X,v)
plate((0,-.345,.903),.27,.039,.023,silver,.005,X,v)
p=display((0,.007,1.19),.766,.493,cyan,'094782',.09)
box((0,.01,1.463),.806,.436,.05,gun,.034,.009)
for s in S:poly((s*.386,0,1.185),Y,Z,[(-.195,.26),(.188,.26),(.172,-.245),(-.089,-.245)],.035,slate,.006)
root('terminal')
plate(p,.567,.019,.005,cyan)
child('Download',p-X*.2835)
# containment desk
box((0,0,.065),1.08,.68,.13,black,.066,.014)
box((0,.036,.47),.986,.541,.754,navy,.062,.018)
for s in S:
    panel((s*.222,-.239,.481),.407,.561,slate)
    vents((s*.222,-.262,.348),.295,.167,8)
    grip((s*.22,-.259,.661),.173,.048,.012,gun)
    vents((s*.496,.04,.632),.303,.198,7,Y*s,Z)
box((0,0,.887),1.117,.72,.16,gun,.04,.014)
hazard((0,-.362,.895),.997,.069,15)
p=display((0,.063,1.216),1.042,.522,gold,'763908',.35)
for s in S:box((s*.467,.127,1.032),.083,.37,.172,gray,.027)
for i in range(6):
    x=-.43+.105*i
    cyl((x,-.222,.98),.035,.027,gray,Z,8)
    cyl((x,-.132,.974),.019,.014,led if i<4 else gold)
box((.283,-.202,.982),.357,.247,.032,black,.01)
for x in [.152,.414]:cyl((x,-.314,1.013),.026,.063,silver,X)
root('console')
for i in range(6):
    x=-.43+.105*i
    cyl((x,-.222,1.028),.011,.074,silver)
    cyl((x,-.222,1.062),.018,.039,rubber)
    child('Switch'+str(i),(x,-.222,.994))
for x in [.188,.378]:cyl((x,-.222,1.047),.017,.107,scarlet,X*0+Z)
cyl((.283,-.222,1.092),.244/10,.252,scarlet,X)
child('Pull',(.283,-.222,1.0))
for x in [.121,.445]:cable([(x,-.097,1),(x,-.097,1.149),(x,-.314,1.149),(x,-.314,1.008)],.008,silver)
for y in [-.097,-.314]:cyl((.283,y,1.149),.008,.324,silver,X)
box((.283,-.205,1.149),.325,.215,.006,'Glass_D9F4FF')
child('SafetyCover',(.283,-.314,1.006))

# cryo capsule
box((0,0,.079),1,1,.158,gun,.167,.02)
for z,r,h,c in [(.19,.479,.133,slate),(.285,.451,.065,silver),(.352,.424,.071,gun),(.396,.398,.024,cyan),(1.695,.402,.039,cyan),(1.741,.433,.066,gun),(1.834,.461,.132,slate),(1.929,.438,.061,silver),(1.977,.315,.046,navy)]:
    cyl((0,0,z),r,h,c,Z,14)
for i in range(4):
    d,u=angles(pi*.25+i*pi/2)
    for z,h,w,t,c in [(1.048,1.45,.094,.089,gray),(1.048,1.12,.061,.101,silver),(.427,.18,.132,.12,navy),(1.671,.18,.132,.12,navy)]:
        plate(d*.395+Z*z,w,h,t,c,.014,u,Z)
    for z in [.416,1.676]:bolt(d*.456+Z*z,d,.019)
for s in S:
    cable([(s*x,.04,z) for x,z in [(.36,.219),(.491,.261),(.522,.377),(.522,1.648),(.489,1.808),(.38,1.844)]],.036,gray,7)
    for z in [.49,1.566]:cyl((s*.522,.04,z),.051,.08,brass,Z,8)
panel((0,-.466,.211),.38,.197)
for i in range(4):plate((-.123+i*.047,-.485,.21),.033,.086,.004,cyan)
lens((.099,-.487,.211),F,.044,led)
random.seed(28)
for i in range(22):
    d,u=angles(tau*i/22)
    h=random.uniform(.04,.17)
    poly(d*.38+Z*.393,u,Z,[(-.055,0),(.056,0),(.017,h*.57),(0,h)],.021,white)
root('cryo')
cyl((0,0,1.041),.374,1.306,'G_51A9BE',Z,24)
for i in range(8):
    d,u=angles(tau*i/8)
    plate(d*.3745+Z*1.06,.009,1.251,.002,'G_91D6DD',0,u,Z)
child('Coolant',(0,0,.39))
for i in range(14):
    d,u=angles(random.random()*tau)
    cyl(d*.378+Z*random.uniform(.5,1.295),random.uniform(.008,.027),.009,ice,d,5)
child('Bubbles',(0,0,1))
for z,c in [(1.087,gun),(1.11,cyan),(1.131,gun)]:tube((0,0,z),.388,.011,.02,c,16)
child('Scanner',(0,0,1.11))
# reactor riser
for z,r,h,c in [(.731,.169,1.462,gray),(.073,.314,.146,navy),(.202,.206,.075,gun),(.744,.227,.057,silver),(.781,.219,.018,black),(.826,.227,.066,slate),(1.203,.225,.324,navy),(1.021,.241,.066,gray),(1.437,.235,.099,gray),(1.514,.136,.054,gun)]:
    cyl((0,0,z),r,h,c,Z,20)
for i in range(10):
    d,u=angles(i*tau/10)
    for z,r in [(.152,.263),(.867,.201),(1.499,.191)]:cyl(d*r+Z*z,.023,.026,gun,Z,6)
striped(.355,.172,.098,12)
for y,r,l,c in [(-.204,.17,.138,gun),(-.285,.136,.046,silver),(-.341,.072,.134,brass)]:cyl((0,y,1.25),r,l,c,F)
g=(.261,-.199,.732)
cable([(.1,0,.636),(.261,0,.636),(.261,0,.732),g],.033,brass)
gauge(g,.135)
cyl((0,0,1.623),.104,.166,'B65813')
for z in [1.541,1.711]:cyl((0,0,z),.119,.027,black)
root('valve')
needle('Pressure',g,.135)
p=V((0,-.411,1.25))
cable([p+.345*(X*cos(i*tau/32)+Z*sin(i*tau/32)) for i in range(33)],.032,scarlet,8)
for i in range(5):
    a=i*tau/5;v=X*sin(a)+Z*cos(a)
    beam(p,p+v*.346,.048,.037,scarlet,F.cross(v))
    if not i:cyl(p+.347*v+F*.064,.029,.159,black,F)
cyl(p,.084,.066,rust,F)
cyl(p+F*.042,.047,.026,silver,F,6)
child('Wheel',p)
for s in S:plate((0,s*.106,1.625),.099,.12,.013,gold,.019)
child('Beacon',(0,0,1.625))
# cold chain hard case
for z,w,d,h,c in [(.035,.483,.332,.07,gray),(.153,.49,.339,.218,white)]:
    box((0,0,z),w,d,h,c,.039,.008)
box((0,0,.266),.477,.318,.012,rubber,.021)
for s in S:
    box((0,s*.159,.269),.488,.027,.024,black,.008)
    box((s*.235,0,.269),.025,.318,.024,black,.008)
    for j in S:
        box((s*.217,j*.136,.141),.073,.081,.25,slate,.023,.006)
        for z in [.061,.22]:bolt((s*.217,j*.178,z),Y*j,.007)
    cyl((s*.136,.174,.282),.017,.11,gray,X)
    box((s*.16,-.172,.201),.067,.021,.091,gun,.006)
    for y in [-.091,0,.091]:box((s*.247,y,.154),.017,.024,.202,silver,.004)
for x in [-.07,.07]:plate((x,-.178,.166),.038,.072,.022,black,.006)
grip((0,-.179,.178),.14,.051,.013,rubber)
lens((0,-.173,.081),F,.016,led)
for i in range(13):plate((-.055+.009*i,-.171,.231),.003*(i%2+1),.027,.002,gun)
root('sample_case')
for s in S:
    x=s*.16
    plate((x,-.194,.252),.05,.116,.014,silver,.007)
    cyl((x,-.202,.21),.012,.056,gray,X)
    plate((x,-.203,.26),.031,.042,.006,gun)
    child('Latch'+str(s),(x,-.194,.203))
for i in range(3):
    x=(i-1)*.123
    cyl((x,0,.24),.05,.069,navy)
    cyl((x,0,.259),.035,.013,cyan)
    cyl((x,0,.271),.041,.012,cyan)
child('Specimens',(0,0,.22))
box((0,0,.321),.498,.349,.082,white,.038,.009)
box((0,0,.38),.455,.316,.04,white,.034,.006)
box((0,0,.284),.418,.292,.009,black,.02)
for s in S:
    box((s*.177,0,.401),.031,.297,.018,silver,.006)
    box((s*.16,-.18,.314),.059,.021,.032,gray,.004)
# three hooked biohazard crescents
for i in range(3):
    d,u=angles(i*tau/3+pi);a=V((0,0,.402))+d*.068
    rows=[]
    for j in range(17):
        t=rad(32+j*296/16);v=d*cos(t)+u*sin(t)
        rows.append(ringrow([a+v*.062,a+d*.018+v*.043]))
    for b,e in zip(rows,rows[1:]):face([b[0],b[1],e[1],e[0]],orange)
tube((0,0,.402),.063,.01,.002,orange,24)
child('Lid',(0,.174,.282))
# card pedestal
box((0,0,.043),.6,.6,.086,gun,.057,.011)
box((0,0,.107),.474,.449,.053,gray,.055,.009)
for i in S:
    for j in S:bolt((i*.24,j*.24,.087),Z,.018)
poly((0,0,.347),Y,Z,[(-.16,-.24),(.164,-.24),(.138,.274),(-.04,.244)],.291,navy,.016)
for s in S:
    vents((s*.158,.03,.39),.081,.133,5,Y*s,Z)
    bolt((s*.152,.04,.224),X*s,.012)
    bolt((s*.152,.04,.485),X*s,.012)
hazard((0,-.118,.325),.169,.041,6,X,Y*.21+Z*.978)
for s in S:plate((s*.15,.037,.349),.115,.362,.012,slate,.014,Y*s,Z)
v=Y*cos(.48)+Z*sin(.48);n=X.cross(v)
p=V((0,-.004,.617))
plate(p,.486,.42,.159,slate,.046,X,v,.013)
plate(p+n*.083,.415,.37,.023,black,.024,X,v)
for i in range(3):
    plate(p+n*.098-v*.119+X*(-.14+.044*i),.032,.042,.006,gray,.004,X,v)
plate(p+n*.098-v*.119+X*.093,.139,.033,.006,led,0,X,v)
for s in S:box((0,.018+s*.024,.748),.286,.031,.072,gun,.008)
root('keycard')
plate((0,.018,.844),.224,.182,.013,'FFD11D',.012)
plate((0,.009,.9),.217,.032,.004,black)
plate((-.066,.009,.844),.049,.044,.005,brass,.005)
for i in range(9):plate((.007+.009*i,.009,.838),.004,.044,.003,gun)
plate((0,.009,.92),.048,.009,.004,gray)
child('Card',(0,.018,.844))
# armoured locker
box((0,.273,1),1.18,.053,1.96,black,.019)
for s in S:
    box((s*.556,0,1),.086,.592,1.976,navy,.017,.006)
    box((0,0,1+s*.944),1.198,.6,.112,slate,.023,.012)
    box((s*.397,.23,1),.058,.051,1.77,gray)
    for i in range(6):plate((s*.397,.202,.39+i*.24),.028,.096,.005,black)
    for z in [.288,1,1.712]:cyl((s*.553,-.307,z),.036,.206,gun)
for z in [.548,1.51]:box((0,0,z),1.036,.47,.047,gray,.016)
for x in [-.311,0,.311]:
    box((x,.018,.317),.271,.343,.315,olive,.025,.009)
    box((x,.018,.435),.285,.355,.061,deep,.016)
    plate((x,-.157,.309),.119,.049,.005,cream)
    box((x,.018,1.712),.272,.382,.241,gun,.023)
    hazard((x,-.174,1.703),.24,.044,4)
for x in [-.26,.26]:
    plate((x,.167,1.035),.373,.558,.13,deep,.068,b=.017)
    for j in [-1,0,1]:box((x+j*.103,.069,1.023),.091,.106,.252,olive,.017)
plate((0,-.152,1.484),.806,.031,.009,ice)
root('locker')
for s in S:
    x=s*.267
    plate((x,-.259,1),.524,1.765,.074,navy,.035,b=.011)
    plate((x,-.302,1),.454,1.646,.019,slate,.039)
    plate((x,-.314,1),.367,1.435,.012,navy,.029)
    for k in S:
        for j in range(9):bolt((x+k*.202,-.318,.238+j*.19),F,.012)
        vents((x,-.323,1+k*.537),.27,.178,5)
    for z in [.288,1,1.712]:
        plate((s*.491,-.325,z),.131,.084,.035,gray,.014)
        cyl((s*.553,-.307,z),.039,.087,silver)
    for z in [.705,1.33]:plate((x,-.336,z),.408,.048,.041,gun,.009)
    cable([(s*.101,-.316,.86),(s*.101,-.397,.86),(s*.101,-.397,1.157),(s*.101,-.316,1.157)],.017,silver)
    if s==1:
        pad((.292,-.345,.996),.193,.269)
        plate((.292,-.367,1.179),.157,.049,.019,red,.007)
    child('Door'+str(s),(s*.553,-.307,1))
# nest in normalized hurtbox space
random.seed(17);R=random.uniform
tissue=['692933','7E3030','54202A','77605A','583438']
def lump(p,r,c,n=8,m=5,rough=.13):
    a=len(faces)
    rows=[]
    for j in range(m):
        t=pi*((j+.16)/(m-.68)-.5)
        row=[]
        for i in range(n):
            phi=tau*i/n
            v=V((cos(phi)*cos(t),sin(phi)*cos(t),sin(t)))*R(1-rough,1+rough)
            row.append(V(p)+V([v[k]*r[k] for k in range(3)]))
        rows.append(row)
    loft(rows,c)
def horn(path,r,c):
    rows=[]
    for j,p in enumerate(path):
        p=V(p);d=V(path[min(j+1,len(path)-1)])-V(path[max(0,j-1)])
        u,v=frame(d);rr=r*(1-.985*j/(len(path)-1))
        rows.append([p+rr*(u*sin(i*tau/6)+v*cos(i*tau/6)) for i in range(6)])
    loft(rows,c)
lump((0,0,-.202),(.405,.372,.312),tissue[2],11,7)
lump((.06,.064,-.016),(.262,.273,.343),tissue[0],10,6)
sacs=[]
for i in range(11):
    d,u=angles(tau*i/11)
    p=d*R(.244,.331)+Z*R(-.315,-.246)
    lump(p,(.151,.142,R(.159,.26)),random.choice(tissue),7,5)
    horn([p-Z*.049,p+d*.117-Z*.122,d*.435+u*.06-Z*.425,d*.517+u*.112-Z*.46],.06,tissue[3])
    if i%2 or i==0:
        b=d*.231+Z*R(-.191,-.056)
        horn([b,b+d*.097+Z*.119,b+d*.106+Z*.291,b+d*.08+Z*.394,b+d*.029+Z*.474],R(.041,.068),'C6AA82')
    if i in [1,4,7,10]:
        for k in range(3):
            a=p+d*.08+u*(k-1)*.053
            horn([a+Z*.118,a+d*.084+Z*.08,a+d*.094-Z*R(.016,.101)],.038,deep if k!=1 else olive)
for i in range(8):
    d,u=angles(tau*i/8+.013)
    a=d*.213+Z*R(-.104,.096)
    lump(a,(.129,.122,.154),random.choice(tissue),7,5)
    if i%3!=2:sacs.append((a+d*.082+Z*.088,R(.047,.083)))
    for j in range(3):
        v=d+u*(j-1)*.147
        cable([Z*.218+v*.08,v*.181+Z*.149,v*.316+Z*(a.z+.078),v*.376-Z*.143,v*.448-Z*.281],R(.002,.005),'C5B49D' if j else 'A65647',4)
for i in range(9):
    d,u=angles(tau*i/9)
    for j in range(2):
        p=d*.338-Z*(.073+.073*j)
        a=V((0,0,.246))+d*.153
        b=d*.397+u*.136-Z*.237
        points=[a,p+u*.093,d*.391+u*.082-Z*.143,b]
        for l,r in zip(points,points[1:]):beam(l,r,.005,.004,'C5B49D')
for i in range(6):
    d,u=angles(tau*i/6)
    horn([d*.122+Z*.15,d*.149+Z*.285,d*.115+Z*.394,d*.069+Z*R(.41,.511)],.045,tissue[1])
sacs.append((V((0,0,.283)),.109))
nest=root('nest')
for j,(p,r) in enumerate(sacs):
    lump(p,(r,r,r*1.23),'G_FF630C',8,5,.067)
    for i in range(2):lump(p+V((R(-r,r),-r*.754,-r*.61+i*r)),(r*.29,)*3,'G_FFAA1A',5,4)
    child('Pustule'+str(j),p)
for o in [nest,*nest.children]:
    for f in o.data.polygons:f.use_smooth=True
for o in [nest,*nest.children]:
    bpy.context.view_layer.objects.active=o
    mod=o.modifiers.new('Game mesh','DECIMATE')
    mod.ratio=.532
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # Resolve non-planar faces from the decimator before Unity imports the organic mesh.
    bm=bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(o.data)
    bm.free()
for o in roots:export(o)
for i,o in enumerate(roots):o.location.x=i*3
nest.scale=(2.2,2.2,1.5);nest.location.z=.7
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Objectives.blend'),compress=True)
