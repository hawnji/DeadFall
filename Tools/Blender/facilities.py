from pathlib import Path
# Blender 5.2. Run after weapons, infected, engineering and objectives. Pass output folder after --.
source=Path(__file__).with_name('halcyon.py').read_text()
exec(source[:source.index('S=(-1')])
models=Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/Models'
random.seed(1708)
def read(name):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(models/(name+'.fbx')),use_anim=False)
    bpy.context.view_layer.update()
    return [o for o in bpy.context.selected_objects if o.type=='MESH']
src=source
src=src[src.index('S=(-1'):src.index('roots=[booth')]
src=src[:src.index('        for i in range(4):\n            for j in S:')]+src[src.index('        for x in [r-.177'):]
src=src[:src.index('        # wiring')]+src[src.index('        # Frame bolts'):]
src=src.replace('3.641','3.811')
exec(src)
oldvent=vent
def vent(*args):
    if len(args)==6:return oldvent(args[:3],*args[3:])
    return oldvent(*args)
s=sc; font=bpy.data.fonts.load('C:/Windows/Fonts/bahnschrift.ttf')
dark='141D20'; gold='C29952'; paper='F1E8CE';green='G_98DE85'; violet='G_B890FF';glass='18363C'
def text(msg,x,y,z,h,c=paper,parent=None):
    cv=bpy.data.curves.new(msg,'FONT');cv.font=font;cv.body=msg;cv.size=h;cv.align_x='CENTER';cv.align_y='CENTER';cv.extrude=.001;cv.resolution_u=3
    ob=bpy.data.objects.new(msg,cv);s.collection.objects.link(ob);ob.parent=parent or root;ob.location=x,y,z;ob.rotation_euler.x=pi/2;ob.data.materials.append(mat(c));return ob
def item(n,p=(0,0,0),parent=None):return finish(code+' '+n,p,parent or root)
def group(n,p):
    o=bpy.data.objects.new(code+' '+n,None);s.collection.objects.link(o);o.parent=root;o.location=p;return o
def place(name,p,size,angle=0,par=None,head=False):
    old=set(s.objects);obs=read(name);new=set(s.objects)-old
    rot=M.Rotation(rad(angle),4,'Z')
    for o in obs:
        w=o.matrix_world.copy()
        if head:
            ids={g.index for g in o.vertex_groups if g.name in ['Head','Jaw','Neck']}
            keep={v.index for v in o.data.vertices if sum(g.weight for g in v.groups if g.group in ids)>.32}
            bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table()
            bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in keep],context='VERTS')
            bm.to_mesh(o.data);bm.free()
        o.modifiers.clear();o.parent=None;o.data.transform(rot@w);o.matrix_world=M.Identity(4)
        for i,ma in enumerate(o.data.materials):
            if not ma:continue
            n=ma.name.split('.')[0]
            o.data.materials[i]=mat(n.removeprefix('C_') if n.startswith(('C_','G_')) else gold if head else gray)
    for o in new-set(obs):o.parent=None
    ps=[v.co for o in obs for v in o.data.vertices]
    lo,hi=[V([fn(q[i] for q in ps) for i in range(3)]) for fn in (min,max)]
    if 'specimen' in name:
        for o in obs:
            bm=bmesh.new();bm.from_mesh(o.data)
            bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z<hi.z-(hi.z-lo.z)*.51],context='VERTS')
            bm.to_mesh(o.data);bm.free()
        ps=[v.co for o in obs for v in o.data.vertices]
        lo,hi=[V([fn(q[i] for q in ps) for i in range(3)]) for fn in (min,max)]
    a=size/max(hi-lo)
    for o in obs:
        o.data.transform(M.Scale(a,4)@M.Translation(-(hi+lo)/2))
        o.parent=par or root;o.location=p;o.name=code+' '+o.name
    return obs
tracks=[]
def motion(ob,travel=(0,0,0),turn=(0,0,0),a=.12,b=.52,c=.76,d=1,fn=None):
    def f(t):return ease((t-a)/(b-a))-ease((t-c)/(d-c))
    tracks.append((ob,ob.location.copy(),ob.rotation_euler.copy(),V(travel),V([rad(r) for r in turn]),fn or f))
    return ob
