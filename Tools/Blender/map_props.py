"""DeadFall | map props. Blender 5.2, metre units."""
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
S=(-1,1);R=random.uniform
canvas=['817855','968965','A39771','716A4D']
slate='455052';charcoal='252E2F';moss='454E37';steel='647175';leaf='727950';khaki='B0AA81';cream='E1D9BA'
aqua='G_48D4C6';mint='G_A5F1C2';warm='G_FFB638';nav='0D3134';rust='A94F2A'
def decal(p,w,h,c,u=X,v=Z):
    p=V(p);a=u*w*.5;b=v*h*.5
    face(ringrow([p-a-b,p+a-b,p+a+b,p-a+b]),c)
def line(a,b,t,c,u=F):
    v=V(b)-V(a);decal(V(a)+v*.5,t,v.length,c,v.cross(u).normalized(),v.normalized())
def vent(p,w,h,n=6,u=X):
    for i in range(n):decal(V(p)+Z*((i+.5)/n-.5)*h,w,h*.56/n,rubber,u)
navy='364854'; slate='526371';rust='994437'; scarlet='BC2B21';white='DBE1D8';gold='G_FFA31A';cyan='G_58DCF6';orange='EB5714'
S=(-1,1)
roots=[]
def root(n):
    o=finish('prop_'+n);roots.append(o);return o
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
random.seed(467)
concrete='938F83';bright='D8D9CE';dark='21282D';mid='717C7C';pine='C9985F';sky='477294';wine='822A22';forest='526455';toxic='G_89BF43';glass='Glass_9ED4CC';fog='Frost_96C2C4'
def cub(p,w,d,h,c):box(p,w,d,h,c,min(w,d,h)*.113,min(w,d,h)*.038)
def grip(p,w,h,t,c,u=X,v=F):
    p=V(p);a=w*.5*u;b=h*v
    cable([p-a,p-a+b*.8,p-a*.85+b,p+a*.85+b,p+a+b*.8,p+a],t,c,7)
def lathe(p,profile,c,n=16):
    loft([[V(p)+Z*z+angles(i*tau/n)[0]*r for i in range(n)] for z,r in profile],c)
def oval(p,r,c,n=9,m=6):
    loft([[V(p)+V((r[0]*sin(tau*i/n)*sin(a),r[1]*cos(tau*i/n)*sin(a),r[2]*cos(a))) for i in range(n)] for a in [.11+j*(pi-.22)/(m-1) for j in range(m)]],c)
def ring(p,r,t,c,d=Z,n=18):
    a,b=frame(d)
    cable([V(p)+(a*cos(i*tau/n)+b*sin(i*tau/n))*r for i in range(n+1)],t,c,5)
def wear(p,w,h,n=25,c=silver,u=X,v=Z):
    for i in range(n):
        m=V(p)+u*R(-.48,.48)*w+v*R(-.48,.48)*h
        face(ringrow([m,m+u*R(.012,.062)*w+v*R(-.013,.013)*h,m+v*R(.002,.015)*h]),c)
def warning(p,w,u=X,v=Z):
    p=V(p);a=u*w;b=v*w;d=u.cross(v)
    face(ringrow([p-a*.5-b*.39,p+a*.5-b*.39,p+b*.5]),amber)
    face(ringrow([p+d*.002-a*.06+b*.238,p+d*.002-a*.18-b*.088,p+d*.002-b*.088,p+d*.002-a*.075-b*.319,p+d*.002+a*.161+b*.021,p+d*.002+a*.018+b*.021,p+d*.002+a*.127+b*.238]),black)
def split(p,u,v,w,h):
    a=V(p)
    for i in range(7):
        d=u*cos(i*.898)*w+v*sin(i*.898)*h
        b=a
        for j in range(1,4):
            e=a+d*(j*.102*R(.8,1.18))+u*R(-.052,.052)*w
            line(b,e,.005,bright,u.cross(v));b=e
def tag(p,w,h):
    decal(p,w,h,light)
    for j in range(12):decal(V(p)+F*.001+X*(j-5.5)*w*.067,w*R(.008,.055),h*.66,dark)
