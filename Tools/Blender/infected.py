"""DeadFall infected. Run Blender with -P Tools/Blender/infected.py -- output"""
import os,sys,math,random
from pathlib import Path
import bpy
from mathutils import Vector as V, Matrix
sys.path.insert(0,str(Path(__file__).resolve().parent))
from soldier import Suit,blend,bm,X,Y,Z,HEAD,NECK,HIPS,CHEST,SPINE
import soldier as kit
import character_motion as motion
out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(parents=True,exist_ok=True)
bm.OUT=str(out)
names=['zm_standard','zm_lean','zm_stalker','zm_plated']
skin,cloth,pants,hide,black,dark,metal,trim,blood,tendon,rust,bone,boot,shadow,eye,edge=range(16)
# Palette channels are common across all four archetypes.
def maps():
    kit.COLORS=[['837987','555966','876d4d'],['ac9f90','911e23','343743'],
                ['72333e','69523c','382e30'],['7e7959','475365','303b59']][k]+[
                '543d31','18151a','302932','555e67','af8c56','4b1019','9c3841','c76522',
                'e1cc9d','372b29',['594958','706154','381e28','45442f'][k],'ffac2e','858c90']
    kit.atlas(out)
    paint()
    for part in ('albedo','normal'):
        (out/('player_body_'+part+'.png')).replace(out/(name+'_'+part+'.png'))

def rig():
    global j,h,w,d,reach,hs,base
    h=[.89,.86,.80,1.05][k]
    w=[.199,.123,.164,.398][k]
    d=[.122,.088,.117,.232][k]
    reach=[.31,.382,.339,.404][k]
    hs=[1,.94,.96,1.28][k]
    base=h+[.655,.589,.585,.824][k]
    j=dict(hips=(0,h,0),spine=(0,h+.121,0),chest=(0,h+(base-h)*.47,.014),
           uchest=(0,base-.109,.024),head=(0,base-.055*hs,.106),head_top=(0,base+.205*hs,.106))
    for side,s in [('L',-1),('R',1)]:
        x=[.097,.066,.082,.182][k]
        j['hip'+side]=(s*x,h-.045,0)
        j['knee'+side]=(s*x*1.2,h*.498,.034)
        j['ankle'+side]=(s*x*1.35,.084,0)
        j['toe'+side]=(s*x*1.35,.035,.17)
        p=V((s*w,base-.119,.015))
        q=p+reach*V((.196*s,-.942,.27))
        r=q+reach*V((.06*s,-.60,.76))
        for key,val in [('shoulder',p),('elbow',q),('wrist',r),('hand',r+V((0,-.082,.116)))]:
            j[key+side]=val
    j={key:V(val) for key,val in j.items()}
    arm=bpy.data.objects.new(name,bpy.data.armatures.new(name))
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active=arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for key,parent,start,end in bm.ZM_BONES:
        b=arm.data.edit_bones.new(key)
        b.head,b.tail=bm.to_b(j[start]),bm.to_b(j[end])
        if parent: b.parent=arm.data.edit_bones[parent]
    for side,s in [('L',-1),('R',1)]:
        b=arm.data.edit_bones.new('Clavicle.'+side)
        b.parent=arm.data.edit_bones['Chest']
        b.head=bm.to_b(j['shoulder'+side]-X*s*w*.79-Y*.026)
        b.tail=bm.to_b(j['shoulder'+side])
        arm.data.edit_bones['UpperArm.'+side].parent=b
    b=arm.data.edit_bones.new('Jaw')
    b.parent=arm.data.edit_bones['Head']
    b.head=bm.to_b(j['head']+hs*V((0,.088,.007)))
    b.tail=bm.to_b(j['head']+hs*V((0,.02,.097)))
    bpy.ops.object.mode_set(mode='OBJECT')
    mk=bpy.data.objects.new('HeadMarker',None)
    bpy.context.scene.collection.objects.link(mk)
    mk.parent,mk.parent_type,mk.parent_bone=arm,'BONE','Head'
    bpy.context.view_layer.update()
    mk.matrix_world=Matrix.Translation(bm.to_b(j['head']+Y*.12*hs)) @ Matrix.Scale(.25*hs,4)
    return arm

def bulb(b,p,size,col,n=14):
    x,y,z=size
    m.loft(b,[(p+Y*y*t,x*r,z*r) for t,r in [(-1,.29),(-.74,.74),(-.24,.99),(.34,.965),(.76,.7),(1,.23)]],col,n,.9,form=(X,Z))

