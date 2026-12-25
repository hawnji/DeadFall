"""DeadFall attachment builders. Blender 5.2, Unity coordinates."""
from pathlib import Path
import sys, bpy, math
sys.path.insert(0,str(Path(__file__).resolve().parent))
import heavy as h, trio as t
from arsenal import box,side,bar,screw,ink,steel,edge,alloy,poly,rubber,amber,gold,bm

from math import sin,cos,tau

dark='C_20262B'
gray='C_40474C'
mid='C_59646A'
blue='C_356F9D'
glass='C_73B3DA'
red='G_BA0A01'
brass='C_C48E44'
def pin(x,y,z,d,l,c,n=24):
    m.cyl((x,y,z),(d,l,d),c,rot=(0,0,90),segments=n)
def dial(x,y,z,d,l,c,n=24):
    m.cyl((x,y,z),(d,l,d),c,segments=n)
def cable(points,r,c):
    for p,q in zip(points,points[1:]):
        p,q=bm.to_b(p),bm.to_b(q)
        bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=r,depth=(p-q).length+.0004,location=(p+q)/2)
        o=bpy.context.object
        o.rotation_euler=(q-p).to_track_quat('Z','Y').to_euler()
        o.data.materials.append(bm.material(c))
        m._add(o)
def clamp(z,l,up=1):
    box(0,.003*up,z,.034,.006,l,poly)
    for s in [-1,1]:
        box(s*.015,.001*up,z,.005,.008,l-.003,steel)
        screw(s,.017,.001*up,z,.007)
def knob(x,y,z,d):
    pin(x,y,z,d,.008,dark)
    s=1 if x>0 else -1
    pin(x+s*.004,y,z,d*.72,.002,alloy)
    for i in range(14):
        u=tau*i/14
        pin(x,y+cos(u)*d*.48,z+sin(u)*d*.48,.0016,.006,steel,8)
    box(x+s*.005,y,z,.001,.0015,d*.55,ink,0,22)
def hood(w,lo,hi,z,depth):
    for s in [-1,1]:
        box(s*(w+.002),(lo+hi)/2,z,.004,hi-lo,depth,ink)
        box(s*(w+.004),lo+.005,z,.004,.012,depth+.002,poly)
        m.box((s*w,hi-.002,z),(.004,.007,depth),dark,rot=(0,0,s*42),bevel=.0006)
        screw(s,w+.005,lo+.004,z,.005)
    box(0,hi,z,2*w,.004,depth,ink)
    box(0,hi+.001,z,w*1.35,.003,depth*.86,steel)
def dot():
    clamp(0,.05)
    box(0,.009,0,.036,.009,.06,dark,.002)
    box(0,.013,.009,.038,.006,.036,ink)
    hood(.018,.014,.046,.015,.013)
    knob(.023,.016,-.008,.013)
    knob(-.02,.004,-.008,.01)
    box(0,.014,-.02,.021,.005,.014,poly)
    bar(-.0275,-.026,.0015,'C_8C211C',.014)
    for s in [-1,1]:
        for j in range(4):box(s*.018,.009,-.023+j*.004,.002,.006,.0015,steel,0,14)
    for x in [-.012,.012]:bar(-.031,-.029,.003,alloy,.009,x)
def holo():
    clamp(0,.079)
    box(0,.01,0,.046,.012,.1,ink,.002)
    box(0,.015,.018,.049,.007,.062,steel)
    for s in [-1,1]:
        bar(-.049,.005,.017,poly,.014,s*.011)
        bar(-.05,-.045,.014,ink,.014,s*.011)
        bar(-.051,-.049,.011,gray,.014,s*.011)
        box(s*.011,.014,-.051,.006,.001,.0006,edge,0)
        for j in range(5):box(.023*s,.01,-.038+j*.006,.002,.008,.003,steel)
    box(.011,.014,-.051,.001,.006,.0006,edge,0)
    hood(.024,.017,.057,.022,.031)
    box(0,.037,.032,.048,.04,.0005,glass,0)
    for s in [-1,1]:
        box(s*.028,.037,.022,.002,.021,.023,poly)
        for j in range(3):box(s*.029,.037,.015+j*.006,.001,.014,.002,alloy,0,18)
    knob(.029,.025,-.003,.012)
