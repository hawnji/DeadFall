"""Export the reviewed Motion.blend. Run from the repo root with Blender -b -P Tools/Blender/export_mutations.py -- path/to/Motion.blend"""
import bpy,sys
from pathlib import Path
import numpy as np
sys.path.insert(0,str(Path(__file__).parent))
import build_models as bm
source=Path(sys.argv[sys.argv.index('--')+1]).resolve()
root=Path.cwd()/'Assets/_Project/Resources'
bm.OUT=str(root/'Models')
def atlas(name,colors):
    rng=np.random.default_rng(421)
    # Suit UVs index a 4x4 palette, with padding on every swatch.
    n=256
    def noise(k):
        a=rng.normal(size=(k,k))
        t=np.arange(n)*k/n
        idx=t.astype(int)
        f=t-idx
        f=f*f*(3-2*f)
        for _ in range(2):
            a=((1-f)*a[:,idx]+f*a[:,(idx+1)%k]).T
        return a
    maps=np.ones((2,n*4,n*4,4),dtype='f')
    y,x=np.indices((n,n))
    for i,color in enumerate(colors):
        grain=noise(n)
        stain=noise(7)*.09+noise(26)*.055+noise(64)*.034
        weave=np.sin(x*1.7)*np.cos(y*1.7) if i in (1,2,3) else 0
        rgb=np.array(color[:3])*(.86+stain+.073*grain+.1*weave).clip(.31,1.45)[...,None]
        dy,dx=np.gradient(.052*grain+.12*weave+.18*stain)
        normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=2)
        normal/=np.linalg.norm(normal,axis=2,keepdims=True)
        r,c=divmod(i,4)
        tile=maps[:,r*n:(r+1)*n,c*n:(c+1)*n,:3]
        tile[0]=rgb;tile[1]=normal*.5+.5
    for pixels,kind in zip(maps,['albedo','normal']):
        img=bpy.data.images.new(name+'_'+kind,width=n*4,height=n*4,alpha=False,float_buffer=True)
        if kind=='normal':img.colorspace_settings.name='Non-Color'
        img.pixels.foreach_set(pixels.ravel())
        img.file_format='PNG'
        img.filepath_raw=str(root/'Textures/Models'/(name+'_'+kind+'.png'))
        img.save()
for i in range(8):
    bpy.ops.wm.open_mainfile(filepath=str(source))
    arm=sorted([o for o in bpy.data.objects if o.type=='ARMATURE'],key=lambda a:a.location.x)[i]
    obj=next(c for c in arm.children if c.type=='MESH')
    arm.location.x=0
    arm.name={'enemy_crawler':'zm_crawler','enemy_brood':'zm_brood'}.get(arm.name,arm.name)
    marker=next(c for c in arm.children if c.type=='EMPTY')
    marker.rename('HeadMarker',mode='ALWAYS')
    assert marker.name=='HeadMarker'
    if arm.name in ('zm_spitter','zm_specimen','zm_brood'):
        from mathutils import Matrix,Vector
        mouth=bpy.data.objects.new('MouthMarker',None)
        bpy.context.collection.objects.link(mouth)
        mouth.parent=arm
        mouth.parent_type='BONE'
        mouth.parent_bone='Head'
        bpy.context.view_layer.update()
        anchor=arm.data.bones['Head'].head_local+Vector((0,-.122,.056))*arm['unit']
        mouth.matrix_world=arm.matrix_world@Matrix.Translation(anchor)
    for track in list(arm.animation_data.nla_tracks):arm.animation_data.nla_tracks.remove(track)
    for act in list(bpy.data.actions):
        if act.name.startswith(obj.name+' | '):act.name=act.name.split(' | ')[1]
        else:bpy.data.actions.remove(act)
    for b in arm.pose.bones:b.matrix_basis.identity()
    colors=[tuple(m.diffuse_color) for m in obj.data.materials]
    atlas(arm.name,colors)
    mesh=obj.data
    slots=[f.material_index for f in mesh.polygons]
    mesh.materials.clear()
    mesh.materials.append(bpy.data.materials.new('T_'+arm.name))
    glow=[14]+([11] if i==7 else [])
    for j in glow:
        mesh.materials.append(bpy.data.materials.new('G_'+''.join('%02X'%round(x**(1/2.2)*255) for x in colors[j][:3])))
    for f,j in zip(mesh.polygons,slots):f.material_index=glow.index(j)+1 if j in glow else 0
    print(arm.name,arm['walk_stride'],arm['run_stride'],list(bpy.data.actions.keys()),flush=True)
    bpy.context.view_layer.update()
    bm.export_zombie(arm)
