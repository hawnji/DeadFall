"""Blender 5.2, run from DeadFall root. Uses the existing soldier and arsenal libraries."""
from pathlib import Path
import sys, math, bpy
sys.path.insert(0,str(Path(__file__).resolve().parent))
import arsenal as a
from arsenal import box,side,bar,screw,grip,rail,muzzle,badge,ink,steel,edge,alloy,poly,rubber,tan,sand,earth,amber,gold,orange,bm,Model,Suit,hand,V,X,Y,Z,export,BLACK,RUBBER
from soldier import glove
olive='C_5F6944'
moss='C_38412A'
yellow='C_F4B526'
gray='C_404850'
canvas='C_A3895F'
def start(name):
    global m
    a.m=m=Model(name,triangulate=True)
def finish():
    root=m.finish()
    print('MESH',root.name,sum(len(o.data.polygons) for o in [root,*root.children]))
    bm.export(root)
def radial(z,y,r,w,h,l,n,col,phase=0):
    for i in range(n):
        t=2*math.pi*(i+phase)/n
        m.box((r*math.cos(t),y+r*math.sin(t),z),(w,h,l),col,rot=(0,0,math.degrees(t)),bevel=.00055)
def ring(z,y,r,w):
    import bmesh
    mesh=bmesh.new()
    rows=[]
    for i in range(96):
        t=i*math.tau/96
        rows.append([mesh.verts.new(bm.to_b((d*math.cos(t),y+d*math.sin(t),z+dz))) for d,dz in
          [(r,.001),(r+.0008,0),(r+w-.001,0),(r+w,.001),(r+w,.006),(r,.006)]])
    for l,h in zip(rows[-1:]+rows[:-1],rows):
        for i in range(6):
            f=mesh.faces.new([l[i-1],h[i-1],h[i],l[i]])
            f.material_index=int(i==3)
    bmesh.ops.recalc_face_normals(mesh,faces=mesh.faces[:])
    data=bpy.data.meshes.new('Aperture')
    mesh.to_mesh(data);mesh.free()
    obj=bpy.data.objects.new('Aperture',data)
    bpy.context.scene.collection.objects.link(obj)
    for c in [ink,alloy]:data.materials.append(bm.material(c))
    m._add(obj)
def irons(y,line,z,f,deck,kind):
    m.group('Irons',(0,0,0))
    box(0,y+.003,z,.043,.007,.033,steel)
    box(0,line-.019,z,.026,.009,.016,ink)
    if kind=='precision':
        ring(z-.004,line,.0115,.004)
    else:
        gap=.010 if kind=='anvil' else .014
        box(0,line-.014,z,.042,.007,.014,steel)
        for s in [-1,1]:
            side(s,[(z-.007,line-.014),(z-.007,line),(z+.003,line),(z+.009,line-.006),(z+.009,line-.014)],gap+.005,.01,ink)
            bar(z-.0076,z-.0069,.003,'G_638281',line-.0036,s*(gap+.004))
    for s in [-1,1]:
        screw(s,.021,y+.003,z,.005)
    box(0,deck+(line-deck-.015)/2,f,.02,line-deck-.015,.019,steel)
    box(0,line-.016,f,.042,.005,.015,ink)
    width=.004 if kind=='precision' else .006
    box(0,line-.008,f,width,.016,.009,ink)
    box(0,line-.003,f-.0046,width*.77,.0058,.0006,orange,0)
    for s in [-1,1]:
        m.box((s*.017,line-.006,f),(.003,.021,.011),steel,rot=(0,0,-s*14),bevel=.0006)
