"""blender: p_이름.npz → 이름.fbx (모양 셋). 뼈대, 물체 이름, 재질 칸은 지금 게임의 것을 그대로 쓴다"""
import bpy,bmesh,sys,os,time,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; D,MODELS,OLD,OUT,*who=a
def only(o): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
def load(p):
    old=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=p); new=[o for o in bpy.data.objects if o not in old]; return next(o for o in new if o.type=='ARMATURE'),sorted((o for o in new if o.type=='MESH'),key=lambda o:o.name)
def reduce(o,want):
    for _ in range(5):
        n=len(o.data.polygons)
        if n<=want*1.03: break
        only(o); m=o.modifiers.new('d','DECIMATE'); m.ratio=want/n; m.use_collapse_triangulate=True
        if o.vertex_groups.get('_k') and _==0: m.vertex_group='_k'; m.vertex_group_factor=1.2
        bpy.ops.object.modifier_apply(modifier='d')
def bag(n,shift):
    """옛 장구에서 등에 메는 것만 가져온다"""
    rig,ms=load(f'{OLD}/{n}.fbx'); o=ms[0]; me=o.data.copy(); me.transform(o.matrix_world); bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=1],context='FACES'); seen=set(); drop=[]; pos={}
    key=lambda v:tuple(round(c,4) for c in v.co)
    for v in bm.verts: pos.setdefault(key(v),[]).append(v)
    for v in bm.verts:
        if v in seen: continue
        st=[v]; seen.add(v); c=[]
        while st:
            x=st.pop(); c.append(x)
            for y in [e.other_vert(x) for e in x.link_edges]+pos[key(x)]:
                if y not in seen: seen.add(y); st.append(y)
        p=np.array([x.co[:] for x in c]); back=-p[:,1]
        if not(back.min()<-.20 and p[:,2].min()>1.0): drop+=c
        else: [setattr(x,'co',(x.co.x,x.co.y+shift,x.co.z)) for x in c]; 
    bmesh.ops.delete(bm,geom=drop,context='VERTS')
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.calc_center_median().y<.10+shift*.5],context='FACES')      # 앞으로 넘어오는 멜빵은 조끼에 묻히므로 뺀다
    bm.to_mesh(me); bm.free(); [bpy.data.objects.remove(x) for x in ms+[rig]]; return me
for n in who:
    t0=time.time(); d=np.load(f'{D}/p_{n}.npz'); bpy.ops.wm.read_factory_settings(use_empty=True); src=f'{MODELS}/{n}.fbx'; rig,ms=load(src); spec=[(o.name,o.data.name,[m.name for m in o.data.materials]) for o in ms]; [bpy.data.objects.remove(o) for o in ms]; [bpy.data.meshes.remove(m) for m in list(bpy.data.meshes)]
    v=d['v']; f=d['f']; tall=float(d['tall']); C=bpy.context.scene.collection; me=bpy.data.meshes.new('m'); me.from_pydata(np.stack([-v[:,0],-v[:,2],v[:,1]],1).tolist(),[],f.tolist()); me.uv_layers.new(name='UVMap').data.foreach_set('uv',d['uv'].reshape(-1).astype(np.float32)); o=bpy.data.objects.new('m',me); C.objects.link(o)
    for b in rig.data.bones: o.vertex_groups.new(name=b.name)
    w=d['w'].copy(); o4=np.argsort(-w,1)[:,4:]; np.put_along_axis(w,o4,0,1); w/=w.sum(1,keepdims=True)
    for j,b in enumerate(d['names']):
        g=o.vertex_groups[str(b)]; ids=np.nonzero(w[:,j]>.004)[0]; [g.add([int(i)],float(w[i,j]),'REPLACE') for i in ids]
    g=o.vertex_groups.new(name='_k'); face=(np.abs(v[:,0]-.018)<.08)&(v[:,1]>1.53)&(v[:,1]<1.70)&(v[:,2]>.05); g.add(np.nonzero(face)[0].tolist(),.35,'REPLACE'); g.add(np.nonzero(~face)[0].tolist(),1.,'REPLACE')
    slots=spec[0][2]; mats=[bpy.data.materials.get(m) or bpy.data.materials.new(m) for m in slots]; pk=str(d['pack']); gear=bag(pk,.055) if pk and len(slots)>1 else None; tri=[]; made=[]
    for i,(on,dn,sl) in enumerate(spec):
        q=bpy.data.objects.new('q',me.copy()); C.objects.link(q)
        for x in o.vertex_groups: q.vertex_groups.new(name=x.name)
        # 복사한 물체는 무게를 메시가 이미 갖고 있다
        reduce(q,(28000,10500,2900)[i]); q.data.materials.clear(); [q.data.materials.append(m) for m in mats]
        for pl in q.data.polygons: pl.material_index=0
        q.data.shade_smooth()
        if len(slots)>1:
            if gear: gm=gear.copy()
            else: gm=bpy.data.meshes.new('dot'); gm.from_pydata([(0,0,1.2),(.001,0,1.2),(0,.001,1.2)],[],[(0,1,2)]); gm.uv_layers.new(name='UVMap')
            go=bpy.data.objects.new('g',gm); C.objects.link(go); gm.uv_layers[0].name='UVMap'; gm.materials.clear(); [gm.materials.append(m) for m in mats]; go.vertex_groups.clear(); cg=go.vertex_groups.new(name='Chest'); cg.add(list(range(len(gm.vertices))),1.,'REPLACE')
            for pl in gm.polygons: pl.material_index=1
            if gear: only(go); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT'); reduce(go,(4000,1500,380)[i]); gm=go.data; gm.shade_smooth(); gm.polygons.foreach_set('material_index',[1]*len(gm.polygons))
            bpy.ops.object.select_all(action='DESELECT'); go.select_set(True); q.select_set(True); bpy.context.view_layer.objects.active=q; bpy.ops.object.join()
        kg=q.vertex_groups.get('_k'); q.vertex_groups.remove(kg); q.parent=rig; q.modifiers.new('rig','ARMATURE').object=rig; made.append((q,on,dn)); tri.append([sum(p.material_index==m for p in q.data.polygons) for m in range(len(slots))])
    bpy.data.objects.remove(o)
    for q,on,dn in made: q.data.name=dn; q.name=on
    bpy.ops.object.select_all(action='DESELECT'); [q.select_set(True) for q,_,_ in made]; rig.select_set(True); bpy.context.view_layer.objects.active=made[0][0]
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{n}.fbx',use_selection=True,object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,mesh_smooth_type='OFF',add_leaf_bones=False,bake_anim=False,use_armature_deform_only=False,path_mode='STRIP'); print('MAN',n,tri,[q[0].name for q in made],round(time.time()-t0,1))
