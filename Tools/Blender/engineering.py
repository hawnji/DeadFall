"""DeadFall field engineering. Run with Blender 5.2, passing a staging directory after --."""
import bpy,bmesh,math,random,sys
from pathlib import Path
from math import sin,cos,pi,tau,radians as rad
from mathutils import Vector as V,Matrix as M
out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(parents=True, exist_ok=True)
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
# Tripod hub, power pack and bearing race
for z,r,h,c in [(.334,.09,.158,black),(.324,.105,.085,olive),(.29,.11,.016,gun),(.379,.113,.025,silver),(.448,.133,.116,deep),(.51,.131,.023,gun),(.563,.093,.09,black),(.664,.063,.154,silver),(.733,.09,.072,olive),(.788,.115,.045,gun),(.819,.153,.027,deep),(.844,.163,.022,accent),(.866,.176,.028,black)]:cyl((0,0,z),r,h,c,Z,16)
striped(.565,.098,.066,12)
for i in range(12):
    d,u=angles(tau*i/12)
    beam(d*.11+Z*.414,d*.11+Z*.488,.024,.041,olive,u)
    bolt(d*.142+Z*.858,Z,.01)
for s in [-1,1]:
    cable([(s*.051,.075,.405),(s*.096,.123,.507),(s*.091,.132,.657),(s*.053,.108,.762),(s*.045,.082,.827)],.012)
plate((0,-.122,.45),.124,.075,.047,gun,.009)
plate((0,-.148,.45),.086,.032,.006,rubber)
for i in range(4):plate((i*.019-.029,-.153,.45),.013,.018,.004,led if i!=3 else olive)
base=finish('eng_sentry_base')
legs=[];anchors=[]
for i,a in enumerate([rad(60),rad(-60),pi]):
    d,u=angles(a);p=d*.101+Z*.456;foot=d*.363+Z*.051
    v=foot-p
    cyl(p,.048,.109,black,u,12)
    for s in [-1,1]:bolt(p+u*.057*s,u*s,.026)
    beam(p,foot,.058,.06,gun,u)
    beam(p+v*.05,p+v*.6,.077,.077,olive,u)
    beam(p+v*.57,p+v*.66,.084,.085,amber,u)
    beam(p+v*.72,p+v*.87,.063,.065,silver,u)
    for s in [-1,1]:
        rod(p+u*s*.041+v*.12,p+u*s*.041+v*.51,.01,deep,7)
    plate(foot-Z*.03,.138,.106,.042,rubber,.017,u,d,.005)
    plate(foot-Z*.004,.119,.091,.022,gray,.014,u,d)
    cyl(foot,.029,.096,black,u,10)
    anchors.append(p+v*.42+d*.047)
    legs.append(finish('Outrigger'+str(i),p,base))
for j,p in enumerate(anchors):
    beam(p,anchors[j-1],.035,.008,'85623D',Z)
plate((0,anchors[0].y-.006,anchors[0].z),.087,.046,.015,black,.003)
plate((0,anchors[0].y-.015,anchors[0].z),.054,.03,.009,silver)
strap=finish('Ratchet',(0,0,anchors[0].z),base)
export(base)

headstage=True
# Sentry. Mount bearing meets the pedestal at .88 when the aim pivot is at 1.05.
cyl((0,0,-.144),.127,.061,gun)
cyl((0,0,-.109),.118,.024,silver)
box((0,.003,0),.444,.506,.234,black,.078)
box((0,.012,.111),.458,.473,.075,olive,.072,.009)
box((0,.063,.153),.286,.294,.025,deep,.032)
for i in range(7):box((0,.147-.027*i,.169),.195,.014,.009,gun,.004)
for s in [-1,1]:
    x=s*.226;u=Y*s
    plate((x,.012,.015),.524,.251,.074,olive,.065,u,Z)
    plate((s*.266,.022,.029),.368,.155,.012,deep,.033,u,Z)
    plate((s*.274,.037,.034),.32,.126,.01,olive,.026,u,Z)
    plate((s*.281,.105,.032),.046,.116,.005,accent,0,u,Z)
    for j in range(4):plate((s*.281,-.074+j*.028,.034),.014,.062,.006,gun,.003,u,Z)
    bolts((s*.266,.007,.017),.39,.183,.01,u,Z)
    cyl((s*.228,0,-.063),.081,.104,gun,X,16)
    cyl((s*.284,0,-.063),.056,.022,gray,X,12)
    bolt((s*.299,0,-.063),s*X,.03,black)
    plate((s*.109,-.252,.004),.212,.224,.067,olive,.038)
    bolts((s*.109,-.289,.004),.154,.157,.009)
    cyl((s*.109,-.296,0),.085,.067,gun,F,12)
    cyl((s*.109,-.321,0),.071,.022,gray,F,12)
    cyl((s*.109,-.341,0),.064,.029,black,F,12)
