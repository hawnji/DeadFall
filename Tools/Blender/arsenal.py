"""DeadFall weapons, metres in the game's model coordinate system.
Run Blender from project root with -P arsenal.py -- output_directory
"""
import bpy, math, sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import build_models as bm
from build_models import Model,tube,rivet
from first_person import hand,export,Suit,V,X,Y,Z,BLACK,RUBBER
ink,steel,edge,alloy,poly,rubber='C_101519','C_323C44','C_74818A','C_49565E','C_22292C','C_171B1D'
tan,earth,sand='C_957859','C_66513D','C_C5A476'
amber,red,gold,orange='C_E09C29','C_A12D25','C_B48B4A','G_F84D07'
def box(x,y,z,w,h,l,col,bevel=.001,angle=0):
    m.box((x,y,z),(w,h,l),col,rot=(angle,0,0),bevel=0 if bevel<=.0007 or min(w,h,l)<.004 else bevel)
def side(s,pts,x,thick,col,c=.0005):
    m.sym(pts,thick*.5,col,chamfer=c,x=s*x)
def bar(z0,z1,diam,color,y=.02,x=0,n=16):
    tube(m,z0,z1,diam,color,y,x,n)
def screw(s,x,y,z,diam=.007):
    rivet(m,s*x,y,z,diam,ink)
    rivet(m,s*(x+.001),y,z,diam*.58,edge)
    box(s*(x+.004),y,z,.0003,.001,diam*.41,ink,0,24)
def muzzle(z,r):
    bar(z-.009,z-.001,r+.003,alloy)
    bar(z-.002,z,r,steel)
    bar(z-.001,z+.0001,r*.75,ink)
def rail(start,end,y,width=.026):
    box(0,y-.006,(start+end)/2,width*.73,.01,end-start,ink)
    count=round((end-start)/.012)
    for i in range(count):
        box(0,y-.0025,start+(end-start)*(i+.5)/count,width,.005,.008,alloy,.0007)
def badge(y,z,size):
    for i in [-1,0,1]:
        m.box((size*i,y,z),(size*.44,size*1.37,.0006),amber,rot=(0,0,24),bevel=0)
def grip(mat,insert,g=.0,v=.0):
    def shape(points):return [(z+g,y+v) for z,y in points]
    m.sym(shape([(.011,-.018),(.075,-.018),(.066,-.059),(.048,-.144),(-.004,-.144),(-.009,-.134),(.009,-.053),(-.006,-.04)]),.0175,mat,.004)
    for s in [-1,1]:
        side(s,shape([(.019,-.061),(.056,-.064),(.041,-.134),(.003,-.134)]),.0176,.002,insert)
        for i in range(11):
            box(.0186*s,v-.068-i*.0057,g+.036-i*.00125,.0009,.0017,.031,mat,0,7)
        screw(s,.017,v-.048,g+.036,.006)
    m.sym(shape([(.064,-.026),(.068,-.061),(.082,-.068),(.123,-.068),(.132,-.058),(.132,-.026),
                 (.125,-.026),(.124,-.056),(.119,-.061),(.079,-.061),(.073,-.056),(.073,-.026)]),.007,mat,.001)
    m.sym(shape([(.08,-.022),(.096,-.022),(.085,-.046),(.094,-.058),(.086,-.054),(.078,-.045)]),.004,ink,.0008)

