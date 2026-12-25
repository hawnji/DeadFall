"""DeadFall | FOB Halcyon. Blender 5.2, metre units."""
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
def track(p,w,d,c):box(p,w,d,.035,c,.009)
def crate(p,w,d,h):
    p=V(p);box(p,w,d,h,olive,.035,.012)
    for s in S:box(p+Z*s*h*.385,w+.027,d+.019,.052,deep,.036)
    for s in S:decal(p+X*s*w*.307+F*(d*.5+.002),.032,h*.69,amber)
    decal(p+F*(d*.5+.003),w*.28,.067,cream)
def sack(x,y,z,w,theta):
    # tapered pressed ends and asymmetric soft corners
    u=X*cos(theta)+Y*sin(theta);v=Z.cross(u)
    p=V((x,y,z));rows=[]
    for k,m in [(-.5,.61),(-.36,1),(.29,1),(.5,.64)]:
        pts=[]
        for i in range(8):
            a=(i+.5)*tau/8
            def q(f):return math.copysign(abs(f)**.61,f)
            pts.append(p+u*k*w+v*(.246*m*q(cos(a)))+Z*(.155*m*q(sin(a))+R(-.016,.016)))
        rows.append(pts)
    loft(rows,random.choice(canvas))
    for i in [0,1,2]:line(rows[i][3]+F*.004,rows[i+1][3]+F*.004,.013,'564E37')
def screen(p,w,h,mode=0):
    p=V(p)
    plate(p,w,h,.089,gun,.034,b=.007)
    decal(p+F*.046,w-.055,h-.062,rubber)
    inner=p+F*.049
    decal(inner,w*.873,h*.776,nav)
    def rect(x,z,a,b,c):decal(inner+F*.002+X*x*w+Z*z*h,w*a,h*b,c)
    rect(-.202,.311,.37,.024,aqua)
    rect(.318,.311,.141,.034,warm)
    for j in range(6):rect(.241,-.264+j*.085,.22+.09*sin(j*4),.021,aqua if j!=4 else mint)
    if mode==1:
        for i in range(14):
            f=.19+.23*abs(sin(i*.74))
            rect(-.382+i*.031,-.285+f*.5,.018,f,mint if i<10 else warm)
    elif mode==2:
        for k in range(4):
            rect(-.18,.136-k*.128,.379,.089,'205159')
            rect(-.22+.018*k,.136-k*.128,.24-.033*k,.023,mint)
    else:
        p=inner-X*w*.16-Z*h*.036+F*.004
        for j in range(3):
            r=h*(j+1)*.09
            for i in range(14):
                a=i*tau/14;b=(i+1)*tau/14
                line(p+r*(X*sin(a)+Z*cos(a)),p+r*(X*sin(b)+Z*cos(b)),h*.009,'419089')
        for i in range(5):rect(-.18+.105*cos(i*3),-.02+.171*sin(i*7),.014,.032,warm)
def roof(W,wide):
    # Patchwork camouflage with a scalloped open edge and suspended cord runs.
    n=round(W*4);m=10
    def surf(i,j):
        a=i/n;b=j/m
        return V((W*(a-.5),-.48+b*2.60,3.641+.38*b-(.125 if wide else .136)*abs(sin(pi*a*(2 if wide else 1)))-.113*sin(pi*b)))
    colors=['454D30','666C43','828054','3F4732','A09663','555A39']
    pts=[[surf(i,j)+V((R(-.043,.043),R(-.054,.054),R(-.036,.036))) for j in range(m+1)] for i in range(n+1)]
    for i in range(n):
        for j in range(m):
            if random.random()<.151:continue
            a,b,c,d=pts[i][j],pts[i+1][j],pts[i+1][j+1],pts[i][j+1]
            col=colors[int(12+1.59*sin(i*.56+j*1.24)+1.92*sin(i*1.53-j*.51)+R(-1.1,1.1))%6]
            if R(0,1)<.21:face(ringrow([a,b,d]),col)
            else:face(ringrow([a,b,c,d]),col)
            if j==0:
                face(ringrow([a,a-Z*R(.072,.24),b-Z*R(.061,.182),b]),col)
    for i in range(0,n+1,3):
        for j in range(0,m,2):line(surf(i,j)-Z*.04,surf(i,j+2)-Z*.04,.021,black,-Z)
    for i in range(n):
        for j in [0,5]:
            line(surf(i,j)-Z*.053,surf(i+1,j+3)-Z*.053,.024,'373D2D',-Z)
    for j in [0,m]:
        for i in range(0,n,2):line(surf(i,j)-Z*.04,surf(i+2,j)-Z*.04,.042,deep)