import numpy as np
def paint():
    # Face uses tile 11. Sample the same cylindrical parameterization as the skull.
    image=bpy.data.images.load(str(out/'player_body_albedo.png'))
    pixels=np.empty(2048*2048*4,dtype='f')
    image.pixels.foreach_get(pixels)
    rgb=pixels.reshape((2048,2048,4))
    y,u=np.indices((512,512),dtype=float)
    y=(y/512-.044)/.912*.25
    a=((u/512-.044)/.912-.5)*math.tau
    x=.09*np.sin(a)
    rng=np.random.default_rng(200+k)
    color=np.array(list(bytes.fromhex(kit.COLORS[0])))/255
    v=np.broadcast_to(color,(512,512,3)).copy()
    def layer(c,mask):
        t=(np.clip(mask,0,1)*np.clip(2*np.cos(a),0,1))[...,None]
        v[:]=v*(1-t)+np.array(c)*t
    def spot(x0,y0,w,d):
        return np.exp(-(((x-x0)/w)**2+((y-y0)/d)**2))
    grain=rng.normal(0,.05,x.shape)
    for freq,amt in [(5,.05),(23,.038),(61,.033),(113,.02)]:
        grain+=amt*np.sin(a*freq+np.sin(y*freq*13))*np.sin(y*freq*20+np.cos(a*freq*.7))
    for s in [-1,1]:
        layer([.17,.085,.11],spot(s*.036,.132,.031,.021)*1.55)
        layer([.13,.07,.1],spot(s*.061,.073,.022,.034)*.71)
        layer([.78,.65,.49],spot(s*.058,.105,.017,.009)*.45)
        layer([.095,.06,.057],spot(s*.038,.151+.26*(s*x-.038),.03,.005)*.8)
        for i in range(2):
            d=x-s*(.022+.009*i+.006*np.sin(y*65+i)+.003*np.sin(y*229+i))
            layer([.25,.03,.045],np.exp(-(d/.0017)**2)*np.clip((.132-y)*140,0,1)*np.clip((y-.065-i*.009)*64,0,1)*.5)
    layer([.24,.025,.03],spot(.005,.048,.054,.032)*(.78+grain*1.9))
    layer([.09,.035,.04],spot(0,.093,.018,.008))
    for i in range(4):
        layer([.28,.19,.18],spot(.001,.173+.008*i+.002*np.sin(x*130),.05,.0013)*.35)
    for i in range(34):
        cx,cy=rng.uniform(-.084,.084),rng.uniform(.02,.216)
        layer([.18,.046,.04],spot(cx,cy,rng.uniform(.001,.005),rng.uniform(.001,.007))*.58)
    if k in (0,3):
        layer([.21,.027,.043],spot(-.039,.132,.018,.043)*.75)
    rgb[1024:1536,1536:,:3]=np.clip(v*(1+grain[...,None]),0,1)**2.2
    image.pixels.foreach_set(pixels)
    image.save()
    bpy.data.images.remove(image)

