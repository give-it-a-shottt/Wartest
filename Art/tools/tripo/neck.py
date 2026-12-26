"""맨머리 두 사람의 목과 옷깃: 목을 매끈한 곡면에 올리고, 두께가 있는 옷깃을 새로 두른다. homeface.py가 부른다. 좌우는 같은 값을 쓴다."""
import numpy as np; from scipy.ndimage import gaussian_filter1d,gaussian_filter,maximum_filter
AX,AZ=.018,.018; ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
Y_=np.array([1.42,1.44,1.47,1.49,1.51,1.53,1.56,1.60]); A_=np.array([.066,.063,.0585,.0565,.055,.054,.0535,.055]); F_=np.array([.032,.034,.040,.048,.056,.060,.062,.064]); B_=np.array([.072,.070,.065,.0615,.0585,.056,.0525,.050])
_y=np.linspace(1.42,1.60,181); _c=[gaussian_filter1d(np.interp(_y,Y_,q),7,mode='nearest') for q in (A_,F_,B_)]
def loft(th,y):
    """목의 반지름: th 0이 앞, y는 높이"""
    a,f,b=(np.interp(y,_y,q) for q in _c); c=np.cos(th); e=np.where(c>0,f,b); return ((np.abs(np.sin(th))/a)**2.15+(np.abs(c)/e)**2.15)**(-1/2.15)
TT=np.radians([0,12,25,40,60,90,120,150,180]); TY=np.array([1.448,1.456,1.480,1.506,1.533,1.552,1.557,1.560,1.561]); _t=np.linspace(0,np.pi,361); _T=gaussian_filter1d(np.interp(_t,TT,TY),14,mode='nearest')
top=lambda th:np.interp(np.abs(th),_t,_T)      # 옷깃 윗선
polar=lambda v:(np.arctan2(v[:,0]-AX,v[:,2]-AZ),np.hypot(v[:,0]-AX,v[:,2]-AZ))
def shape(v,W,names,S,s,arm,f):
    """v를 고쳐 돌려준다. S 살빛 비율, s 턱선 아래로 내려간 거리"""
    v=v.copy(); W=W.copy(); th,r=polar(v); y=v[:,1]; z=v[:,2]; H,N,C=(names.index(q) for q in ('Head','Neck','Chest')); near=(arm<.6)&(r<.16)
    R=loft(th,y); front=ss(.06,.10,z); k=ss(.001,.013+.022*front,s)*(1-ss(1.578,1.606,y))*(y>1.43); sk=near&(S>.35)&(r<R+.045); kk=np.where(sk,k,0.)
    nr=r+(R-r)*kk; v[:,0]=AX+np.sin(th)*nr; v[:,2]=AZ+np.cos(th)*nr
    bk=ss(1.75,2.35,np.abs(th)); h=np.maximum(ss(1.515,1.590,y)*(1-bk)+ss(1.500,1.672,y)*bk,(1-ss(.0,.03,s))*(y>1.52)*(1-bk)); n=ss(1.455,1.505,y)*(1-h); nw=np.zeros_like(W); nw[:,H]=h; nw[:,N]=n; nw[:,C]=1-h-n; q=np.maximum(np.where(sk,ss(0,.01,s),0)*(y<1.60),np.where(near&((S>.35)|(y>1.562)),bk,0)*(y<1.70))[:,None]; W=W*(1-q)+nw*q
    # 옷: 옷깃 윗선 아래로 눌러 넣고, 목 안으로 파고들지 않게 한다. 고개를 따라 움직이지 않는다
    cl=near&~sk&(y>1.44)&(y<1.585)&(S<.5)&(r<.13)&(s>.012); t=top(th)-.007; lift=cl&(y>t)&(np.abs(th)>.15); v[lift,1]=t[lift]-.15*np.minimum(y[lift]-t[lift],.03); r2=np.where(cl,np.maximum(np.hypot(v[:,0]-AX,v[:,2]-AZ),loft(th,v[:,1])+.0015),0); on=cl&(np.abs(th)>.5); v[on,0]=AX+np.sin(th[on])*r2[on]; v[on,2]=AZ+np.cos(th[on])*r2[on]
    c2=near&~sk&(S<.5)&(y>1.40)&(y<top(th)+.004)&(s>.012); m=W[c2,H]+W[c2,N]; keep=np.minimum(m,.12); W[c2,H]=0; W[c2,N]=keep; W[c2,C]+=m-keep
    # 겹쳐 접힌 자리를 풀어 고르게 편 다음 다시 곡면에 올린다
    from scipy.sparse import coo_matrix
    e=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); e=np.r_[e,e[:,::-1]]; M=(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),shape=(len(v),len(v))).tocsr()>0).astype(float); deg=np.maximum(np.asarray(M.sum(1)).ravel(),1); g=(np.clip((kk-.35)/.4,0,1)*ss(1.470,1.485,y))[:,None]
    band=(np.where(near&(S>.35),ss(.000,.006,s)*(1-ss(.034,.045,s))*ss(.02,.05,z),0)*(y<1.575))[:,None]
    for _ in range(40): v=v+(M@v/deg[:,None]-v)*band*.6   # 턱 밑
    nape=(near*ss(1.7,2.1,np.abs(th))*ss(1.560,1.580,y)*(1-ss(1.612,1.640,y)))[:,None]
    for _ in range(45): v=v+(M@v/deg[:,None]-v)*nape*.6   # 뒷머리와 목이 만나는 턱
    for _ in range(40):
        v=v+(M@v/deg[:,None]-v)*g*.6; t2,r2=polar(v); R2=loft(t2,v[:,1]); m=r2+(R2-r2)*g[:,0]*np.clip(kk,0,1); v[:,0]=AX+np.sin(t2)*m; v[:,2]=AZ+np.cos(t2)*m
    return v,W,kk