def stock(mat,short=False):
    m.group('Stock',(0,0,0))
    end=-.22 if short else -.28
    box(0,.009,-.012,.052,.065,.032,mat,.006)
    m.sym([(-.012,.033),(end,.023),(end,-.009),(end+.028,-.009),(-.02,.005)],.021,mat,.004)
    m.sym([(-.02,-.012),(end+.024,-.074),(end+.015,-.051),(-.04,.003)],.013,mat,.002)
    box(0,-.024,end+.014,.041,.10,.026,mat,.004)
    box(0,-.024,end,.047,.114,.018,rubber,.005)
    for s in [-1,1]:
        screw(s,.027,.012,-.015,.014)
        box(s*.021,.012,end*.52,.003,.006,.11,ink)
    if not short:
        box(0,.032,-.133,.038,.011,.186,earth,.004)
        box(0,.037,-.133,.033,.004,.169,poly,.001)
        for i in range(8):box(0,.039,-.192+i*.016,.03,.001,.004,rubber,0)
    m.group(None)
def pouch(fast=False):
    box(0,-.016,0,.092,.032,.133,poly,.006)
    box(0,-.082,0,.115,.134,.158,canvas,.014)
    box(0,-.035,0,.12,.042,.163,tan,.009)
    for s in [-1,1]:
        for z in [-.049,.049]:
            box(s*.058,-.09,z,.006,.117,.02,earth,.002)
            box(s*.061,-.056,z,.006,.022,.024,steel)
            box(s*.064,-.056,z,.002,.013,.016,ink)
        for i in range(8):box(s*.058,-.128,i*.009-.032,.001,.001,.005,sand,0)
        box(s*.058,-.088,0,.003,.028,.048,moss)
        for j in range(3):box(s*.06,-.082-j*.005,0,.001,.002,.032-j*.006,sand,0)
    if fast:
        for s in [-1,1]:box(0,-.158,s*.035,.028,.04,.012,yellow)
        box(0,-.178,0,.028,.009,.08,yellow)
def anvil():
    grip(tan,earth)
    m.sym([(-.005,-.028),(.135,-.035),(.156,-.058),(.335,-.058),(.37,-.024),(.37,.042),(.305,.057),(.01,.057),(-.005,.04)],.041,steel,.006)
    box(0,.058,.166,.087,.023,.338,ink,.005)
    box(0,.07,.162,.081,.016,.321,gray,.004)
    rail(.004,.315,.087)
    box(0,.024,-.006,.062,.045,.008,poly,.005)
    badge(.029,-.011,.009)
    for s in [-1,1]:
        side(s,[(.007,.031),(.026,.048),(.166,.048),(.179,.025),(.154,-.012),(.014,-.012)],.041,.006,alloy)
        box(.045*s,.02,.087,.005,.012,.094,ink)
        for z in [.028,.154,.323]:screw(s,.044,.022,z,.012)
        for i in range(6):box(s*.041,.069,.055+.028*i,.003,.009,.012,steel)
        a.rivet(m,s*.044,.06,.31,.021,edge)
    # exposed disintegrating belt
    for i in range(12):
        t=i*.215
        x=-.043-.036*math.sin(t)+max(0,i-8)*.007
        y=.039-.069*(1-math.cos(t))
        bar(.201,.269,.012,gold,y,x)
        bar(.268,.285,.008,'C_B86939',y,x)
        for z in [.213,.246]:bar(z,z+.008,.014,ink,y,x)
    bar(.31,.813,.038,steel)
    for i in range(13):bar(.588+i*.012,.593+i*.012,.055,alloy)
    bar(.345,.578,.074,gray)
    radial(.46,.02,.037,.004,.012,.21,12,poly)
    for i in range(7):radial(.378+i*.028,.02,.039,.002,.007,.018,10,ink,.5)
    box(0,-.02,.475,.035,.012,.186,ink)
    for z in [.355,.57,.752,.788]:bar(z,z+.014,.063,ink)
    muzzle(.813,.034)
    # carry handle folded to starboard
    for z in [.38,.528]:
        box(.033,.061,z,.015,.052,.016,steel,.003)
        screw(1,.041,.061,z,.01)
    bar(.371,.537,.018,ink,.082,.033)
    for i in range(12):bar(.4+i*.009,.405+i*.009,.021,earth,.082,.033)
    # Feed chute, latch and top hinge
    box(-.048,-.057,.24,.023,.019,.096,poly,.003)
    box(0,.063,-.005,.047,.021,.012,steel,.003)
    for i in range(5):box(0,.057+i*.003,-.011,.034,.001,.002,alloy,0)
    for s in [-1,1]:
        bar(-.011,.003,.008,alloy,.061,.032*s)
        bar(-.012,-.01,.004,ink,.061,.032*s)
    stock(tan)
    m.group('Mag',(0,0,0))
    k=len(m.parts)
    pouch()
    for o in m.parts[k:]:o.location+=bm.to_b((0,-.057,.251))
    m.group(None)
    irons(.087,.116,.038,.759,.047,'anvil')

