from pathlib import Path
import sys, math, bpy
sys.path.insert(0,str(Path(__file__).resolve().parent))
import heavy as h, arsenal as a
from arsenal import box,side,bar,screw,grip,rail,muzzle,badge,ink,steel,edge,alloy,poly,rubber,tan,sand,earth,amber,gold,orange,bm,Model,Suit,hand,V,X,Y,Z,export,BLACK,RUBBER
from soldier import glove
def start(name):
    global m
    h.start(name)
    m=h.m
def pin(x,y,z,d,l,c,n=32):
    m.cyl((x,y,z),(d,l,d),c,rot=(0,0,90),segments=n)
blue='C_263344'
blued='C_17212E'
silver='C_A6AFB6'
wood='C_813F2A'
grain='C_50251A'
hot='C_F66516'
white='C_AAB3BA'
mist='C_758590'
teal='G_1A827F'
def latch(fast):
    box(-.02,0,0,.009,.012,.024,alloy,.002)
    box(-.026,0,-.005,.007,.016,.014,hot if fast else blue,.002)
    for i in range(4):box(-.03,-.005+i*.0035,-.005,.001,.001,.012,ink,0)
    if fast:
        box(-.026,.002,.011,.01,.019,.02,steel,.003)
        for j in range(4):box(-.031,.002,.005+j*.004,.001,.013,.002,silver,0,14)
def bulldog():
    # Contour the backstrap and carve individual finger scallops.
    shape=[(-.014,-.008),(.063,-.017),(.057,-.045)]
    for j in range(3):
        y=-.045-j*.026
        z=.057-j*.006
        shape.extend([(z-.008,y-.009),(z-.009,y-.016),(z-.006,y-.025)])
    shape.extend([(.035,-.132),(.014,-.139),(-.027,-.127),(-.03,-.114),(-.007,-.049)])
    m.sym(shape,.019,wood,.005)
    for s in [-1,1]:
        side(s,[(.002,-.036),(.043,-.044),(.023,-.121),(-.013,-.114)],.019,.004,grain)
        for i in range(15):
            z=.015+(i%3)*.001-.0012*i
            box(.021*s,-.048-.0044*i,z+.005,.0013,.0026,.032,'C_AA5834' if i%3 else wood,0,10)
        screw(s,.021,-.084,.01,.009)
        pin(.021*s,-.051,.022,.014,.002,gold)
    m.sym([(-.008,-.02),(.018,-.042),(.068,-.029),(.082,-.016),(.078,.036),(.021,.04),(-.008,.021)],.018,blue,.004)
    box(0,-.016,.106,.031,.015,.093,blued,.003)
    m.sym([(.053,-.021),(.065,-.052),(.083,-.059),(.109,-.055),(.122,-.037),(.12,-.02),(.113,-.021),(.114,-.036),(.104,-.049),(.082,-.053),(.071,-.048),(.06,-.021)],.0065,blue,.001)
    m.sym([(.074,-.018),(.084,-.019),(.078,-.032),(.087,-.044),(.079,-.042),(.071,-.032)],.004,silver,.001)
    box(0,-.006,-.008,.022,.029,.004,blued,.002)
    for j in range(6):box(0,-.015+j*.004,-.010,.016,.001,.001,alloy,0)
    for s in [-1,1]:
        bar(-.009,-.006,.004,edge,.009,.011*s)
        for j in range(4):box(.018*s,.017,.017+j*.004,.001,.008,.002,alloy,0,17)
    # Hammer spur and checkered thumb pad
    m.sym([(.013,.006),(.025,.022),(.012,.034),(-.023,.03),(-.026,.024),(-.004,.021)],.006,alloy,.001)
    for j in range(7):box(0,.030+j*.0004,-.021+j*.004,.013,.002,.002,edge,0)
    for s in [-1,1]:
        for z,y in [(.009,.004),(.051,-.015),(.123,-.013)]:screw(s,.018,y,z,.006)
        box(.017*s,.033,.043,.001,.001,.043,silver,0)
    with m.rig('Mag',(0,.012,.044)):
        latch(False)
        for o in m.groups['Mag'][1]:o.location+=bm.to_b((0,.012,.044))
    with m.rig('Cylinder',(0,.01,.107)):
        bar(.077,.143,.047,blue,.01,0,48)
        for i in range(6):
            t=i*math.tau/6
            x=.018*math.sin(t);y=.01+.018*math.cos(t)
            bar(.08,.141,.019,blue,y,x,16)
            bar(.078,.081,.013,gold,y,x,16)
            bar(.14,.144,.012,ink,y,x,16)
        for z in [.078,.132]:bar(z,z+.009,.056,blued,.01,0,48)
        for z in [.079,.14]:bar(z,z+.001,.0564,edge,.01,0,48)
    box(0,.04,.1,.024,.008,.121,blue,.002)
    bar(.144,.263,.03,blued,.028,0,32)
    box(0,.011,.201,.024,.031,.119,blue,.003)
    box(0,.042,.202,.016,.007,.122,blue,.001)
    bar(.144,.238,.007,alloy,.005,-.012)
    for s in [-1,1]:
        box(s*.012,.014,.205,.001,.001,.108,silver,0)
        for i in range(6):box(s*.008,.042,.16+i*.015,.001,.003,.009,ink,0)
    bar(.26,.265,.03,edge,.028,0,32)
    bar(.264,.266,.024,blued,.028)
    bar(.265,.2662,.014,ink,.028)
    box(0,-.005,.202,.025,.005,.062,steel)
    with m.rig('Irons',(0,.044,.031)):
        box(0,.045,.037,.033,.006,.028,ink)
        for s in [-1,1]:
            box(s*.012,.051,.031,.009,.012,.014,blued)
            bar(.023,.024,.0028,'G_567F80',.054,s*.012)
        m.sym([(.228,.045),(.253,.045),(.249,.057),(.242,.057)],.003,ink,.0006)
        m.sym([(.2333,.050),(.2414,.057),(.244,.057),(.235,.050)],.0022,orange,0)