# 01 double-sided vertical bulkhead
for i in S:
    plate((i*.673,0,1.5),1.332,2.986,.16,gun,.059,b=.017)
    for j in S:
        u=X*j;v=Z;d=F*j
        def door(x,z,q):return V((x,-q*j,z))
        plate(door(i*.656,1.486,.087),1.048,2.61,.047,slate,.124,u,v,.01)
        plate(door(i*.654,1.547,.114),.916,2.197,.023,navy,.137,u,v)
        hazard(door(i*1.259,1.5,.086),2.913,.131,17,Z,-u)
        for z in [.122,2.875]:
            plate(door(i*.653,z,.113),1.084,.141,.048,gray,.031,u,v)
            bolts(door(i*.653,z,.14),.937,.065,.014,u,v)
        for z in [.547,.916,2.415]:
            plate(door(i*.676,z,.129),.799,.071,.021,gun,.016,u,v)
        wear(door(i*.659,1.498,.129),.816,2.017,31,mid,u,v)
        plate(door(i*.065,1.5,.122),.086,2.932,.04,gray,.011,u,v)
        for z in [1.1,2.21]:
            plate(door(i*.18,z,.14),.248,.123,.039,gun,.02,u,v)
            bolt(door(i*.168,z,.166),d,.028)
        if i<0:
            for q,r,col in [(.143,.57,gray),(.155,.464,rubber),(.168,.399,'20414A')]:
                plate(door(-.647,1.749,q),r,r,.018,col,.039,u,v)
            bolts(door(-.647,1.749,.168),.488,.488,.015,u,v)
            for k in range(-1,2):decal(door(-.647+k*.102,1.749,.183),.018,.413,steel,u,v)
        else:
            warning(door(.608,1.875,.145),.354,u,v)
            decal(door(.609,1.577,.143),.444,.048,amber,u,v)
root('door')
# 02 electrical transfer relay
cub((0,0,.796),1.27,.676,1.581,gray)
for z in [.082,1.565]:box((0,0,z),1.322,.729,.134,gun,.03,.011)
for s in S:
    plate((s*.294,-.351,.478),.541,.562,.043,slate,.026)
    bolts((s*.294,-.38,.478),.479,.497,.012)
    vents((s*.294,-.379,.491),.406,.369,10)
    vents((s*.639,0,1.187),.409,.42,8,s*Y)
    cyl((s*.57,-.354,1.108),.024,.578,silver)
plate((0,-.353,1.1),1.023,.625,.062,navy,.052,b=.009)
for x in [-.31,0,.31]:
    plate((x,-.387,1.123),.227,.466,.031,rubber,.03)
    for z,col in [(.941,scarlet),(1.312,led)]:decal((x,-.407,z),.158,.025,col)
    cyl((x,-.418,1.132),.059,.24,steel,X)
hazard((0,-.371,.811),1.024,.061,12)
warning((.008,-.404,.512),.191)
cable([(-.355,.09,1.59),(-.355,.09,1.924),(-.268,.09,2.032),(.242,.09,2.032),(.321,.09,1.96),(.321,.09,1.63)],.057,amber,10)
for x in [-.355,.321]:cyl((x,.09,1.68),.088,.12,gun)
cyl((.5,-.226,1.662),.094,.071,black)
lathe((.5,-.226,1.697),[(0,.082),(.114,.079),(.135,.051)],'G_F08914')
root('relay')
for i in range(3):
    x=(i-1)*.31
    beam((x,-.412,1.132),(x,-.59,1.132),.069,.064,gray,X)
    cyl((x,-.595,1.132),.04,.204,amber,X,9)
    child('Breaker'+str(i),(x,-.412,1.132))
# 03 door access lever
cub((0,0,.45),.69,.185,.886,gun)
plate((0,-.095,.45),.641,.817,.036,steel,.036,b=.008);bolts((0,-.116,.45),.57,.731,.014)
plate((0,-.129,.52),.423,.564,.043,navy,.031)
for x in [-.119,.119]:
    plate((x,-.156,.535),.061,.458,.035,rubber,.014)
    cyl((x,-.174,.516),.069,.089,silver,X,10)
for x,c in [(-.107,red),(.107,'194C2F')]:lens((x,-.128,.143),F,.068,c)
hazard((0,-.156,.769),.329,.033,8)
root('switch')
for x in [-.119,.119]:
    cyl((x,-.294,.516),.023,.24,scarlet,F)
cyl((0,-.414,.516),.045,.37,scarlet,X,12)
for s in S:cyl((s*.178,-.414,.516),.049,.027,wine,X,9)
child('Handle',(0,-.174,.516))
# 04 hinged junction box
cub((0,-.033,.35),.495,.066,.695,gray)
for s in S:
    box((s*.232,-.108,.35),.035,.135,.691,steel)
    box((0,-.102,.35+s*.331),.482,.135,.031,steel)
    cyl((-.25,-.177,.35+s*.211),.021,.138,gun)
for i in range(3):
    z=.178+i*.173
    box((0,-.092,z),.395,.041,.122,black,.009)
    for j in range(6):
        x=(j-2.5)*.058
        box((x,-.124,z),.048,.046,.092,cream,.005)
        box((x,-.153,z),.034,.023,.035,[sky,scarlet,black][(j+i)%3],.003)
        cable([(x,-.091,z+.029),(x,-.122,z+.077),(x-.019,-.125,z+.109),(-.195,-.096,z+.085)],.005,[copper,amber,sky,scarlet][(i+j)%4],5)
