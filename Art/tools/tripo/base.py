"""군복 한 벌의 바탕: 색 고르기, 자세 옮기기, 뼈 무게. → k_base.npz"""
import sys,time,numpy as np; D,k=sys.argv[1:]; sys.path.insert(0,D); from common import *
from PIL import Image; from scipy.spatial import cKDTree; from scipy.ndimage import distance_transform_edt; from scipy.sparse import coo_matrix,diags
src=open(D+'/../gen/pose.py',encoding='utf-8').read().split('if __name__')[0].replace('from fig import PX, W, FLOOR',''); exec(src)
t0=time.time(); N=2048; step=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x)-a)/(b-a),0,1))
L=np.load(f'{D}/{k}_low.npz'); v=L['v']; f=L['f']; H=np.load(f'{D}/{k}_hands.npz')
def raster(uv,P):
    """UV판의 칸마다 자리(P를 섞은 값)와 면 번호"""
    pos=np.full((N,N,P.shape[-1]),np.nan,np.float32); q=uv*N; q=np.stack([q[...,0],N-q[...,1]],-1)
    for i in range(len(q)):
        a,b,c=q[i]; x0,y0=np.maximum(np.floor(q[i].min(0)-.6).astype(int),0); x1,y1=np.minimum(np.ceil(q[i].max(0)+.6).astype(int),N-1); X,Y=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5); d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(d)<1e-9: continue
        u=((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/d; w=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/d; r=1-u-w; e=.6/max(abs(d)**.5,1); e=min(e,.6); m=(u>-e)&(w>-e)&(r>-e); s=pos[y0:y1+1,x0:x1+1]; s[m]=(r[...,None]*P[i,0]+u[...,None]*P[i,1]+w[...,None]*P[i,2])[m]
    return pos
n=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]])*-1; vn=np.zeros_like(v); [np.add.at(vn,f[:,i],n) for i in range(3)]; vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12
print('위쪽 법선 확인',vn[v[:,1]>1.79].mean(0).round(2)); pos=raster(L['uv'],np.concatenate([v[f],vn[f]],-1)); ok=np.isfinite(pos[...,0])
im=np.asarray(Image.open(f'{D}/{k}_col.png').convert('RGBA')).astype(np.float32)/255; good=im[...,3]>.99; ix=distance_transform_edt(~good,return_distances=False,return_indices=True); c=im[...,:3][ix[0],ix[1]]
P=pos[ok]; C=c[ok]; r,g,b=C.T; lum=C@[.3,.59,.11]; sat=C.max(1)-C.min(1)
skin=np.clip((r-b-.10)/.10,0,1)*np.clip((r-g-.035)/.05,0,1)*np.clip((r-.22)/.12,0,1)*(np.abs(P[:,0])<.13)*(P[:,1]>1.45)*(P[:,1]<1.72)
if k=='a':   # 파란 표식을 장비의 색으로
    blue=np.clip((b-np.maximum(r,g*.98)-.035)/.06,0,1)*(P[:,1]<1.60); from scipy.ndimage import gaussian_filter as gf, binary_closing; bm=np.zeros((N,N)); bm[ok]=blue; patch=binary_closing(bm>.5,iterations=14)&ok; wide=np.clip(gf(patch.astype(float),2.5)*1.6,0,1)[ok]; blue=np.maximum(blue,wide*(np.abs(P[:,0])>.20)*(P[:,1]>1.25)); o=np.array([.93,1.0,.86]); C=C*(1-blue[:,None])+((.27+.10*(lum-.35))[:,None]*o)*blue[:,None]; lum=C@[.3,.59,.11]; far=(P[:,1]>1.60)|((np.abs(P[:,0])<.30)&(P[:,1]>1.02)&(C.max(1)-C.min(1)<.075)); u=np.array([.95,1.02,.90]); u=u/(u@[.3,.59,.11]); t_=(far*(1-skin)*np.where(P[:,1]>1.60,.85,.6))[:,None]; C=C*(1-t_)+lum[:,None]*u*t_
# 앞은 풀색인데 옆과 뒤는 잿빛이라, 부위마다 옆과 뒤의 색을 앞에 맞춘다
part=np.where(P[:,1]>1.60,0,np.where((np.abs(P[:,0])>.24)&(P[:,1]>.9),1,np.where(P[:,1]>.99,2,np.where(P[:,1]>.30,3,4)))); az=P[:,5]; cen=np.linspace(-1,1,9)
for q in range(4):
    m=(part==q)&(skin<.15); A=C[m]; z=az[m]; B=np.stack([np.average(A,axis=0,weights=np.exp(-((z-t)/.16)**2)+1e-6) for t in cen]); ref=B[6]; gain=np.clip((ref/B)**np.array([.85]),.6,2.6); G=np.stack([np.interp(z,cen,gain[:,i]) for i in range(3)],1); C[m]=np.clip(A*G,0,1); print(k,'부위',q,'앞',ref.round(2),'옆',B[4].round(2),'뒤',B[1].round(2))