def drum(fast):
    box(0,-.016,0,.058,.036,.078,steel,.004)
    pin(0,-.101,0,.166,.093,ink,48)
    for s in [-1,1]:
        pin(.046*s,-.101,0,.154,.006,alloy,48)
        pin(.049*s,-.101,0,.147,.005,poly,48)
        for j in range(12):
            t=math.tau*j/12
            box(s*.052,-.101+.052*math.sin(t),.052*math.cos(t),.003,.008,.035,steel,.001,-j*30)
        pin(s*.052,-.101,0,.066,.007,ink)
        pin(s*.055,-.101,0,.043,.008,steel)
        screw(s,.06,-.101,0,.014)
        for j in range(3):box(.057*s,-.076,-.008+j*.008,.002,.009,.004,hot,0,22)
    if fast:
        for z in [-.026,.026]:box(0,-.187,z,.032,.034,.012,hot)
        box(0,-.204,0,.033,.01,.064,hot)
def hail():
    grip(poly,ink)
    m.sym([(-.207,.052),(-.213,-.015),(-.187,-.034),(-.019,-.034),(.006,-.026),(.141,-.026),(.174,-.015),(.352,-.015),(.382,.01),(.36,.049),(.121,.059),(-.18,.059)],.04,poly,.006)
    box(0,.052,.061,.071,.017,.504,steel,.004)
    rail(-.15,.331,.07)
    box(0,.064,-.163,.041,.008,.025,poly,.002)
    for i in [-1,0,1]:box(i*.008,.068,-.163,.003,.001,.014,hot,0)
    for s in [-1,1]:
        box(s*.026,.06,-.062,.006,.004,.205,ink)
        for k in range(6):box(s*.026,.062,-.13+k*.029,.004,.001,.012,alloy,0)
    for s in [-1,1]:
        side(s,[(-.2,.04),(-.185,-.016),(-.035,-.016),(.009,.036)],.04,.006,steel)
        side(s,[(.025,.04),(.002,-.014),(.137,-.014),(.169,.037)],.04,.006,poly)
        box(.044*s,.017,.091,.004,.015,.091,ink)
        for z in [-.168,-.056,.032,.147,.334]:screw(s,.041,.007,z,.011)
        for j in range(9):
            box(.04*s,.021,.183+j*.019,.004,.035,.011,ink,.001,24)
            box(.042*s,.022,.185+j*.019,.001,.029,.002,alloy,0,24)
        for j in range(3):box(.043*s,.019,-.114+j*.01,.002,.018,.005,hot,0,25)
    box(-.052,.019,.074,.025,.012,.014,alloy)
    box(-.068,.019,.074,.023,.018,.025,hot,.004)
    for j in range(4):box(-.079,.019,.066+j*.005,.002,.014,.002,ink,0)
    box(0,-.043,.085,.01,.023,.007,hot,.001,12)
    box(0,-.02,.265,.056,.019,.19,ink,.004)
    box(0,-.031,.295,.032,.006,.13,alloy)
    bar(.356,.575,.036,steel)
    bar(.367,.515,.057,ink)
    for j in range(7):h.radial(.379+j*.02,.02,.028,.003,.007,.013,10,alloy)
    for z in [.362,.51,.546]:bar(z,z+.012,.059,poly)
    muzzle(.579,.036)
    with m.rig('Mag',(0,-.032,-.105)):
        drum(False)
        for o in m.groups['Mag'][1]:o.location+=bm.to_b((0,-.032,-.105))
    with m.rig('Stock',(0,.01,-.199)):
        m.sym([(-.199,.052),(-.305,.046),(-.305,-.084),(-.275,-.079),(-.205,-.013)],.037,poly,.006)
        box(0,-.018,-.309,.078,.15,.026,rubber,.006)
        for i in range(13):box(0,-.077+i*.01,-.322,.063,.004,.003,steel)
        box(0,.052,-.234,.058,.012,.105,rubber,.004)
    h.irons(.07,.099,.012,.515,.049,'precision')