def booth(W,tag):
    wide=W>6;random.seed(761);r=W/2;bw=W*.5;dw=3.2 if wide else 2
    # keep 1.95m depth clear for the game's live facility overlay
    box((0,2.2,2),W,.3,4,deep,.05)
    box((0,2.151,4.167),W,.396,.401,gun,.071,.02)
    decal((0,1.946,4.158),W-.33,.11,accent)
    box((0,.6,.019),W-.342,3,.038,charcoal,.06)
    for s in S:
        decal((s*(r-.305),.582,.041),.066,2.75,accent,X,Y)
        box((s*r,1,1.248),.195,2.58,2.496,moss,.04,.012)
        box((s*r,1,2.485),.222,2.65,.081,gray,.016)
        for y in [.13,1.81]:
            box((s*(r+.102),y,1.23),.044,.143,2.406,gun)
        decal((s*(r+.103),1,1.9),1.57,.149,amber,Y*s)
        vent((s*(r+.104),1,1.411),1.29,.489,5,Y*s)
        cyl((s*(r-.086),-.387,1.878),.068,3.756,gray,Z,8)
        for z in [.32,2.46,3.616]:
            cyl((s*(r-.086),-.387,z),.088,.114,amber if z==2.46 else gun,Z,8)
        beam((s*(r-.086),-.387,2.974),(s*(r-.086),.406,3.61),.055,.061,gun)
        for i in range(4):
            for j in S:
                sack(s*(r-.877)+j*.397+R(-.118,.118),-.443+R(-.092,.092),.164+i*.248,.842+R(-.051,.043),R(-.213,.213))
        for x in [r-.177,bw*.5+.134]:box((s*x,2.004,1.98),.105,.126,3.939,steel)
        # wiring from display racks into cable trays
        x=s*(r*.735)
        for k in range(2):
            xx=x+s*(k-.5)*.218
            cable([(xx,1.875,1.91),(xx,1.825,1.69),(xx+s*.135,1.81,1.446),(xx+s*.081,1.862,1.092),(xx-s*.116,1.898,.97),(s*.68,1.905,.97),(s*.58,1.913,.156)],.024,black,5)
        screen((x,1.937,2.29),r*.361,.897,1 if s<0 else 2)
        for j in range(2 if wide else 1):
            crate((s*(r-.736-j*.894),1.177,.386),.803,.681,.682)
        if wide:
            plate((s*(r-1.17),2.01,3.125),1.52,.295,.119,gun,.043)
            vent((s*(r-1.17),1.943,3.125),1.208,.157,4)
            for j in range(3):
                x2=s*(bw*.5-.122+.43*j)
                box((x2,.459,.457),.409,.684,.817,gun,.024)
                vent((x2,.11,.517),.284,.391,6)
                decal((x2,.109,.78),.256,.035,aqua)
            # Remote radio rack on each wing
            x=s*(bw*.5+.304)
            box((x,.447,.915),1.366,.749,.104,slate,.027)
            box((x,.539,1.14),.79,.456,.364,olive,.023)
            plate((x,.306,1.14),.728,.291,.025,gun,.013)
            decal((x,.29,1.179),.326,.111,black)
            decal((x,.287,1.179),.262,.038,aqua)
            for k in S:cyl((x+.274*k,.276,1.14),.055,.057,gray,F,8)
            for k in range(5):decal((x+(k-2)*.065,.29,1.056),.034,.025,amber)
            cyl((x+s*.289,.613,1.72),.018,.891,black,Z,5)
            cyl((x+s*.289,.613,1.394),.034,.244,gun,Z,6)
        # Frame bolts, warning tape, and inset vertical cable trays
        for z in [.284,1.253,2.14]:
            bolt((s*r,-.3,z),F,.017)
        for i in range(6):decal((s*(r-.39-i*.104),1.943,4.159),.039,.113,black)
        x3=s*(r-.311)
        plate((x3,1.977,1.874),.164,2.913,.104,gun)
        for i in range(8):decal((x3,1.922,1.341+.193*i),.127,.081,gray)
    plate((0,2.012,2.2),bw+.145,1.55,.097,black,.057)
    decal((0,1.961,2.2),bw,1.4,nav)
    # overhead strip light
    box((0,1.73,3.087),bw*.83,.243,.106,gun,.031)
    decal((0,1.605,3.087),bw*.814,.05,ice)
    # main console
    box((0,0,.124),dw,.847,.194,gun,.067)
    box((0,.017,.571),dw-.084,.773,.795,olive,.061,.021)
    for s in S:
        plate((s*dw*.238,-.382,.564),dw*.431,.645,.047,deep,.032,b=.008)
        bolts((s*dw*.238,-.407,.564),dw*.431-.083,.556,.012)
        vent((s*dw*.238,-.409,.474),dw*.294,.205,6)
        decal((s*dw*.238,-.41,.733),dw*.298,.046,khaki)
        cyl((s*(dw*.5-.102),-.428,.579),.025,.604,gray,Z,6)
    box((0,0,1.01),dw+.081,.926,.152,gun,.045,.014)
    decal((0,-.467,1.032),dw-.092,.041,accent)
    for s in S:
        x=(dw*.5-.207)*s
        for k in range(3):
            for j in range(2):decal((x+.073*(j-.5),-.22+.082*k,1.089),.057,.054,amber if k==0 else silver,X,Y)
    for x in ([-.88,.88] if wide else [0]):
        cyl((x,.169,1.126),.053,.216,gray)
        cyl((x,.169,1.228),.048,.379,black,X)
    base=finish(tag)
    roof(W-.16,wide)
    net=finish(tag+'-Net',(0,0,0),base)
    for j,x in enumerate([-.88,.88] if wide else [0]):
        screen((x,.17,1.51),1.063,.618,j)
        finish(tag+'-Display'+str(j),(x,.17,1.225),base)
    box((0,-.154,1.106),1.161,.351,.038,black,.032)
    for i in range(15):
        for j in range(4):
            if j==0 and i in range(4,11):continue
            decal(((i-7)*.071,-.153+(j-1.5)*.076,1.127),.058,.059,gray if i<13 else amber,X,Y)
    decal((0,-.267,1.127),.469,.058,light,X,Y)
    finish(tag+'-Keyboard',(0,-.154,1.106),base)
    # paired segmented shutter leaves pocket into the lower and upper frame
    for s in S:
        for k in range(5):
            z=2.2+s*(k+.5)*.14
            y=1.923-.024*k
            plate((0,y,z),bw,.139,.019,gray if k!=0 else gun)
            if k==0:decal((0,y-.012,z),bw-.07,.04,accent)
            finish(tag+'-Shutter'+str(s)+'_'+str(k),(0,y,z),base)
    return base