def ranger():
    # Scalloped sand-coloured lower and two-tone slide.
    grip(tan,earth,0,.011)
    m.sym([(0,.013),(.179,.013),(.179,-.01),(.125,-.014),(.12,-.022),(.028,-.022),(.002,-.029),(-.003,-.013)],.018,tan,.003)
    box(0,.005,.093,.035,.006,.184,ink)
    box(0,.0235,.094,.036,.034,.188,steel,.005)
    box(0,.0235,-.0007,.027,.024,.003,ink,.0015)
    box(0,.0235,-.0024,.021,.019,.0008,alloy,.0003)
    for i in range(5):box(0,.017+i*.003,-.003,.017,.001,.0005,steel,0)
    badge(.005,-.001,.003)
    box(0,.0403,.098,.011,.0015,.151,ink,.0005)
    for s in [-1,1]:
        for z,n in [(.011,8),(.144,6)]:
            for i in range(n):
                box(s*.018,.023,z+i*.005,.0008,.023,.0028,ink,0,17)
                box(s*.01845,.023,z+i*.005+.0013,.00035,.022,.00045,edge,0,17)
        side(s,[(.051,.015),(.067,.028),(.129,.028),(.137,.015)],.0181,.0006,poly,0)
        for i in range(3):box(s*.0186,.021,.066+.005*i,.0004,.009,.002,amber,0,28)
        box(s*.019,-.003,.047,.005,.008,.025,steel)
        for i in range(5):box(s*.022,-.003,.039+i*.004,.001,.006,.0013,ink,0)
        for z in [.024,.081,.111]: screw(s,.017,-.007,z,.005)
        box(s*.018,-.033,.056,.007,.011,.012,ink,.002)
    box(.012,.033,.105,.015,.017,.041,ink,.001)
    box(.012,.033,.104,.0156,.015,.036,alloy,.001)
    bar(.185,.201,.018,ink)
    muzzle(.201,.017)
    bar(.185,.19,.012,alloy,.005)
    box(0,-.013,.155,.023,.009,.054,earth)
    for i in range(4):box(0,-.019,.135+i*.013,.029,.006,.009,tan)
    with m.rig("Mag",(0,-.132,.022)):
        box(0,-.133,.022,.037,.009,.055,rubber,.002)
        box(0,-.138,.022,.032,.002,.046,earth)
    with m.rig("Irons",(0,.041,.016)):
        box(0,.042,.017,.037,.006,.022,ink,.001)
        for s in [-1,1]:
            box(s*.012,.049,.015,.011,.014,.013,ink,.0013)
            bar(.0075,.0088,.0056,alloy,.052,s*.011)
            bar(.007,.0077,.0034,"G_558579",.052,s*.011)
        box(0,.047,.175,.0058,.014,.012,ink,.0005)
        bar(.168,.1695,.0043,orange,.052)
    # Low-profile seat also takes a removable reflex optic.
    box(0,.042,.05,.027,.004,.044,poly,.0007)
    for s in [-1,1]:m.cyl((s*.009,.044,.047),(.004,.001,.004),ink,segments=8)

