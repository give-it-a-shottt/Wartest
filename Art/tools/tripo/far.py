import bpy,sys,os
D,OUT=sys.argv[-2:]; tri=lambda o:sum(len(p.vertices)-2 for p in o.data.polygons)
def only(o): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
for f in sorted(os.listdir(D)):
    n=f[:-4]
    if not f.endswith('.fbx') or n in('ManFoeE','ManHeroHome','ManOhHome'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{D}/{f}'); rig=next(o for o in bpy.data.objects if o.type=='ARMATURE'); o=bpy.data.objects[n+'_LOD2']; made=[]
    for x in list(bpy.data.objects):
        if x.type=='MESH' and x!=o: bpy.data.objects.remove(x)
    for i,want in enumerate((900,) if n.startswith('Man') else (900,130)):
        q=o.copy(); q.data=o.data.copy(); bpy.context.scene.collection.objects.link(q); [q.modifiers.remove(m) for m in list(q.modifiers)]
        for _ in range(5):
            k=tri(q)
            if k<=want*1.03: break
            only(q); d=q.modifiers.new('d','DECIMATE'); d.ratio=want/k; d.use_collapse_triangulate=True; bpy.ops.object.modifier_apply(modifier='d')
        only(q); bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=2); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL',lock_active=False); q.data.shade_smooth(); made.append(q)
    bpy.data.objects.remove(o)
    for i,q in enumerate(made): q.name=q.data.name=f'{n}Far_{i}'; q.parent=rig; q.modifiers.new('rig','ARMATURE').object=rig
    bpy.ops.object.select_all(action='DESELECT'); [q.select_set(True) for q in made+[rig]]; bpy.context.view_layer.objects.active=made[0]
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{n}Far.fbx',use_selection=True,object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,mesh_smooth_type='OFF',add_leaf_bones=False,bake_anim=False,use_armature_deform_only=False,path_mode='STRIP'); print('FAR',n,[tri(q) for q in made],len(made[0].data.materials))