roots=[booth(6,'fob_booth'),booth(9,'fob_booth_fit')]

# Supply cache. The tray nests inside the case until the lid clears.
W=1.6
box((0,0,.075),1.61,.815,.15,gun,.054,.012)
box((0,0,.18),1.554,.753,.127,black,.026)
for s in S:
    plate((0,s*.373,.411),1.569,.579,.064,olive,.029,b=.008)
    box((s*.772,0,.406),.076,.751,.595,moss,.02)
    for y in S:
        x=s*.735
        for z in [.116,.632]:box((x,.366*y,z),.162,.121,.161,gray,.03)
        box((x,.389*y,.397),.073,.049,.419,gun)
        for z in [.116,.628]:bolt((x,.427*y,z),Y*y,.017)
        decal((s*.528,.407*y,.387),.087,.454,accent,-y*X)
        decal((s*.455,.407*y,.387),.019,.454,amber,-y*X)
    box((s*.785,0,.681),.068,.755,.059,gun)
    box((0,s*.39,.681),1.569,.061,.059,gun)
    plate((s*.816,0,.398),.455,.257,.03,gun,0,Y*s,Z)
    for k in S:cyl((s*.849,.167*k,.459),.041,.083,silver,X,6)
    cable([(s*x,y,z) for x,y,z in [(.864,-.167,.46),(.901,-.167,.341),(.907,-.135,.315),(.907,.135,.315),(.901,.167,.341),(.864,.167,.46)]],.021,black,5)
    cyl((s*.907,0,.315),.028,.211,gray,Y,8)
    for j in S:decal((s*.813,j*.256,.39),.043,.384,amber,s*Y)
    cyl((s*.482,.411,.715),.038,.271,steel,X,10)
    # draw catches
    plate((s*.338,-.416,.547),.178,.19,.051,gun)
    cyl((s*.338,-.455,.555),.029,.181,gray,X,8)
    for i in S:bolt((s*.338+i*.043,-.442,.479),F,.01)