plate((0,-.26,.131),.298,.034,.034,accent,.006)
plate((0,.256,0),.34,.148,.06,deep,.021)
for j in range(5):plate((0,.285,j*.024-.046),.234,.014,.005,black,0,-X,Z)
# Hooded tracking lens
box((0,-.111,.153),.167,.14,.056,gun,.013)
plate((0,-.115,.213),.146,.112,.133,deep,.028)
lens((0,-.187,.214),F,.048,red)
box((0,-.137,.271),.166,.164,.015,olive,.014)
for s in [-1,1]:
    cyl((.174*s,.175,.172),.019,.056,gun)
    rod((.174*s,.175,.2),(.174*s,.211,.316 if s==1 else .266),.006,black,7,.003)
# Feed box with ribbed lid and individually linked cartridges.
box((.319,.034,-.014),.131,.32,.244,deep,.017)
box((.319,.034,.107),.151,.333,.037,olive,.018)
plate((.319,-.129,-.016),.092,.146,.01,olive,.009)
hazard((.319,-.137,.056),.083,.029,3)
for j in range(4):plate((.388,j*.052-.044,-.016),.012,.146,.01,olive,0,Y,Z)
for j in range(8):
    x=.172+.024*j;z=.14+.058*sin(pi*j/7)
    cyl((x,.012,z),.0105,.093,brass,Y,7)
    rod((x,-.034,z),(x,-.059,z),.01,copper,8,.003)
    cyl((x,.026,z),.012,.022,gun,Y,5)
head=finish('eng_sentry_head')
slides=[]
for i,s in enumerate([-1,1]):
    x=s*.109
    cyl((x,-.475,0),.039,.409,black,F,12)
    cyl((x,-.464,0),.054,.21,gun,F,12)
    for j in range(4):
        y=-.394-.045*j
        loft([[V((x+.055*cos(t*tau/10),y+k,.055*sin(t*tau/10))) for t in range(10)] for k in (-.006,.006)],gray,False)
    for j in range(6):
        a=j*pi/3
        plate((x+.054*sin(a),-.46,.054*cos(a)),.012,.197,.004,black,0,V((cos(a),0,-sin(a))),Y)
    cyl((x,-.558,0),.056,.018,amber,F,12)
    cyl((x,-.605,0),.04,.072,gray,F,12)
    cyl((x,-.693,0),.046,.098,gun,F,12)
    tube((x,-.768,0),.054,.02,.064,black,10,F)
    tube((x,-.79,0),.055,.018,.014,gray,10,F)
    for j in range(3):
        for sign in [-1,1]:plate((x+sign*.045,-.672-j*.023,0),.011,.026,.004,rubber,0,Y*sign,Z)
    slides.append(finish('Slide'+str(i),(x,-.32,0),head))
export(head)
# Quadcopter
box((0,0,.01),.266,.341,.107,gun,.075)
box((0,.007,.062),.261,.324,.067,olive,.068,.009)
box((0,.02,.096),.175,.233,.022,deep,.031)
for j in range(6):box((0,.084-.021*j,.11),.11,.012,.009,black)
for s in [-1,1]:
    box((.089*s,.002,.098),.019,.217,.007,accent)
    for j in [-1,1]:bolt((s*.068,j*.079,.111),Z,.006)
    box((.124*s,.007,.017),.041,.188,.086,deep,.018)
    cable([(.094*s,-.079,-.025),(.114*s,-.107,-.096),(.114*s,-.086,-.112),(.114*s,.078,-.112),(.095*s,.092,-.017)],.007)
