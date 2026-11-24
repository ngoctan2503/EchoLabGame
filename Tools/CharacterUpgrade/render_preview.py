import bpy, math
from mathutils import Vector
from pathlib import Path
root=Path('D:/HK1nam4/LapTrinhGame/ECHOLAB/EchoLab')
scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.samples=16
scene.render.resolution_x=1100;scene.render.resolution_y=700;scene.render.resolution_percentage=100
scene.world.color=(.14,.14,.14)
for name,pos,power,size in [('Key',(.4,.1,.5),8,.5),('Fill',(-.3,-.5,.2),4,.4),('Rim',(.5,-.6,.2),6,.3)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((.20,-.38,-.17))-o.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('Preview');camera=bpy.data.objects.new('Preview',data);scene.collection.objects.link(camera);scene.camera=camera
camera.location=(0,.04,0);camera.rotation_euler=Vector((0,-1,0)).to_track_quat('-Z','Y').to_euler();data.lens=24;data.clip_start=.01
scene.render.filepath=str(root/'Library/Tooling/hand-fps-preview.png');bpy.ops.render.render(write_still=True)
camera.location=(.62,-.75,.09);camera.rotation_euler=(Vector((.19,-.38,-.17))-camera.location).to_track_quat('-Z','Y').to_euler();data.lens=46
scene.render.filepath=str(root/'Library/Tooling/hand-detail-preview.png');bpy.ops.render.render(write_still=True)
print('Rendered actual Blender hand previews')