def outer(v,f,S,arm):
    """옛 옷의 바깥 반지름 표(각도 3도, 높이 3mm)"""
    ya=np.arange(1.40,1.575,.003); ta=np.radians(np.arange(-180,180,3)); G=np.zeros((len(ya),len(ta))); k=(S[f].mean(1)<.5)&(arm[f].max(1)<.6); q=f[k]; b=np.random.default_rng(1).dirichlet((1,1,1),60); P=np.concatenate([(v[q]*w[None,:,None]).sum(1) for w in b]); th,r=polar(P); ok=(P[:,1]>1.40)&(P[:,1]<1.572)&(r<.17); i=np.clip(((P[ok,1]-1.40)/.003).round().astype(int),0,len(ya)-1); j=((th[ok]+np.pi)/np.radians(3)).round().astype(int)%len(ta); np.maximum.at(G,(i,j),r[ok]); return ya,ta,G
def collar(tab,names,seg,rect,arc):
    """새 옷깃: 안쪽, 둥근 윗선, 바깥으로 접힌 깃. (점, 삼각형, uv, 무게)"""
    ya,ta,G=tab; A=np.linspace(np.pi,np.radians(11),seg+1)   # 뒤쪽 가운데에서 앞으로
    out=[]
    for side in (1,-1):
        ang=A*side; sec=[]
        for a in ang:
            j=((a+np.pi)/np.radians(3)); idx=(np.arange(int(j)-4,int(j)+6))%len(ta); w=np.exp(-((np.arange(int(j)-4,int(j)+6)-j)/2.)**2); col=G[:,idx]; has=(col>0)*w; prof=np.where(has.sum(1)>.15,(col*w).sum(1)/np.maximum(has.sum(1),1e-6),0); L=loft(np.full(len(ya),a),ya)+.0055; env=np.maximum(prof,L)
            T=top(a); yd=np.arange(T-.003,1.405,-.0015); e=np.interp(yd,ya,env); e=np.maximum.accumulate(e); e=gaussian_filter1d(e,4,mode='nearest'); sec.append((T,yd,e))
        # 각도 쪽으로도 고르게
        E=np.stack([np.interp(np.arange(0,.12,.0015),t[0]-.003-t[1],t[2]) for t in sec]); m=min(11,seg); E=gaussian_filter1d(np.concatenate([E[1:m+1][::-1],E]),seg/18,axis=0,mode='nearest')[m:]
        ring=[]
        for i,a in enumerate(ang):
            T=sec[i][0]; d=np.arange(0,.12,.0015); r=E[i]; rm=r[0]; p=np.stack([r,T-.003-d],1); l=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]; fe=ss(np.radians(11),np.radians(45),abs(a)); LEN=.014+.026*fe; k=np.linspace(0,1,9)[1:]; q=np.stack([np.interp(k*LEN,l,p[:,c]) for c in (0,1)],1); g=np.gradient(q,axis=0); nn=np.stack([-g[:,1],g[:,0]],1); nn/=np.maximum(np.hypot(*nn.T),1e-6)[:,None]; q=q+nn*np.linspace(.0030,.0024,8)[:,None]; hem=q[-1]-nn[-1]*.0045+(q[-1]-q[-2])*.05
            Li=lambda yy:loft(a,yy)+.0022; inn=[(Li(T-.028),T-.028),(Li(T-.016)+.0004,T-.016),(max(Li(T-.007),rm-.0036),T-.007),(rm-.0024,T-.0018)]; rim=[(rm-.0006,T+.0004),(rm+.0016,T-.0004)]
            ring.append(np.array(inn+rim+[tuple(x) for x in q]+[tuple(hem)]))
        out.append(np.stack(ring))
    nr=out[0].shape[1]; V=[];F=[];UV=[]; Wt=[]
    for side,R in zip((1,-1),out):
        ang=A*side; base=sum(len(x) for x in V); P=np.stack([AX+np.sin(ang)[:,None]*R[...,0],R[...,1],AZ+np.cos(ang)[:,None]*R[...,0]],-1); V.append(P.reshape(-1,3)); sl=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[:,6],axis=0),axis=1))]; vl=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[len(A)//3],axis=0),axis=1))]
        U=np.stack([np.broadcast_to(rect[0]+side*sl[:,None]*arc,P.shape[:2]),np.broadcast_to(rect[1]+vl[None]*arc,P.shape[:2])],-1).reshape(-1,2); U[:,0]=np.maximum(U[:,0],2*140/2048-U[:,0])   # 등판 그림의 왼쪽 끝을 넘으면 접어서 되돌아온다
        for i in range(len(A)-1):
            for j in range(nr-1):
                a0,b0,c0,d0=i*nr+j,(i+1)*nr+j,(i+1)*nr+j+1,i*nr+j+1
                for t in ((a0,b0,c0),(a0,c0,d0)): t=t if side<0 else t[::-1]; F.append([base+x for x in t]); UV.append([U[x] for x in t])
    V=np.concatenate(V); W=np.zeros((len(V),len(names))); W[:,names.index('Chest')]=.9; W[:,names.index('Neck')]=.1; return V,np.array(F),np.array(UV),W

def mirror(v,f,uv,W,S,s,arm,names):
    """얼굴, 머리, 목의 한쪽(x>AX)을 거울처럼 복사해 다른 쪽을 바꾼다. 모양도 그림도 좌우가 똑같아진다"""
    CUT=1.507; th,r=polar(v); y=v[:,1]; hd=(arm<.3)&(r<.17)&((y>1.562)|((s<.012)&(v[:,2]>.03))|((S>.35)&((r<loft(th,y)+.012)|(v[:,2]>.05)))); a=hd[f].all(1); top_=v[f][:,:,1].max(1)>CUT; mv=a&top_
    A=np.concatenate([v[f[mv]],uv[mv],W[f[mv]]],2); junk=(v[f][:,:,1].mean(1)>1.515)&(((y-top(th))[f].mean(1)>-.022)|((y-top(th))[f].max(1)>-.010))&((r-loft(th,y))[f].mean(1)<.016)&(arm[f].max(1)<.3)&(np.abs(th)[f].mean(1)>.7); rest=~mv&~junk   # 목과 옷깃 사이에 남은 옛 조각은 버린다
    def clip(T,d):   # d>=0 쪽만 남긴다
        o=[]
        for t,e in zip(T,d):
            if (e>=0).all(): o.append(t); continue
            if (e<=0).all(): continue
            q=[]
            for i in range(3):
                j=(i+1)%3
                if e[i]>=0: q.append(t[i])
                if (e[i]>0)!=(e[j]>0) and e[i]!=e[j]: u=e[i]/(e[i]-e[j]); q.append(t[i]+(t[j]-t[i])*u)
            o+= [np.stack([q[0],q[i],q[i+1]]) for i in range(1,len(q)-1)]
        return np.array(o)
    low=clip(A,CUT-A[...,1]); up=clip(A,A[...,1]-CUT+.0015); half=clip(up,up[...,0]-AX); half[np.abs(half[...,0]-AX)<2e-5,0]=AX; half[...,5:]*=[[[0 if ('arm' in n.lower() or 'Hand' in n) else 1 for n in names]]]; half[...,5:]/=half[...,5:].sum(-1,keepdims=True)
    m=half[:,::-1].copy(); m[...,0]=2*AX-m[...,0]; N=np.concatenate([low,half,m]); area=np.linalg.norm(np.cross(N[:,1,:3]-N[:,0,:3],N[:,2,:3]-N[:,0,:3]),axis=1); N=N[area>1e-11]
    P=N.reshape(-1,N.shape[2]); key,idx,inv=np.unique(np.round(P[:,:3],6),axis=0,return_index=True,return_inverse=True); k=len(v); V=np.r_[v,P[idx,:3]]; F=np.r_[f[rest],inv.reshape(-1,3)+k]; Wn=np.r_[W,P[idx,5:]]; use,nf=np.unique(F,return_inverse=True); print('거울',mv.sum(),'->',len(N),'버림',junk.sum()); return V[use],nf.reshape(-1,3),np.r_[uv[rest],P[:,3:5].reshape(-1,3,2)],Wn[use]

def sleeve(v,f,uv,S,names,nt,ny):
    """옷깃 안쪽까지 이어지는 속 목. 겉의 목보다 조금 안쪽에 있어 틈이 있어도 살이 보인다"""
    a=np.linspace(.75,2*np.pi-.75,nt+1); q=np.linspace(0,1,ny+1); A,Q=np.meshgrid(a,q,indexing='ij'); A2=np.where(A>np.pi,A-2*np.pi,A); lo=top(A2)-.045; Y=lo+(1.578-lo)*Q; R=loft(A2,Y)-.00018; V=np.stack([AX+np.sin(A2)*R,Y,AZ+np.cos(A2)*R],-1).reshape(-1,3); F=[]
    for i in range(nt):
        for j in range(ny): a0,b0=i*(ny+1)+j,(i+1)*(ny+1)+j; F+=[(a0,a0+1,b0+1),(a0,b0+1,b0)]
    F=np.array(F); n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); c=V[F].mean(1); out=(n*(c-np.array([AX,0,AZ])*[1,0,1]-c*[0,1,0])).sum(1); F[out>0]=F[out>0][:,::-1]   # 이 모델은 안쪽으로 감는 순서가 겉면이다
    # 그림의 빈 자리(PX, PY)를 속 목 전용으로 쓴다. 뒤쪽 가운데에서 양옆으로 같은 그림. 색은 patch가 칠한다
    U=np.stack([(PX+8+(Y-PY0)*PK)/2048,1-(PY+8+(np.pi-np.abs(A2))*.055*PK)/2048],-1).reshape(-1,2); UV=U[F]
    th=A2.ravel(); y=V[:,1]; bk=ss(1.75,2.35,np.abs(th)); h=ss(1.515,1.590,y)*(1-bk)+ss(1.500,1.672,y)*bk; m=ss(1.455,1.505,y)*(1-h); W=np.zeros((len(V),len(names))); W[:,names.index('Head')]=h; W[:,names.index('Neck')]=m; W[:,names.index('Chest')]=1-h-m; return V,F,UV,W