for x in [-.09,.09]:cyl((x,-.086,-.049),.03,.117,rubber,Z,8)
root('fusebox')
plate((0,-.189,.35),.497,.697,.031,slate,.018,b=.006)
warning((0,-.209,.447),.214)
vents((0,-.209,.161),.271,.118,5)
cyl((.183,-.213,.338),.022,.036,silver,F,8)
child('Cover',(-.25,-.177,.35))
# 05 bent vent with lifted corner
plate((0,-.018,.25),.894,.495,.036,gun,.024)
decal((0,-.038,.25),.814,.423,'080E11')
bolts((0,-.055,.25),.841,.452,.012)
root('wall_vent')
for i in range(7):
    z=.071+i*.061
    bend=[0,.037,.08,.043,0,0,0][i]
    p=[(-.413,-.052,z),(-.188,-.053,z),(.018,-.056-bend,z-.44*bend),(.203,-.057-bend*.33,z),(.419,-.056-.145*max(0,1-i*.41),z+.011)]
    for a,b in zip(p,p[1:]):beam(a,b,.039,.018,mid,(Z+Y*.43).normalized())
for x in [-.415,.415]:
    beam((x,-.06,.451),(x,-.06,.165),.033,.023,gray,X)
    beam((x,-.06,.165),(x,-.197 if x>0 else -.06,.034),.033,.023,gray,X)
child('Slats',(0,-.052,.46))
# 06 chain mounted work light
cyl((0,0,.835),.142,.064,slate)
cyl((0,0,.784),.067,.057,gun)
root('light_fixture')
for i in range(4):ring((0,0,.754-i*.058),.039,.009,silver,X if i%2 else Y,10)
lathe((0,0,0),[(.419,.237),(.438,.247),(.528,.095),(.584,.073),(.601,.034)],gray)
cyl((0,0,.38),.061,.108,black)
lathe((0,0,0),[(.126,.025),(.158,.087),(.231,.113),(.306,.079),(.36,.048)],'G_FFB953')
for z in [.131,.259,.386]:ring((0,0,z),.171,.009,gun)
for i in range(9):
    d=angles(tau*i/9)[0];cable([d*.205+Z*.427,d*.171+Z*.387,d*.171+Z*.131,d*.098+Z*.05,Z*.05],.009,gun,5)
child('Pendant',(0,0,.783))
# 07 spalled pillar with exposed reinforcement
rows=[]
for z,k in [(0,.02),(.48,.02),(1.33,.019),(1.67,.159),(1.91,.21),(2.234,.179),(2.472,.082),(2.577,.016),(3.7,.016)]:
    a=.35
    rows.append([V((x,y,z)) for x,y in [(-a,-a+k),(-a+k,-a),(a,-a),(a,a),(-a,a)]])
loft(rows,concrete)
for x,y in [(-.302,-.319),(-.327,-.263)]:
    cyl((x,y,1.94),.021,1.196,'824531',Z,7)
    for j in range(12):cyl((x,y,1.61+j*.066),.025,.014,copper,Z,6)
for s in S:
    for u in [X*s,Y*s]:
        d=u.cross(Z)
        plate(d*.353+Z*.241,.711,.461,.034,slate,.016,u,Z)
        bolts(d*.371+Z*.241,.622,.382,.016,u,Z)
        hazard(d*.352+Z*1,.693,.231,5,u)
        wear(d*.357+Z*1,.693,.218,19,concrete,u)
        wear(d*.351+Z*2.556,.62,1.59,33,'6C665A',u)
split((-.194,-.355,2.39),X,Z,.299,1.19)
root('column')
# 08 broken safety glazing
for x in [-1.448,0,1.448]:
    box((x,0,.599),.093,.166,1.198,gray,.016)
    box((x,0,.049),.117,.393,.098,gun,.019)
for z in [.058,.593,1.162]:box((0,0,z),2.984,.151,.074,steel,.019)
for s in S:
    x=s*.72
    box((x,0,.323),1.37,.091,.484,slate)
    box((x,0,.881),1.37,.036,.518,fog)
    for j in S:
        u=X*j
        plate((x,-.051*j,.321),1.262,.371,.023,mid,.039,u,Z)
        bolts((x,-.067*j,.321),1.139,.294,.012,u,Z)
        decal((x,-.022*j,.819),1.328,.029,cream,u)
        for k in range(8):decal((x+(k-3.5)*.151,-.023*j,.861),.091,.013,cream,u)
