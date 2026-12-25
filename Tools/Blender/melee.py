from pathlib import Path
import bpy, sys, math, random
sys.path.insert(0,str(Path(__file__).resolve().parent))
from arsenal import bm,Model,Suit,hand,V,X,Y,Z,export,BLACK,RUBBER,ink,steel,edge,alloy,poly,rubber,amber
from soldier import glove
from mathutils import Vector
import heavy as h
from arsenal import box,side,bar,screw

silver='C_BCC8CC'
satin='C_798892'
rust='C_843F26'
oxide='C_58362B'
worn='C_B55E30'
blood='C_511D1A'
red='C_822F2B'
rng=random.Random(71)
def begin(id):
    global m
    h.start('weapon_'+id)
    m=h.m
def rod(p,q,r,c,n=10):
    p,q=bm.to_b(p),bm.to_b(q)
    bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=(p-q).length,location=(p+q)/2)
    o=bpy.context.object
    o.rotation_euler=(q-p).to_track_quat('Z','Y').to_euler()
    o.data.materials.append(bm.material(c))
    m._add(o)
def line(pts,r,c):
    for p,q in zip(pts,pts[1:]):rod(p,q,r,c)
def ring(x,y,z,r,w,c):
    bpy.ops.mesh.primitive_torus_add(major_segments=36,minor_segments=8,major_radius=r,minor_radius=w,location=bm.to_b((x,y,z)),rotation=(0,math.pi/2,0))
    o=bpy.context.object
    o.data.materials.append(bm.material(c))
    m._add(o)
def wrap(start,end,r,step,colors):
    bar(start,end,r*1.93,colors[0],0,0,24)
    for i in range(round((end-start)/step)):
        z=start+(i+.5)*step
        o=m.cyl((0,0,z),(r*2,step*1.12,r*1.94),colors[i%len(colors)],rot=(84+(i%4)*2,0,0),segments=20)
        if i%4==1:
            line([(r*math.cos(j*.23),r*math.sin(j*.23),z+.002*math.sin(j*.23)) for j in range(28)],.00065,colors[-1])
def mottled(s,x,z0,z1,y0,y1,count,colors):
    for j in range(count):
        y=rng.uniform(y0,y1);z=rng.uniform(z0,z1)
        w=rng.uniform(.001,.009);l=rng.uniform(.0004,.0035)
        side(s,[(z-w,y),(z,y+l),(z+w,y+.3*l),(z+.2*w,y-l)],x+j*.000001,.00025,rng.choice(colors),0)
def saber():
    bar(.012,.15,.031,steel,0)
    wrap(.024,.139,.018,.008,[rubber,poly,ink,steel])
    ring(0,0,.012,.008,.004,alloy)
    for z in [.02,.133,.145]:bar(z,z+.006,.043,alloy,0)
    m.sym([(.016,-.014),(.02,-.034),(.04,-.059),(.063,-.066),(.129,-.066),(.155,-.052),(.155,.034),(.144,.032),(.144,-.046),(.127,-.058),(.061,-.058),(.045,-.053),(.028,-.032),(.025,-.014)],.009,steel,.0015)
    for s in [-1,1]:
        screw(s,.009,-.045,.147,.009)
        side(s,[(.061,-.064),(.126,-.064),(.133,-.061),(.062,-.061)],.009,.0006,edge,0)
    # Blade flats, stepped bevel and notched cutting edge.
    spine=[(.154,.019),(.209,.02)]
    for j in range(17):
        z=.209+j*.01
        spine.extend([(z+.002,.013),(z+.005,.013),(z+.006,.021),(z+.01,.021)])
    spine.extend([(.441,.023),(.516,.033),(.563,.035),(.6,.027)])
    bevel=[(.154,-.012),(.205,-.017),(.345,-.02),(.453,-.022),(.523,-.014),(.567,.001),(.6,.027)]
    sharp=[(.154,-.023),(.205,-.029),(.259,-.031),(.263,-.028),(.265,-.031),(.345,-.034),(.427,-.035),(.432,-.031),(.434,-.035),(.46,-.034),(.522,-.026),(.569,-.006),(.6,.027)]
    m.sym(spine+bevel[-2::-1],.004,satin,0)
    m.sym(bevel+sharp[-2::-1],.0037,silver,0)
    for s in [-1,1]:
        side(s,[(.18,.012),(.452,.012),(.5,.019),(.457,.007),(.19,.005)],.0041,.0003,alloy,0)
        side(s,[(.19,.006),(.453,.008),(.478,.013),(.452,.01),(.19,.008)],.0043,.0002,edge,0)
        for j in range(3):box(s*.0044,0,.174+j*.006,.0003,.011,.003,steel,0,25)
        mottled(s,.0042,.208,.458,-.014,.002,43,[edge,'C_89959B'])
        side(s,[(.481,-.015),(.508,-.009),(.502,-.006),(.534,-.002),(.552,.014),(.549,.006),(.578,.018),(.558,.004),(.527,-.009)],.0043,.0004,blood,0)
        mottled(s,.0046,.49,.552,.001,.022,46,[blood,'C_773328',oxide])
