"""Original, deliberately small private test fixture, not a commercial 3D asset."""
import bpy, os, math, json
from pathlib import Path
out=Path(os.environ['HPR_GARMENT_OUT'])
assert str(out)=="/data/var/marketplace-account-setup/unity-producer-current/wave217-CALTASK_6374633dd9f8f5cf9d55/fixture"
assert out.is_dir() and not (out/'OriginalGarment.fbx').exists()
bpy.ops.wm.read_factory_settings(use_empty=True)
rig_data=bpy.data.armatures.new('QA_Armature')
rig=bpy.data.objects.new('QA_Rig',rig_data);bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
names=['Torso','ShoulderL','ShoulderR','Collar','Spine']
root=rig_data.edit_bones.new(names[0]);root.head=(0,0,0);root.tail=(0,0,.7)
for i,name in enumerate(names[1:]):
 b=rig_data.edit_bones.new(name);b.head=(0,0,.4)
 b.tail=((-0.45,0,.8),(.45,0,.8),(0,0,1.05),(0,0,.85))[i];b.parent=root
bpy.ops.object.mode_set(mode='OBJECT')
# A small closed band with two rings and sleeves represented by flared top.
# All faces and weights authored here. The actual importer, not these
# assumed positions, is the source of Unity's final bone-index ordering.
verts=[]
for z,width,depth in [(.15,.31,.16),(.60,.38,.20),(.85,.46,.17)]:
 for i in range(8):
  a=2*math.pi*i/8;verts.append((width*math.cos(a),depth*math.sin(a),z))
faces=[]
for j in range(2):
 for i in range(8):
  a=j*8+i;b=j*8+(i+1)%8;faces.append((a,b,b+8,a+8))
mesh=bpy.data.meshes.new('OriginalGarmentMesh');mesh.from_pydata(verts,[],faces);mesh.update()
garment=bpy.data.objects.new('QA_Garment',mesh);bpy.context.collection.objects.link(garment)
garment.parent=rig;mod=garment.modifiers.new('Original binding','ARMATURE');mod.object=rig
groups={name:garment.vertex_groups.new(name=name) for name in names}
# One known vertex has five nonzero influences, and all five bones are used.
for i in range(len(verts)):
 if i==0: weights=[.40,.25,.15,.12,.08]
 elif i<8:weights=[.8,0,0,0,.2]
 elif i<16:weights=[.5,.4 if verts[i][0]<0 else 0,.4 if verts[i][0]>=0 else 0,.1,0]
 else:weights=[.2,.3 if verts[i][0]<0 else 0,.3 if verts[i][0]>=0 else 0,.5,0]
 assert abs(sum(weights)-1)<1e-6
 for name,w in zip(names,weights):
  if w:groups[name].add([i],w,'REPLACE')
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);garment.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.wm.save_as_mainfile(filepath=str(out/'OriginalGarment.blend'))
bpy.ops.export_scene.fbx(filepath=str(out/'OriginalGarment.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=False,path_mode='AUTO',use_armature_deform_only=True)
assert (out/'OriginalGarment.fbx').stat().st_size>4000
(out/'author.json').write_text(json.dumps({'original':True,'vertices':len(verts),'faces':len(faces),'bone_names':names,'five_influence_source_vertex':0,'source_weights':[.4,.25,.15,.12,.08],'scope':'private non-sale QA fixture'},indent=2)+'\n')
print('HPR_ORIGINAL_GARMENT_FBX_PASS')