def mule():
    grip(ink,rubber)
    box(0,.021,.068,.081,.102,.144,olive,.01)
    box(0,.021,-.005,.069,.077,.012,moss,.007)
    box(0,.023,-.012,.051,.052,.006,steel,.006)
    badge(.025,-.016,.008)
    for s in [-1,1]:
        screw(s,.041,.036,.045,.019)
        box(s*.041,.01,.092,.006,.014,.052,ink,.002)
        for i in range(4):box(.041*s,.056,.063+i*.013,.004,.009,.005,moss)
    m.group('Cylinder',(0,-.021,.233))
    bar(.136,.328,.168,moss,-.021,0,48)
    for i in range(6):
        t=i*math.tau/6
        x=.064*math.sin(t); y=-.021+.064*math.cos(t)
        bar(.139,.326,.056,olive,y,x,24)
        bar(.135,.331,.046,ink,y,x,24)
        bar(.33,.332,.041,gold,y,x,24)
        bar(.331,.333,.036,steel,y,x,24)
    for z in [.147,.292]:
        bar(z,z+.028,.188,moss,-.021,0,48)
        bar(z+.009,z+.019,.189,yellow,-.021,0,48)
    radial(.232,-.021,.092,.002,.009,.089,6,moss)
    for i in range(8):radial(.19+i*.012,-.021,.092,.001,.004,.008,6,edge,i*.01)
    m.group(None)
    box(0,.083,.202,.041,.018,.39,moss,.004)
    for z in [.026,.127,.341,.382]:
        box(0,.074,z,.047,.046,.026,olive,.004)
        for s in [-1,1]:screw(s,.024,.081,z,.011)
    box(0,.098,.199,.042,.015,.403,olive,.004)
    rail(.004,.389,.115)
    box(0,.016,.355,.083,.116,.048,olive,.009)
    bar(.363,.568,.081,moss,.043,0,36)
    bar(.379,.508,.087,olive,.043,0,36)
    radial(.444,.043,.043,.003,.009,.106,14,moss)
    bar(.504,.545,.09,olive,.043,0,36)
    for z in [.512,.532]:bar(z,z+.006,.091,yellow,.043,0,36)
    bar(.548,.57,.087,steel,.043,0,36)
    bar(.569,.571,.062,ink,.043,0,36)
    bar(.57,.572,.041,rubber,.043,0,36)
    box(0,-.009,.436,.048,.026,.135,ink,.005)
    box(0,-.023,.436,.033,.01,.13,alloy)
    for i in range(8):box(0,-.029,.383+i*.015,.033,.005,.008,poly)
    for s in [-1,1]:
        for yy in [.001,.045]:
            bar(-.015,-.011,.006,alloy,yy,.02*s)
            bar(-.016,-.014,.003,ink,yy,.02*s)
        for i in range(4):
            box(.039*s,.032+i*.004,.017,.006,.002,.018,edge,0,7)
    box(0,.063,-.009,.038,.011,.008,ink)
    for i in range(5):box(0,.06+i*.0016,-.013,.032,.0006,.001,alloy,0)
    stock(ink,True)
    irons(.115,.143,.036,.531,.088,'mule')
