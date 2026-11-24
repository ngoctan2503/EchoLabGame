import bpy, json
from pathlib import Path
root=Path('D:/HK1nam4/LapTrinhGame/ECHOLAB/EchoLab')
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/ThirdParty/HorrorCollection/FirstPerson/Models/FlashlightArms.fbx'))
info=[]
for o in bpy.context.scene.objects:
    d={'name':o.name,'type':o.type,'location':list(o.location),'size':list(o.dimensions)}
    if o.type=='MESH':
        d.update(verts=len(o.data.vertices),polys=len(o.data.polygons),materials=[s.name for s in o.data.materials], bounds=[list(v) for v in o.bound_box])
    elif o.type=='ARMATURE':
        d['bones']=[{'name':b.name,'head':list(b.head_local),'tail':list(b.tail_local)} for b in o.data.bones]
    info.append(d)
report={'objects':info,'actions':[a.name for a in bpy.data.actions]}
(root/'Library/Tooling/source-inspection.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report)[:18000])
