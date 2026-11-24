"""ECHO LAB art source: run through Blender MCP. Metres, Blender Z up / -Y forward.

Remy is licensed Mixamo content downloaded through the user's Adobe session.
All flashlight geometry and technical clothing additions are authored here.
Original third-party files are never overwritten.
"""
import bpy, bmesh, math, json
from mathutils import Vector, Matrix, Quaternion
from pathlib import Path

ROOT=Path('D:/HK1nam4/LapTrinhGame/ECHOLAB/EchoLab')
OUT=ROOT/'Assets/_EchoLab/Art/CharacterUpgrade'
SRC=ROOT/'Tools/ArtSources/CharacterUpgrade'
for p in (OUT,OUT/'Textures',SRC):p.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
# Remove previous imports, keeping packed textures only for this fresh import.
for data in list(bpy.data.materials):bpy.data.materials.remove(data)
for data in list(bpy.data.images):
    if data.name not in ('Render Result','Viewer Node'):bpy.data.images.remove(data)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Tools/ArtSources/Mixamo/Remy_TPose.fbx'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
rig.animation_data_clear()
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
points=[o.matrix_world@Vector(v) for o in meshes for v in o.bound_box]
height=max(p.z for p in points)-min(p.z for p in points)
factor=1.80/height
print('Source height:',height,'normalization:',factor)
rig.scale*=factor
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active=rig
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
bpy.context.view_layer.update()
for o in meshes:
    for p in o.data.polygons:p.use_smooth=True
for i in bpy.data.images:
    if i.packed_file and i.size[0]>0:
        i.filepath_raw=str(OUT/'Textures'/(i.name+'.png'));i.file_format='PNG';i.save()

def material(name,color,metal=0,rough=.65):
    m=bpy.data.materials.new(name);m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
    m.diffuse_color=(*color,1)
    return m

fabric=material('EL_Workwear',(.045,.065,.058),0,.88)
pants=material('EL_WorkTrousers',(.055,.075,.065),0,.9)
bpy.data.objects['Bottoms'].data.materials.clear();bpy.data.objects['Bottoms'].data.materials.append(pants)
skin=bpy.data.materials.get('Bodymat')
metal=material('EL_AnodizedBlack',(.022,.026,.029),.88,.29)
rubber=material('EL_GripRubber',(.012,.014,.016),.12,.76)
steel=material('EL_BrushedSteel',(.32,.35,.36),.95,.24)
reflector=material('EL_Reflector',(.65,.69,.7),.97,.13)
glass=material('EL_Lens',(.13,.19,.20),.65,.12)
led=material('EL_LED',(.82,.85,.72),.2,.2)
p=led.node_tree.nodes.get('Principled BSDF');p.inputs['Emission Color'].default_value=(1,.92,.75,1);p.inputs['Emission Strength'].default_value=1.5

# Retain original UVs, normal maps and skin. Darken hair and workwear in material.
for name,tint in [('Hairmat',(.14,.11,.09,1)),('Topmat',(.6,.75,.67,1)),('Shoesmat',(.16,.18,.18,1))]:
    m=bpy.data.materials.get(name)
    if m and m.use_nodes:
        p=m.node_tree.nodes.get('Principled BSDF')
        links=list(p.inputs['Base Color'].links)
        if links:
            source=links[0].from_socket
            mix=m.node_tree.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1
            mix.inputs[2].default_value=tint;m.node_tree.links.new(source,mix.inputs[1]);m.node_tree.links.new(mix.outputs[0],p.inputs['Base Color'])

def mesh_obj(name,verts,faces,mat):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);o.data.materials.append(mat)
    for p in me.polygons:p.use_smooth=True
    return o

def bind(o,weights):
    o.parent=rig
    for name,indices in weights.items():
        g=o.vertex_groups.new(name=name)
        for idx,w in indices:g.add([idx],w,'REPLACE')
    mod=o.modifiers.new('Technician rig','ARMATURE');mod.object=rig

def bonepoint(name,tail=False):
    b=rig.data.bones['mixamorig:'+name];return rig.matrix_world@(b.tail_local if tail else b.head_local)