split((.887,-.024,.932),X,Z,1.123,.468)
root('partition')
# 09 pine slats, grain and corner shoes
for i in range(6):
    x=(i-2.5)*.154
    for u in [X,-X,Y,-Y]:
        d=u.cross(Z);a=u*x+d*.432+Z*.494
        plate(a,.151,.879,.048,random.choice([pine,'DEA76A','BF8A53']),.007,u,Z,.003)
        for j in range(7):
            p=a+d*.026+u*R(-.064,.064)+Z*R(-.413,.214)
            face(ringrow([p,p+u*.004,p+u*.003+Z*R(.044,.194)]),'86502E')
    box((x,0,.935),.15,.89,.057,pine,.004)
for u in [X,-X,Y,-Y]:
    d=u.cross(Z)
    for z in [.077,.907]:
        plate(d*.466+Z*z,.97,.134,.068,'E4B575',.009,u,Z)
        for s in S:
            plate(d*.504+Z*z+u*s*.397,.186,.141,.021,gray,.011,u,Z)
            for j in S:bolt(d*.521+Z*z+u*s*.397+u*j*.05,d,.014)
    if abs(u.x)>.5:
        b=(u*.696+Z*.719).normalized()
        plate(d*.476+Z*.495,.108,1.014,.049,'E2AD68',.006,b.cross(d),b)
    else:
        for s in S:cyl(d*.457+u*.166*s+Z*.589,.041,.063,gun,d,8)
        cable([d*.487-u*.166+Z*.589,d*.56-u*.147+Z*.511,d*.584+Z*.467,d*.56+u*.147+Z*.511,d*.487+u*.166+Z*.589],.019,'9F7748')
tag((.248,-.464,.648),.221,.124)
root('crate')
# 10 dented chemical drum
n=32
def drum(a,z,dr=0):
    dent=max(0,1-abs(z-.669)*6.4)*max(0,1-abs(a-.65)*2.05)
    return angles(a)[0]*(.283+dr-.054*dent)+Z*z
loft([[drum(i*tau/n,z) for i in range(n)] for z in [.022,.267,.525,.605,.679,.746,.866]],sky)
for z in [.028,.294,.557,.872]:tube((0,0,z),.297,.022,.037,gun if z in [.028,.872] else '426281',32)
for i in range(n):
    a=i*tau/n;b=(i+1)*tau/n
    face(ringrow([drum(a,.349,.003),drum(b,.349,.003),drum(b,.498,.003),drum(a,.498,.003)]),amber if i%8 else black)
    for z in [.275,.54,.857]:
        a2=a+R(.005,.048);end=z-R(.012,.122)
        face(ringrow([drum(a,z,.006),drum(a2,z,.006),drum(a,end,.006)]),random.choice([rust,'793D21',copper]))
for x in [-.173,.164]:cyl((x,0,.88),.043,.029,gray,Z,8)
decal((0,-.294,.423),.108,.108,cream,(X+Z).normalized(),(Z-X).normalized())
# corrosion pictogram
decal((0,-.299,.392),.089,.009,black)
for i in S:
    line((i*.044,-.301,.449),(i*.01,-.301,.431),.012,black)
    decal((i*.011,-.301,.416),.008,.011,black)
root('barrel')
# 11 paired staff lockers and hanging jacket
box((0,.254,.938),1.154,.055,1.806,forest,.021)
for x in [-.559,0,.559]:box((x,0,.937),.048,.567,1.801,'62746A',.013)
for z in [.073,1.471,1.815]:box((0,0,z),1.142,.544,.054,forest)
for s in S:
    for j in S:box((s*.49,j*.195,.061),.093,.09,.122,gun)
    for z in [.288,1.419]:cyl((s*.541,-.3,z),.023,.173,gray)
cyl((-.282,.013,1.343),.016,.52,silver,X)
cable([(-.283,.015,1.34),(-.282,.015,1.24),(-.469,.015,1.14),(-.104,.015,1.14),(-.282,.015,1.24)],.009,silver)
loft([[V((-.28+w*cos(i*tau/9),.043+d*sin(i*tau/9),z+R(-.019,.019))) for i in range(9)] for w,d,z in [(.159,.104,.49),(.179,.109,.872),(.18,.09,1.133),(.061,.075,1.218)]],'556A83')
for s in S:
    cable([(-.28+s*.126,.006,1.125),(-.28+s*.188,-.013,1.044),(-.28+s*.197,-.087,.834),(-.28+s*.172,-.119,.612)],.057,navy)
    beam((-.28+s*.063,-.061,1.216),(-.28,-.081,1.069),.052,.018,slate)
    plate((-.28+s*.079,-.073,.867),.112,.094,.02,slate,.014)