def face():
    def pt(x,y,z):return j['head']+hs*V((x,y,z))
    jaw='Jaw'
    def weight(y):return blend(HEAD,jaw,max(0,min(1,(.067-y)/.022)))
    def tube(path,r,col,b=HEAD):
        m.loft(b,[(pt(*p),s*hs,s*hs) for p,s in zip(path,r)],col,9,form=(Y,Z))
    def pad(b,p,size,col):bulb(b,pt(*p),V(size)*hs,col,16)
    # Continuous asymmetric planes from the chin through the supraorbital ridge.
    rows=[]
    for row in range(51):
        y=row*.005
        width=np.interp(y,[0,.015,.038,.067,.086,.108,.132,.155,.19,.211,.24,.25],
            [.026,.051,.064,.072,.074,.084,.082,.088,.09,.084,.057,.029])
        width*=1+([.0,-.14,-.075,.14][k])*max(0,1-y/.145)
        mid=np.interp(y,[0,.045,.095,.145,.2,.25],[.052,.03,.005,0,-.004,-.012])
        depth=np.interp(y,[0,.014,.038,.06,.09,.11,.14,.16,.2,.24,.25],
            [.036,.057,.078,.088,.096,.096,.094,.104,.1,.069,.039])
        ring=[]
        for i in range(64):
            a=math.tau*(i/64-.5)
            x=width*math.sin(a)
            z=mid+depth*math.cos(a)
            if abs(a)<math.pi/2:
                def g(cx,cy,w,h):return math.exp(-((abs(x)-cx)/w)**2-((y-cy)/h)**2)
                z+=.013*g(.054,.106,.026,.014)-.012*g(.048,.078,.017,.021)
                z+=.01*g(.035,.154+.23*(abs(x)-.035),.031,.011)-.012*g(.036,.131,.024,.014)
                z+=.016*g(0,.12,.012,.036)+.010*g(0,.103,.013,.012)
                z-=.016*g(.004,.056,.041,.019)
                z+=.006*g(.023,.077,.019,.013)+.006*g(.005,.021,.025,.009)
                if k==3 and x<0:z-=.008*g(.037,.13,.032,.025)
            ring.append(m.vertex(pt(x,y,z),weight(y)))
        rows.append(ring)
    m.surface(rows,bone)
    for s in [-1,1]:
        if k<2:
            pad(HEAD,(s*.084,.116,-.009),(.015,.029,.018),skin)
            pad(HEAD,(s*.093,.118,.001),(.007,.013,.009),shadow)
        # Tapered lids, a deep socket and set-back iris.
        def eyept(x,y,z):return (s*x,y+(x-.035)*[.16,-.13,.28,.08][k],z)
        hurt=s<0 and k in (0,3)
        size=(.004 if hurt else [.007,.009,.006,.008][k])
        pad(HEAD,eyept(.036,.132,.083),(.025,.014,.01),dark)
        if not hurt:
            pad(HEAD,eyept(.035,.132,.093),(.011,size*.81,.005),eye)
            pad(HEAD,eyept(.035,.132,.098),(.003,size*.76,.0015),black)
            pad(HEAD,eyept(.032,.135,.099),(.0013,.0014,.001),trim)
        for sign in [-1,1]:
            tube([eyept(x,.132+sign*size*r,z) for x,r,z in
                 [(.012,.1,.093),(.024,.85,.097),(.038,1.14,.097),(.05,.7,.089),(.064,.23,.073)]],
                 [.002,.004,.0046,.004,.001],shadow if sign==1 else skin)
        tube([(s*x,y,z) for x,y,z in [(.007,.143,.104),(.021,.15,.104),(.04,.158,.096),(.062,.163,.082),(.081,.156,.059)]],
             [.002,.006,.006,.005,.001],shadow)
        # Narrow crease between the nose and the hollow cheek.
        m.pipe(HEAD,[pt(s*.016,.092,.107),pt(s*.028,.084,.103),pt(s*.044,.063,.098)],.0017*hs,shadow,6)
        pad(HEAD,(s*.011,.097,.111),(.009,.007,.008),shadow)
        pad(HEAD,(s*.009,.094,.118),(.005,.003,.003),black)
        if hurt:
            for dx in [-.006,0,.007]:
                m.pipe(HEAD,[pt(-.052+dx,.17,.093),pt(-.043+dx,.148,.102),pt(-.031+dx,.125,.096),
                      pt(-.027+dx,.102,.105)],.0016*hs,blood,6)
    # Recessed mouth stretches between the fixed upper teeth and the moving mandible.
    gap=[.009,.018,.012,.008][k]
    width=[.04,.036,.044,.043][k]
    def lip(u,sign,extra=0):
        shape=max(0,1-abs(u)**3)**.62
        y=.056+sign*(gap+extra)*shape-.004*u*u+[.009,-.003,-.006,.004][k]*u+.002*math.sin(u*6+k)
        return (width*u,y,.116-.023*u*u)
    for offset,col in [(.005,blood),(0,black)]:
        lo,hi=[],[]
        for i in range(25):
            u=i/12-1
            for sign,row,b in [(-1,lo,jaw),(1,hi,HEAD)]:
                x,y,z=lip(u,sign,offset)
                row.append(m.vertex(pt(x,y,z+.001-offset*.43),b))
        m.surface([lo,hi],col,False,False)
    if k in (1,2):
        pad(jaw,(0,.05-gap,.104),(.024,.008,.012),blood)
    for sign,b in [(1,HEAD),(-1,jaw)]:
        tube([lip(i/10,sign,.004) for i in range(-10,11)],[.0036]*21,blood,b)
        for i in range(9):
            if (i+2*k)%11==0 and sign<0 or i==k+2 and sign==1:continue
            u=(i-4)*.192
            x,y,z=lip(u,sign)
            length=(.006 if i in (1,7) else .004)+random.uniform(0,.003)
            m.loft(b,[(pt(x,y+sign*dy,z+.002),w*hs,d*hs) for dy,w,d in
                [(.002,.0037,.0025),(-length*.55,.0036,.003),(-length,.002,.002)]],
                trim if i%3==0 else edge,8,.56,form=(X,Z))