def garment(name,start,end,radii,bones):
    start,end=Vector(start),Vector(end);direction=(end-start).normalized()
    u=direction.cross(Vector((0,1,0))).normalized();v=direction.cross(u).normalized()
    verts=[];faces=[];weights={b:[] for b in bones}
    rings=17;segments=32
    for j in range(rings):
        t=j/(rings-1);center=start.lerp(end,t)
        radius=radii[0]*(1-t)+radii[1]*t
        for k in range(segments):
            a=k*math.tau/segments
            wrinkle=1+.025*math.sin(j*2.7+a*3)+.018*math.sin(j*5.3-a*4)
            p=center+radius*wrinkle*(u*math.cos(a)+v*math.sin(a)*.87)
            idx=len(verts);verts.append(p)
            if len(bones)==1:weights[bones[0]].append((idx,1))
            else:
                w=max(0,min(1,(t-.32)/.30));weights[bones[0]].append((idx,1-w));weights[bones[1]].append((idx,w))
            if j<rings-1:faces.append((idx,j*segments+(k+1)%segments,(j+1)*segments+(k+1)%segments,idx+segments))
    o=mesh_obj(name,verts,faces,fabric);bind(o,weights)
    return o

for side in ('Left','Right'):
    elbow=bonepoint(side+'ForeArm');wrist=bonepoint(side+'Hand')
    shoulder=bonepoint(side+'Arm')
    garment('EL_'+side+'Sleeve',shoulder.lerp(elbow,.36),elbow.lerp(wrist,.86),(.077,.045),['mixamorig:'+side+'Arm','mixamorig:'+side+'ForeArm'])
    knee=bonepoint(side+'Leg');ankle=bonepoint(side+'Foot')
    trouser=garment('EL_'+side+'Trouser',knee+Vector((0,0,.11)),ankle+Vector((0,0,.025)),(.104,.074),['mixamorig:'+side+'Leg'])
    trouser.data.materials.clear();trouser.data.materials.append(pants)

# Remove hidden skin under the new sleeves and trousers; this prevents skin
# poking through fabric at bent elbows/knees during retargeted locomotion.
body=bpy.data.objects['Body']
remove_skin=[]
for vert in body.data.vertices:
    weights={body.vertex_groups[g.group].name:g.weight for g in vert.groups}
    p=body.matrix_world@vert.co
    covered=False
    for side in ('Left','Right'):
        elbow=bonepoint(side+'ForeArm');wrist=bonepoint(side+'Hand')
        t=(p-elbow).dot(wrist-elbow)/(wrist-elbow).length_squared
        armweight=sum(w for n,w in weights.items() if n in ('mixamorig:'+side+'ForeArm','mixamorig:'+side+'Arm'))
        if armweight>.5 and t<.82:covered=True
        legweight=sum(w for n,w in weights.items() if n in ('mixamorig:'+side+'Leg','mixamorig:'+side+'UpLeg'))
        if legweight>.5 and bonepoint(side+'Foot').z+.01<p.z<bonepoint(side+'Leg').z+.09:covered=True
    if covered:remove_skin.append(vert.index)
bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm,geom=[bm.verts[i] for i in remove_skin],context='VERTS');bm.to_mesh(body.data);bm.free()

def cube(name,pos,scale,mat,bevel=.004,bone=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=bpy.context.object;o.name=name;o.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(mat)
    if bevel:
        b=o.modifiers.new('Tailored edge','BEVEL');b.width=bevel;b.segments=3
        bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=b.name)
    if bone:
        # Mesh vertices are put in rig-local coordinates before assigning weights.
        world=o.matrix_world.copy()
        for vert in o.data.vertices:vert.co=rig.matrix_world.inverted()@world@vert.co
        o.matrix_world=rig.matrix_world.copy();bind(o,{bone:[(i,1) for i in range(len(o.data.vertices))]})
    return o

# Sewn pockets, placket and collar give the short-sleeved base a technician silhouette.
chest=bonepoint('Spine2')
top=bpy.data.objects['Tops']
top_points=[top.matrix_world@v.co for v in top.data.vertices]
def shirt_front(x,z):
    nearby=[p.y for p in top_points if abs(p.x-x)<.045 and abs(p.z-z)<.04]
    return min(nearby) if nearby else -.13
for sign in (-1,1):
    x=chest.x+sign*.081;z=chest.z-.045;front=shirt_front(x,z)-.01
    cube('EL_ChestPocket',(x,front,z),(.101,.012,.094),fabric,.006,'mixamorig:Spine2')
    cube('EL_PocketFlap',(x,front-.009,z+.043),(.103,.01,.027),fabric,.003,'mixamorig:Spine2')
cube('EL_ShirtPlacket',chest+Vector((0,-.123,-.065)),(.019,.009,.255),fabric,.002,'mixamorig:Spine2')
neck=bonepoint('Neck')
for sign in (-1,1):
    collar=mesh_obj('EL_FoldedCollar',[
        neck+Vector((sign*.048,-.045,.018)),neck+Vector((sign*.075,-.055,-.018)),
        neck+Vector((sign*.045,-.105,-.07)),neck+Vector((sign*.009,-.087,-.035))],[(0,1,2,3)],fabric)
    bind(collar,{'mixamorig:Spine2':[(i,1) for i in range(4)]})