def ease(t):
    t=max(0,min(1,t));return t*t*(3-2*t)
def sweep(t):return sin(t*tau)*ease(t/.19)*ease((1-t)/.2)
def rotate(t):return ease((t-.12)/.77)
def boxplate(x,y,z,w,h,c):
    plate((x,y,z),w,h,.056,c,.033,b=.007);bolts((x,y-.032,z),w-.056,h-.052,.009)
def ring(x,y,z,r,c,t=.014):tube((x,y,z),r,t,.021,c,40,F)
def stand(x,y,z,r):
    for off,dr,h,c in [(0,1,.098,gun),(.065,.86,.038,accent),(.102,.91,.052,gray),(.14,.87,.034,black)]:
        cyl((x,y,z+off),r*dr,h,c,Z,24)
def cross(x,y,z,r,c):
    for w,h in [(r,r*.31),(r*.31,r)]:decal((x,y,z),w,h,c)
def wing(x,w,h=1.03):
    box((x,.669,h/2),w,.862,h,gun,.046,.012)
    box((x,.68,h),w+.058,.95,.092,gray,.047,.012)
    for a in S:
        xx=x+w*.235*a
        boxplate(xx,.226,h*.517,w*.437,h*.816,deep)
        vent(xx,.191,h*.377,w*.33,h*.279,6)
        box((xx,.175,h*.773),.251,.036,.048,black,.007)
    hazard((x,.195,h-.028),w*.849,.052,14)
def board(x,z,w,h):
    boxplate(x,1.889,z,w,h,gun);decal((x,1.856,z),w-.068,h-.088,dark)
    for a in S:decal((x+a*(w*.5-.032),1.852,z),.018,h-.24,accent)
def badge(x,y,z,w,txt,c=None):
    boxplate(x,y,z,w,.165,black);text(txt,x,y-.037,z,.095,c or paper)
def lamp(x,z,w=1.04):
    box((x,1.619,z),w,.245,.079,gun,.024)
    box((x,1.487,z-.012),w*.882,.038,.029,ice)
def ammo(x,y,z,n):
    box((x,y,z+.064),n*.05+.067,.228,.128,olive,.017,.007)
    for k in range(n):
        p=V((x+(k-(n-1)/2)*.05,y,z+.132))
        cyl(p,.019,.135,brass);rod(p+Z*.065,p+Z*.122,.018,copper,8,.001)
    decal((x,y-.115,z+.063),.139,.038,amber)
def cameraHead(x,y,z):
    cyl((x,y,z+.214),.036,.412,silver)
    box((x,y,z),.311,.514,.202,gray,.043,.009)
    box((x,y,z+.117),.343,.598,.045,gun,.022)
    for f,r,c in [(.26,.091,black),(.295,.072,steel),(.327,.057,black),(.346,.027,red)]:cyl((x,y-f,z),r,.049,c,F)
    motion(item('Pan tilt',(x,y,z)),turn=(0,0,39),fn=sweep)
