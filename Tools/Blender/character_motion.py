"""DeadFall infected poses in Blender rest space."""
import math

import bpy
from mathutils import Vector, Matrix

import build_models as bm



# Forward distance per complete cycle, measured in the model's unscaled metres.
# The runtime uses the same values, multiplied by the horizontal scale of each spawn.
STRIDES = {
    'zm_standard': (1.02, 1.95),
    'zm_lean': (1.42, 2.86),
    'zm_stalker': (1.19, 2.39),
    'zm_plated': (1.18, 2.26),
}


def leg_chain(arm, side):
    joints = [arm.data.bones[key+'.'+side].head_local for key in ('UpperLeg','LowerLeg','Foot')]
    segments = [b-a for a,b in zip(joints,joints[1:])]
    return [(math.hypot(v.y,v.z), math.degrees(math.atan2(-v.y,-v.z))) for v in segments]


def plant(pose, side, chain, forward, lift, drop, roll=0):
    """Sagittal two-link IK. Keep the entire sole level during stance."""
    (a,alpha),(b,beta) = chain
    vertical = a*math.cos(math.radians(alpha))+b*math.cos(math.radians(beta))-drop-lift
    dist = min(a+b-.0001, math.hypot(vertical,forward))
    cos_knee = (dist*dist-a*a-b*b)/(2*a*b)
    knee = math.acos(max(-1,min(1,cos_knee)))
    thigh = math.atan2(forward,vertical)+math.atan2(b*math.sin(knee),a+b*math.cos(knee))
    upper = math.degrees(thigh)-alpha
    shin = math.degrees(thigh-knee)-beta
    pose['UpperLeg.'+side] = [bm.flex(upper)]
    pose['LowerLeg.'+side] = [bm.flex(shin-upper)]
    pose['Foot.'+side] = [bm.flex(roll-shin)]


def ground(name, chains, pose, hips, running, t):
    stride = STRIDES[name][int(running)]
    duty = .325 if running else .56
    lean = name == 'zm_lean'
    heavy = name == 'zm_plated'
    # Two downward weight transfers per cycle, lowest at mid-stance.
    phase = math.tau*t
    length = min(sum(a for a,_ in chain) for chain in chains.values())
    dip = .5+.5*math.cos(2*phase-math.tau*duty)
    drop = length*((.174+.022*dip) if running else (.12-.072*dip))
    hips.y = -drop
    hips.x = (.031 if heavy else .016)*math.cos(phase-math.pi*duty)
    hips.z = 0
    pose['Hips'] = []
    for side,off in bm.SIDES:
        p = (t+off/math.tau)%1
        # A linear planted section and a cubic swing with matching velocity at both ends.
        swing = max(0,(p-duty)/(1-duty))
        travel = stride*(duty*.5-p+swing*swing*(3-2*swing))
        arc = math.sin(math.pi*swing)**2
        height = length*(.20 if running else .105)*arc
        if not running and side=='R' and name=='zm_standard':
            height *= .45
        plant(pose,side,chains[side],travel,height,drop,-arc*(29 if running else 12))
        sway = -math.cos(math.tau*p-.24)
        reach = (10 if heavy else 20) if running else (18 if side=='L' else 2)
        wave = (25 if heavy else 39) if running else 13
        pose['UpperArm.'+side] = [bm.flex(reach+wave*sway),bm.spread(side,8 if lean else 4)]
        pose['LowerArm.'+side] = [bm.flex((-24 if lean else -16)+8*sway)]
    pose['Chest'] = [bm.turn((6 if heavy else 10)*math.cos(phase-math.pi*duty))]
    pose['Spine'] = [bm.lean((13 if heavy else 19) if running else 9),
                     bm.tilt((5 if heavy else 3)*math.cos(phase-math.pi*duty))]
    pose['Neck'] = [bm.lean(-13 if running else -6)]