def scope():
    y=.048
    bar(-.139,.16,.03,dark,y,0,36)
    for z in [-.057,.05]:
        clamp(z,.036)
        box(0,.021,z,.026,.031,.023,steel,.002)
        bar(z-.01,z+.01,.042,ink,y,0,32)
        box(0,y,z,.05,.006,.019,alloy)
        for s in [-1,1]:
            dial(s*.022,y+.003,z,.004,.005,ink)
            screw(s,.014,.021,z,.008)
        pin(-.018,.012,z,.012,.007,steel)
        box(-.021,.012,z-.011,.006,.007,.025,poly,.001,-14)
    bpy.ops.mesh.primitive_cone_add(vertices=40,radius1=.015,radius2=.028,depth=.046,location=bm.to_b((0,y,.091)),rotation=(math.pi/2,0,0))
    bell=bpy.context.object
    bell.data.materials.append(bm.material(poly));m._add(bell)
    bar(.068,.073,.033,ink,y,0,40)
    bar(.111,.115,.057,steel,y,0,40)
    for z,e,d in [(-.14,-.097,.042),(-.098,-.076,.04),(.112,.16,.056)]:
        bar(z,e,d,poly,y,0,40)
        for i in [z+.002,e-.005]:bar(i,i+.003,d+.002,ink,y,0,40)
    h.radial(-.087,y,.020,.002,.002,.018,28,alloy)
    bar(-.141,-.139,.035,ink,y,0,36)
    bar(-.1415,-.141,.029,'C_243C4C',y,0,36)
    bar(.159,.161,.048,ink,y,0,40)
    bar(.16,.1615,.044,'C_335866',y,0,40)
    bar(-.021,.021,.038,steel,y)
    knob(.021,y,0,.029)
    dial(0,.071,0,.029,.018,poly)
    dial(0,.081,0,.023,.002,steel)
    for i in range(20):
        u=tau*i/20
        dial(.014*cos(u),.073,.014*sin(u),.002,.012,alloy,8)
    box(0,.076,-.015,.0015,.008,.001,amber,0)
def muzzle(long):
    end=.12 if long else .05
    bar(0,.015,.025,steel)
    for j in range(3):bar(.002+.004*j,.004+.004*j,.027,ink)
    if long:
        h.radial(.009,.02,.013,.002,.0016,.012,18,alloy)
        bar(.013,.12,.016,ink)
        h.radial(.066,.02,.008,.004,.006,.094,6,gray)
    else:
        bar(.014,.049,.025,gray,.02,0,40)
        # Cut through the outer shell and leave a recessed inner bore.
        shell=m.parts[-1]
        def cut(x,y,z,w,v,l):
            box(x,y,z,w,v,l,ink,0)
            tool=m.parts.pop()
            mod=shell.modifiers.new('port','BOOLEAN')
            mod.operation='DIFFERENCE';mod.object=tool
            bpy.context.view_layer.objects.active=shell
            bpy.ops.object.modifier_apply(modifier=mod.name)
            bpy.data.objects.remove(tool,do_unlink=True)
        cut(0,.02,.032,.012,.012,.045)
        for i in range(3):cut(0,.03,.021+i*.01,.014,.017,.005)
        for i in range(2):cut(0,.02,.026+i*.011,.04,.009,.005)
        bar(.014,.049,.012,ink)
    d=.021 if long else .026
    bar(end-.006,end-.002,d,steel)
    bar(end-.002,end,d-.002,alloy)
    bar(end-.0002,end+.0001,.014,ink)
    for o in m.parts:o.location.z-=.02