def head():
    def pt(x,y,z):
        return j['head']+hs*V((x,y,z))
    def form(rows,col,n=24):
        m.loft(HEAD,[(pt(0,y,z),x*hs,r*hs) for y,x,r,z in rows],col,n,.84,.026,(X,Z))
    m.shell(NECK,[(base+a*hs,x*hs,x*hs,.071+a*.22,0) for a,x in [(-.16,.092),(-.06,.079),(.006,.062),(.04,.063)]],shadow)
    face()
    if k==0:
        form([(.186,.097,.11,-.006),(.222,.099,.113,-.007),(.256,.074,.088,-.014),(.275,.037,.046,-.011)],dark)
        for i in range(25):
            a=i*math.tau/25
            v=V((math.sin(a),0,math.cos(a)))
            p=pt(0,.154+.033*v.z+random.uniform(-.016,.017),-.006)+v*.108
            m.loft(HEAD,[(pt(.04,.264,0),.023,.022),(pt(0,.23,-.01)+v*.084,.031,.03),
                         (p,.016,.015),(p-X*.019-Y*.031,.002,.002)],dark if i%3 else black,8,form=(X,Z))
    if k==2:
        # Recessed lining encloses the hood behind the moving jaw.
        bulb(HEAD,pt(0,.11,.008),V((.119,.17,.084))*hs,black,26)
        # Cowl follows the silhouette around an open, shadowed face.
        rows=[]
        for t in range(25):
            a=math.tau*t/24
            if t==24:break
            x,y=math.sin(a),math.cos(a)
            rows.append([m.vertex(pt(x*rx,.119+y*ry,z+peak*max(y,0)**5),HEAD)
              for rx,ry,z,peak in [(.067,.119,.094,.006),(.097,.149,.165,.071),(.106,.163,.162,.074),
              (.143,.196,.045,.03),(.119,.18,-.085,0),(.071,.13,-.14,0),(.004,.007,-.157,0)]])
        m.surface(list(zip(*rows)),[dark,trim,cloth,cloth,cloth,cloth],True,False)
    if k==3:
        form([(.166,.111,.124,-.004),(.18,.115,.131,-.006),(.194,.114,.13,-.006),(.24,.099,.113,-.008),
              (.266,.072,.08,-.011),(.28,.032,.05,-.014)],[black,edge,metal,metal,metal])
        for s in [-1,1]:
            m.panel(HEAD,pt(s*.099,.139,-.018),(.035,.129,.139),metal,bevel=.013,power=.66)
            m.band(HEAD,pt(s*.115,.147,.011),pt(s*.122,.147,.011),.021,dark)