decal((-.28,-.08,.811),.009,.526,silver)
root('locker')
for s in S:
    x=s*.273
    plate((x,-.281,.934),.521,1.694,.045,'63786B',.023,b=.008)
    vents((x,-.31,1.546),.308,.216,6)
    vents((x,-.31,.254),.308,.128,4)
    tag((x,-.308,1.343),.201,.071)
    plate((s*.086,-.317,.939),.059,.179,.027,gun,.009)
    cyl((s*.086,-.344,.938),.022,.039,silver,F)
    wear((x,-.306,.643),.472,.458,36,gray)
    child('Locker'+str(s),(s*.541,-.306,.932))
# 12 wet bench
def cabinet(x,w,h,y,d,drawers):
    cub((x,y,h*.5),w,d,h,slate)
    for i in range(drawers):
        z=h*((i+.5)/drawers)
        plate((x,y-d/2-.011,z),w-.055,h/drawers-.028,.034,mid,.013,b=.004)
        grip((x,y-d/2-.027,z+h/drawers*.221),w*.37,.039,.012,gun)
cabinet(-.723,.895,.814,0,.793,2);cabinet(.808,.703,.814,0,.793,3)
box((.108,.322,.419),.794,.126,.786,gray)
for x,w in [(-1.132,.136),(.399,1.598)]:box((x,0,.864),w,.888,.098,bright,.012,.004)
for y in [-.372,.372]:box((-.734,y,.864),.67,.146,.098,bright)
box((-.733,0,.824),.666,.601,.023,steel)
cyl((-.732,0,.837),.057,.007,gun)
cable([(-1.129,.223,.91),(-1.129,.223,1.159),(-1.077,.223,1.212),(-.937,.223,1.212),(-.902,.223,1.16)],.021,silver,8)
for x in [-.214,.357]:cyl((x,.194,1.107),.013,.392,gun)
for z in [.929,1.076]:box((.068,.194,z),.635,.176,.034,steel,.009)
for i in range(5):
    x=-.166+.116*i
    lathe((x,.193,.948),[(0,.042),(.129,.048),(.214,.022),(.316,.022),(.322,.029)],glass,10)
    cyl((x,.194,1.012),.038,.118,[cyan,amber,toxic,scarlet,blue][i],Z,8)
box((.771,-.133,.948),.409,.377,.071,cream,.036,.009)
cable([(.874,-.135,.942),(.974,-.135,1.107),(.944,-.135,1.301),(.819,-.135,1.418),(.741,-.135,1.418)],.049,cream)
box((.759,-.145,1.165),.353,.284,.035,black)
cyl((.924,-.146,1.24),.072,.201,gun,Y,12)
cyl((.924,-.258,1.24),.041,.037,gray,F)
cyl((.707,-.144,1.421),.061,.147,cream)
rod((.702,-.137,1.46),(.601,-.219,1.614),.036,gray)
rod((.618,-.205,1.588),(.573,-.242,1.657),.037,black)
lathe((.261,-.189,.918),[(0,.081),(.019,.094),(.171,.03),(.244,.03),(.252,.04)],glass,14)
lathe((.261,-.189,.927),[(0,.075),(.061,.067)],'G_148B81',14)
root('lab_bench')
cyl((.707,-.144,1.336),.087,.033,gun)
for i in range(3):
    a=angles(i*tau/3)[0];rod(V((.707,-.144,1.326))+a*.058,V((.707,-.144,1.229))+a*.087,.018,silver)
child('Turret',(.707,-.144,1.336))
# 13 quarantine tank
for z,r,h,c in [(.117,.588,.226,slate),(.262,.537,.072,black),(.339,.556,.092,gray),(.404,.498,.035,toxic),(2.011,.498,.034,toxic),(2.079,.552,.109,gray),(2.205,.579,.147,gun),(2.328,.485,.099,steel),(2.391,.308,.023,black)]:cyl((0,0,z),r,h,c,Z,20)
for i in range(10):
    d,u=angles(i*tau/10)
    for z in [.112,2.194]:bolt(d*.59+Z*z,d,.022,steel)
for i in S:
    box((i*.5,.076,1.205),.073,.093,1.719,gun,.012)
    cable([(i*.414,.108,.317),(i*.554,.126,.482),(i*.568,.213,1.883),(i*.472,.147,2.193)],.026,brass)
tube((0,0,1.209),.478,.011,1.612,glass,24)
cyl((0,0,1.157),.452,1.479,'Fluid_81BD2F',Z,24)
for i in range(12):
    a=(i-6)*pi/12+pi;b=a+pi/12
    face(ringrow([angles(t)[0]*.438+Z*z for t,z in [(a,.42),(b,.42),(b,1.92),(a,1.92)]]),'G_76A928')