def strike(name, chains, t):
    """Contact at frame 11 of 27. Only the upper body commits, feet stay planted."""
    pose = bm.new_pose()
    wind = bm.keys(t,[(0,0),(.23,1),(11/27,0),(1,0)])
    hit = bm.keys(t,[(0,0),(.21,0),(11/27,1),(.51,.94),(.83,.16),(1,0)])
    follow = bm.keys(t,[(0,0),(11/27,0),(.58,1),(.88,0),(1,0)])
    if name=='zm_plated':  # raise both fists, hammer down
        bend, twist, bank = -16*wind+32*hit+15*follow, 0, 0
        push = .112*hit-.056*wind
    elif name=='zm_stalker':  # coil left, slash across the body
        bend, twist, bank = 11*wind+19*hit, -29*wind+19*hit+14*follow, -13*wind+9*hit
        push = .105*hit
    elif name=='zm_lean':  # spring from a crouch into a staggered two-hand grab
        bend, twist, bank = 20*wind+24*hit, 12*wind-11*hit, 5*wind
        push = .14*hit-.055*wind
    else:  # right-handed overhand rake
        bend, twist, bank = -8*wind+22*hit, 22*wind-18*hit, -6*hit
        push = .085*hit
    pose['Spine'] = [bm.lean(8+bend*.64),bm.turn(twist*.45),bm.tilt(bank)]
    pose['Chest'] = [bm.lean(bend*.36),bm.turn(twist*.55)]
    pose['Neck'] = [bm.lean(-6-bend*.7),bm.turn(-twist*.8)]
    pose['Head'] = [bm.lean(8+5*follow)]
    drop = .036 + (.12 if name=='zm_lean' else .028)*wind + .041*hit + .035*follow
    for side,_ in bm.SIDES:
        left = side=='L'
        if name=='zm_plated':
            upper = -20+124*wind+118*hit-54*follow
            lower = -12+24*wind-37*hit-20*follow
            spread = 15*wind-24*hit
        elif name=='zm_stalker' and left:
            upper = -20+71*wind+104*hit-20*follow
            lower = -12-18*wind-27*hit
            spread = 54*wind+5*hit-66*follow
        elif name=='zm_lean':
            upper = -19-18*wind+(102 if left else 90)*hit-18*follow
            lower = -15-8*wind-26*hit
            spread = 25*wind-13*hit
        elif name=='zm_standard' and not left:
            upper = -21+98*wind+111*hit-41*follow
            lower = -13+9*wind-33*hit
            spread = 30*wind-7*hit-27*follow
        else:
            upper, lower, spread = -18+30*wind-20*hit, -15-10*hit, 12+19*hit
        pose['UpperArm.'+side] = [bm.spread(side,spread),bm.flex(upper)]
        pose['LowerArm.'+side] = [bm.flex(lower)]
        pose['Hand.'+side] = [bm.flex(-15+14*wind-18*follow)]
        plant(pose,side,chains[side],-push,0,drop)
    return pose,Vector((0,-drop,push))


def animate(arm, style=None):
    name = arm.name
    chains = {side:leg_chain(arm,side) for side,_ in bm.SIDES}
    # Solve ground height on the deformed mesh to include boots, armour and the final fall.
    body = bpy.data.objects['Body']
    scene = bpy.context.scene
    scene.render.fps = bm.ZM_FPS
    arm.animation_data_create()
    arm['zm_k'] = 1.
    for key,seconds,fn,_ in bm.ZM_CLIPS:
        if key in bpy.data.actions:
            bpy.data.actions.remove(bpy.data.actions[key])
        action = bpy.data.actions.new(key)
        action.use_fake_user = True
        count = round(seconds*bm.ZM_FPS)
        samples = []
        previous = {}
        for frame in range(count+1):
            t = frame/count
            if key=='Attack':
                pose, hips = strike(name,chains,t)
            elif key in ('Hit','Convulse','Spit','Death'):
                pose,hips = fn(t)
                if key == 'Death':
                    # Unfold the legs behind the falling torso, brace with the forearms.
                    fall = bm.smooth(.31,.75,t)
                    for side,_ in bm.SIDES:
                        (_,a),(_,b) = chains[side]
                        for key_name,target in [('UpperLeg',-6-a),('LowerLeg',a-b-7),
                                                ('Foot',b+4)]:
                            joint = key_name+'.'+side
                            old = pose[joint][0].to_quaternion()
                            pose[joint][0] = old.slerp(bm.flex(target).to_quaternion(),fall).to_matrix()
                        brace = bm.smooth(.24,.63,t)
                        for segment, start, end in [('UpperArm',24,145), ('LowerArm',-34,-45), ('Hand',-15,-8)]:
                            pose[segment+'.'+side] = [bm.flex(start+(end-start)*brace)]
                        pose['UpperArm.'+side].insert(0,bm.tilt((34 if side=='L' else -48)*brace))
                else:
                    for side,_ in bm.SIDES:
                        plant(pose,side,chains[side],-hips.z,0,-hips.y)
            else:
                pose,hips = fn(t)
                if key=='Idle':
                    for side,_ in bm.SIDES:
                        plant(pose,side,chains[side],0,0,-hips.y)
                else:
                    ground(name,chains,pose,hips,key=='Run',t)
            if style is not None:
                pose,hips = style(key,t,pose,hips,chains)
            bm.apply_pose(arm,pose,hips)
            bpy.context.view_layer.update()
            evaluated = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
            floor = min(v.co.z for v in evaluated.data.vertices)
            if key != 'Run' or floor < 0:
                hips.y -= floor
            samples.append((pose,hips))
        arm.animation_data.action = action
        for frame,(pose,hips) in enumerate(samples):
            bm.apply_pose(arm,pose,hips)
            for bone in arm.pose.bones:
                q = bone.rotation_quaternion
                if bone.name in previous and previous[bone.name].dot(q)<0:
                    q.negate()
                previous[bone.name] = q.copy()
                bone.keyframe_insert('rotation_quaternion',frame=frame)
                if bone.name=='Hips':
                    bone.keyframe_insert('location',frame=frame)
        arm.animation_data.action = None
    for bone in arm.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)

