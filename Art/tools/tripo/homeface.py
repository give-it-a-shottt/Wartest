"""맨머리 두 사람의 턱과 목: 귀 아래에 턱 모서리를 세우고, 목을 턱보다 좁히고, 옆얼굴의 얼룩을 고른다. 좌우는 같은 값을 쓴다. home.py 다음에 돌린다."""
import sys,numpy as np; from PIL import Image; from scipy.ndimage import gaussian_filter
D,OUT=sys.argv[1:3]; N=2048; CX=.018; ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
LINE=np.array([(.034,1.612),(.040,1.598),(.050,1.581),(.070,1.564),(.090,1.551),(.110,1.541),(.128,1.535)]); JW=np.array([.068,.066,.0635,.0595,.052,.040,.027])   # 턱선(z,y)과 그 자리의 반너비
def jaw(z,y):
    """턱선까지의 거리(아래가 +)와 그 자리의 반너비"""
    p=np.stack([z,y],-1); best=np.full(z.shape,9.); w=np.zeros(z.shape); s=np.zeros(z.shape)
    for i in range(len(LINE)-1):
        a,b=LINE[i],LINE[i+1]; e=b-a; t=((p-a)@e)/(e@e); lo=-9 if i==0 else 0; hi=9 if i==len(LINE)-2 else 1; tt=np.clip(t,lo,hi); q=a+tt[...,None]*e; r=p-q; d=np.hypot(r[...,0],r[...,1]); sg=np.where(e[0]*(p[...,1]-a[1])-e[1]*(p[...,0]-a[0])<0,1,-1); k=d<best; best=np.where(k,d,best); s=np.where(k,sg*d,s); w=np.where(k,JW[i]+np.clip(tt,0,1)*(JW[i+1]-JW[i]),w)
    return s,w
neck=lambda z,y:(.0505+.004*ss(1.545,1.60,y))*np.sqrt(np.clip(1-((z-.012)/.076)**2,.12,1))
GZ=np.arange(-.06,.16,.003); GY=np.arange(1.49,1.64,.003)
def field(v,cloth):
    """옆모습의 칸마다 양쪽 반너비를 재고, 원하는 반너비와의 비를 돌려준다"""
    zz,yy=np.meshgrid(GZ,GY); out=[]; s,w=jaw(zz,yy); F=[]
    for side in (-1,1):
        H=np.zeros(zz.shape); x=(v[:,0]-CX)*side; k=(x>.008)&(x<.074)&~cloth; iz=np.round((v[k,2]-GZ[0])/.003).astype(int); iy=np.round((v[k,1]-GY[0])/.003).astype(int); ok=(iz>=0)&(iz<len(GZ))&(iy>=0)&(iy<len(GY)); np.maximum.at(H,(iy[ok],iz[ok]),x[k][ok]); B=(H>.02).astype(float); F.append((gaussian_filter(H*B,1.2),gaussian_filter(B,1.2)))
    cur=[a/np.maximum(b,1e-3) for a,b in F]; has=[b for a,b in F]; both=(cur[0]*has[0]+cur[1]*has[1])/np.maximum(has[0]+has[1],1e-3)
    # 턱선 위: 원래 반너비에서 턱선 쪽으로 갈수록 w로. 아래: w에서 목으로
    up=both+(w-both)*ss(-.040,.000,s); dn=w+(np.minimum(neck(zz,yy),w)-w)*ss(-.004,.019,s); want=np.where(s<0,up,dn)
    for c,h in zip(cur,has):
        r=np.where(h>.08,want/np.maximum(c,.012),1); r=np.clip(r,.72,1.3); q=(h>.08).astype(float); out.append(gaussian_filter(r*q,1.4)/np.maximum(gaussian_filter(q,1.4),1e-3))
        out[-1]=np.where(gaussian_filter(q,.8)<.05,1,out[-1])
    return out
def take(G,z,y):
    a=np.clip((z-GZ[0])/.003,0,len(GZ)-1.01); b=np.clip((y-GY[0])/.003,0,len(GY)-1.01); i,j=b.astype(int),a.astype(int); u,t=a-j,b-i
    return (G[i,j]*(1-u)+G[i,j+1]*u)*(1-t)+(G[i+1,j]*(1-u)+G[i+1,j+1]*u)*t