PX,PY,PW,PH=145,1300,122,142; PY0=.0+1.455; PK=.444*2048*.95
def patch(res,p,col,ok,seed=5):
    """속 목 그림: 같은 각도와 높이에 있는 겉 목의 색을 이어 칠한다. p 자리, col 색, ok 목 살인 곳"""
    th,r=polar(p); y=p[:,1]; m=ok&(p[:,0]>AX)&(np.abs(r-loft(th,y))<.0012)&(y>1.550)&(y<1.604)&(np.abs(th)>.7); q=np.abs(th[m]); gi=np.clip((q/np.radians(3)).astype(int),0,60); gj=np.clip(((y[m]-1.54)/.002).astype(int),0,34)
    A=np.zeros((35,61,3)); W=np.zeros((35,61)); np.add.at(A,(gj,gi),col[m]); np.add.at(W,(gj,gi),1); num=0; den=0
    for a,w in ((1.2,1.),(3,.02),(8,.0004),(20,1e-6)): num=num+w*np.stack([gaussian_filter(A[...,c],a,mode='nearest') for c in range(3)],-1); den=den+w*gaussian_filter(W,a,mode='nearest')
    L=num/den[...,None]; from scipy.ndimage import map_coordinates as mc
    j,i=np.mgrid[0:PH,0:PW]; Y=PY0+(i-7.5)/PK; T=np.pi-(j-7.5)/(.055*PK); at=lambda G,t,h:np.stack([mc(G[...,c],[np.clip((h-1.54)/.002-.5,0,34),np.clip(t/np.radians(3)-.5,0,60)],order=1,mode='nearest') for c in range(3)],-1)
    d=(col[m]-at(L,q,y[m])).mean(1); n=gaussian_filter(np.random.default_rng(seed).normal(0,1,(PH,PW)),.9); n*=min(d.std(),.02)/n.std(); res[PY:PY+PH,PX:PX+PW]=np.clip(at(L,T,Y)+n[...,None],0,1); print('속 목',m.sum(),d.std().round(4)); return n
