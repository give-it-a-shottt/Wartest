import bpy,sys,time,numpy as np
D,k=sys.argv[-2:]; sys.path.insert(0,D); from common import *
t0=time.time(); J=joints(k); d=np.load(f'{D}/{k}_high.npz'); bpy.ops.wm.read_factory_settings(use_empty=True); B=lambda p:(-p[0],-p[2],p[1])
me=bpy.data.meshes.new('h'); me.from_pydata([B(p) for p in d['v']],[],d['t'].tolist()); o=bpy.data.objects.new('h',me); C=bpy.context.scene.collection; C.objects.link(o); act=lambda x:(bpy.ops.object.select_all(action='DESELECT'),x.select_set(True),setattr(bpy.context.view_layer.objects,'active',x)); act(o)
import bmesh; bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if len(e.link_faces)==1],sides=0); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.scale(bm,vec=(10,10,10),verts=bm.verts); print('열린 모서리',sum(len(e.link_faces)==1 for e in bm.edges)); bm.to_mesh(me); bm.free()
m=o.modifiers.new('r','REMESH'); m.mode='VOXEL'; m.voxel_size=.10; bpy.ops.object.modifier_apply(modifier='r')
BN=[("Hips","hips","spine",None),("Spine","spine","chest","Hips"),("Chest","chest","neck","Spine"),("Neck","neck","head","Chest"),("Head","head","top","Neck")]
for q in "RL": BN+=[("UpperArm"+q,"upper"+q,"fore"+q,"Chest"),("Forearm"+q,"fore"+q,"hand"+q,"UpperArm"+q),("Thigh"+q,"thigh"+q,"shin"+q,"Hips"),("Shin"+q,"shin"+q,"foot"+q,"Thigh"+q),("Foot"+q,"foot"+q,"toe"+q,"Shin"+q)]
a=bpy.data.armatures.new('A'); r=bpy.data.objects.new('A',a); C.objects.link(r); act(r); bpy.ops.object.mode_set(mode='EDIT')
for n,h,t,p in BN:
    b=a.edit_bones.new(n); b.head,b.tail=[[c*10 for c in B(J[q])] for q in (h,t)]
    if p: b.parent=a.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT'); act(o); r.select_set(True); bpy.context.view_layer.objects.active=r; bpy.ops.object.parent_set(type='ARMATURE_AUTO'); names=[g.name for g in o.vertex_groups]; w=np.zeros((len(o.data.vertices),len(names)),np.float32)
for i,v in enumerate(o.data.vertices):
    for g in v.groups: w[i,g.group]=g.weight
p=np.empty(len(w)*3); o.data.vertices.foreach_get('co',p); p=p.reshape(-1,3)/10; p=np.stack([-p[:,0],p[:,2],-p[:,1]],1); print('W',k,len(w),{n:round(float(w[:,i].sum())) for i,n in enumerate(names)},'없음',int((w.sum(1)<.01).sum()),round(time.time()-t0,1)); np.savez(f'{D}/{k}_w.npz',p=p,w=w,names=names)