split((-.042,-.482,1.663),X,Z,.799,.962)
for i in range(12):decal((.241,-.424,.628+i*.092),.052 if i%3 else .089,.008,light)
root('tank')
# stylized sealed specimen, head bowed over tucked limbs
skin='101B19'
oval((-.111,0,1.603),(.179,.162,.223),skin)
oval((.059,.039,1.286),(.214,.137,.273),skin)
oval((.113,.034,1.014),(.177,.158,.173),skin)
cable([(.146,.041,1.036),(.214,.042,1.276),(.138,.01,1.476),(-.049,-.009,1.516)],.119,skin)
for i in S:
    y=i*.139
    cable([(.106,y,1.006),(-.216,y,1.174),(-.292,y,.836),(-.36,y,.782)],.073,skin)
    cable([(.112,y,1.38),(-.036,y*1.49,1.166),(-.253,y*1.31,1.278)],.055,skin)
    oval((-.232,y*1.18,1.254),(.069,.037,.053),skin,7,4)
child('Specimen',(0,0,1.2))
for i in range(21):
    d=angles(R(0,tau))[0]
    oval(d*.381+Z*R(.513,1.505),[R(.009,.021)]*3,toxic,5,3)
child('Gas',(0,0,1))
# 14 server cabinet
box((0,.012,1.104),.758,.908,2.156,black,.041,.01)
for s in S:
    box((s*.364,-.464,1.12),.052,.083,2.139,gray,.009)
    vents((s*.382,.106,1.624),.514,.469,11,Y*s)
    box((s*.361,.468,1.102),.056,.119,2.127,gun)
    for j in S:cyl((s*.299,j*.366,.045),.057,.09,rubber)
for i in range(11):
    z=.19+.179*i
    plate((0,-.46,z),.644,.157,.069,gun if i%3 else charcoal,.013,b=.004)
    for j in range(6):decal((-.266+j*.067,-.498,z),.052,.116,black)
    for j in range(5):decal((.181+.023*j,-.499,z-.034),.012,.016,led if j%2 else blue)
    decal((.206,-.498,z+.019),.118,.019,steel)
    y=.534+R(.026,.119);x=(1 if i%2 else -1)*.27
    cable([(x,.42,z),(x,y,z),(x*.35,y+.032,z-.056),(-x*.39,y+.031,max(.16,z-.346)),(-x,.581,max(.153,z-.417)),(-x,.44,max(.161,z-.321))],.013,[sky,copper,black,amber][i%4],5)
root('server_rack')
for i in range(11):
    for k in range(2):decal((-.269+k*.193,-.501,.22+i*.179),.022,.009,led if i%3 else blue)
child('Activity',(0,-.5,1.1))
# 15 racking
for s in S:
    for j in S:
        box((s*1.141,j*.293,1.082),.077,.083,2.164,gray,.009)
        for k in range(17):decal((s*1.141,j*.337,.117+.117*k),.026,.047,black,-j*X)
    beam((s*1.137,-.274,.18),(s*1.137,.269,1.777),.064,.031,mid,X)
for i in range(4):
    z=.167+i*.514
    box((0,0,z),2.369,.682,.074,mid,.011)
    for k in range(3):tag(((k-1)*.729,-.343,z),.172,.045)
    if i<3:
        for j in range(3):
            x=(j-1)*.711+R(-.033,.038)
            a=V((x,0,z+.037));h=R(.28,.423)
            if (i+j)%3:
                box(a+Z*h/2,.628,.545,h,random.choice(['9C734A','C39862','B68F65']),.012)
                box(a+Z*h*.69,.632,.549,.027,'866749')
                decal(a+Z*(h+.002),.085,.541,'D5B984',X,Y)
                decal(a+F*.275+Z*(h-.064),.086,.124,'D5B984')
                tag(a+X*.133+F*.277+Z*.114,.169,.113)
            else:
                box(a+Z*.137,.594,.49,.274,sky,.035)
                box(a+Z*.262,.626,.512,.039,navy,.018)
                plate(a+Z*.164+F*.25,.182,.048,.014,black,.011)
for i in S:
    box((i*.778,0,1.905),.568,.451,.297,olive,.039)
    box((i*.778,0,2.043),.594,.479,.042,deep,.016)
root('shelf')
# 16 mess table
cub((0,0,.739),2.178,1.482,.089,gray)
box((0,0,.786),2.129,1.428,.019,'879093',.035)
for i in S:
    x=i*.884
    cable([(x,-.564,.708),(x,-.564,.099),(x,-.497,.046),(x,.497,.046),(x,.564,.099),(x,.564,.708)],.043,gun,8)
    beam((x,-.562,.481),(x,-.214,.693),.038,.03,silver)
    for j in S:cyl((x,j*.567,.052),.055,.099,black)