def topmag(extended):
    length=.362 if extended else .29
    z=.15-length/2
    box(0,.013,z,.047,.026,length,'C_425663',.003)
    box(0,.003,z,.048,.006,length,ink)
    for i in range(26 if extended else 20):
        pos=.136-i*.0136
        pin(-.002,.014,pos,.011,.033,'C_C59842',12)
        pin(.015,.014,pos,.008,.007,'C_AB6541',12)
    for p in [.15,.15-length]:
        box(0,.013,p,.05,.028,.013,poly,.003)
        box(0,.013,p-.006,.035,.018,.003,steel,.001)
        for j in range(3):box(0,.009+.004*j,p-.008,.023,.001,.001,ink,0)
        for s in [-1,1]:bar(p-.008,p-.006,.003,edge,.014,s*.02)
        for s in [-1,1]:box(.026*s,.015,p,.004,.012,.005,amber)
    for s in [-1,1]:
        box(.023*s,.024,z,.004,.004,length,steel)
        for i in range(4):box(s*.024,.014,.094-i*.061,.004,.023,.005,steel)
def kestrel():
    # Sculpted shell surrounding an open thumb hole.
    m.sym([(-.164,.041),(-.162,-.009),(-.139,-.026),(-.012,-.024),(.031,-.032),(.136,-.033),(.159,-.023),(.298,-.023),(.347,.001),(.348,.036),(.323,.05),(-.133,.05)],.034,white,.009)
    m.sym([(-.156,.01),(-.132,-.117),(-.114,-.135),(.024,-.14),(.04,-.115),(-.103,-.11),(-.121,-.006)],.025,white,.006)
    box(0,.049,-.118,.048,.007,.074,mist,.003)
    for j in range(6):box(0,.053,-.139+.008*j,.031,.002,.004,steel,0)
    box(0,-.038,-.156,.063,.164,.023,rubber,.008,8)
    grip(white,poly)
    for s in [-1,1]:
        side(s,[(-.132,.023),(-.121,-.009),(.053,-.01),(.088,.014),(.055,.03),(-.107,.03)],.033,.005,mist,.001)
        side(s,[(.094,.036),(.136,.004),(.219,.004),(.281,.036)],.034,.003,steel)
        box(.036*s,.018,.158,.004,.012,.069,ink)
        box(.041*s,.018,.137,.012,.013,.025,poly,.003)
        pin(.035*s,-.007,.041,.027,.006,ink)
        box(.04*s,-.005,.04,.007,.009,.024,steel,.002,27)
        for j in range(5):box(s*.034,.017,.252+j*.014,.005,.026,.006,poly,.001,30)
        for j in range(3):box(s*.036,.012,-.076+.009*j,.002,.016,.004,ink,0,25)
        for z in [-.109,.063,.224,.32]:screw(s,.034,.016,z,.007)
    box(0,-.023,.23,.054,.016,.145,mist,.004)
    box(0,-.031,.245,.032,.008,.107,ink)
    bar(.319,.378,.051,poly)
    bar(.369,.381,.037,alloy)
    muzzle(.383,.021)
    with m.rig('Mag',(0,.049,.068)):
        topmag(False)
        for o in m.groups['Mag'][1]:o.location+=bm.to_b((0,.049,.068))
    # Bridge over the clear magazine.
    for s in [-1,1]:
        for z in [.044,.178]:
            box(s*.028,.064,z,.008,.041,.019,poly,.002,-14)
            screw(s,.032,.056,z,.007)
    box(0,.082,.114,.062,.012,.175,steel,.003)
    rail(.027,.2,.096)
    with m.rig('Irons',(0,.096,.048)):
        box(0,.1,.048,.04,.008,.026,ink)
        for s in [-1,1]:
            box(.014*s,.108,.048,.01,.017,.012,poly,.002)
            box(.012*s,.112,.041,.0025,.007,.001,teal,0)
        m.sym([(.299,.049),(.333,.049),(.32,.099),(.307,.099)],.01,steel,.002)
        box(0,.098,.315,.028,.004,.018,ink)
        for s in [-1,1]:m.box((s*.012,.104,.315),(.0025,.016,.01),poly,rot=(0,0,-s*18),bevel=.0005)
        box(0,.107,.315,.005,.019,.01,ink)
        box(0,.114,.309,.004,.005,.001,orange,0)