def racks():
    for side in S:
        x=side*2.164
        board(x,2.19,1.128,1.909);lamp(x,3.17)
        for k in range(11):box((x,1.834,1.368+k*.158),1.006,.038,.033,gray,.004)
        for k,name in enumerate((['halberd_ar','breacher_12','wasp_smg','ranger_9'] if side<0 else ['vesper_dmr','anvil_lmg','kestrel_pdw','bulldog_44'])):
            z=2.771-k*.374
            place('weapon_'+name,(x,1.657,z),[.946,.95,.739,.432][k],90)
            for j in S:box((x+j*(.14 if k==3 else .247),1.763,z-.023),.034,.109,.109,accent,.009)
            decal((x-.378,1.806,z-.17),.166,.029,cream)
        wing(x,1.254,.835)
        for k in range(5):
            xx=x-.414+.196*k
            box((xx,.625,1.061),.145,.233,.309,black,.025,.007)
            for i in S:box((xx+.033*i,.501,1.056),.015,.022,.218,gray)
            box((xx,.624,1.216),.127,.152,.025,brass,.016)
        box((x,.615,.922),1.015,.343,.064,slate,.018)
        for j in S:box((x+j*.5,.62,1.02),.029,.335,.211,accent)
        for j in S:box((x+j*.369,.615,.77),.063,.107,.27,steel)
        motion(item('Magazine lift'),(0,0,.19),a=.35,b=.56,c=.7,d=.89)
        for j in S:
            xx=x+j*.272
            for i in range(7):
                zz=1.453+.232*i
                plate((xx,1.532,zz),.541,.222,.052,slate,.015,b=.006)
                vent(xx,1.50,zz,.409,.088,3)
            box((xx-j*.24,1.484,2.15),.046,.032,1.576,accent)
            motion(item('Security grille',(x+j*.545,1.532,2.15)),turn=(0,0,j*88),a=.035,b=.271,c=.788,d=.985)
    ammo(-.802,.005,1.095,5)
    place('att_sniper_scope',(.808,.046,1.21),.329,90)
    box((.808,.09,1.138),.275,.169,.086,black)
    item('Receiver stock')

def lab():
    x=-2.16
    wing(x,1.22,.737);lamp(x,3.17)
    for sgn in S:
        cyl((x+sgn*.477,.912,1.888),.039,2.31,gray)
        for k in range(6):cyl((x+sgn*.477,.912,1.963+k*.161),.044,.055,aqua)
    for z in [.844,2.967]:
        cyl((x,.93,z),.47,.154,gun)
        tube((x,.93,z+.048),.474,.033,.039,aqua,36)
        cyl((x,.93,z-.057),.481,.044,bone)
    cyl((x,.93,1.899),.344,1.964,'174E51')
    for j in range(7):
        a=j*pi/6
        cyl((x+cos(a)*.348,.93+sin(a)*.348,1.903),.014,1.88,aqua)
    for i in range(8):decal((x-.20,.635,1.284+.171*i),.071,.012,mint)
    badge(x,.369,.59,.86,'CRYO    /    03',aqua)
    item('Containment')
    place('obj_nest',(x,.48,1.934),.681)
    for j in S:cyl((x+j*.293,.301,1.916),.012,1.884,silver)
    item('Sample rails')
    for zoff,r,h,c in [(0,.487,.111,slate),(-.046,.489,.023,aqua),(.046,.49,.019,aqua)]:tube((x,.762,1.044+zoff),r,.076,h,c,40)
    box((x,.241,1.048),.255,.133,.158,gray,.04);decal((x,.171,1.046),.169,.055,ice)
    motion(item('Cryo scan collar'),(0,0,1.688),a=.145,b=.542,c=.611,d=.923)
    x=2.15;wing(x,1.24);board(x,2.573,1.166,1.098);lamp(x,3.17)
    screen((x,1.778,2.598),1.033,.776,1)
    for k in range(2):
        box((x+.136,.936,1.157+k*.285),.69,.227,.036,bone,.008)
    for k in range(6):
        xx=x-.114+k*.101
        cyl((xx,.938,1.325),.037,.324,aqua if k%2 else blue)
        cyl((xx,.938,1.522),.047,.096,light)
    # microscope with angled binocular head and rotating objective carrier
    x=2.041
    box((x,.476,1.118),.658,.384,.103,bone,.056,.012)
    beam((x+.177,.537,1.166),(x+.246,.537,1.742),.106,.152,bone)
    beam((x+.246,.537,1.742),(x-.024,.537,1.814),.124,.148,bone)
    cyl((x+.169,.426,1.49),.093,.11,black,F)
    box((x-.052,.452,1.357),.362,.252,.059,gun)
    cyl((x-.064,.452,1.396),.066,.022,ice)
    for i in S:
        a=V((x-.062+i*.049,.524,1.86));rod(a,a+V((-.06,-.133,.222)),.041,gun)
        cyl(a+V((-.054,-.132,.223)),.054,.059,rubber,V((-.21,-.49,.826)))
    box((x-.062,.508,1.842),.209,.163,.113,bone,.027,.007)
    box((x+.15,.495,1.352),.126,.155,.061,gun)
    item('Microscope')
    cyl((x-.064,.458,1.736),.128,.115,gray)
    for j in range(4):
        a=j*pi/2;u=X*cos(a)+Y*sin(a)
        rod(V((x-.064,.458,1.685))+u*.064,V((x-.064,.458,1.524))+u*.108,.03,brass if j==2 else silver)
    motion(item('Objective turret',(x-.064,.458,1.736)),turn=(0,0,180),a=.43,b=.727)
    for k in S:
        box((k*.796,.016,1.15),.245,.278,.118,light,.019)
        for l in range(3):
            xx=k*.796+(l-1)*.075
            cyl((xx,.007,1.288),.027,.181,aqua)
            cyl((xx,.007,1.386),.033,.04,blue)
    item('Vial blocks')