def cleaver():
    bar(.007,.383,.032,alloy,0,0,24)
    wrap(.047,.225,.019,.013,['C_636769','C_83888A','C_565958','C_74797A'])
    for z in [.012,.218,.305,.331]:bar(z,z+.012,.041,steel,0)
    for z in [.025,.303,.344]:bar(z,z+.003,.038,edge,0)
    ring(0,0,.005,.009,.003,steel)
    with m.rig('Tether',(0,0,.005)):
        pts=[]
        for j in range(49):
            t=math.tau*j/48
            pts.append((-.035*math.sin(t)-.03*(1-math.cos(t)),.024*math.sin(t),.003-.088*(1-math.cos(t))))
        line(pts,.003,steel)
        line([(x+.0028*math.cos(i*1.7),y+.0028*math.sin(i*1.7),z) for i,(x,y,z) in enumerate(pts)],.0008,edge)
        bar(-.029,-.004,.016,alloy,0,-.008)
    m.sym([(.345,.019),(.628,.029),(.648,.01),(.648,-.118),(.621,-.128),(.373,-.118),(.35,-.095)],.008,oxide,.002)
    m.sym([(.355,-.096),(.374,-.116),(.62,-.125),(.648,-.115),(.645,-.137),(.608,-.148),(.396,-.142),(.358,-.131)],.007,satin,.0006)
    m.sym([(.358,-.128),(.398,-.138),(.609,-.143),(.645,-.133),(.645,-.14),(.608,-.152),(.41,-.147),(.4,-.143),(.396,-.147),(.358,-.136)],.006,silver,0)
    for s in [-1,1]:
        side(s,[(.352,.011),(.627,.021),(.637,.005),(.636,-.082),(.606,-.102),(.4,-.096),(.363,-.077)],.008,.001,'C_744533')
        mottled(s,.0086,.38,.625,-.091,.004,145,[rust,worn,oxide,'C_955433','C_533229'])
        for z in [.377,.412,.447]:screw(s,.009,-.009,z,.013)
        for j in range(15):
            z=.346+j*.007
            box(s*.013,-.014,z,.01,.013,.01,alloy if j%3 else edge,.002,22)
        for j in range(4):box(.017*s,0,.259+.006*j,.001,.009,.003,rust,0,23)
    bar(.295,.304,.035,amber,0)