def warp(v,F,cloth):
    x=v[:,0]-CX; L,R=(take(g,v[:,2],v[:,1]) for g in F); m=ss(-.012,.012,x); r=L*(1-m)+R*m; k=ss(1.512,1.532,v[:,1])*(1-ss(1.606,1.622,v[:,1]))*(1-cloth); lobe=ss(.071,.076,np.abs(x))*ss(1.590,1.598,v[:,1]); o=v.copy(); o[:,0]=CX+x*(1+(r-1)*k*(1-lobe)); return o
skin=lambda c:np.clip((c[...,0]-c[...,2]-.09)/.07,0,1)*np.clip((c[...,0]-c[...,1]-.03)/.04,0,1)*np.clip((c[...,0]-.26)/.12,0,1)
def raster(v,f,uv,arm):
    P=np.full((N,N,3),np.nan,np.float32)
    c=v[f].mean(1)
    ts=np.nonzero((c[:,1]>1.40)&(np.abs(c[:,0]-CX)<.13)&(arm[f].max(1)<.05))[0]   # 팔과 손은 건드리지 않는다. 가장자리를 넉넉히 채운 다음 안쪽을 덮는다
    for t,pad in [(t,9.) for t in ts]+[(t,.7) for t in ts]:
        q=np.stack([uv[t][:,0]*N-.5,(1-uv[t][:,1])*N-.5],1); x0,y0=np.maximum(np.floor(q.min(0)).astype(int)-10,0); x1,y1=np.minimum(np.ceil(q.max(0)).astype(int)+11,N); M=np.array([q[1]-q[0],q[2]-q[0]]).T; dt=np.linalg.det(M)
        if abs(dt)<1e-9: continue
        X,Y=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1)); bc=np.linalg.inv(M)@np.stack([X.ravel()-q[0,0],Y.ravel()-q[0,1]]); a=1-bc.sum(0); e=-pad/max(np.sqrt(abs(dt)),3.); ok=(a>=e)&(bc[0]>=e)&(bc[1]>=e); p=a[ok,None]*v[f[t,0]]+bc[0][ok,None]*v[f[t,1]]+bc[1][ok,None]*v[f[t,2]]; P[Y.ravel()[ok],X.ravel()[ok]]=p
    return P
