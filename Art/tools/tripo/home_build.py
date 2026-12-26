import bpy,sys,numpy as np
D,M=sys.argv[-2:]
for n in ('ManHeroHome','ManOhHome'):
    d=np.load(f'{D}/p_{n}.npz'); bpy.ops.wm.read_factory_settings(use_empty=True); base='ManOhHome'; bpy.ops.import_scene.fbx(filepath=f'{M}/{base}.fbx'); rig=next(o for o in bpy.data.objects if o.type=='ARMATURE'); [bpy.data.objects.remove(o) for o in list(bpy.data.objects) if o.type=='MESH']; [bpy.data.meshes.remove(m) for m in list(bpy.data.meshes)]; made=[]; slots=[n,'Gear'] if n.startswith('Man') else [n]
    for i in range(3):
        v=d[f'v{i}'].tolist(); f=d[f'f{i}'].tolist(); uv=d[f'uv{i}'].reshape(-1); w=d[f'w{i}']; k=len(v); v=[(-x,-z,y) for x,y,z in v]
        if len(slots)>1: v+=[(0,0,1.2),(.001,0,1.2),(0,.001,1.2)]; f.append([k,k+1,k+2]); uv=np.r_[uv,np.zeros(6)]
        me=bpy.data.meshes.new(f'{n}_LOD{i}'); me.from_pydata(v,[],f); me.uv_layers.new(name='UVMap').data.foreach_set('uv',uv.astype(np.float32)); [me.materials.append(bpy.data.materials.get(s) or bpy.data.materials.new(s)) for s in slots]
        if len(slots)>1: me.polygons[-1].material_index=1
        o=bpy.data.objects.new(f'{n}_LOD{i}',me); bpy.context.scene.collection.objects.link(o)
        for b in rig.data.bones: o.vertex_groups.new(name=b.name)
        for j,b in enumerate(d['names']):
            if str(b) in o.vertex_groups:
                g=o.vertex_groups[str(b)]; [g.add([int(x)],float(w[x,j]),'REPLACE') for x in np.nonzero(w[:,j]>.004)[0]]
        if len(slots)>1: o.vertex_groups['Chest'].add([k,k+1,k+2],1.,'REPLACE')
        # UV 이음매에서 갈라진 점을 붙여 매끄럽게
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT'); me.shade_smooth(); o.parent=rig; o.modifiers.new('rig','ARMATURE').object=rig; made.append(o)
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in made+[rig]]; bpy.context.view_layer.objects.active=made[0]
    bpy.ops.export_scene.fbx(filepath=f'{D}/out/{n}.fbx',use_selection=True,object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,mesh_smooth_type='OFF',add_leaf_bones=False,bake_anim=False,use_armature_deform_only=False,path_mode='STRIP'); print('HOME',n,[len(o.data.polygons) for o in made])
