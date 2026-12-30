"""Generate Forge Mk II from repo root. Pass output directory after --."""
from pathlib import Path
src=Path(__file__).with_name('purchase_stations.py')
exec(src.read_text(encoding='utf8').split('def begin(n):')[0])
root=None
def panel(x,y,z,w,h,t,c,k=.02):
 plate((x,y,z),w,h,t,c,k,X,Z,.005)
def strip(x,y,z,w,h,c):
 plate((x,y,z),w,h,.004,c,.002)
def lug(x,y,z,w,h):
 bolts((x,y,z),w,h,.009)
fire='G_FF510B';hot='G_FFB44A';paint='D95019';white='DDCEAA';metal='424D53';edge='818C8F';dark='20282D'
# Undercut plinth and armored power cabinet
box((0,.03,.075),1.36,.64,.15,rubber,.075,.015)
box((0,.03,.15),1.31,.62,.045,fire,.055)
box((0,.03,.47),1.32,.612,.61,dark,.07,.012)
box((0,.02,.76),1.49,.74,.11,metal,.095,.013)
box((0,.02,.83),1.44,.71,.054,silver,.075,.008)
box((0,.02,.864),1.29,.59,.026,black,.045)
for j in S:
 x=.57*j
 box((x,0,.423),.27,.71,.59,gun,.047,.012)
 box((x,0,.069),.34,.76,.134,metal,.05,.012)
 panel(x,-.358,.434,.233,.54,.053,paint,.039)
 panel(x,-.39,.435,.132,.388,.026,dark,.02)
 for i in range(8):
  strip(x,-.407,.3+i*.038,.093,.018,fire if i<5 else gun)
  plate((x,-.409,.285+i*.038),.111,.014,.019,edge,.003)
 lug(x,-.387,.435,.172,.414)
 for k in range(3):
  box((j*.708,.12-k*.135,.43),.042,.092,.416,copper,.015,.005)
  for z in [.281,.56]:box((j*.712,.12-k*.135,z),.058,.104,.045,gray,.01)
 for z in [.21,.639]:
  cable([(j*.42,-.309,z),(j*.35,-.378,z),(j*.29,-.379,z+.048),(j*.25,-.35,z+.048)],.022,black)
panel(0,-.303,.437,.79,.518,.071,metal,.073)
panel(0,-.346,.44,.712,.433,.035,black,.046)
for i in range(6):strip(0,-.37,.281+.019*i,.553,.008,gray)
for j in S:
 for i in range(3):lens((j*(.23+.033*i),-.37,.58),F,.013,hot if i==0 else edge)
panel(0,-.372,.472,.608,.139,.023,gun)
strip(0,-.389,.472,.58,.111,'091719')
label('WEAPON   FORGE',0,-.368,.577,.061,white)
lug(0,-.343,.44,.692,.306)
hazard((0,-.351,.759),.684,.038,18)
for j in S:
 for i in range(4):bolt((j*(.437+.056*i),-.352,.759))
 # rear buttresses
 x=j*.608
 panel(x,.225,1.146,.198,.586,.238,metal,.05)
 panel(x,.088,1.16,.157,.523,.078,paint,.035)
 for n in range(4):strip(x,.042,1.015+.046*n,.116,.023,black)
 lug(x,.045,1.164,.11,.418)
 cable([(j*.599,-.052,.876),(j*.654,-.059,.98),(j*.704,-.045,1.118),(j*.703,-.024,1.292),(j*.646,.107,1.42)],.028,copper)
 for z in [1.123,1.17,1.217,1.264]:cyl((j*.704,-.036,z),.038,.022,gun)
# circular stator
C=V((0,.222,1.396))
def radial(a,r,y=0):return C+V((sin(a)*r,y,cos(a)*r))
def arc(a,span,ri,ro,y,dep,c):
 n=max(3,int(span*24))
 loft([[radial(a+span*(k/n-.5),r,h) for r,h in [(ri,y),(ro,y),(ro,y+dep),(ri,y+dep)]] for k in range(n+1)],c)