def torso():
    y=base-.119
    def at(t):return h+t*(y-h)
    def body(t):return HIPS if t<.08 else SPINE if t<.4 else CHEST
    def shell(rows,col,wrinkle=.05):
        m.shell([body(t) for t,x,z in rows],[(at(t),w*x,d*z,.02*t,0) for t,x,z in rows],col,24,.84,wrinkle)
    shell([(-.07,.62,.72),(-.022,.76,.87),(.1,.77,.94),(.26,.71,.86),(.37,.74,.84),(.56,.86,.97),
           (.77,.98,1.09),(.92,1,1.08),(1,.99,.94),(1.055,.78,.74),(1.128,.37,.56)],
          [cloth,skin,skin,dark][k])
    if k==0:
        shell([(-.081,1.025,1.15),(-.057,1.024,1.17),(.11,.81,1.07),(.16,.845,1.1),(.24,.75,.97),
               (.46,.86,1.03),(.52,.93,1.06),(.61,.92,1.11),(.83,1,1.15),(1,1.01,.98),(1.073,.63,.72)],cloth,.087)
        for s in [-1,1]:
            p=V((s*.099,at(.715),.146))
            m.panel(CHEST,p,(.114,.126,.02),cloth,bevel=.009)
            m.panel(CHEST,p+Y*.043+Z*.013,(.116,.041,.01),shadow)
            m.band(CHEST,p+Y*.04+Z*.017,p+Y*.04+Z*.021,.006,trim)
            m.loft(CHEST,[((s*x,at(t),z),r,.014) for x,t,z,r in [(.069,1.09,.065,.031),(.083,.985,.134,.047),(.053,.863,.16,.005)]],cloth,10,.6,form=(X,Z))
        m.panel(CHEST,(.092,at(.84),.16),(.084,.025,.007),hide)
        for i in range(4):m.panel(CHEST,(.071+i*.012,at(.84),.165),(.006,.011,.004),trim,n=8)
        for t,z in [(.8,.161),(.64,.155),(.49,.146),(.32,.128),(.15,.14),(-.01,.139)]:
            m.band(body(t),(0,at(t),z-.013),(0,at(t),z+.003),.008,trim)
        for i in range(6):
            bulb(SPINE,V((-.081+.024*math.sin(i*3),at(.2+i*.04),.123)),V((.017,.031,.012)),blood if i%2 else dark)
    elif k==1:
        shell([(.16,.76,1.01),(.21,.8,1.04),(.36,.84,.99),(.58,.94,1.1),(.72,1,1.18),(.875,.96,1.22)],cloth,.092)
        for s in [-1,1]:
            m.loft(CHEST,[((s*x,at(t),z),.026,.014) for x,t,z in [(.068,.74,.119),(.077,.895,.125),
              (.074,1.024,.106),(.084,1.092,.026),(.077,.99,-.065),(.067,.78,-.084)]],cloth,12,.6)
            for i in range(3):
                m.pipe(CHEST,[(s*.092,at(.51+i*.095),.068),(s*.043,at(.45+i*.095),.109),(s*.022,at(.42+i*.095),.109)],.005,blood)
    elif k==2:
        shell([(-.12,.9,1.02),(.07,.88,1.1),(.17,.79,.97),(.49,.93,1.1),(.65,1,1.18),
               (.87,1.35,1.32),(1,1.31,1.28),(1.15,.91,.87)],cloth,.105)
        for i in range(9):
            t=.17+.088*i
            m.pipe(body(t),[(s*w*(1.21 if i>6 else .84),at(t+.15*s*(-1)**i),d*(1.21+.027*i-.53*s*s)) for s in [-1,-.5,0,.5,1]],.017,hide if i%2 else cloth)
        for i in range(7):
            m.loft(HIPS,[((x,-r+h,.104),rad,.012) for x,r,rad in [((i-3)*.038,0,.026),((i-3)*.037,.126,.023),
                 ((i-3)*.041,.18+random.random()*.126,.002)]],cloth,8,form=(X,Z))
    else:
        shell([(.025,.81,1.01),(.15,.85,1.14),(.33,.8,1.09),(.52,.91,1.12),(.8,.99,1.13),(1,.93,.95)],dark)
        for s in [-1,1]:
            m.loft(CHEST,[((s*x,at(t),z),r,.058) for x,t,z,r in [(.174,.39,.196,.118),(.182,.49,.215,.159),
               (.188,.776,.239,.185),(.182,.89,.231,.169),(.208,.969,.202,.1)]],metal,16,.46,form=(X,Z))
            m.pipe(CHEST,[(s*.213,at(.92),.179),(s*.218,at(1.09),.09),(s*.219,at(1.112),-.064),(s*.23,at(.85),-.22)],.061,metal,12)
            for i in range(4):
                m.panel(CHEST,(s*.215,at(.935)+i*.037,.25-.024*i),(.144,.021,.031),edge)
            for x,t in [(.085,.81),(.29,.79),(.27,.59),(.093,.54)]:
                m.band(CHEST,(s*x,at(t),.273),(s*x,at(t),.293),.016,black)
            for i in range(3):
                m.pipe(CHEST,[(s*.024,at(.58+i*.09),.297),(s*.111,at(.62+i*.08),.297),(s*.157,at(.622+i*.088),.297)],.004,dark)
        for i in range(3):
            m.panel(SPINE,(0,at(.148+i*.095),.256),(.56+i*.034,.072,.058),metal,bevel=.02)
        m.panel(CHEST,(0,at(.69),-.228),(.627,.448,.12),metal,bevel=.042,power=.57)
    if k==0:
        shell([(-.178,.57,.78),(-.116,.88,1.04),(-.033,.94,1.07)],pants)
        for s in [-1,1]:
            m.loft(CHEST,[((s*x,at(t),z),r,.009) for x,t,z,r in
                [(.076,1.086,.069,.028),(.088,1.021,.127,.036),(.074,.984,.153,.036),(.032,.852,.163,.002)]],cloth,12,.39,form=(X,Z))
    if k==2:
        for i in range(4):
            m.shell(CHEST,[(at(t),w*wide,d*deep,.035,0) for t,wide,deep in
             [(.74+i*.064,1.24-i*.105,1.37),(.82+i*.064,1.37-i*.1,1.52),(.939+i*.064,1.24-i*.12,1.42)]],
             [hide,cloth],24,.82,.11)
    if k==3:
        m.shell(CHEST,[(at(t),x,z,.03,0) for t,x,z in [(.85,.27,.246),(.94,.258,.244),(1.044,.168,.172),(1.116,.132,.142)]],
           [metal,dark,metal],24,.79)
        for s in [-1,1]:
            for i in range(3):
                x=.255-.03*i
                m.band(CHEST,(s*x,at(.645),.295),(s*(x-.026),at(.717),.295),.008,rust)
    if k!=0:
        shell([(-.167,.71,.89),(-.083,.89,1.08),(-.033,.86,1.12),(.041,.83,1.06)],pants)
        shell([(-.022,.87,1.13),(.05,.84,1.12)],hide)
        m.panel(HIPS,(0,h,d*1.132),(.086*hs,.047*hs,.018),metal)
    if k in (1,2):
        for i in range(12):
            a=i*math.tau/12
            p=V((w*.8*math.sin(a),at(.19),d*math.cos(a)))
            m.loft(SPINE,[(p,.021,.019),(p-Y*random.uniform(.031,.094),.003,.002)],cloth,7)