for n in ('ManHeroHome','ManOhHome'):
    d=dict(np.load(f'{D}/p_{n}.npz')); im=np.asarray(Image.open(f'{OUT}/{n}_Color.png').convert('RGB')).astype(np.float32)/255
    def cloths(i):
        v,f,uv=d[f'v{i}'],d[f'f{i}'],d[f'uv{i}'].reshape(-1,3,2); c=im[np.clip(((1-uv[...,1])*N).astype(int),0,N-1),np.clip((uv[...,0]*N).astype(int),0,N-1)]; q=np.zeros(len(v)); m=np.zeros(len(v)); np.add.at(q,f.ravel(),(c.max(-1)-c.min(-1)<.17).ravel()); np.add.at(m,f.ravel(),1); z=(q/np.maximum(m,1)); return np.where(v[:,1]<1.565,z,0)
    cl=[cloths(i) for i in range(3)]; F=field(d['v0'],cl[0]>.5)
    for i in range(3): d[f'v{i}']=warp(d[f'v{i}'],F,cl[i])
    np.savez(f'{D}/q_{n}.npz',**d)
    P=raster(d['v0'],d['f0'],d['uv0'].reshape(-1,3,2),d['w0'][:,[i for i,b in enumerate(d['names']) if 'Forearm' in str(b) or 'Hand' in str(b)]].sum(1)); iy,ix=np.nonzero(np.isfinite(P[...,0])); p=P[iy,ix]; o=im[iy,ix].copy(); x=np.abs(p[:,0]-CX); y,z=p[:,1],p[:,2]; sk=skin(o)
    s,_=jaw(z,y); th=np.arctan2(p[:,0]-CX,z-.03); gi=np.clip(((th+np.pi)/(2*np.pi)*180).astype(int),0,179); gj=np.clip(((y-1.49)/.25*125).astype(int),0,124)   # 2도 x 2mm
    soft=lambda q:1-ss(.95,1.35,q)   # 이목구비 둘레는 서서히 남긴다
    lip=soft(np.hypot(x/.032,(y-1.5795)/.012)); ear=ss(.071,.076,x)*ss(1.588,1.596,y); eye=soft(np.hypot((x-.031)/.027,(y-1.664)/.024)); hold=np.maximum(np.maximum(lip,ear),eye); w=sk*(1-hold)
    A=np.zeros((125,180,3)); W=np.zeros((125,180)); [np.add.at(A[...,c],(gj,gi),o[:,c]*w) for c in range(3)]; np.add.at(W,(gj,gi),w); g=lambda q,a:gaussian_filter(q,a,mode=('nearest','wrap')); L=np.stack([g(A[...,c],(1.4,1.5)) for c in range(3)],-1)/np.maximum(g(W,(1.4,1.5)),1e-3)[...,None]
    def bil(G):   # 칸 사이를 이어 읽어 계단이 생기지 않게
        a=(th+np.pi)/(2*np.pi)*180-.5; b=np.clip((y-1.49)/.25*125-.5,0,123.9); j0=np.floor(a).astype(int); i0=b.astype(int); u=(a-j0)[:,None]; t=(b-i0)[:,None]; j1=(j0+1)%180; j0=j0%180; return (G[i0,j0]*(1-u)+G[i0,j1]*u)*(1-t)+(G[i0+1,j0]*(1-u)+G[i0+1,j1]*u)*t
    # 높이마다 앞얼굴 가장자리의 살빛을 재서 옆으로 잇는다
    ring=(x>.034)&(x<.046)&(s<-.006)&(sk>.75)&(hold<.05)&(z>.06); R=np.zeros((125,3)); Rw=np.zeros(125); np.add.at(Rw,gj[ring],1); [np.add.at(R[:,c],gj[ring],o[ring,c]) for c in range(3)]; ok=Rw>60; R=R/np.maximum(Rw,1)[:,None]; q=np.arange(125); R=np.stack([gaussian_filter(np.interp(q,q[ok],R[ok,c]),7,mode='nearest') for c in range(3)],-1); print(n,'살빛',R[[25,45,60,75,90]].round(2).tolist())
    C0=R[np.maximum(gj,34)]; side=np.maximum(ss(.032,.050,x)*ss(1.575,1.60,y)+ss(.026,.042,x)*(1-ss(1.575,1.60,y)),ss(-.010,.004,s))*(1-ss(1.690,1.712,y)); hw=np.zeros((125,180)); ha=np.zeros((125,180)); np.add.at(hw,(gj,gi),(1-sk)*(1-hold)); np.add.at(ha,(gj,gi),1); hd=bil((g(hw,(1.5,1.5))/np.maximum(g(ha,(1.5,1.5)),1e-3))[...,None])[:,0]; hair=ss(.12,.40,hd)*ss(1.60,1.62,y); m=(side*np.clip(sk*1.5,0,1)*(1-hold)*(1-hair))[:,None]; shade=1-.05*ss(.055,.075,x)-.15*ss(-.003,.014,s)+.04*ss(.02,.04,s)
    q=np.clip(C0*shade[:,None]/np.maximum(bil(L),.05),.5,2.0); o=o*(1-m)+o*q*m
    k=(ss(.010,.018,s)*np.clip(sk*1.5,0,1)*(1-ss(1.570,1.585,y)))[:,None]*.92; o=o*(1-k)+C0*shade[:,None]*k   # 옷깃 옆의 밝은 조각
    # 전체 살빛을 조금 낮춰 창가 햇빛에서 하얗게 뜨지 않게
    o=o*(1-sk[:,None]*.10); res=im.copy(); res[iy,ix]=np.clip(o,0,1); Image.fromarray((res*255+.5).astype(np.uint8)).save(f'{OUT}/{n}_Color.png')