for r,t,d,y,c in [(.612,.16,.26,.041,gun),(.55,.11,.038,-.092,black),(.565,.017,.027,-.116,fire),(.453,.017,.03,-.118,hot),(.428,.016,.045,-.068,copper),(.395,.013,.021,-.031,fire)]:
 tube(C+Y*y,r,t,d,c,96,F)
cyl(C+Y*.134,.476,.04,black,F,48)
for i in range(60):
 a=i*tau/60
 arc(a,.078,.104,.389,.064,.024,dark if i%2 else gun)
 arc(a,.042,.46,.49,-.136,.023,hot if i%5==0 else copper)
for i in range(12):
 a=i*tau/12
 arc(a,.493,.555,.636,-.138,.253,metal)
 arc(a,.438,.569,.646,-.155,.225,white if i%3 else paint)
 arc(a,.33,.595,.615,-.16,.008,black)
 arc(a,.285,.601,.61,-.164,.006,fire)
 for k in S:bolt(radial(a+k*.19,.607,-.16),F,.011,gun)
for r,y,c in [(.291,.055,metal),(.267,.034,black),(.233,.015,gun),(.195,.001,black)]:cyl(C+Y*y,r,.027,c,F,48)
tube(C-Y*.019,.18,.008,.019,fire,64,F)
# anvil crest
poly(C-Y*.02,X,Z,[(-.126,.052),(.123,.052),(.081,.008),(.044,.001),(.042,-.033),(.08,-.064),(.08,-.078),(-.08,-.078),(-.08,-.064),(-.042,-.033),(-.042,.001),(-.092,.008)],.016,hot)
for j in S:
 panel(.552*j,-.111,.93,.121,.112,.328,gun)
 strip(.552*j,-.279,.937,.074,.013,teal)
finish('Stator and foundry cabinet',parent=root)
for i in range(18):
 a=i*tau/18
 arc(a,.303,.494,.545,-.145,.029,copper)
 arc(a,.264,.505,.536,-.149,.012,fire if i%3 else hot)
 for k in range(3):arc(a+.062*(k-1),.026,.407,.447,-.112,.075,brass)
rotor=finish('Rotor',C,root)
panel(0,-.131,.921,.946,.081,.307,metal)
tray=finish('Elevator',parent=root)
for j in S:
 x=j*.311;dz=.118 if j<0 else .15
 panel(x,-.137,1.045+dz/2,.088,.197+dz,.09,silver)
 panel(x,-.14,1.118+dz,.121,.072,.18,gun)
 strip(x,-.233,1.12+dz,.085,.014,hot)
 for k in S:box((x,-.14+.077*k,1.167+dz),.094,.033,.071,brass,.008)
 finish('RearSupport' if j<0 else 'FrontSupport',(x,-.14,.946),root)
for j in S:
 cyl((j*.338,-.135,.918),.044,.095,gun)
 cyl((j*.338,-.135,.97),.025,.151,silver)
# scanner tracks
for j in S:rod((-.59,-.309+j*.019,.957),(.59,-.309+j*.019,.957),.012,silver)
finish('Guides',parent=root)
for r,t,c in [(.229,.019,gun),(.211,.006,hot),(.235,.008,paint)]:
 tube((0,-.14,1.36),r,t,.046,c,56,X)
panel(0,-.339,1.096,.055,.302,.044,gray)
panel(0,-.244,.951,.073,.083,.234,paint)
for j in S:panel(0,-.14+.223*j,1.36,.071,.099,.056,copper)
scan=finish('Scanner',(0,-.14,1.36),root)
shell=bpy.data.objects['Stator and foundry cabinet']
shell.name='station_weapon_forge'
for ob in list(sc.objects):
 if ob.type=='FONT':
  bpy.ops.object.select_all(action='DESELECT')
  bpy.context.view_layer.objects.active=ob
  ob.select_set(True)
  bpy.ops.object.convert(target='MESH')
 if ob!=shell and not ob.parent:ob.parent=shell
export(shell)