def grip():
    clamp(0,.045,-1)
    box(0,-.011,0,.031,.013,.034,steel,.002)
    m.limb((0,-.011,0),(0,-.095,.005),(.027,.03),poly,kind='cyl')
    for i in range(4):
        y=-.029-.017*i
        box(0,y,.014+.001*i,.021,.006,.008,rubber,.002)
    for s in [-1,1]:
        box(.013*s,-.054,.002,.002,.056,.015,ink,.001,-5)
        for j in range(8):box(.014*s,-.032-.006*j,.001+j*.0005,.001,.002,.012,steel,0,16)
    dial(0,-.095,.005,.032,.011,rubber)
    dial(0,-.1,.005,.023,.002,alloy)
def laser():
    clamp(0,.051,-1)
    box(0,-.018,-.001,.043,.026,.069,poly,.004)
    for x,d,c in [(-.01,.013,red),(.008,.02,'G_B3B6A3')]:
        bar(.028,.038,d+.003,steel,-.018,x)
        bar(.036,.039,d,ink,-.018,x)
        bar(.038,.04,d*.71,c,-.018,x)
    for s in [-1,1]:
        screw(s,.021,-.018,.018)
        for i in range(6):box(s*.021,-.019,-.027+.005*i,.002,.016,.002,gray,0,15)
    cable([(-.012,-.018,-.034),(-.015,-.017,-.044),(-.024,-.012,-.048),(-.027,-.01,-.037),(-.024,-.01,-.022)],.0018,rubber)
    box(-.024,-.011,-.015,.005,.01,.024,ink)
    box(-.027,-.011,-.015,.002,.006,.015,alloy)
def stock(heavy):
    bar(-.105,0,.032,ink,0)
    for j in range(3):bar(-.019-.004*j,-.017-.004*j,.036,steel,0)
    if heavy:
        m.sym([(-.006,.022),(-.067,.028),(-.284,.025),(-.296,-.105),(-.25,-.103),(-.105,-.056),(-.008,-.027)],.026,gray,.005)
        box(0,.035,-.178,.053,.022,.175,ink,.006)
        box(0,.045,-.178,.045,.011,.166,rubber,.004)
        for i in range(8):box(0,.051,-.227+.014*i,.031,.001,.003,poly,0)
        for s in [-1,1]:
            side(s,[(-.263,.009),(-.251,-.063),(-.101,-.027),(-.072,.009)],.026,.003,steel)
            for z in [-.105,-.212]:screw(s,.028,-.006,z,.015)
            for i in range(5):box(.028*s,-.019,-.188+.012*i,.002,.032,.006,poly,0,16)
            pin(.027*s,-.073,-.263,.022,.005,alloy)
            pin(.03*s,-.073,-.263,.015,.002,ink)
        z=-.298
    else:
        for i in range(4):bar(-.047-i*.014,-.04-i*.014,.034,poly,0)
        m.sym([(-.047,.01),(-.242,.017),(-.243,-.001),(-.048,-.01)],.014,steel,.002)
        m.sym([(-.059,-.007),(-.242,-.083),(-.239,-.099),(-.062,-.025)],.01,alloy,.002)
        box(0,-.04,-.239,.028,.114,.015,poly,.002)
        for s in [-1,1]:
            for y in [.006,-.081]:screw(s,.014,y,-.239,.009)
            box(.014*s,.004,-.166,.002,.005,.115,ink,0,-2)
        z=-.252
    box(0,-.043,z,.048,.143,.032 if heavy else .018,rubber,.005)
    for i in range(11):box(0,-.103+.012*i,z-(.016 if heavy else .009),.039,.004,.003,poly)

def stick(x,z,y,height,flip=False):
    direction=1 if flip else -1
    mid=y+direction*height/2
    box(x,mid,z,.032,height,.059,steel,.002)
    box(x,y+height*direction,z,.036,.013,.066,ink,.002)
    box(x,y+.008*direction,z,.033,.014,.062,poly)
    for s in [-1,1]:
        for dz in [-.018,.018]:box(x+s*.016,mid,z+dz,.003,height-.033,.006,alloy)
        for j in range(6):
            yy=y+direction*(.03+j*(height-.06)/5)
            pin(x+s*.016,yy,z,.005,.002,ink,10)
            if j<4:pin(x+s*.017,yy,z,.003,.001,brass,10)
