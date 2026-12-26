import bpy,sys,time,numpy as np
D,k=sys.argv[-2:]; sys.path.insert(0,D); from common import *
t0=time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; C=s.collection
def make(n,v,t,uv):
    me=bpy.data.meshes.new(n); me.from_pydata(np.stack([-v[:,0],-v[:,2],v[:,1]],1).tolist(),[],t.tolist()); me.uv_layers.new(name='UVMap').data.foreach_set('uv',uv.reshape(-1).astype(np.float32)); me.polygons.foreach_set('use_smooth',[True]*len(t)); o=bpy.data.objects.new(n,me); C.objects.link(o); return o
d=np.load(f'{D}/../glb/out/{k}.npz'); hi=make('hi',toM(d['v'],k),d['t'],d['uv'][d['l'].reshape(-1)])
bm=__import__('bmesh').new(); bm.from_mesh(hi.data); __import__('bmesh').ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bm.to_mesh(hi.data); bm.free(); hi.data.shade_smooth()
l=np.load(f'{D}/{k}_low.npz'); lo=make('lo',l['v'],l['f'],l['uv'])
m=bpy.data.materials.new('h'); m.use_nodes=True; N=m.node_tree; x=N.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(f'{D}/../glb/out/{k}.png'); e=N.nodes.new('ShaderNodeEmission'); N.links.new(x.outputs[0],e.inputs[0]); N.links.new(e.outputs[0],N.nodes['Material Output'].inputs[0]); hi.data.materials.append(m)
m2=bpy.data.materials.new('l'); m2.use_nodes=True; tn=m2.node_tree.nodes.new('ShaderNodeTexImage'); m2.node_tree.nodes.active=tn; lo.data.materials.append(m2)
s.render.engine='CYCLES'; s.cycles.device='CPU'; s.render.bake.use_selected_to_active=True; s.render.bake.cage_extrusion=.012; s.render.bake.max_ray_distance=.03; s.render.bake.margin=6
hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active=lo
def go(kind,n,sm,data):
    im=bpy.data.images.new(n,2048,2048,alpha=True,float_buffer=False,is_data=data); im.generated_color=(0,0,0,0); tn.image=im; s.cycles.samples=sm; bpy.ops.object.bake(type=kind); im.filepath_raw=f'{D}/{k}_{n}.png'; im.file_format='PNG'; im.save(); print('BAKE',k,n,round(time.time()-t0,1))
go('EMIT','col',4,False); go('NORMAL','nor',4,True)
w=bpy.data.worlds.new('w'); s.world=w; w.light_settings.distance=.25; hi.hide_render=True; s.render.bake.use_selected_to_active=False; hi.select_set(False); go('AO','ao',24,True)