def shop():
    for k in S:
        x=k*2.164;wing(x,1.246,.847);stand(x,.648,.958,.468)
        board(x,2.479,1.082,1.242);lamp(x,3.161)
        for i in range(5):
            xx=x+(i-2)*.176
            h=.39+.13*(i%3)
            cyl((xx,1.73,2.356),.021,h,silver)
            cyl((xx,1.73,2.216),.048,.222,accent if i%2 else gray)
            if i%2:
                ring(xx,1.733,2.356+h*.5,.078,silver,.027)
            else:box((xx,1.734,2.356+h*.5),.104,.067,.032,gray)
        box((x,1.692,2.397),1.03,.046,.048,gun)
        badge(x,1.733,2.827,.969,'TORQUE   /   01' if k<0 else 'REPAIR   /   02')
        for j in S:
            cable([(x+j*.463,1.715,2.922),(x+j*.498,1.639,2.54),(x+j*.519,1.618,1.689),(x+j*.355,1.59,1.367),(x,1.54,1.084)],.022,amber if j<0 else black)
    item('Service pedestals')
    x=-2.164
    cyl((x,.648,1.226),.166,.216,gun);cyl((x,.648,1.318),.192,.09,amber)
    item('Spindle')
    swivel=group('Sentry alignment',(x,.648,1.33))
    place('eng_sentry_head',(0,-.018,.25),1.152,0,swivel)
    motion(swivel,turn=(0,0,43),fn=sweep)
    x=2.164
    for j in S:cyl((x+j*.229,.648,1.138),.055,.224,silver)
    item('Hydraulics')
    drone=group('Repair lift',(x,.648,1.25))
    place('eng_drone',(0,0,.128),1.025,0,drone)
    cyl((x,.648,.915),.079,.669,steel)
    motion(item('Lift piston'),(0,0,.515),a=.37,b=.637,c=.736,d=.965)
    cyl((0,0,0),.333,.041,steel);item('Lift flange',parent=drone)
    motion(drone,(0,0,.515),(0,0,92),a=.37,b=.637,c=.736,d=.965)
    for j in S:
        box((j*.786,.046,1.176),.259,.363,.18,gun,.019)
        for i in range(4):cyl((j*.786,-.08+i*.082,1.301),.037,.204,copper,X)
    item('Spare parts')
def radar(x,y,z,r):
    p=V((x,y,z));cyl(p,r,.098,black,F,28)
    for i in range(1,5):ring(x,y-.055,z,r*.237*i,aqua if i==4 else '35776D',.008)
    for i in range(12):
        a=i*tau/12;u=X*cos(a)+Z*sin(a)
        line(p+u*r*.81+F*.072,p+u*r*.921+F*.072,.012,aqua)
    for i in range(7):
        u=p+X*sin(i*8)*r*.647+Z*cos(i*5)*r*.48+F*.077
        decal(u,.041,.041,orange if i%3==0 else mint)
    item('Scope')
    line(p+F*.086,p+F*.086+Z*r*.92,.022,mint)
    motion(item('Sweep',p),turn=(0,720,0),fn=rotate)