def leg(side,s):
    a,b,c=[key+'.'+side for key in ('UpperLeg','LowerLeg','Foot')]
    p,q,r=[j[key+side] for key in ('hip','knee','ankle')]
    radius=[.094,.045,.064,.147][k]
    def at(t):return p.lerp(q,t) if t<1 else q.lerp(r,t-1)
    def tube(rows,col):
        m.loft([blend(a,b,max(0,min(1,(t-.82)/.36))) for t,x in rows],
               [(at(t),radius*x,radius*x*1.1) for t,x in rows],col,18,.91,.068,(X,Z))
    tube([(-.15,.82),(.04,1.05),(.18,1.06),(.32,.99),(.47,.91),(.63,.83),(.72,.84),(.78,.75),
          (.91,.68),(1,.72),(1.11,.63),(1.28,.77),(1.41,.74),(1.6,.61),(1.75,.51),(1.82,.49),(1.97,.45),(2,.38)],
          pants if k in [0,3] else skin)
    if k==0:
        kit.pouch(m,a,at(.41)+s*X*.084,(-s*Z,Y,s*X),.115,.152,pants)
        tube([(1.41,.77),(1.56,.77),(1.61,.7),(1.74,.69),(1.78,.76),(1.83,.68)],pants)
    if k==1:
        tube([(-.06,1.23),(.08,1.34),(.33,1.28),(.41,1.29)],pants)
    if k==2:
        for i in range(4):
            tube([(1.54+i*.088,.71-i*.04),(1.64+i*.088,.68-i*.04)],hide if i%2 else cloth)
    if k==2:
        for i in range(4):
            m.pipe(a,[at(t)+Z*radius*z+X*((i-1.5)*.019) for t,z in [(.36,1),(.49,1.01),(.64,.914),(.74,.79)]],radius*.054,tendon if i%2 else shadow)
    if k==3:
        tube([(.83,.83),(.91,.9),(1.09,.93),(1.17,.82)],[dark,metal,dark])
        tube([(1.19,.86),(1.23,.95),(1.42,.91),(1.74,.77),(1.82,.721)],[edge,metal,metal,black])
        m.panel(blend(a,b,.5),q+Z*.116,(.203,.226,.092),metal,bevel=.034,power=.66)
        for i in range(4):
            z=.15-.007*i
            m.band(b,at(1.25+i*.12)+Z*(z-.018),at(1.25+i*.12)+Z*z,.012,dark)
    scale=[1,.8,.94,1.49][k]
    barefoot=k in (1,2)
    rows=[(.002,.061,.134,.043),(.015,.066,.147,.044),(.039,.068,.147,.044),(.068,.065,.137,.039),
          (.087,.06,.11,.014),(.133,.054,.072,-.004),(.156,.056,.068,-.004)]
    if barefoot:
        rows=[(.002,.051,.112,.029),(.013,.056,.117,.03),(.027,.056,.114,.03),(.045,.049,.094,.021),(.066,.041,.073,.006),(.093,.035,.05,0),(.12,.03,.037,0)]
    m.shell([c,c,c,c,c,blend(c,b,.72),b],[(y,x*scale,z*scale,o*scale,r.x) for y,x,z,o in rows],
            skin if barefoot else [black,black,boot,boot,boot,hide],16,.64)
    if barefoot:
        for i in range(5):
            bulb(c,r+V((s*(i-2)*.019,-.061,.157*scale-.006*i)),V((.012,.018,.037)),skin,8)