def breacher():
    grip(poly,rubber)
    m.sym([(-.006,-.011),(.013,-.031),(.244,-.031),(.26,-.016),(.26,.028),(.241,.044),(.012,.044),(-.006,.03)],.028,steel,.005)
    box(0,.014,-.006,.048,.045,.006,ink,.003)
    box(0,.016,-.01,.034,.026,.003,alloy,.001)
    badge(.017,-.012,.005)
    rail(.026,.221,.053,.029)
    box(.028,.011,.175,.003,.037,.126,ink,.0014)
    box(.03,.012,.175,.002,.027,.106,edge,.0009)
    box(.031,.009,.172,.001,.005,.101,steel,0)
    box(0,-.031,.183,.037,.003,.091,ink)
    for s in [-1,1]:
        for z in [.018,.077,.242]:screw(s,.028,-.015,z)
        for i in range(5):
            box(s*.0281,.026,.026+i*.007,.0008,.019,.003,ink,0,24)
        for i in range(8):
            box(s*.0281,-.023+i*.0016,.126+.018*math.sin(i*12),.0004,.00042,.011+.013*(i%3),edge,0,i*2-6)
    # Side saddle. Shell heads face up.
    box(-.031,.004,.147,.008,.048,.17,ink,.002)
    for i in range(6):
        z=.079+.027*i
        for y,l,d,c in [(0,.062,.021,red),(.029,.011,.022,gold),(.035,.003,.024,sand),(.037,.001,.009,steel),(-.006,.021,.024,poly)]:
            m.cyl((-.045,y,z),(d,l,d),c,segments=10)
        box(-.0565,-.006,z,.003,.016,.012,steel)
    bar(.233,.758,.032,poly,n=24)
    bar(.254,.714,.029,steel,-.018,n=14)
    for z in [.256,.279,.675,.693]:
        for y in [.02,-.018]:bar(z,z+.012,.038,alloy,y)
        box(0,0,z+.006,.027,.039,.012,poly,.002)
    bar(.703,.725,.034,ink,-.018)
    muzzle(.758,.033)
    box(0,.038,.486,.01,.007,.498,steel)
    for i in range(14):box(0,.035,.277+i*.033,.011,.008,.015,ink,.0005)
    with m.rig("Pump",(0,-.018,.477)):
        bar(.371,.592,.057,poly,-.018,n=20)
        for i in range(17):
            bar(.38+i*.012,.387+i*.012,.062,steel if i in [0,16] else rubber,-.018,n=20)
        for s in [-1,1]:box(s*.02,-.014,.311,.005,.012,.16,alloy)
    box(0,-.036,.653,.026,.011,.071,steel,.0015)
    with m.rig("Stock",(0,0,0)):
        m.sym([(.011,.023),(-.035,.017),(-.222,.008),(-.232,-.117),(-.211,-.123),(-.107,-.079),(-.053,-.037),(.01,-.029)],.024,poly,.005)
        m.sym([(-.225,.01),(-.246,.006),(-.253,-.116),(-.23,-.123)],.026,"C_664431",.004)
        for s in [-1,1]:
            side(s,[(-.213,-.012),(-.209,-.092),(-.132,-.062),(-.061,-.018)],.024,.002,rubber)
            for i in range(7):box(.025*s,-.041,-.195+i*.01,.002,.041-i*.003,.004,steel,.0005,21)
            screw(s,.024,-.086,-.204)
    with m.rig("Irons",(0,.04,.73)):
        box(0,.047,.731,.012,.015,.021,ink,.002)
        box(0,.055,.731,.006,.01,.008,alloy)
        m.sph((0,.061,.731),(.009,.009,.009),orange,segments=12)

