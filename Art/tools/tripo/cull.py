"""게임처럼 뒷면을 빼고 그려 본다(빛 없이 그림 색 그대로). cull.py 이름 out.png 각도,각도 [굽힘,돌림]"""
import numpy as np,sys; from PIL import Image
def view(n,yaw,pose=None,S=700,cx=.018,cy=1.525,w=.20,lod=0,pitch=0):
    d=np.load(f'q_{n}.npz'); v=d[f'v{lod}'].copy(); f=d[f'f{lod}']; uv=d[f'uv{lod}'].reshape(-1,3,2); im=np.asarray(Image.open(f'out/{n}_Color.png').convert('RGB')).astype(np.float32)
    N0=[str(x) for x in d['names']]; arm=d[f'w{lod}'][:,[i for i,b in enumerate(N0) if 'Forearm' in b or 'Hand' in b]].sum(1)[f].max(1)>.05
    if pose:
        a1,a2=np.radians(pose); N=[str(x) for x in d['names']]; W=d[f'w{lod}']; h=W[:,N.index('Head')][:,None]; k=W[:,N.index('Neck')][:,None]; J0=np.array([.016,1.535,.036]); J1=np.array([.010,1.475,.022]); c,s=np.cos,np.sin; rx=lambda t:np.array([[1,0,0],[0,c(t),-s(t)],[0,s(t),c(t)]]); ry=lambda t:np.array([[c(t),0,s(t)],[0,1,0],[-s(t),0,c(t)]]); Rn=ry(a2*.4)@rx(a1*.4); Rh=ry(a2)@rx(a1); vn=(v-J1)@Rn.T+J1; j0=Rn@(J0-J1)+J1; v=v*(1-h-k)+vn*k+((v-J0)@Rh.T+j0)*h
    t=np.radians(yaw); p=v-[cx,cy,.03]; X=p[:,0]*np.cos(t)-p[:,2]*np.sin(t); Z=p[:,0]*np.sin(t)+p[:,2]*np.cos(t); Y=p[:,1]; q=np.radians(pitch); Y,Z=Y*np.cos(q)-Z*np.sin(q),Y*np.sin(q)+Z*np.cos(q)   # 보는 쪽이 +Z
    sx=(-X/w+.5)*S; sy=(.5-Y/w)*S; zb=np.full((S,S),-9.); ib=np.full((S,S),-1); bb=np.zeros((S,S,2))
    P=np.stack([sx,sy],1)[f]; ar=(P[:,1,0]-P[:,0,0])*(P[:,2,1]-P[:,0,1])-(P[:,1,1]-P[:,0,1])*(P[:,2,0]-P[:,0,0]); ok=(P.min(1)<S).all(1)&(P.max(1)>0).all(1)&(np.abs(ar)>1e-9)
    sg=SG*ar>0
    for i in np.where(ok&sg&~arm)[0]:
        a,b,c_=P[i]; x0,y0=np.maximum(np.floor(P[i].min(0)).astype(int),0); x1,y1=np.minimum(np.ceil(P[i].max(0)).astype(int)+1,S); gx,gy=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5); u=((gx-a[0])*(c_[1]-a[1])-(gy-a[1])*(c_[0]-a[0]))/ar[i]; w_=((b[0]-a[0])*(gy-a[1])-(b[1]-a[1])*(gx-a[0]))/ar[i]; m=(u>=0)&(w_>=0)&(u+w_<=1); z=Z[f[i,0]]+(Z[f[i,1]]-Z[f[i,0]])*u+(Z[f[i,2]]-Z[f[i,0]])*w_; s_=(slice(y0,y1),slice(x0,x1)); m&=z>zb[s_]; zb[s_][m]=z[m]; ib[s_][m]=i; bb[s_][m]=np.stack([u,w_],-1)[m]
    out=np.full((S,S,3),(255,0,255),np.float32); m=ib>=0; i=ib[m]; U=uv[i,0]+(uv[i,1]-uv[i,0])*bb[m][:,:1]+(uv[i,2]-uv[i,0])*bb[m][:,1:]; out[m]=im[np.clip(((1-U[:,1])*2048).astype(int),0,2047),np.clip((U[:,0]*2048).astype(int),0,2047)]; return out,ib,v,f
SG=-1
if __name__=='__main__':
    n,o,y=sys.argv[1:4]; ps=[float(x) for x in sys.argv[4].split(',')] if len(sys.argv)>4 else None; R=[view(n,float(a),ps)[0] for a in y.split(',')]; Image.fromarray(np.concatenate(R,1).clip(0,255).astype(np.uint8)).save(o)