plate((0,-.166,.027),.141,.055,.031,black,.013)
for s in [-1,1]:lens((s*.043,-.185,.03),F,.018,ice)
box((0,-.05,-.056),.148,.143,.059,deep,.028)
cyl((0,-.083,-.079),.045,.126,gun,X,14)
lens((0,-.115,-.093),V((0,-.848,-.53)),.034,blue)
lens((0,.042,-.081),-Z,.046,ice)
centres=[]
for i in range(4):
    d,u=angles(pi/4+i*pi/2);p=d*(.304*2**.5)+Z*.027;centres.append(p)
    beam(d*.089,d*.31+Z*.027,.07,.045,gun,u)
    beam(d*.141+Z*.021,d*.294+Z*.041,.062,.046,olive,u)
    for t in [.21,.233]:beam(d*t+Z*.032,d*(t+.014)+Z*.034,.064,.047,amber,u)
    rod(d*.151+Z*.048,d*.294+Z*.066,.009,deep,8)
    # Shared seams keep the guard open without three nested cylinders.
    n=18
    rows=[ringrow([p+V((r*cos(j*tau/n),r*sin(j*tau/n),z)) for j in range(n)]) for r,z in [(.131,-.028),(.146,-.028),(.146,-.016),(.146,.021),(.146,.03),(.131,.03)]]
    for j,col in enumerate([black,black,olive,black,gray,gray]):
        for l in range(n):
            a,b=rows[j-1],rows[j]
            face([a[l-1],a[l],b[l],b[l-1]],col)
    for k in range(3):
        v,w=angles(k*tau/3)
        beam(p-Z*.023,p+v*.14-Z*.023,.012,.012,gun,w)
    cyl(p-Z*.014,.029,.039,gun,Z,12)
    for t in [-1,1]:
        box(p+V((0,t*.14,.031)),.046,.013,.004,amber if i in [0,3] else red)
drone=finish('eng_drone')
rotors=[]
for i,p in enumerate(centres):
    p=p+Z*.009
    cyl(p,.023,.022,black,Z,12);bolt(p+Z*.014,Z,.013,brass)
    for k in range(3):
        v,w=angles(k*tau/3+i*.34)
        w=w*(-1 if i%2 else 1)
        poly(p,v,w,[(.012,-.01),(.048,-.021),(.105,-.014),(.125,.001),(.123,.015),(.069,.011),(.012,.006)],.006,'343E41')
        tip=[p+Z*.0036+v*x+w*y for x,y in [(.105,-.014),(.117,-.005),(.115,.014),(.103,.013)]]
        face(ringrow(tip if v.cross(w).z>0 else tip[::-1]),accent)
    rotors.append(finish('Rotor'+str(i),p,drone))
export(drone)

headstage=False
# Modular barricade. A real open slot between the brow and the main plates.
for s in [-1,1]:
    x=1.441*s
    cyl((x,.029,.693),.058,1.36,gun,Z,12)
    for z in [.122,.673,1.281]:cyl((x,.029,z),.065,.064,silver,Z,12)
    box((x,.033,.044),.117,.281,.088,rubber,.021)
    for j in range(3):
        plate((s*1.329,-.055,.267+.427*j),.124,.41,.136,gun,.018)
        plate((s*1.329,-.128,.267+.427*j),.058,.198,.02,accent if j==2 else gray)
        for dz in [-.149,.149]:bolt((s*1.329,-.133,.267+.427*j+dz),F,.017)
for z in [.09,.47,.874,1.302]:
    cyl((0,.034,z),.047,2.88,gun,X,12)
for j in range(4):
    x=(j-1.5)*.637
    box((x,.018,.68),.089,.09,1.21,gun,.015)
    for k in range(2):
        y=-.038-.041*k;z=.291+k*.422
        plate((x,y,z),.638,.478,.09,gray if (j+k)%3 else '485459',.05)
        plate((x,y-.05,z),.544,.312,.006,gun,.034)
        plate((x,y-.061,z),.511,.281,.018,'485257',.029,b=.004)
        for h in [-1,1]:
            plate((x,y-.074,z+h*.061),.38,.039,.018,gray,.0)
        bolts((x,y-.052,z),.543,.354,.016)
        if k==1 and j in [1,2]:
            plate((x,-.169,z),.196,.186,.027,deep,.019)
            for l in [-1,0,1]:plate((x+l*.037,-.184,z),.016,.094,.005,cream)
    if j in (0,3):
        plate((x,-.048,1.022),.633,.237,.126,gun,.022)
        plate((x,-.113,1.027),.548,.15,.014,olive,.023)
        bolts((x,-.125,1.027),.467,.086,.013)
        for k in range(6):plate((x-.127+k*.051,-.126,1.022),.021,.071,.017,black)