def maul():
    bar(.004,.966,.036,steel,0,0,24)
    for lo,hi in [(.025,.226),(.327,.558)]:
        wrap(lo,hi,.022,.015,[red,'C_5F2221','C_9E3930','C_752420'])
    for z in [.007,.219,.32,.552,.71,.795,.978]:bar(z,z+.018,.049,ink,0)
    for z in [.025,.548,.725,.817]:bar(z,z+.005,.05,alloy,0)
    for j in range(7):bar(.737+j*.009,.742+j*.009,.04,alloy,0)
    # Rail head runs across the haft, with a web between the foot and crown.
    m.sym([(.812,-.149),(.831,-.149),(.852,-.042),(.852,.046),(.831,.139),(.812,.139)],.073,oxide,.004)
    box(0,-.005,.896,.045,.284,.134,rust,.006)
    box(0,-.005,.966,.101,.299,.068,oxide,.01)
    for y in [-.153,.143]:
        box(0,y,.966,.092,.009,.058,alloy,.003)
        box(0,y,.826,.133,.009,.02,steel,.002)
    for s in [-1,1]:
        mottled(s,.0506,.948,.983,-.133,.122,76,[rust,worn,steel,'C_754733'])
        mottled(s,.0226,.859,.919,-.126,.12,70,[rust,oxide,worn])
        for j in range(23):
            y=-.137+.012*j
            box(.028*s,y,.934,.017,.015,.015,alloy if j%3 else steel,.003,26)
        for y in [-.078,.068]:screw(s,.023,.0+y,.889,.024)
    for i,x in enumerate([-.043,0,.043]):
        z=.836 if i!=1 else .963
        box(x,-.148,z,.035,.029,.039,steel,.004)
        box(x,-.191,z,.023,.081,.023,ink,.002)
        for k in range(4):box(x,-.156-k*.005,z,.029,.004,.029,alloy,.001)
        bpy.ops.mesh.primitive_cone_add(vertices=4,radius1=.016,radius2=.001,depth=.046,location=bm.to_b((x,-.251,z)),rotation=(math.pi,0,math.pi/4))
        o=bpy.context.object;o.data.materials.append(bm.material(edge));m._add(o)
    for j in range(3):box(0,.098+j*.012,1,.062,.006,.002,amber,0)
def hands(key,center):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g=Suit()
    for s,z0 in ([(1,center),(-1,.368)] if key=='railspike_maul' else [(1,center)]):
        def pt(x,y,z):return V((s*x,y,z0+z))
        g.loft('hand',[(pt(x,y,0),w,d) for x,y,w,d in [
            (.034,.065,.036,.034),(.032,.04,.033,.039),(.033,.017,.025,.044),
            (.033,-.004,.021,.043),(.027,-.021,.014,.039)]],BLACK,24,.88)
        def finger(path,scale=1):
            g.loft('hand',[(pt(*p),r*scale,r*scale) for p,r in zip(path,[.013,.012,.011,.011,.01,.009,.006])],RUBBER,14)
        for i in range(4):
            z=.031-i*.0205
            finger([(.035,.002,z),(.031,-.021,z),(.018,-.031,z),(-.007,-.032,z),
                    (-.025,-.021,z),(-.031,.002,z),(-.026,.014,z)],1-i*.035)
        finger([(.02,.039,.008),(.005,.032,.021),(-.014,.031,.026),(-.031,.023,.024),
                (-.039,.008,.018),(-.04,-.008,.011),(-.034,-.018,.005)],1.23)
        frame=(Z,-Y,X*s)
        g.panel('hand',(.056*s,.018,z0),(.063,.034,.012),RUBBER,frame)
        for j in range(4):g.panel('hand',(.063*s,.017,z0-.022+j*.014),(.011,.029,.006),BLACK,frame)
    export(g,'fp_'+key+'_gloves')


BUILDERS = {'saber_7': (saber, .08), 'tether_cleaver': (cleaver, .143), 'railspike_maul': (maul, .114)}


def weapon(key):
    begin(key)
    BUILDERS[key][0]()
    return m


if __name__ == '__main__':
    output = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    output.mkdir(parents=True, exist_ok=True)
    bm.OUT = str(output)
    for key, (_, grip_center) in BUILDERS.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        weapon(key)
        h.finish()
        hands(key, grip_center)