def wasp():
    grip(steel,rubber)
    box(0,.012,.122,.054,.074,.244,steel,.006)
    box(0,.014,-.002,.052,.062,.01,ink,.004)
    box(0,.016,-.008,.04,.041,.004,alloy,.002)
    box(0,.02,-.01,.034,.017,.002,poly)
    badge(.02,-.0113,.005)
    m.sym([(.006,-.012),(.225,-.012),(.215,-.035),(.196,-.043),(.19,-.067),(.132,-.067),(.126,-.033),(.01,-.029)],.024,poly,.003)
    box(0,-.063,.161,.049,.014,.07,steel,.003)
    rail(.002,.26,.061,.029)
    for s in [-1,1]:
        box(.027*s,.016,.087,.002,.035,.147,ink,.0008)
        for i in range(7):
            box(s*.0283,.012,.031+i*.016,.001,.025,.008,amber,0,32)
        box(s*.029,.034,.094,.004,.009,.152,ink,.001)
        box(.028*s,.013,.201,.003,.025,.066,poly,.001)
        for z in [.018,.116,.218]:screw(s,.027,-.011,z)
        for i in range(5):box(s*.03,.013,.181+i*.01,.002,.016,.005,ink,0,14)
        box(s*.025,-.041,.151,.005,.012,.027,alloy)
    box(-.042,.035,.124,.036,.009,.012,edge)
    box(-.058,.035,.124,.013,.016,.034,poly,.002)
    for i in range(5):box(-.064,.035,.111+i*.006,.002,.015,.002,alloy,0)
    # Separated longitudinal ribs leave true windows through the shroud.
    bar(.234,.405,.023,ink)
    for i in range(10):
        a=math.tau*i/10
        m.box((.028*math.sin(a),.02+.028*math.cos(a),.301),(.011,.006,.14),poly,rot=(0,0,-i*36),bevel=.001)
    for i in range(5):
        z=.235+.031*i
        bar(z,z+.012,.063,steel,n=14)
        bar(z+.004,z+.007,.064,alloy,n=14)
    box(0,-.013,.335,.028,.008,.08,steel)
    box(0,.053,.297,.023,.01,.125,ink)
    bar(.37,.386,.034,steel)
    muzzle(.405,.023)
    with m.rig("Mag",(0,-.068,.161)):
        box(0,-.163,.161,.032,.206,.05,alloy,.003)
        box(0,-.264,.161,.038,.014,.055,ink,.002)
        for s in [-1,1]:
            for z in [.146,.176]:box(s*.016,-.164,z,.002,.167,.006,steel,.0007)
            for i in range(6):rivet(m,s*.016,-.105-i*.028,.161,.005,ink)
            box(s*.017,-.235,.161,.001,.013,.047,amber,0)
    with m.rig("Stock",(0,0,0)):
        box(0,-.004,-.013,.045,.036,.027,poly,.002)
        for s in [-1,1]:
            screw(s,.023,-.01,-.015,.014)
            for y in [-.076,.001]:
                m.limb((s*.019,-.006,-.019),(s*.019,y,-.179),(.008,.008),alloy,kind="cyl")
            box(.019*s,-.037,-.18,.01,.094,.009,steel)
        box(0,-.045,-.189,.047,.117,.013,ink,.003)
        for i in range(8):box(0,-.091+i*.012,-.196,.041,.004,.002,steel,0)
    with m.rig("Irons",(0,.061,.026)):
        line=.094
        box(0,.064,.026,.04,.009,.042,ink)
        box(0,.073,.026,.023,.015,.018,steel)
        for s in [-1,1]:
            box(s*.015,.071,.026,.008,.016,.022,poly)
            screw(s,.019,.071,.026)
        # Bevelled aperture, dark inner edge.
        import bmesh
        mesh=bmesh.new()
        rows=[]
        segments=96
        for i in range(segments):
            a=i*math.tau/segments
            rows.append([mesh.verts.new(bm.to_b((r*math.cos(a),line+r*math.sin(a),z))) for r,z in
                [(.014,.023),(.015,.022),(.018,.022),(.019,.023),(.019,.029),(.018,.03),(.014,.03)]])
        for a,b in zip(rows[-1:]+rows[:-1],rows):
            for i in range(7):
                f=mesh.faces.new([a[i-1],b[i-1],b[i],a[i]])
                f.material_index=int(i in (1,3))
        bmesh.ops.recalc_face_normals(mesh,faces=mesh.faces[:])
        data=bpy.data.meshes.new("Aperture")
        mesh.to_mesh(data);mesh.free()
        o=bpy.data.objects.new("Aperture",data)
        bpy.context.scene.collection.objects.link(o)
        for mat in [ink,alloy]:data.materials.append(bm.material(mat))
        m._add(o)
        box(0,.061,.339,.035,.01,.027,steel)
        for s in [-1,1]:
            bar(.0214,.0224,.0024,'G_477469',line,s*.0164)
            m.box((s*.014,.079,.339),(.004,.037,.012),ink,rot=(0,0,-s*13),bevel=.0008)
        box(0,.079,.339,.0055,.03,.01,ink,.0005)
        box(0,.0908,.3338,.0038,.006,.0006,orange,0)

