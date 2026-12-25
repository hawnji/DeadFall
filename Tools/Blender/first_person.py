"""First-person geometry sharing the soldier's glove pattern and texture atlas.
blender -b --factory-startup -P Tools/Blender/first_person.py -- output
"""
import os
import sys
from pathlib import Path

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soldier import Suit, glove, bm, V, X, Y, Z, CAMO, DRAB, WEB, BLACK, RUBBER, SAND


def sleeve(m, wrist):
    # The local pivot is inside the glove. A tapered gasket covers wrist rotation.
    def section(profile, tile, cloth=0):
        m.loft('arm', [(wrist-Z*z,w,h) for z,w,h in profile],
               tile,24,.91,cloth,(X,Y))

    section([(-.026,.028,.027),(-.012,.037,.034),(.012,.041,.037),
             (.035,.042,.038),(.055,.044,.041)],BLACK)
    section([(.037,.038,.035),(.064,.042,.039),(.082,.053,.05),
             (.093,.06,.056),(.107,.061,.056),(.115,.056,.052),
             (.137,.064,.06),(.15,.065,.062),(.164,.061,.058),
             (.199,.071,.063),(.236,.075,.068),(.25,.072,.065),
             (.268,.077,.071),(.32,.075,.072),(.44,.083,.078),(.73,.092,.085)],CAMO,.075)
    section([(.019,.042,.039),(.023,.046,.042),(.066,.051,.046),
             (.07,.048,.044)],WEB)
    for z,w in [(.023,.046),(.061,.051)]:
        section([(z,w,w-.004),(z+.004,w+.001,w-.003)],DRAB)
    section([(.001,.041,.038),(.005,.043,.04),(.017,.044,.041),(.02,.042,.04)],RUBBER)
    frame=(X,-Z,Y)
    m.panel('arm',wrist+Y*.044-Z*.044,(.052,.033,.008),BLACK,frame)
    m.panel('arm',wrist+Y*.049-Z*.044,(.043,.024,.004),DRAB,frame)
    for i in range(3):
        p=wrist+Y*.052-Z*.044+X*(i-1)*.009
        m.band('arm',p-X*.003-Z*.006,p+X*.003+Z*.006,.0016,SAND)


def hand(m,side,offset):
    def gun(x,y,z):
        return V((x,y,z))-offset
    left=side=='L'
    wrist=gun(-.071,-.059,.234) if left else gun(.031,-.078,-.024)
    glove(m,side,gun,wrist,closeup=True)
    # Reinforcement across the metacarpals, with individual knuckle pads.
    if left:
        normal=V((-.8,-.6,0))
        along=V((.6,-.8,0))
        p=gun(-.069,-.054,.282)
        frame=(Z,along,normal)
    else:
        p=gun(.057,-.081,.01)
        frame=(Y,Z,X)
    u,v,n=frame
    m.panel('hand',p,(.06,.037,.011),RUBBER,frame,.004,16,.65)
    for i in range(4):
        m.panel('hand',p+u*(i-1.5)*.014+n*.006,(.012,.028,.006),BLACK,frame,.002,12,.64)
    return wrist


def export(m,name):
    obj=m.create(None)
    obj.name=name
    bm.export(obj)


if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
    out.mkdir(parents=True,exist_ok=True)
    bm.OUT=str(out)
    m=Suit()
    wrist=hand(m,'R',V((0,-.087,.052)))
    sleeve(m,wrist)
    export(m,'fp_arm')
    m=Suit()
    sleeve(m,V())
    export(m,'fp_sleeve')
    m=Suit()
    for side in ('L','R'):
        hand(m,side,V())
    export(m,'fp_halberd_gloves')

