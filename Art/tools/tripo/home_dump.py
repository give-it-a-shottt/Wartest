import bpy,sys,numpy as np
D=sys.argv[-1]
for n in ('Sejin','ManOh'):
  bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{D}/../old/m/{n}.fbx')
  for i in range(3):
    o=bpy.data.objects[f'{n}_LOD{i}']; me=o.data; me.calc_loop_triangles(); M=np.array(o.matrix_world); v=np.array([x.co[:] for x in me.vertices])@M[:3,:3].T+M[:3,3]; T=[x for x in me.loop_triangles if x.material_index==0]; t=np.array([x.vertices[:] for x in T]); l=np.array([x.loops[:] for x in T]); uv=np.array([x.uv[:] for x in me.uv_layers[0].data])[l]; names=[g.name for g in o.vertex_groups]; w=np.zeros((len(v),len(names)))
    for j,x in enumerate(me.vertices):
        for g in x.groups: w[j,g.group]=g.weight
    u,inv=np.unique(t,return_inverse=True); np.savez(f'{D}/home_{n}{i}.npz',v=np.stack([-v[u,0],v[u,2],-v[u,1]],1),f=inv.reshape(-1,3),uv=uv,w=w[u],names=names); print('H',n,i,len(t))