for z in [.952,1.122]:
    plate((0,-.041,z),1.283,.056,.192,black,.015)
    plate((0,-.142,z),1.25,.019,.013,silver)
plate((0,-.047,1.254),2.629,.231,.155,gun,.031,b=.009)
hazard((0,-.133,1.254),2.49,.112,20)
for x in [-1.212,-.62,0,.62,1.212]:
    for z in [1.176,1.335]:bolt((x,-.13,z),F,.012)
cyl((0,.026,1.358),.042,2.91,gray,X,12)
wall=finish('eng_barricade')
braces=[]
for s in [-1,1]:
    p=V((s*1.016,.095,1.061));b=p+V((0,.294,-1.022))
    cyl(p,.069,.166,black,X,10)
    for k in [-1,1]:bolt(p+X*.085*k,X*k,.032)
    beam(p,b,.081,.084,olive,X)
    beam(p.lerp(b,.19),p.lerp(b,.7),.105,.101,gun,X)
    beam(p.lerp(b,.675),p.lerp(b,.71),.107,.106,amber,X)
    box(b,.195,.126,.078,rubber,.023)
    cyl(b+Z*.026,.038,.133,gray,X,12)
    braces.append(finish('Brace'+str(len(braces)),p,wall))
export(wall)
# Insulated electric fence emitter
box((0,0,.039),.302,.302,.078,gun,.039,.006)
box((0,0,.091),.261,.261,.043,olive,.035,.006)
bolts((0,0,.081),.239,.239,.015,X,Y)
box((0,0,.216),.193,.192,.247,deep,.021,.006)
plate((0,-.101,.224),.15,.166,.02,gun,.012)
hazard((0,-.114,.177),.132,.043,4)
plate((0,-.116,.259),.089,.035,.009,accent,.004)
for j in [-1,0,1]:plate((j*.022,-.122,.26),.01,.019,.004,black)
cyl((0,0,.923),.055,1.175,gun,Z,12)
for z in [.356,.691,.744,1.056,1.401,1.514]:
    cyl((0,0,z),.096,.041,gray,Z,16)
    cyl((0,0,z+.021),.078,.017,brass,Z,16)
for j in range(4):
    z=.417+.075*j
    rod((0,0,z-.022),(0,0,z+.007),.071,light,16,.109)
    rod((0,0,z+.007),(0,0,z+.029),.109,'F0ECDD',16,.066)
for s in [-1,1]:
    cable([(s*.069,-.051,.311),(s*.122,-.051,.386),(s*.139,-.028,.454),(s*.142,-.016,.615),(s*.127,-.019,.728),(s*.091,-.013,.809)],.014,rubber,8)
    cable([(s*.038,.048,.29),(s*.108,.08,.374),(s*.106,.091,.68),(s*.066,.071,.76)],.01,copper)
for j in range(7):
    z=.783+.038*j
    cyl((0,0,z),.093,.03,copper,Z,12)
    ring=[[V((.094*cos(tau*t/12),.094*sin(tau*t/12),z+d)) for t in range(12)] for d in [-.007,.007]]
    loft(ring,blue,False)
cyl((0,0,.9),.048,.246,gun,X,12)
for s in [-1,1]:
    lens((s*.118,0,.9),s*X,.043,ice)
    plate((s*.067,0,1.231),.104,.317,.032,olive,.027,Y,Z)
    for z in [1.118,1.348]:bolt((s*.084,0,z),s*X,.01)
plate((0,-.058,1.226),.092,.294,.027,black,.016)
for j in range(5):plate((0,-.073,1.148+.038*j),.05,.019,.007,blue if j<4 else gray)
cyl((0,0,1.457),.076,.069,black)
cyl((0,0,1.465),.081,.036,accent)
rod((0,0,1.542),(0,0,1.579),.072,gun,12,.044)
cyl((0,0,1.585),.041,.03,blue,Z,12)
post=finish('eng_arc_post')
export(post)
head.location.z=1.05
drone.location=(1.6,0,1.1)
wall.location=(4,0,0)
post.location=(6.2,0,0)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Engineering.blend'),compress=True)