cyl((0,0,.419),.029,1.81,steel,X)
p=V((-.329,-.119,.838));u=V((.952,.307,0));v=Z.cross(u)
plate(p,.649,.439,.067,navy,.043,u,v,.009)
for j in S:plate(p+u*j*.141+Z*.034,.243,.342,.036,mid,.029,u,v,.005)
cyl((.361,-.165,.813),.166,.027,cream)
for i in range(19):
    a=angles(R(0,tau))[0]*R(.008,.112)
    oval(a+V((.366,-.173,.841)),(.022,.016,.012),random.choice([olive,copper,'9D693F']),5,3)
cyl((-.09,.239,.861),.061,.159,silver,X)
tube((-.184,.239,.861),.061,.009,.028,black,12,X)
for i in range(9):decal((R(-.433,.103),R(.147,.368),.797),R(.02,.092),R(.012,.044),'663920',X,Y)
root('table')
# 17 office workstation
cabinet(.623,.619,.693,0,.784,3)
for y in [-.34,.34]:box((-.857,y,.364),.071,.071,.728,gun,.011)
box((0,.368,.47),1.842,.047,.413,'69462F')
box((0,0,.748),1.989,.892,.108,'895935',.027,.011)
for i in range(67):
    x=R(-.968,.815);y=R(-.431,.437)
    face(ringrow([V((x,y,.803)),V((x+R(.065,.147),y+.001,.803)),V((x,y+.004,.803))]),random.choice(['60422D','B7804A']))
cyl((-.21,.139,.842),.211,.078,gray)
plate((-.21,.135,1.117),.641,.496,.456,'BAAF96',.044,b=.019)
plate((-.21,-.108,1.137),.569,.387,.067,cream,.036,b=.011)
plate((-.21,-.149,1.142),.501,.326,.031,'172D2C',.029)
for i in range(6):decal((-.333+R(-.032,.032),-.167,1.222-i*.031),R(.084,.147),.011,'G_63B886')
for i in range(6):decal((-.366+i*.04,-.096,.928),.029,.018,gun)
vents((.114,.16,1.184),.238,.168,8,Y)
box((-.197,-.29,.829),.603,.172,.047,cream,.013)
for i in range(14):
    for j in range(4):decal((-.452+i*.039,-.344+j*.035,.856),.034,.028,gray if i<12 else sky,X,Y)
for i in range(6):
    t=R(-.67,.47);u=X*cos(t)+Y*sin(t);v=Z.cross(u);p=V((R(.323,.678),R(-.241,.068),.807+i*.002))
    decal(p,.231,.321,bright if i%2 else cream,u,v)
    for j in range(6):decal(p+Z*.0006+v*(.084-j*.026),R(.11,.206),.004,gray,u,v)
tube((-.721,-.097,.892),.091,.009,.177,cream,16)
cyl((-.721,-.097,.957),.079,.014,'36211A')
grip((-.791,-.097,.893),.104,.088,.013,cream,Z,-X)
root('desk')
decal((-.401,-.168,1.027),.036,.012,'G_9BE672')
child('Cursor',(-.401,-.168,1.027))
# 18 standby generator
box((0,0,.093),1.777,1.313,.186,gun,.058,.013)
box((0,0,.764),1.647,1.227,1.167,slate,.064,.017)
box((0,0,1.378),1.724,1.301,.121,gray,.038)
hazard((0,-.661,.107),1.487,.101,18)
for s in S:
    vents((s*.828,0,.867),.854,.618,13,s*Y)
    box((s*.769,-.625,.742),.059,.061,1.075,gun)
plate((-.361,-.621,.784),.729,.899,.062,gun,.036)
tube((-.363,-.671,.791),.317,.046,.074,steel,24,F)
cyl((-.363,-.663,.791),.277,.036,rubber,F)
for k in range(6):
    a=k*pi/6;v=Z*cos(a)+X*sin(a)
    beam(V((-.363,-.746,.791))-v*.29,V((-.363,-.746,.791))+v*.29,.012,.024,black,F)
plate((.358,-.621,.78),.631,.891,.057,gray,.021)
gpos=[(.207,-.659,1.016),(.509,-.659,1.016)]
for p in gpos:gauge(p,.124)
vents((.361,-.657,.515),.466,.234,8)
for i,c in enumerate([led,gold,red]):lens((.218+i*.133,-.659,.747),F,.041,c)
cable([(.566,.147,1.414),(.566,.147,1.581),(.422,.147,1.714),(-.311,.147,1.714),(-.441,.147,1.587),(-.441,.147,1.416)],.081,gun,10)
cyl((.043,.147,1.712),.115,.565,gray,X,12)
root('generator')
p=V((-.363,-.708,.791))
for i in range(7):
    t=i*tau/7;v=X*cos(t)+Z*sin(t);u=X*sin(t)-Z*cos(t)
    poly(p,u,v,[(-.014,.038),(.032,.035),(.111,.218),(.056,.252),(-.043,.208)],.019,steel)
