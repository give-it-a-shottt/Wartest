import bpy,sys,math,os
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; yaw=[float(x) for x in a[1].split(',')]; z0,z1=[float(x) for x in a[2].split(',')]; fs=a[3:]
bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='BLENDER_EEVEE'; s.view_settings.view_transform='Standard'
w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; n=w.node_tree.nodes['Background']; n.inputs[0].default_value=(.5,.52,.55,1); n.inputs[1].default_value=.8
l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); l.data.energy=2.4; l.rotation_euler=(math.radians(55),0,math.radians(20)); s.collection.objects.link(l)
wide=(z1-z0)*(1.05 if z1-z0>1 else 1.0); cols=len(fs)
for r,y in enumerate(yaw):
  for i,f in enumerate(fs):
    f,_,lod=f.partition('@'); old=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f); new=[o for o in bpy.data.objects if o not in old]; base=os.path.basename(f)[:-4]; d=os.path.dirname(f)
    rig=next(o for o in new if o.type=='ARMATURE')
    if r==0 and i==0: print('J',{b.name:[round(x,4) for x in (rig.matrix_world@b.head_local)] for b in rig.data.bones})
    for o in new:
        if o.type=='MESH':
            if not o.name.split('.')[0].endswith(lod or '0'): bpy.data.objects.remove(o); continue
            if r==0: print('M',base,o.name,len(o.data.polygons),[m.name for m in o.data.materials])
            for k,sl in enumerate(o.material_slots):
                m=bpy.data.materials.new('x'); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=.7; nm=sl.material.name.split('.')[0]
                p=next((q for q in (f'{d}/{nm}_Color.png',f'{d}/../Textures/{nm}_Color.png',f'{d}/../../old/m/{nm}_Color.png',f'{d}/{base}_Color.png') if os.path.exists(q)),None)
                if p: x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(p,check_existing=True); m.node_tree.links.new(x.outputs[0],b.inputs['Base Color'])
                q=p and p.replace('_Color','_Normal')
                if p and not os.path.exists(q): q=f"{d}/{'Home' if 'Home' in nm else 'Soldier' if 'Foe' in nm else 'Sejin'}_Normal.png"
                if p and os.path.exists(q) and os.path.getsize(q): x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(q,check_existing=True); x.image.colorspace_settings.name='Non-Color'; nn=m.node_tree.nodes.new('ShaderNodeNormalMap'); m.node_tree.links.new(x.outputs[0],nn.inputs[1]); m.node_tree.links.new(nn.outputs[0],b.inputs['Normal'])
                sl.material=m
    rig.location.x+=0; e=bpy.data.objects.new('e',None); s.collection.objects.link(e)
    rig.parent=e; e.rotation_euler=(0,0,math.radians(-y)); e.location=(i*wide,0,-r*(z1-z0))
c=bpy.data.objects.new('c',bpy.data.cameras.new('c')); s.collection.objects.link(c); s.camera=c; c.data.type='ORTHO'; W=wide*cols; H=(z1-z0)*len(yaw); c.data.ortho_scale=max(W,H); c.location=(W/2-wide/2,-6,z1-H/2); c.rotation_euler=(math.pi/2,0,0); c.data.clip_start=.01; k=1700/max(W,H); s.render.resolution_x=int(W*k); s.render.resolution_y=int(H*k)
s.render.filepath=out; bpy.ops.render.render(write_still=True)