def curved():
    rows=[(.0,0),(.0,-.076),(.009,-.137),(.032,-.195),(.066,-.248)]
    m.sym([(z-.032,y) for z,y in rows]+[(z+.032,y) for z,y in reversed(rows)],.017,steel,.002)
    for s in [-1,1]:
        for x in [-.019,-.006,.007,.02]:
            cable([(s*.017,y,z+x) for z,y in rows],.0025,gray)
        for i in range(3):pin(s*.018,-.058-.021*i,.002,.004,.002,ink,10)
    box(0,-.247,.066,.041,.015,.076,poly,.002)
    cable([(0,-.249,.043),(0,-.272,.043),(0,-.279,.052),(0,-.279,.085),(0,-.271,.092),(0,-.249,.092)],.005,rubber)
def fast():
    stick(0,0,0,.184)
    stick(-.034,.023,-.193,.158,True)
    for y in [-.072,-.14]:
        for i in range(3):box(-.017,y+i*.007,.011,.071,.009,.087,ink if i!=1 else poly,.002,3)
    for j in [-1,1]:dial(-.034,-.192,.023+j*.01,.011,.009,brass)
def drum():
    box(0,-.016,0,.049,.037,.066,poly,.002)
    pin(0,-.113,0,.19,.094,ink,48)
    for i in range(32):
        angle=i*tau/32
        box(0,-.113+.095*cos(angle),.095*sin(angle),.083,.007,.009,steel,.001,i*360/32)
    for s in [-1,1]:
        pin(.047*s,-.113,0,.177,.006,gray,48)
        pin(.05*s,-.113,0,.163,.004,poly,48)
        for i in range(10):
            angle=i*tau/10
            box(.052*s,-.113+.054*cos(angle),.054*sin(angle),.004,.041,.009,steel,.001,36*i)
            pin(.054*s,-.113+.074*cos(angle),.074*sin(angle),.006,.003,ink,10)
        pin(.054*s,-.113,0,.065,.009,ink)
        pin(.059*s,-.113,0,.044,.006,steel)
        box(.064*s,-.113,0,.01,.015,.065,alloy,.003,27)
        screw(s,.069,-.113,0,.009)
        for i in range(3):box(.054*s,-.045,.009*i-.009,.003,.009,.004,amber,0,24)
def top():
    t.m=m
    t.topmag(True)
    for x in [-.023,.023]:
        for j in range(4):
            box(x,.016,-.193+.006*j,.003,.017,.003,gray)
        for j in range(6):box(x,.007,.098-.044*j,.002,.003,.012,amber,0)
    box(0,.026,-.194,.028,.003,.015,ink)
    for j in range(3):box(-.007+.007*j,.028,-.194,.003,.001,.01,amber,0,19)
def speed():
    dial(0,0,0,.055,.02,ink,36)
    dial(0,.012,0,.052,.006,steel,36)
    dial(0,.018,0,.013,.012,alloy)
    dial(0,.026,0,.026,.01,edge)
    for j in range(20):dial(.013*cos(tau*j/20),.026,.013*sin(tau*j/20),.002,.01,gray,8)
    for j in range(6):
        x=.018*cos(tau*j/6); z=.018*sin(tau*j/6)
        dial(x,-.023,z,.013,.034,brass)
        dial(x,-.012,z,.015,.003,gold)
        dial(x,-.043,z,.011,.008,'C_995C40')
        dial(x,.015,z,.008,.002,alloy)
parts=dict(red_dot=dot,holo=holo,sniper_scope=scope,compensator=lambda:muzzle(False),long_barrel=lambda:muzzle(True),foregrip=grip,laser=laser,light_stock=lambda:stock(False),heavy_stock=lambda:stock(True),ext_mag_curved=curved,ext_mag_stick=lambda:stick(0,0,0,.213),ext_mag_top=top,ext_drum=drum,fast_mag=fast,speedloader=speed)

def attachment(key):
    global m
    h.start('att_' + key)
    m = h.m
    parts[key]()
    return m


if __name__ == '__main__':
    output = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    output.mkdir(parents=True, exist_ok=True)
    bm.OUT = str(output)
    for key in parts:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        attachment(key)
        h.finish()