plate((0,-.409,.402),.481,.276,.026,deep)
bolts((0,-.424,.402),.433,.232,.011)
hazard((0,-.425,.34),.364,.031,9)
for i in range(3):
    decal(((i-1)*.056,-.427,.454),.037,.089,cream)
    decal(((i-1)*.056,-.427,.512),.037,.012,amber)
for s in S:decal((s*.148,-.427,.46),.071,.022,led)
base=finish('supply_cache')
roots.append(base)
for s in S:
    x=s*.338
    plate((x,-.466,.664),.124,.24,.034,silver,.017)
    plate((x,-.492,.646),.078,.123,.023,gun)
    decal((x,-.507,.661),.045,.026,amber)
    cyl((x,-.444,.781),.019,.137,gray,X,7)
    finish('Catch'+str(s),(x,-.455,.555),base)
box((0,0,.79),1.629,.836,.148,olive,.046,.012)
box((0,0,.863),1.552,.757,.053,deep,.028)
box((0,0,.716),1.56,.776,.022,rubber,.03)
box((0,0,.703),1.415,.641,.014,charcoal,.031)
for s in S:
    for j in S:box((s*.739,j*.359,.808),.167,.144,.17,gray,.027)
    for x in [.453,.541]:
        decal((s*x,0,.894),.038 if x<.5 else .091,.721,amber,X,Y)
    for j in range(3):
        box((s*.501,(j-1)*.159,.693),.293,.065,.012,gray)
    box((s*.338,-.421,.798),.154,.055,.073,gun)
for j in range(3):
    k=.228-j*.139
    for s in S:line((s*.244,k-.128,.693),(0,k,.693),.046,accent,-Z)
for s in S:box((s*.321,0,.691),.028,.539,.015,olive)
finish('Lid',(0,.412,.714),base)
box((0,0,.279),1.439,.66,.054,gray,.025)
for x in [-.238,.235]:box((x,0,.398),.022,.633,.221,gun,.006)
for y in [-.156,.151]:
    p=V((-.478,y,.462));box(p,.399,.254,.294,deep,.013)
    box(p+Z*.135,.415,.266,.051,olive)
    box(p+Z*.17,.201,.055,.03,black)
    decal(p+F*.129,.222,.068,khaki)
    for j in range(3):decal(p+F*.132+X*(j-1)*.055,.022,.048,gun)
    for s in S:box(p+X*s*.2,.032,.097,.141,gray)
    box((0,y,.479),.389,.234,.319,'E9E9DB',.034)
    box((0,y,.587),.397,.242,.031,'A7B3AD')
    for u,v in [(X,Z),(X,Y)]:
        mid=V((0,y,.457))+(F*.119 if v==Z else Z*.184)
        decal(mid,.154,.051,'C53325',u,v)
        decal(mid+u.cross(v)*.001,.052,.154,'C53325',u,v)
for j in range(3):
    for s in S:
        x=.468+.104*s;y=(j-1)*.195
        p=V((x,y,.44))
        loft([[p+V((r*sin(i*tau/7),r*cos(i*tau/7),z)) for i in range(7)] for z,r in [(-.121,.051),(-.067,.084),(.048,.081),(.102,.051)]],moss)
        cyl(p+Z*.047,.083,.021,amber,Z,7)
        box(p+Z*.124,.084,.061,.061,gray)
        beam(p+Z*.153-X*.045,p+Z*.145+X*.073,.039,.015,silver,Y)
        beam(p+Z*.145+X*.071,p+Z*.021+X*.094,.039,.015,silver,Y)
        tube(p+Z*.127-X*.058,.035,.008,.009,silver,6,F)
finish('SupplyLift',(0,0,.279),base)
for i,o in enumerate(roots):
    export(o);o.location.x=i*15
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Field.blend'),compress=True)
