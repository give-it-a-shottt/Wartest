# headview.py out.png npz color normal(or -) yaws clay|color|both [lod]
import bpy,sys,math,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; out,npz,col,nrm,yaw,mode=a[:6]; lod=a[6] if len(a)>6 else '0'; yaw=[float(x) for x in yaw.split(',')]
bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='BLENDER_EEVEE'; s.view_settings.view_transform='Standard'
w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; n=w.node_tree.nodes['Background']; n.inputs[0].default_value=(.45,.5,.55,1); n.inputs[1].default_value=.55
for e,rx,rz in ((2.2,55,35),(.5,70,-60)): l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); l.data.energy=e; l.rotation_euler=(math.radians(rx),0,math.radians(rz)); s.collection.objects.link(l)
d=np.load(npz); v=d['v'+lod]; f=d['f'+lod]; uv=d['uv'+lod].reshape(-1,3,2); names=[str(x) for x in d['names']]; W=d['w'+lod]; hw=W[:,names.index('Head')]+W[:,names.index('Neck')]
c=v[f].mean(1); k=(c[:,1]>1.49)&(np.abs(c[:,0]-.018)<.17)&(hw[f].mean(1)>.02); f=f[k]; uv=uv[k]
me=bpy.data.meshes.new('h'); me.from_pydata([(-x-(-.018),-z,y) for x,y,z in v],[],f.tolist()); me.uv_layers.new().data.foreach_set('uv',uv.reshape(-1).astype(np.float32)); me.materials.append(None)
import bmesh; b=bmesh.new(); b.from_mesh(me); bmesh.ops.remove_doubles(b,verts=b.verts,dist=1e-5); b.to_mesh(me); me.shade_smooth()
modes=['clay','color'] if mode=='both' else [mode]; S=.34
for r,md in enumerate(modes):
    m=bpy.data.materials.new(md); m.use_nodes=True; p=m.node_tree.nodes['Principled BSDF']; p.inputs['Roughness'].default_value=.62; p.inputs['Base Color'].default_value=(.42,.4,.38,1)
    if md=='color':
        x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(col); m.node_tree.links.new(x.outputs[0],p.inputs['Base Color'])
        if nrm!='-': x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(nrm); x.image.colorspace_settings.name='Non-Color'; q=m.node_tree.nodes.new('ShaderNodeNormalMap'); m.node_tree.links.new(x.outputs[0],q.inputs[1]); m.node_tree.links.new(q.outputs[0],p.inputs['Normal'])
    for i,y in enumerate(yaw):
        o=bpy.data.objects.new('o',me.copy()); o.data.materials.clear(); o.data.materials.append(m); s.collection.objects.link(o); o.rotation_euler=(0,0,math.radians(y)); o.location=(i*S,0,-r*S)
nx,ny=len(yaw),len(modes); c=bpy.data.objects.new('c',bpy.data.cameras.new('c')); s.collection.objects.link(c); s.camera=c; c.data.type='ORTHO'; c.data.ortho_scale=S*max(nx,ny); c.location=((nx-1)*S/2,-5,1.655-(ny-1)*S/2); c.rotation_euler=(math.pi/2,0,0); s.render.resolution_x=500*nx; s.render.resolution_y=500*ny; s.render.filepath=out; bpy.ops.render.render(write_still=True)
