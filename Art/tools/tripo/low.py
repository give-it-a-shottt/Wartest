"""blender: 정밀한 몸에서 손을 떼고 가볍게 줄인다. 얼굴은 덜 줄인다"""
import bpy,bmesh,sys,time,numpy as np
D,k,N=sys.argv[-3:]; sys.path.insert(0,D); from common import *
t0=time.time(); d=np.load(f'{D}/../glb/out/{k}.npz'); v=toM(d['v'],k); t=d['t']; J=joints(k)
cut=np.zeros(len(v),bool)
for S,g in (('R',1),('L',-1)):
    a,b=J['fore'+S],J['hand'+S]; u=(b-a)/np.linalg.norm(b-a); cut|=(((v-b)@u)>.012)&(np.linalg.norm(v-b,axis=1)<.30)&(v[:,0]*g>.36)
t=t[~cut[t].any(1)]; used,inv=np.unique(t,return_inverse=True); v=v[used]; t=inv.reshape(-1,3)
bpy.ops.wm.read_factory_settings(use_empty=True); me=bpy.data.meshes.new('h'); me.from_pydata(v.tolist(),[],t[:,::-1].tolist() if False else t.tolist()); o=bpy.data.objects.new('h',me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True)
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); seen=set(); drop=[]; comp=0
for x in bm.verts:
    if x in seen: continue
    st=[x]; seen.add(x); c=[]
    while st:
        a=st.pop(); c.append(a)
        for e in a.link_edges:
            b=e.other_vert(a)
            if b not in seen: seen.add(b); st.append(b)
    comp+=1
    if len(c)<120: drop+=c
bmesh.ops.delete(bm,geom=drop,context='VERTS'); bm.to_mesh(me); bm.free(); hi=len(me.polygons)
p=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',p); p=p.reshape(-1,3); np.savez(f'{D}/{k}_high.npz',v=p,t=np.array([q.vertices[:] for q in me.polygons]))
face=(np.abs(p[:,0])<.082)&(p[:,1]>1.53)&(p[:,1]<1.70)&(p[:,2]>.03); g=o.vertex_groups.new(name='k'); w=np.where(face,.12,1.)
g.add(np.nonzero(face)[0].tolist(),.10,'REPLACE'); g.add(np.nonzero(~face)[0].tolist(),1.,'REPLACE')
for _ in range(4):
    n=len(o.data.polygons)
    if n<=int(N)*1.03: break
    m=o.modifiers.new('d','DECIMATE'); m.ratio=int(N)/n; m.use_collapse_triangulate=True
    if _==0: m.vertex_group='k'; m.vertex_group_factor=1.5
    bpy.ops.object.modifier_apply(modifier='d')
while o.data.validate(): pass
me=o.data; v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3); f=np.array([q.vertices[:] for q in me.polygons]); c=v[f].mean(1)
print('LOW',k,'덩어리',comp,'정밀',hi,'가벼움',len(f),'얼굴',int(((np.abs(c[:,0])<.082)&(c[:,1]>1.53)&(c[:,1]<1.70)&(c[:,2]>.03)).sum()),round(time.time()-t0,1)); np.savez(f'{D}/{k}_low0.npz',v=v,f=f)