BUILDERS = {'bulldog_44': bulldog, 'hailstorm': hail, 'kestrel_pdw': kestrel}


def weapon(key):
    start('weapon_' + key)
    BUILDERS[key]()
    return m


if __name__ == '__main__':
    out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    out.mkdir(exist_ok=True, parents=True)
    bm.OUT = str(out)
    for key in BUILDERS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        weapon(key)
        h.finish()
        if key=='bulldog_44':
            bpy.ops.wm.read_factory_settings(use_empty=True)
            a.gloves(key)
            continue
        for vertical in [False,True]:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            g=Suit()
            hand(g,'R',V())
            if vertical:
                off=V((0,-.017,-.047)) if key=='hailstorm' else V((0,-.018,-.09))
                def transform(x,y,z):
                    return V((-x*.86,y+.012,.338+(z-.042)*.64))+off
                glove(g,'R',transform,V((-.061,-.092,.267))+off,True)
                g.panel('hand',V((-.049,-.07,.311))+off,(.06,.034,.01),RUBBER,(Y,Z,-X))
                for i in range(4):g.panel('hand',V((-.055,-.09+i*.014,.311))+off,(.011,.029,.004),BLACK,(Y,Z,-X))
            else:hand(g,'L',V((0,.024,.044 if key=='hailstorm' else .07)))
            export(g,'fp_'+key+('_vertical' if vertical else '')+'_gloves')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    start('att_bulldog_latch')
    latch(True)
    h.finish()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    start('att_hailstorm_pull')
    drum(True)
    h.finish()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    start('att_kestrel_extended')
    topmag(True)
    h.finish()