for y0,y1 in ((0,0),): pass
out=c.copy(); out[ok]=C
# 손: 옛 손의 밝기를 장갑 색에 입힌다
old=np.asarray(Image.open(f"{D}/../old/m/{dict(a='Sejin',b='Soldier')[k]}_Color.png").convert('RGB').resize((2048,2048))).astype(np.float32)/255; glove=np.array(dict(a=(.17,.175,.18),b=(.30,.205,.14))[k])
for S in 'RL':
    h=raster(L['uv'+S],H['uv'+S].astype(np.float32)); m=np.isfinite(h[...,0]); u=np.clip((h[m][:,0]%1)*N,0,N-1).astype(int); w=np.clip((1-h[m][:,1]%1)*N,0,N-1).astype(int); s=old[w,u]@np.array([.3,.59,.11]); out[m]=glove*np.clip(s/np.median(s),.35,1.7)[:,None]**1.1; ok=ok|m; print('손',S,int(m.sum()))
ix=distance_transform_edt(~ok,return_distances=False,return_indices=True); out=out[ix[0],ix[1]]; out[-60:,:60]=(.075,.066,.062)      # 왼쪽 아래 구석: 어두운 칸 (먼 병사의 총, 머리카락)
nor=np.asarray(Image.open(f'{D}/{k}_nor.png').convert('RGBA')).astype(np.float32); bad=(nor[...,3]<250)|~np.isfinite(pos[...,0]); nor=nor[...,:3]; nor[bad]=(128,128,255); S_=pos[...,:3]; dot=np.zeros((N,N)); m_=np.isfinite(S_[...,0]); dot[m_]=np.exp(-(((np.abs(S_[m_][:,0])-.0372)/.0065)**4)-((S_[m_][:,1]-1.6190)/.0060)**4)*(S_[m_][:,2]>.05) if k=='a' else 0; nor=nor*(1-dot[...,None])+np.array([128,128,255.])*dot[...,None]; 
ao=np.asarray(Image.open(f'{D}/{k}_ao.png').convert('L')).astype(np.float32)/255; ao[~np.isfinite(pos[...,0])]=1
hel=np.zeros((N,N)); hel[np.isfinite(pos[...,0])]=(P[:,1]>1.70)*(skin<.2); smooth=.24+.10*hel; smooth[np.isfinite(pos[...,0])]+=.10*skin
# ---- 뼈 무게와 자세
A=joints(k); J={a:b.astype(float) for a,b in np.load(D+'/../pv/cache/joints.npz').items()}; NAMES=list(ENDS); I={a:i for i,a in enumerate(NAMES)}; W=np.load(f'{D}/{k}_w.npz')
M=(lambda e:coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(len(v),len(v))).tocsr())(np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]])); M.data[:]=1; M=diags(1/np.maximum(np.asarray(M.sum(1)).ravel(),1))@M
d,i=cKDTree(W['p']).query(v,k=6); q=1/(d+.002)**2; q/=q.sum(1,keepdims=True); q=np.einsum('vk,vkb->vb',q,W['w'][i]); w=np.zeros((len(v),len(NAMES)))
for j,a in enumerate(W['names']): w[:,I[str(a)]]=q[:,j]
w/=np.maximum(w.sum(1,keepdims=True),1e-9)
for _ in range(5): w=.5*w+.5*(M@w)
x,y,z=v.T; arm=w[:,[I[a+s] for a in ('UpperArm','Forearm') for s in 'RL']].sum(1); near=(np.abs(x)<.17)&(arm<.5)
def force(sel,kk,**to):
    g=np.zeros_like(w); [g.__setitem__((slice(None),I[a]),b) for a,b in to.items()]; m=(sel*kk)[:,None]; w[:]=w*(1-m)+g*m
rr=np.hypot(x,z+.01); up=dict(a=1.500,b=1.512)[k]+.035*step(.045,.085,np.abs(x)); up=up+(1.580-up)*step(.05,-.03,z); hd=step(up,up+.014,y); force(near&(y>1.50)&(y<1.62),1.,Chest=1.); force(near&(y>1.44)&(y<=1.50),step(1.44,1.50,y),Chest=1.)
force((np.abs(x)<.17)&(y>1.50),hd,Head=1.); force(near&(y>1.46)&(rr<.066)&(y<1.56),(1-hd)*step(1.46,1.49,y),Neck=.7,Chest=.3)
s_=step(1.02,1.12,y); body=arm<.25; force(body&(y>.93)&(y<1.10),step(.93,.955,y)*step(1.10,1.06,y),Hips=1-s_,Spine=s_)
r_=step(-.06,.06,x); kk=step(.955,.84,y)*.5; force(body&(y>(.80 if k=='b' else .86))&(y<=.955),1. if k=='b' else .6,Hips=1-kk,ThighR=kk*r_,ThighL=kk*(1-r_)); force(y<.20,step(.20,.14,y),FootR=x>0,FootL=x<=0)
for _ in range(2): w=.5*w+.5*(M@w)
w/=w.sum(1,keepdims=True)
np.savez(f'{D}/{k}_base.npz',v=v,f=f,uv=L['uv'],w=w,names=NAMES,col=(out*255).astype(np.uint8),pos=pos[...,:3],skin=np.zeros(1),hel=hel.astype(np.uint8))
Image.fromarray(nor.astype(np.uint8)).save(f'{D}/{k}_Normal.png'); Image.fromarray(np.stack([np.zeros((N,N)),np.clip(.15+.85*ao,0,1)*255,np.zeros((N,N)),np.clip(smooth,0,1)*255],-1).astype(np.uint8)).save(f'{D}/{k}_Mask.png'); Image.fromarray((out*255).astype(np.uint8)).resize((1024,1024)).save(f'{D}/{k}_prev.png'); print('BASE',k,round(time.time()-t0,1))