cyl(p,.069,.043,brass,F)
child('Rotor',p)
for i,p in enumerate(gpos):needle('Dial'+str(i),p,.124)
# 19 extinguisher
plate((0,-.013,.316),.184,.469,.026,gun,.021)
lathe((0,-.116,0),[(.006,.063),(.027,.081),(.455,.081),(.483,.073),(.508,.044),(.517,.023)],scarlet,18)
for z,h,r,c in [(.036,.046,.085,black),(.221,.163,.085,bright),(.363,.034,.087,gun),(.529,.044,.027,brass)]:cyl((0,-.116,z),r,h,c,Z,14)
for i in range(6):decal((0,-.204,.186+i*.014),.069,.005,gray)
decal((0,-.204,.279),.066,.014,scarlet)
beam((-.014,-.116,.546),(.137,-.116,.537),.019,.018,gun,Y)
beam((-.014,-.116,.554),(.116,-.116,.602),.018,.014,scarlet,Y)
ring((.053,-.158,.529),.023,.003,brass,F,14)
gauge((0,-.155,.536),.025)
cable([(-.017,-.116,.541),(-.097,-.116,.559),(-.142,-.116,.524),(-.156,-.116,.437),(-.135,-.116,.297),(-.101,-.116,.252)],.014,rubber)
rod((-.108,-.116,.269),(-.094,-.116,.15),.017,black,9,.034)
root('extinguisher')
# 20 weathered concrete planter and deadwood
box((0,0,.069),1.201,1.201,.138,gray,.055)
box((0,0,.31),1.324,1.324,.429,concrete,.058,.019)
box((0,0,.534),1.392,1.392,.109,'A9A290',.057)
box((0,0,.59),1.22,1.22,.021,'524034',.062)
for i in range(38):
    p=V((R(-.55,.55),R(-.55,.55),.602));oval(p,(R(.012,.061),.027,.018),random.choice(['72593B','736251',gray]),5,3)
def twig(ps,r,n=6):
    for i in range(len(ps)-1):rod(ps[i],ps[i+1],r*(1-i/(len(ps)-.95)),'675D52' if i==0 else '797468',n,max(.004,r*(1-(i+1)/(len(ps)-.95))))
twig([(0,0,.563),(.064,.019,.786),(-.032,0,1.061),(-.009,.042,1.336),(.154,.077,1.576),(.091,.092,1.826)],.099,9)
for i in range(8):
    d,u=angles(i*2.39);a=V((.044,0,.683))
    twig([a,d*.177+Z*.61,d*.341+Z*.594],.049)
    a=V((-.013,.026,1.017+i*.055));b=a+d*R(.187,.284)+Z*.126;c=b+d*.099+Z*.165;e=c+d*.14+u*.08+Z*R(.018,.177)
    twig([a,b,c,e],.046-i*.003)
    twig([b,b-u*.144+d*.077+Z*.109,b-u*.183+d*.22+Z*.227],.023)
    twig([c,c+Z*R(.119,.217)+u*.048],.018)
split((-.249,-.666,.316),X,Z,.697,.411)
root('planter')
for m in bpy.data.materials:
    b=m.node_tree.nodes.get('Principled BSDF')
    if m.name.startswith(('Glass','Frost','Fluid')):
        b.inputs['Alpha'].default_value=.085 if m.name.startswith('Glass') else .18 if m.name.startswith('Fluid') else .49
        b.inputs['Roughness'].default_value=.26
    if m.name.startswith('G_'):b.inputs['Emission Strength'].default_value=1.55
for i,o in enumerate(roots):o.location=V((i%5*5,i//5*5,0))
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Props.blend'),compress=True)
if 'export' in sys.argv:
    dims=[(2.7,.25,3),(1.3,.7,1.6),(.7,.2,.9),None,None,(1.4,.5,.14),(.7,.7,3.7),(3,.4,1.2),(1,1,1),None,(1.2,1.2,1.8),(2.4,.9,.95),(1.2,1.2,2.4),(.8,1.1,2.2),(2.4,.7,2.2),(2.2,1.6,.8),(2,.9,1.2),(1.8,1.4,1.8),None,(1.4,1.4,1.8)]
    for i,o in enumerate(roots):
        o.location=V((0,0,0))
        dim=dims[i]
        f=V(tuple(1/d for d in dim)) if dim else V((1,1,1))
        offset=Z*(dim[2]*.5 if dim else [.35,.25,.31][[3,4,18].index(i)] if i!=9 else 0)
        if i==5:offset=Z*(.867-.07)
        for obj in [o,*o.children]:
            for v in obj.data.vertices:v.co=(v.co-(offset if obj==o else V((0,0,0))))*f
            if obj!=o:obj.location=(obj.location-offset)*f
            bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free()
        export(o)
