import sys,time,numpy as np,xatlas
D,k=sys.argv[1:]; t0=time.time(); d=np.load(f'{D}/{k}_low0.npz'); h=np.load(f'{D}/{k}_hands.npz'); v=d['v']; f=d['f']; c=v[f].mean(1); face=(np.abs(c[:,0])<.085)&(c[:,1]>1.52)&(c[:,1]<1.70)&(c[:,2]>.02); inner=(c[:,1]>1.79)|((c[:,1]<.03)); src=[(f[face],v,2.0),(f[~face],v,1.),(h['fR'],h['vR'],.9),(h['fL'],h['vL'],.9)]
at=xatlas.Atlas(); ids=[]
for a,p,s in src: u,i=np.unique(a,return_inverse=True); at.add_mesh((p[u]*s).astype(np.float32).copy(),i.reshape(-1,3).astype(np.uint32)); ids.append(u)
c=xatlas.ChartOptions(); c.max_iterations=4; c.normal_deviation_weight=1.2; c.max_cost=5.; q=xatlas.PackOptions(); q.resolution=1980; q.padding=4; q.bilinear=True; at.generate(c,q); print('UV',k,at.atlas_count,at.width,at.height,'조각',at.chart_count,round(at.get_utilization(0),3)); M=max(at.width,at.height); uv=[]
for i in range(4): m,idx,w=at[i]; assert (ids[i][m[idx]]==src[i][0]).all(); uv.append((w*np.array([at.width,at.height])/M)[idx]*.966+.032)
U=np.zeros((len(f),3,2)); U[face]=uv[0]; U[~face]=uv[1]; np.savez(f'{D}/{k}_low.npz',v=v,f=f,uv=U,uvR=uv[2],uvL=uv[3]); print(round(time.time()-t0,1))