def arms(side,s):
    a,b,c=[key+'.'+side for key in ('UpperArm','LowerArm','Hand')]
    p,q,r=[j[key+side] for key in ('shoulder','elbow','wrist')]
    rad=[.072,.036,.054,.149][k]
    def at(t):return p.lerp(q,t) if t<1 else q.lerp(r,t-1)
    clav='Clavicle.'+side
    def attachment(t):
        if t<.26:
            return blend(clav,a,min(.99,max(.05,(t+.145)/.405)))
        return blend(a,b,max(0,min(1,(t-.79)/.43)))
    # Sling the deltoid over the top of the joint and blend its inner edge into the chest.
    cover=[cloth,skin,cloth,metal][k]
    width=w*.74
    m.loft([CHEST,blend(CHEST,clav,.48),clav,blend(clav,a,.2),blend(clav,a,.53)],
           [(p+X*s*width*t+Y*rad*y-Z*.008,rad*size,rad*size*1.04) for t,y,size in
            [(-1.08,-.14,.68),(-.7,.02,.95),(-.27,.03,1.01),(.02,-.07,.97),(.33,-.23,.71)]],
           cover,20,.86,.04,(Y,Z))
    if k in (1,2):
        bulb(blend(clav,a,.24),p-X*s*.009-Y*.004,V((1.24,1.39,1.2))*rad,cover,20)
    if k==1:
        m.loft([CHEST,blend(CHEST,clav,.5),clav,clav],
              [(p-X*s*width*t+Y*y+Z*z,r,r) for t,y,z,r in
               [(1,.012,.084,.006),(.77,.017,.074,.009),(.48,.021,.047,.008),(.09,.016,.021,.005)]],skin,10,form=(Y,Z))
    def tube(rows,col):
        armor=k==3 and rows[0][0]<-.3
        m.loft([blend(clav,a,.87) if armor else attachment(t) for t,x in rows],
            [(at(t*.55 if k==1 and t<0 else t),rad*x,rad*x) for t,x in rows],col,20,.92,.043)
    tube([(-.21,.31),(-.14,.8),(0,1.12),(.21,1.09),(.33,.92),(.46,.98),(.57,.96),(.74,.79),
          (.83,.71),(.99,.68),(1.11,.74),(1.22,.83),(1.38,.84),(1.52,.69),(1.77,.53),(1.92,.48),(2.05,.484)],skin)
    if k==0:
        tube([(-.235,.36),(-.15,.91),(.035,1.2),(.23,1.14),(.34,1.02),(.49,1.07),(.66,.953),(.72,1.025),
              (.86,.924),(.98,.93),(1.08,.97),(1.14,1.08),(1.22,1.07),(1.26,.96)], [cloth]*10+[shadow,cloth,shadow])
    if k==2:
        tube([(-.19,.78),(-.02,1.32),(.16,1.34),(.29,1.22),(.42,1.11)],cloth)
    if k==3:
        tube([(-.32,.44),(-.21,1.04),(-.02,1.28),(.24,1.37),(.39,1.34),(.43,1.37),(.49,1.32)], [metal]*4+[edge,dark])
        tube([(1.14,.92),(1.21,1.03),(1.38,1.02),(1.7,.88),(1.87,.691),(1.9,.65)],[edge,metal,metal,metal,dark])
        for i in range(3):
            pt=at(.108)+V(((i-1)*.049,0,.202-.009*abs(i-1)))
            m.band(blend(clav,a,.87),pt-X*.022-Y*.049,pt+X*.022+Y*.049,.014,rust)
            m.band(blend(clav,a,.87),pt-Y*.084,pt-Y*.084+Z*.014,.014,black)
    if k!=3:
        for i in range(3):
            m.pipe(b,[at(t)+Z*rad*x+X*(i-1)*rad*.285 for t,x in [(1.27,.67),(1.45,.62),(1.7,.45),(1.95,.31)]],
                   .0048,shadow if k==0 or i==1 else tendon)
    scale=[.95,1.09,1,1.49][k]
    length=[1,1.55,1.31,.91][k]
    def pt(x,y,z):return r+V((x*scale*s,y*scale,z*scale))
    m.loft(c,[(pt(0,y,z),x*scale,h*scale) for y,z,x,h in
              [(.019,-.027,.025,.024),(0,0,.033,.028),(-.027,.042,.047,.029),(-.058,.081,.046,.023),(-.07,.098,.034,.014)]],skin,16,.79)
    for i in range(4):
        x=(i-1.5)*.021
        z=.084-.004*abs(i-1)
        l=length*(1-.09*abs(i-1))
        path=[pt(x,-.048,z-.016),pt(x,-.065,z),pt(x*1.33,-.055-.044*l,z+.028*l),
              pt(x*1.45,-.059-.077*l,z+.021*l),pt(x*1.4,-.057-.092*l,z+.006*l)]
        m.loft(c,[(point,w*scale,w*scale) for point,w in zip(path,[.014,.013,.011,.008,.002])],
               [skin,skin,shadow,black],10)
    m.loft(c,[(pt(x,y,z),u*scale,u*scale) for x,y,z,u in [(-.02,0,.021,.019),(-.046,-.023,.042,.016),
           (-.064,-.06,.044,.014),(-.063,-.079,.049,.011),(-.051,-.098,.055,.002)]],skin,10)