def vesper():
    grip(poly,ink)
    m.sym([(-.009,.026),(.009,.047),(.288,.047),(.29,-.007),(.244,-.021),(.228,-.047),(.138,-.047),(.123,-.032),(.004,-.032)],.026,ink,.004)
    bar(-.014,.316,.049,steel)
    box(0,.019,-.014,.037,.036,.005,ink,.004)
    badge(.02,-.017,.006)
    for s in [-1,1]:
        side(s,[(.01,.004),(.027,.038),(.221,.038),(.261,.011),(.211,-.008),(.046,-.008)],.026,.004,poly)
        box(.028*s,.021,.137,.005,.015,.13,ink)
        box(.029*s,.021,.16,.005,.009,.067,alloy)
        for z in [.039,.208,.248]:screw(s,.027,.004,z,.008)
        for i in range(5):box(.029*s,.019,.052+i*.006,.003,.016,.003,gray,.0004,17)
    box(-.04,.025,.035,.041,.008,.009,steel)
    bar(.022,.049,.015,poly,.025,-.059)
    m.group('Mag',(0,0,0))
    box(0,-.093,.184,.042,.103,.081,steel,.005)
    box(0,-.145,.184,.048,.01,.086,ink,.002)
    for s in [-1,1]:
        for z in [.159,.18,.201]:box(.021*s,-.092,z,.003,.078,.009,poly)
    m.group(None)
    bar(.258,.796,.026,alloy)
    radial(.677,.02,.012,.002,.004,.185,10,ink)
    bar(.764,.8,.03,steel)
    muzzle(.801,.026)
    bar(.265,.566,.071,gray,.02,0,32)
    for z in [.26,.275,.551]:bar(z,z+.014,.076,ink,.02,0,32)
    for i in range(7):
        radial(.309+.036*i,.02,.035,.002,.008,.026,12,ink,.5)
    rail(.002,.567,.064)
    box(0,-.02,.424,.032,.012,.189,poly)
    m.group('Stock',(0,0,0))
    bar(-.26,0,.04,steel)
    m.sym([(-.03,.033),(-.12,.044),(-.263,.041),(-.283,-.063),(-.249,-.071),(-.204,-.029),(-.079,-.016)],.022,poly,.005)
    box(0,.045,-.15,.044,.017,.148,poly,.006)
    box(0,.053,-.15,.033,.003,.131,rubber,.001)
    for j in range(9):box(0,.055,-.203+j*.013,.024,.001,.003,ink,0)
    box(0,-.011,-.285,.049,.134,.028,rubber,.008)
    for s in [-1,1]:
        for z in [-.215,-.135]:
            screw(s,.024,.007,z,.017)
            box(.023*s,.029,z,.003,.021,.01,ink)
        for i in range(6):box(s*.024,-.047+.012*i,-.286,.003,.005,.019,steel)
    m.group(None)
    irons(.064,.092,.034,.557,.056,'precision')


# Builder, support-hand shift, and vertical grip mount in Unity model space.
WEAPONS = {
    'anvil_lmg': (anvil, .161, .017, .527, -.026),
    'mule_launcher': (mule, .124, .024, .475, -.0315),
    'vesper_dmr': (vesper, .081, .012, .464, -.026),
}


def weapon(key):
    start('weapon_' + key)
    WEAPONS[key][0]()
    return m


if __name__ == '__main__':
    out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    out.mkdir(exist_ok=True, parents=True)
    bm.OUT = str(out)
    for key, (_, forward, down, uz, uy) in WEAPONS.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        weapon(key)
        finish()
        for vertical in [False,True]:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            g=Suit()
            hand(g,'R',V())
            if vertical:
                off=V((0,uy+.017,uz-.347))
                def transform(x,y,z):
                    return V((-x*.86,y+.012,.338+(z-.042)*.64))+off
                glove(g,'R',transform,V((-.061,-.092,.267))+off,True)
                g.panel('hand',V((-.049,-.07,.311))+off,(.06,.034,.01),RUBBER,(Y,Z,-X))
                for i in range(4):g.panel('hand',V((-.055,-.09+i*.014,.311))+off,(.011,.029,.004),BLACK,(Y,Z,-X))
            else:hand(g,'L',V((0,down,-forward)))
            export(g,'fp_'+key+('_vertical' if vertical else '')+'_gloves')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    start('att_anvil_pull')
    pouch(True)
    finish()