for j in range(4):
    cube('EL_ShirtButton',chest+Vector((0,-.132,.028-j*.055)),(.005,.004,.005),rubber,.002,'mixamorig:Spine2')
char_objects=list(bpy.context.scene.objects)
rig.name='EL_TechnicianRig'
bpy.ops.object.select_all(action='SELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'Technician.blend'))
bpy.ops.export_scene.fbx(filepath=str(OUT/'EL_Technician.fbx'),use_selection=True,object_types={'MESH','ARMATURE'},add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')

# Build a separate first-person mesh from the actual five-finger Mixamo hand.
body=bpy.data.objects['Body']
hand=body.copy();hand.data=body.data.copy();hand.name='EL_LeftHand';bpy.context.collection.objects.link(hand)
keep_groups={g.index for g in hand.vertex_groups if g.name.startswith('mixamorig:LeftHand') or g.name=='mixamorig:LeftForeArm'}
remove=[v.index for v in hand.data.vertices if sum(g.weight for g in v.groups if g.group in keep_groups)<.75]
# The cut forearm no longer has a shoulder. Normalize the surviving hand/forearm
# weights so old upper-arm influence cannot pull the cut edge back into T-pose.
for vert in hand.data.vertices:
    weights=[(g.group,g.weight) for g in vert.groups]
    total=sum(weight for group,weight in weights if group in keep_groups)
    if total>.001:
        for group,weight in weights:
            if group in keep_groups:hand.vertex_groups[group].add([vert.index],weight/total,'REPLACE')
            else:hand.vertex_groups[group].remove([vert.index])
bm=bmesh.new();bm.from_mesh(hand.data);bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm,geom=[bm.verts[i] for i in remove],context='VERTS');bm.to_mesh(hand.data);bm.free()

def pose_world(name,head,direction,reference_normal=None):
    pb=rig.pose.bones['mixamorig:'+name]
    old=rig.matrix_world@pb.matrix
    olddir=old.to_3x3().col[1].normalized();direction=Vector(direction).normalized()
    q=olddir.rotation_difference(direction)
    rot=q.to_matrix()@old.to_3x3().normalized()
    world=rot.to_4x4();world.translation=Vector(head)
    pb.matrix=rig.matrix_world.inverted()@world;bpy.context.view_layer.update()

wrist=Vector((.29,-.35,-.16));handdir=Vector((-.90,-.40,.11)).normalized()
forelen=(bonepoint('LeftHand')-bonepoint('LeftForeArm')).length
foredir=Vector((-.33,-.81,.48)).normalized();elbow=wrist-foredir*forelen
pose_world('LeftForeArm',elbow,foredir)
pose_world('LeftHand',wrist,handdir)
for finger in ('Index','Middle','Ring','Pinky'):
    for j,angle in enumerate((58,72,48),1):
        pb=rig.pose.bones[f'mixamorig:LeftHand{finger}{j}']
        world=rig.matrix_world@pb.matrix;direction=world.to_3x3().col[1].normalized()
        # Curl toward the palm, preserving lengths and knuckle positions.
        axis=handdir.cross(Vector((0,0,-1))).normalized()
        q=Quaternion(axis,math.radians(angle))
        rotated=q.to_matrix()@world.to_3x3().normalized()
        result=rotated.to_4x4();result.translation=world.translation
        pb.matrix=rig.matrix_world.inverted()@result;bpy.context.view_layer.update()
for j,direction in enumerate(((-.023,-.032,.018),(-.026,-.010,.022),(-.015,.004,-.008)),1):
    pb=rig.pose.bones[f'mixamorig:LeftHandThumb{j}']
    pose_world('LeftHandThumb'+str(j),rig.matrix_world@pb.head,direction)
bpy.context.view_layer.update()
# Keep an inspectable record of grip joint positions for future art revisions.
(ROOT/'Library/Tooling/grip-joints.json').write_text(json.dumps({
    'sourceHeight':height,'factor':factor,'forearmLength':forelen,
    'joints':[{ 'name':b.name,'head':list(rig.matrix_world@b.head),'tail':list(rig.matrix_world@b.tail)}
              for b in rig.pose.bones if 'LeftHand' in b.name]},indent=2))
# Bake the approved grip. Runtime sway moves the whole assembly without flexing the lamp.
deps=bpy.context.evaluated_depsgraph_get();evaluated=hand.evaluated_get(deps)
newmesh=bpy.data.meshes.new_from_object(evaluated,depsgraph=deps)
world=hand.matrix_world.copy();hand.modifiers.clear();hand.data=newmesh;hand.parent=None;hand.matrix_world=Matrix.Identity(4)
for vert in hand.data.vertices:vert.co=world@vert.co
for p in hand.data.polygons:p.use_smooth=True
sub=hand.modifiers.new('Hand surface refinement','SUBSURF');sub.levels=1;sub.render_levels=1
bpy.context.view_layer.objects.active=hand;bpy.ops.object.modifier_apply(modifier=sub.name)
for o in char_objects:o.hide_set(True);o.hide_render=True
view=[hand]
cuff=garment('EL_ViewSleeve',elbow,wrist-foredir*.035,(.058,.039),['mixamorig:LeftForeArm'])
# Garment was built in camera space; remove rig binding for the static first-person view.
cuff.modifiers.clear();cuff.parent=None;cuff.matrix_world=Matrix.Identity(4);view.append(cuff)

CX=.169;CZ=-.172
def lathe(name,profile,mat,segments=96):
    verts=[];faces=[]
    for y,r in profile:
        for k in range(segments):
            a=k*math.tau/segments;verts.append((CX+r*math.cos(a),y,CZ+r*math.sin(a)))
    for j in range(len(profile)-1):
        for k in range(segments):
            a=j*segments+k;b=j*segments+(k+1)%segments;faces.append((a,b,b+segments,a+segments))
    o=mesh_obj(name,verts,faces,mat);view.append(o);return o

lathe('EL_FlashlightBody',[(-.265,0),(-.265,.019),(-.267,.021),(-.450,.021),(-.454,.025),(-.478,.030),(-.520,.030),(-.523,.029)],metal)
cap=lathe('EL_Tailcap',[(-.265,.0205),(-.261,.0205),(-.259,.0185),(-.259,0)],rubber)
for polygon in cap.data.polygons:polygon.flip()
for y in (-.272,-.277,-.282,-.449,-.455,-.462,-.470):
    lathe('EL_MachinedRing',[(y-.0008,.0215 if y>-.45 else .027),(y+.0008,.0215 if y>-.45 else .027)],steel if y==-.449 else metal)
# Fine staggered knurl ridges are geometry, with a shared material for batching.
lathe('EL_KnurledGrip',[(-.292,.0214),(-.412,.0214)],rubber)
for j in range(17):
    y=-.295-j*.0068
    lathe('EL_GripGroove',[(y,.0218),(y-.0013,.0218)],metal,64)
lathe('EL_SteelBezel',[(-.516,.0301),(-.524,.0301),(-.525,.0283),(-.524,.0268),(-.520,.0268)],steel)
lathe('EL_ParabolicReflector',[(-.520,.0267),(-.515,.025),(-.507,.021),(-.498,.014),(-.492,.006),(-.492,0)],reflector)
chip=lathe('EL_LEDChip',[(-.493,0),(-.493,.004)],led)
lens=lathe('EL_GlassLens',[(-.5205,0),(-.5205,.0265)],glass)
for o in (chip,lens):
    for polygon in o.data.polygons:polygon.flip()
switch=cube('EL_PowerSwitch',(CX,CX*0-.426,CZ+.022),(.014,.019,.003),rubber,.002);view.append(switch)
# Combine repeated rings by material, retaining the lens as an emitter marker.
for mat,keep_name in [(metal,'EL_FlashlightBody'),(rubber,'EL_KnurledGrip'),(steel,'EL_SteelBezel')]:
    parts=[o for o in view if o.type=='MESH' and len(o.data.materials)==1 and o.data.materials[0]==mat]
    if len(parts)>1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in parts:o.select_set(True)
        active=next((o for o in parts if o.name==keep_name),parts[0]);bpy.context.view_layer.objects.active=active
        bpy.ops.object.join();active.name=keep_name
        view=[o for o in view if o not in parts]+[active]
for o in view:o.hide_set(False);o.hide_render=False
bpy.ops.object.select_all(action='DESELECT')
for o in view:o.select_set(True)
bpy.context.view_layer.objects.active=hand
bpy.ops.export_scene.fbx(filepath=str(OUT/'EL_FlashlightHands.fbx'),use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
for o in char_objects:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'FlashlightHands.blend'))
manifest={'characterHeight':1.80,'handVertices':len(hand.data.vertices),'viewMeshes':len(view),'lensBlender':[CX,-.526,CZ],
    'materials':[m.name for m in bpy.data.materials], 'source':'Mixamo Remy + ECHO LAB authored clothing and flashlight', 'axis':'Blender Z up / -Y forward; FBX -Z forward / Y up'}
(OUT/'art-manifest.json').write_text(json.dumps(manifest,indent=2))
print('ECHO LAB assets exported: '+json.dumps(manifest))