def gloves(id):
    g=Suit()
    if id in ('ranger_9', 'bulldog_44'):
        # Centre the heel of the shooting hand on the backstrap.
        def right(x,y,z):
            return V((x,y+.011,z))
        from soldier import glove
        glove(g,'R',right,V((.007,-.068,-.04)),True)
        g.loft('R',[(V(p),w,h) for p,w,h in [
            ((.008,-.068,-.045),.032,.03),((.006,-.068,-.023),.036,.043),
            ((.006,-.068,-.008),.031,.042),((.007,-.068,.006),.023,.034)]],
            BLACK,20,.88,form=(X,Y))
        g.panel('R',(.05,-.074,.012),(.057,.037,.008),RUBBER,(Y,Z,X))
        # Opposing palm and extended thumb form the two-hand pistol hold.
        g.loft('L',[(V(p),w,h) for p,w,h in [
            ((-.054,-.091,-.025),.034,.033),((-.047,-.079,-.008),.029,.04),
            ((-.042,-.085,.028),.021,.042),((-.037,-.096,.061),.017,.036)]],BLACK,20,.9)
        def finger(path):
            g.loft('L',[(V(p),w,w) for p,w in zip(path,[.013,.012,.011,.01,.009,.005])],RUBBER,12)
        for i in range(4):
            y=-.071-i*.017
            z=.086-i*.005
            finger([(-.04,y,z-.054),(-.042,y,z-.02),(-.031,y,z),(-.005,y,z+.007),(.019,y,z+.003),(.032,y,z-.012)])
        finger([(-.05,-.068,-.006),(-.052,-.042,.006),(-.044,-.029,.027),(-.036,-.028,.048),(-.028,-.025,.07),(-.026,-.023,.084)])
        g.panel('L',(-.066,-.081,.008),(.057,.037,.008),RUBBER,(Y,Z,-X))
    else:
        hand(g,'R',V())
        hand(g,'L',V((0,.042,-.168)) if id=='breacher_12' else V((0,0,.048)))
    export(g,'fp_'+id+'_gloves')

BUILDERS = {'ranger_9': ranger, 'breacher_12': breacher, 'wasp_smg': wasp}


def weapon(key):
    global m
    m = Model('weapon_' + key, triangulate=True)
    BUILDERS[key]()
    return m


if __name__ == '__main__':
    out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    out.mkdir(exist_ok=True, parents=True)
    bm.OUT = str(out)
    for key in BUILDERS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bm.export(weapon(key).finish())
        gloves(key)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    m=Model('att_ranger_pull',triangulate=True)
    box(0,-.004,0,.039,.015,.056,rubber,.002)
    for s in [-1,1]:
        box(0,-.019,s*.018,.021,.022,.007,earth)
    box(0,-.029,0,.021,.007,.041,earth)
    box(0,-.03,-.021,.015,.004,.002,amber)
    bm.export(m.finish())
    bpy.ops.wm.read_factory_settings(use_empty=True)
    m=Model('att_breacher_caddy',triangulate=True)
    box(0,0,0,.007,.045,.068,ink)
    for z in [-.014,.014]:
        for y,l,d,c in [(0,.061,.021,red),(.029,.01,.022,gold),(.035,.003,.024,sand),(-.004,.021,.024,poly)]:
            m.cyl((.013,y,z),(d,l,d),c,segments=12)
    bm.export(m.finish())

    bpy.ops.wm.read_factory_settings(use_empty=True)
    m=Model('att_ranger_extended',triangulate=True)
    box(0,-.017,0,.035,.041,.051,earth,.002)
    box(0,-.038,0,.038,.009,.054,ink,.002)
    for s in [-1,1]:
        box(s*.018,-.017,0,.002,.025,.042,poly)
        for i in range(3):
            rivet(m,.018*s,-.01-i*.007,0,.004,alloy)
    bm.export(m.finish())
    # Vertical grip configuration. The left palm faces the rifle, fingers wrap to its far side.
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g=Suit()
    hand(g,'R',V())
    from soldier import glove
    def vertical(x,y,z):
        return V((-x*.86,y+.012,.338+(z-.042)*.64))
    wr=V((-.061,-.092,.267))
    glove(g,'R',vertical,wr,True)
    g.panel('hand',(-.049,-.07,.311),(.06,.034,.01),RUBBER,(Y,Z,-X))
    for i in range(4):
        g.panel('hand',(-.055,-.09+i*.014,.311),(.011,.029,.004),BLACK,(Y,Z,-X))
    export(g,'fp_wasp_vertical_gloves')
