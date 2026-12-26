import bpy,bmesh,sys,numpy as np
D,k=sys.argv[-2:]; n=dict(a='Sejin',b='Soldier')[k]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{D}/../old/m/{n}.fbx'); o=bpy.data.objects[n+'_LOD0']; out={}
for S in 'RL':
    g=o.vertex_groups['Hand'+S].index; bm=bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); lay=bm.verts.layers.deform.active; bmesh.ops.delete(bm,geom=[v for v in bm.verts if v[lay].get(g,0)<.35],context='VERTS'); me=bpy.data.meshes.new('x'); bm.to_mesh(me); bm.free(); t=bpy.data.objects.new('x',me); bpy.context.scene.collection.objects.link(t); bpy.ops.object.select_all(action='DESELECT'); t.select_set(True); bpy.context.view_layer.objects.active=t
    me.calc_loop_triangles(); have=len(me.loop_triangles); m=t.modifiers.new('d','DECIMATE'); m.ratio=min(1,1500/have); bpy.ops.object.modifier_apply(modifier='d'); me=t.data
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm,faces=bm.faces); bm.to_mesh(me); bm.free(); v=np.array([x.co[:] for x in me.vertices]); f=np.array([p.vertices[:] for p in me.polygons]); uv=np.array([[me.uv_layers[0].data[l].uv[:] for l in p.loop_indices] for p in me.polygons]); out.update({'v'+S:np.stack([-v[:,0],v[:,2],-v[:,1]],1),'f'+S:f,'uv'+S:uv}); print('HAND',k,S,have,len(f),out['v'+S].min(0).round(3),out['v'+S].max(0).round(3))
np.savez(f'{D}/{k}_hands.npz',**out)