def animate_style(key,t,pose,hip,chains):
    phase=t*math.tau
    if key=='Death':
        fall=bm.smooth(.33,.82,t)
        for side,off in bm.SIDES:
            pose['UpperArm.'+side].insert(0,bm.spread(side,25*fall))
            pose['Hand.'+side].append(bm.flex(26*fall))
    moving=key in ('Walk','Run')
    running=key=='Run'
    idle=key=='Idle'
    if moving or idle:
        lag=phase-.85
        sway=math.sin(lag)
        dip=math.cos(2*lag)
        lean=[12,24,32,10][k]+(9 if running else 0)
        if idle:
            hip.y=-[.044,.077,.105,.039][k]+.009*math.sin(phase)
            hip.x=.015*sway
            for side,_ in bm.SIDES:motion.plant(pose,side,chains[side],0,0,-hip.y)
        power=.33 if idle else 1
        pose['Spine']=[bm.lean(lean+power*(3*dip+2*sway)),bm.tilt([6,4,7,5][k]*power*sway)]
        pose['Chest']=[bm.turn([15,18,19,12][k]*power*math.cos(lag)),bm.lean(3*math.sin(2*lag-.66))]
        pose['Neck']=[bm.lean(-lean*.79+3*math.sin(phase-.45)),bm.turn(-9*power*math.cos(lag-.27))]
        pose['Head']=[bm.tilt((6 if k!=3 else 3)*math.sin(phase-1.2)+[6,-4,9,0][k]),bm.lean(4*math.sin(2*phase-.68))]
        for side,off in bm.SIDES:
            l=side=='L'
            p=phase+off
            swing=-math.cos(p-.81)
            up=[7,-7,4,-5][k]+([13,3,21,2][k] if l else -5)
            if running: up+=14
            wave=[23,32,29,17][k]*(1.47 if running else 1)*power
            pose['UpperArm.'+side]=[bm.spread(side,7+power*6*math.sin(p)),bm.flex(up+wave*swing)]
            pose['LowerArm.'+side]=[bm.flex((9 if running else -5)+power*13*math.sin(p-.92)+6*math.sin(2*p-.48))]
            pose['Hand.'+side]=[bm.flex(-17+11*math.sin(p-1.5)),bm.turn(9*math.cos(p))]
    if key=='Attack':
        # Offset the lead shoulder, delayed wrist snap and a weight shift through contact.
        wind=bm.keys(t,[(0,0),(.23,1),(.42,0),(1,0)])
        hit=bm.keys(t,[(0,0),(.21,0),(11/27,1),(.62,.46),(1,0)])
        release=bm.keys(t,[(0,0),(.42,0),(.65,1),(1,0)])
        hip.x=[.059,-.032,-.069,.023][k]*(wind-hit+.45*release)
        for side,off in bm.SIDES:
            pose['Hand.'+side].append(bm.flex(19*wind+17*hit-16*release))
            pose['LowerArm.'+side].append(bm.flex(12*wind+30*hit+6*math.sin(phase+off)))
        pose['Head'].append(bm.tilt(7*wind-9*hit))
        if k==1:
            for side,_ in bm.SIDES:
                pose['UpperArm.'+side]=[bm.spread(side,16*wind-4*hit),bm.flex(-8-21*wind+(103 if side=='L' else 96)*hit)]
                pose['LowerArm.'+side]=[bm.flex(22*wind-16*hit+12*release)]
        if k==3:
            for side,_ in bm.SIDES:
                pose['UpperArm.'+side]=[bm.spread(side,-10*hit),bm.flex(6+139*wind+83*hit-26*release)]
                pose['LowerArm.'+side]=[bm.flex(9+23*wind-23*hit-12*release)]
    if moving or idle or key=='Attack':
        # Cancel the lateral pelvis shift at the ankle, then level the sole.
        angle=math.degrees(math.atan2(hip.x,h-.129+hip.y))
        for side,_ in bm.SIDES:
            pose['UpperLeg.'+side].insert(0,bm.tilt(angle))
            pose['Foot.'+side].append(bm.tilt(-angle))
    # Lead the upper arm by a fraction of a step. The heavy rig has a short, loaded shrug.
    for side,s in [('L',-1),('R',1)]:
        rel=phase+(math.pi if side=='R' else 0)
        lift=reach=roll=0
        if idle or moving:
            scale=.35 if idle else 1.18 if running else .86
            wave=-math.cos(rel-.35)
            lift=scale*([4,6,7,3][k]*math.sin(rel-.72)+2.1*math.sin(2*rel+.31))
            reach=scale*[9,15,14,6][k]*wave
            roll=scale*3*math.sin(rel+.51)
            lift+=[2 if s==1 else -2,-3,7,0][k]
            reach+=[2,5,8,1][k]
        elif key=='Attack':
            lead=(s==1 if k==0 else s==-1) or k in (1,3)
            drag=bm.keys(t,[(0,0),(.185,1),(.35,0),(1,0)])
            thrust=bm.keys(t,[(0,0),(.198,0),(.37,1),(.53,.85),(.89,0),(1,0)])
            if lead:
                lift=[14,2,13,14][k]*drag+[7,9,6,3][k]*thrust-6*release
                reach=-[11,12,14,5][k]*drag+[18,18,19,8][k]*thrust
                roll=5*drag-5*release
            else:
                lift=-4*drag+4*release
                reach=6*drag-11*thrust
        elif key=='Death':
            lift=6*math.sin(t*math.pi)
            reach=11*bm.smooth(.17,.63,t)
        else:
            lift=math.sin(t*math.pi)*6 if key!='Convulse' else 3*math.sin(rel)
            reach=lift*(-1.1 if key=='Hit' else 1)
        pose['Clavicle.'+side]=[bm.turn(-s*reach),bm.tilt(-s*lift),bm.lean(roll)]
        # Partially counterrotate at the ball joint so fingers keep the authored line of attack.
        pose['UpperArm.'+side]=[bm.flex(roll*.67),bm.tilt(s*lift*.68),bm.turn(s*reach*.78)]+pose['UpperArm.'+side]
    breathe=(1+math.sin(phase-.98))*.5
    openjaw=[2,6,3,1][k]+breathe*[3,6,4,2][k]
    if key=='Attack':openjaw+=bm.keys(t,[(0,0),(.29,1),(.45,.64),(.79,.1),(1,0)])*[13,18,11,9][k]
    elif key=='Spit':openjaw+=16*math.sin(t*math.pi)**2
    elif key=='Hit':openjaw+=10*math.sin(t*math.pi)
    elif key=='Death':openjaw=3+8*math.sin(t*math.pi)
    pose['Jaw']=[bm.lean(openjaw)]
    return pose,hip

for k,name in enumerate(names):
    random.seed(271+k)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    maps()
    arm=rig()
    m=Suit()
    torso()
    head()
    for side,s in [('L',-1),('R',1)]:
        leg(side,s)
        arms(side,s)
    obj=m.create(arm)
    obj.data.materials[0].name='T_'+name
    motion.animate(arm,animate_style)
    bm.export_zombie(arm)
    print('DONE',name,flush=True)
