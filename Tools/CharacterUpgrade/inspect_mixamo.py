import bpy,json
from pathlib import Path
root=Path('D:/HK1nam4/LapTrinhGame/ECHOLAB/EchoLab')
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(root/'Tools/ArtSources/Mixamo/Remy_TPose.fbx'))
report=[]
for o in bpy.context.scene.objects:
    d={'name':o.name,'type':o.type,'size':list(o.dimensions),'scale':list(o.scale),'rotation':list(o.rotation_euler)}
    if o.type=='MESH':d.update(verts=len(o.data.vertices),materials=[m.name for m in o.data.materials],groups=[g.name for g in o.vertex_groups])
    if o.type=='ARMATURE':d['bones']=[{'name':b.name,'head':list(b.head_local),'tail':list(b.tail_local)} for b in o.data.bones]
    report.append(d)
out={'objects':report,'images':[{'name':i.name,'path':i.filepath,'size':list(i.size),'packed':bool(i.packed_file)} for i in bpy.data.images]}
(root/'Library/Tooling/mixamo-inspection.json').write_text(json.dumps(out,indent=2))
print(json.dumps(out)[:9000])