def intel():
    for k in S:
        x=k*2.163;wing(x,1.236,.826);lamp(x,3.167)
        for i in range(3):
            z=1.45+.553*i
            screen((x,1.691,z),1.034,.531,(i+(k+1)//2)%3)
            box((x,1.792,z),1.072,.17,.559,gun,.031)
            decal((x-.381,1.631,z+.155),.066,.019,red)
        for i in range(4):
            z=.95+i*.091
            box((x,.734,z),.909,.527,.086,slate,.024,.007)
            vent(x-.192,.462,z,.401,.065,3)
            for j in range(7):decal((x+.063+j*.052,.464,z),.027,.026,violet if j<i+2 else green)
        item('Feed stack')
        cameraHead(x,1.026,2.843)
    for k in range(2):
        x=-2.172+4.344*k
        box((x,.538,1.732),.81,.093,.753,black,.076)
        cyl((x,.553,1.372),.068,.235,slate)
        radar(x,.453,1.72,.354)
    for j in S:
        cyl((j*.805,.002,1.14),.114,.099,black)
        rod((j*.805,0,1.178),(j*.791,-.061,1.297),.028,gray)
        cyl((j*.791,-.061,1.322),.058,.06,violet)
    item('Tracking controls')

def training():
    for k in S:
        x=k*2.146;wing(x,1.264,.809);lamp(x,3.181)
        board(x,2.144,1.145,1.855)
        badge(x,1.737,2.824,.928,'LANE   0'+str(1 if k<0 else 2),green)
        for j in S:
            for i in range(4):
                box((x+.45*j,1.818,1.313+.393*i),.077,.089,.357,gun,.015)
                decal((x+.45*j,1.768,1.313+.393*i),.032,.116,amber)
        box((x,.963,1.055),1.057,.404,.38,olive,.056,.013)
        hazard((x,.756,1.186),.951,.052,18)
        ammo(x,.435,.87,15)
        item('Trap')
        plate((x,1.047,1.847),.681,1.047,.049,cream,.115)
        plate((x,1.048,2.481),.343,.343,.047,cream,.074)
        box((x,1.087,1.328),.069,.087,.236,silver)
        cyl((x,.997,2.479),.098,.026,gun,F)
        for i in range(6):
            cyl((x,1.01-.013*i,1.953),.297-.047*i,.018,[charcoal,light,charcoal,light,charcoal,accent][i],F,22)
        for i in range(5):decal((x+.064*sin(44*i),.916,1.926+.127*cos(i)),.034,.031,black)
        o=item('Pop target',(x,1.047,1.223))
        def flip(t,k=k):
            h=.14 if k>0 else 0
            return 1-(ease((t-.068-h)/.129)-ease((t-.348-h)/.091)+ease((t-.477-h)/.105)-ease((t-.755-h)/.079))
        motion(o,turn=(76,0,0),fn=flip)
    for k in S:ammo(.787*k,.07,1.102,5)
    item('Range counter')
def trophies():
    for k,name,title in [(-1,'specimen','SPECIMEN ZERO'),(1,'orderly','THE ORDERLY'),(0,'brood','BROODMOTHER')]:
        x=k*2.164 if k else .79;y=.789 if k else -.063;z=1.067 if k else 1.148
        if k:
            wing(x,1.217,.935);lamp(x,3.171);board(x,2.019,1.112,1.943)
            for j in range(3):
                xx=x+(j-1)*.296
                plate((xx,1.817,2.373),.226,1.03,.032,('763F33','405469','455639')[j],.025)
                for a in S:decal((xx+a*.072,1.798,2.373),.021,.934,gold)
                cyl((xx,1.775,1.957),.137,.07,gold,F,10)
                cyl((xx,1.718,1.957),.108,.035,black,F,10)
                text(str((j+1)*10),xx,1.694,1.956,.095,cream)
        r=.439 if k else .224
        stand(x,y,z,r)
        scale=1 if k else .505
        badge(x,.155 if k else -.49,.787 if k else .809,1.096 if k else .563,title,cream)
        item('Museum case')
        ob=group(title,(x,y,z+.176))
        cyl((0,0,.097*scale),.321*scale,.199*scale,black)
        for j in [0,.153]:tube((0,0,(j+.028)*scale),.33*scale,.021*scale,.03*scale,gold,24)
        cyl((0,0,.218*scale),.194*scale,.144*scale,gold)
        item('Bust socket',parent=ob)
        place('zm_'+name,(0,0,.568*scale),.816*scale,0,ob,True)
        motion(ob,turn=(0,0,38 if k else 76),fn=sweep)
    for k in [-1]:
        for i in range(3):
            x=k*(.645+i*.121)
            box((x,-.105,1.123),.105,.148,.064,black,.01)
            cyl((x,-.105,1.243),.046,.186,gold);cyl((x,-.102,1.336),.078,.025,gold)
    item('Awards')
def command():
    for k in S:
        x=k*3.375;wing(x,1.734,1.06);lamp(x,3.16,1.586)
        board(x,2.179,1.645,1.749)
        screen((x,1.706,2.313),1.412,1.037,0 if k==-1 else 2)
        badge(x,1.68,1.584,1.362,'UPLINK   /   WEST' if k<0 else 'UPLINK   /   EAST')
        box((x,.674,1.308),1.31,.651,.384,olive,.042,.013)
        boxplate(x,.332,1.306,1.224,.329,black)
        for j in S:
            cyl((x+j*.467,.278,1.326),.102,.092,gray,F)
            cyl((x+j*.467,.215,1.326),.055,.032,gun,F)
        decal((x,.299,1.351),.596,.109,nav)
        for j in range(12):decal((x+(j-5.5)*.046,.29,1.336),.032,.033+.05*abs(cos(j)),aqua)
        for j in range(8):box((x+(j-3.5)*.081,.267,1.231),.047,.066,.048,amber if j==5 else gray)
        cyl((x,.645,1.797),.068,.594,gray)
        for j in S:
            xx=x+j*.585
            cyl((xx,.712,2.098),.018,1.462,black);cyl((xx,.712,1.708),.046,.49,gray)
        item('Field radio')
        p=V((x,.645,2.198));a=V((0,-.768,.64)).normalized();v=a.cross(X)
        for j in range(6):
            r=.119+j*.071
            tube(p+a*(r*r*.69),r,.074,.038,gray if j!=5 else amber,32,a)
        for j in range(3):
            ang=j*tau/3;u=X*cos(ang)+v*sin(ang)
            rod(p+u*.411+a*.132,p+a*.396,.013,black)
        cyl(p+a*.387,.069,.125,gun,a)
        cyl(p+a*.447,.058,.034,aqua,a)
        motion(item('Tracking dish',p),turn=(0,0,-43*k),fn=sweep)
    # Raised brass relief map between the existing dual terminals.
    stand(0,-.004,1.142,.334);cyl((0,0,1.32),.122,.195,steel);item('Plotter')
    cyl((0,0,1.318),.298,.044,nav)
    for i in range(7):
        for j in range(7):
            if (i-3)**2+(j-3)**2>10:continue
            h=.044+.091*sin(i+.77)**2*cos(j*.84)**2
            box(((i-3)*.061,(j-3)*.061,1.34+h/2),.056,.056,h,aqua if h>.095 else '42877E',.005)
    for i,j in [(1,3),(4,1),(5,5)]:
        cyl(((i-3)*.061,(j-3)*.061,1.494),.008,.217,amber)
        cyl(((i-3)*.061,(j-3)*.061,1.612),.022,.034,warm)
    motion(item('Tactical plot',(0,0,1.314)),(0,0,.11),(0,0,90),a=.406,b=.73)
    for j in S:
        x=j*1.175
        box((x,-.134,1.204),.601,.376,.204,gun,.034,.009)
        vent(x,-.329,1.201,.482,.122,4)
    item('Secure link')
orange='G_FF7725';bone='D0D2C5'
specs=[
('ARMORY','C75943','LOADOUTS','Weapon racks   /   magazine lifts',racks),
('RESEARCH LAB','559BD9','RESEARCH','Cryo scanner   /   microscope turret',lab),
('ENGINEERING WORKSHOP','EB902B','ENGINEERING','Sentry alignment   /   drone lift',shop),
('INTELLIGENCE CENTER','A879DB','INTELLIGENCE','Surveillance   /   radar sweep',intel),
('TRAINING RANGE','72B861','CLASS TRAINING','Pop-up targets   /   ammunition',training),
('TROPHY ROOM','D8C273','ACHIEVEMENTS','Boss casts   /   rotating exhibits',trophies),
('COMMAND CENTER','E4AB37','DEPLOYMENT','Tactical plot   /   tracking dishes',command)]
rooms=[]
for i,(title,tint,dept,desc,make) in enumerate(specs):
    code='%02d'%(i+1);wide=i==6;W=9 if wide else 6;mat(tint);accent=tint
    tag='H'+code;root=booth(W,tag);root.location.x=i*18
    for a in S:
        for j in range(3):
            sack(a*(W*.5-.55)+R(-.023,.024),-.443,.156+j*.239,.751,R(-.073,.073))
        for j in range(4):decal((a*(W*.5-.432-j*.119),-.809,.043),.053,.135,accent,X,Y)
    # Overhead unit designation below the existing canopy.
    box((0,-.382,3.274),W-.346,.131,.379,black,.038,.009)
    for a in S:
        xx=(W*.5-.636)*a
        decal((xx,-.452,3.274),.771,.212,accent)
        if a<0:text('H  /  '+code,xx,-.463,3.274,.159,black)
        else:hazard((xx,-.459,3.274),.622,.142,7)
        cyl((a*(W*.5-.221),-.456,3.274),.034,.043,mint,F)
    text(title,0,-.465,3.283,.267 if len(title)<17 else .232,paper)
    decal((0,-.461,3.123),W-.591,.022,tint)
    text('HALCYON   /   '+code,0,-.477,.833,.081,paper)
    item('Identification')
    make()
    rooms.append(root)
    print('finished',title,flush=True)

# Bake signs, then combine rigid parts by pivot. Leave the live board to Unity.
def combine(target, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [target,*parts]:o.select_set(True)
    bpy.context.view_layer.objects.active=target
    bpy.ops.object.join()
    bpy.ops.object.material_slot_remove_unused()

for i,base in enumerate(rooms):
    base.location.x=0
    bpy.context.view_layer.update()
    for o in list(base.children):
        if o.type=='FONT':
            bpy.ops.object.select_all(action='DESELECT')
            o.select_set(True)
            bpy.context.view_layer.objects.active=o
            bpy.ops.object.convert(target='MESH')
    prefix='fob_booth_fit-' if i==6 else 'fob_booth-'
    moving=[]
    for o,p,rot,v,turn,curve in tracks:
        if o.parent!=base:continue
        if o.type=='EMPTY':
            mesh=bpy.data.meshes.new('Pivot')
            obj=bpy.data.objects.new('Pivot',mesh)
            s.collection.objects.link(obj)
            obj.parent=base
            obj.location=p
            bpy.context.view_layer.update()
            combine(obj,list(o.children_recursive))
            o.parent=None
            o=obj
        o.name='Rig%d_%d'%(i,len(moving))
        moving.append(o)
        print(o.name,tuple(v),tuple(round(math.degrees(t)) for t in turn))
    fixed=[]
    for o in base.children:
        if o in moving:continue
        if o.name.startswith(base.name+'-'):o.name=prefix+o.name.split('-',1)[1]
        else:fixed.append(o)
    combine(base,fixed)
    base.name='fob_'+['armory','research','engineering','intel','training','trophy','command'][i]
    export(base)
    for part in base.children:part.name=base.name+'_'+part.name
