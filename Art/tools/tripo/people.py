"""사람마다: 얼굴 바꾸기, 색, 총 겨눈 자세, 손, 체격 → p_이름.npz, 이름_Color.png"""
import sys,time,json,numpy as np; D,OUT,*who=sys.argv[1:]; sys.path.insert(0,D); from common import *; from cast import CAST
from PIL import Image; from scipy.spatial import cKDTree; from scipy.ndimage import gaussian_filter; from scipy.sparse import coo_matrix,diags
exec(open(D+'/../gen/pose.py',encoding='utf-8').read().split('if __name__')[0].replace('from fig import PX, W, FLOOR',''))
code=open(D+'/../faces.py',encoding='utf-8').read(); G0={}; exec('import numpy as np\n'+code[code.index('def warp'):code.index('def paint')],G0)
FP={'a':dict(cx=-.0043,eye=.0203,ez=.9133,bz=.9228,nz=.8936,mz=.8713,chin=.846,lo=.836,hi=.9285),'b':dict(cx=-.0008,eye=.0220,ez=.9099,bz=.9205,nz=.8807,mz=.8659,chin=.845,lo=.842,hi=.9335)}
step=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x)-a)/(b-a),0,1)); N=2048; J={a:b.astype(float) for a,b in np.load(D+'/../pv/cache/joints.npz').items()}
def skinny(c): r,g,b=c[...,0],c[...,1],c[...,2]; return np.clip((r-b-.10)/.10,0,1)*np.clip((r-g-.035)/.05,0,1)*np.clip((r-.22)/.12,0,1)
T={}
def team(k):
    """얼굴에 쓰는 값: 좌우를 맞춘 색과 모양"""
    B=dict(np.load(f'{D}/{k}_base.npz')); P=FP[k]; cx=P['cx']; tex=B['col'].astype(np.float32)/255; pos=B['pos']; ok=np.isfinite(pos[...,0]); s=np.zeros((N,N,3)); s[ok]=fromM(pos[ok],k)
    face=lambda p:(np.abs(p[...,0]-cx)<.046)&(p[...,2]>P['lo'])&(p[...,2]<P['hi'])&(p[...,1]<-.02)
    ok&=face(s); iy,ix=np.where(ok); tp=s[iy,ix]; tc=tex[iy,ix]; v=fromM(B['v'],k); sk=skinny(tc); inner=np.exp(-(((np.abs(tp[:,0]-cx))/.0375)**10))*np.clip((tp[:,2]-(P['mz']-.011))/.004,0,1)*np.clip((P['hi']-.0015-tp[:,2])/.003,0,1); sk=np.maximum(sk,inner)
    kt=cKDTree(tp); dv,iv=kt.query(v,k=24,distance_upper_bound=.006); good=np.isfinite(dv); w=np.where(good,1/(dv+2e-4),0); vs=(w*sk[np.where(good,iv,0)]).sum(1)/np.maximum(w.sum(1),1e-9); vs[~good.any(1)]=0; vs*=face(v)
    mir=lambda p:np.stack([2*cx-p[:,0],p[:,1],p[:,2]],1); fv=np.where(vs>.02)[0]; t2=cKDTree(tp[:,[0,2]])
    def surf(p): dd,ii=t2.query(p[:,[0,2]],k=12); w=1/(dd+1e-4); return (w*tp[ii,1]).sum(1)/w.sum(1)
    v[fv,1]+=np.clip((surf(mir(v[fv]))-surf(v[fv]))*.5,-.003,.003)*vs[fv]
    side=np.clip((tp[:,0]-cx)/.0016*.5+.5,0,1); side=side if k=='a' else 1-side; dd,im=kt.query(mir(tp),k=4); near=dd[:,0]<.006; ww=1/(dd+1e-4); ww/=ww.sum(1,keepdims=True); mc=(tc[im]*ww[...,None]).sum(1); mw=(1-side)*near*np.minimum(sk,sk[im[:,0]]); tc=tc*(1-mw[:,None])+mc*mw[:,None]
    return dict(B=B,P=P,tex=tex,iy=iy,ix=ix,tp=tp,tc=tc,sk=sk,vs=vs,v=v,cx=cx)
def paint(t,p):
    g=p['face']; P=t['P']; tp=t['tp']; sk=t['sk']; tc=t['tc']; iy,ix=t['iy'],t['ix']; o=tc.copy(); x=tp[:,0]-t['cx']; ax=np.abs(x); z=tp[:,2]; k=(sk*np.clip(skinny(tc)*1.6,0,1))[:,None]; tone=np.array(g.get('tone',(1,1,1))); o=o*(1-k)+o*tone*k
    def flat(m,amt):
        # 얼굴은 여러 조각으로 나뉘어 있을 수 있어 자리(3차원)로 둘레의 살색을 구한다
        nonlocal o; gx=np.clip(((x+.05)/.1*200).astype(int),0,199); gz=np.clip(((z-.83)/.11*220).astype(int),0,219); S=np.zeros((220,200,3)); Wt=np.zeros((220,200)); wgt=sk*skinny(o); [np.add.at(S[...,i],(gz,gx),o[:,i]*wgt) for i in range(3)]; np.add.at(Wt,(gz,gx),wgt); S=np.stack([gaussian_filter(S[...,i],6) for i in range(3)],-1)/np.maximum(gaussian_filter(Wt,6),1e-3)[...,None]; a=(m*amt)[:,None]; o=o*(1-a)+S[gz,gx]*a
    if g.get('clean'): flat(np.exp(-((ax-.030)/.011)**2-((z-(P['nz']+.006))/.012)**2)*sk,g['clean'])
    if t['k']=='a': flat(np.exp(-((ax-.0205)/.0030)**2-((z-.8929)/.0030)**2)*sk,1.)
    else: flat(np.exp(-((z-.9345)/.0042)**4)*sk,.85)
    if t['k']=='b': flat(np.exp(-((ax-.026)/.012)**2-((z-(P['nz']+.012))/.010)**2)*sk,.55); flat(np.exp(-(ax/.004)**2-((z-(P['ez']-.006))/.004)**2)*sk,.8)
    if g.get('beard'):
        m=np.clip(np.exp(-((z-P['mz']+.013)/.010)**2)+np.exp(-((ax-.004)/.013)**2-((z-P['mz']-.0085)/.0032)**2)+np.exp(-((ax-.034)/.008)**2-((z-P['mz']+.004)/.016)**2)*.8,0,1)*k[:,0]; m*=1-np.exp(-(ax/.013)**4-((z-P['mz'])/.0045)**4); a=(m*g['beard']*(.75+.5*np.random.default_rng(1).random(len(m))))[:,None]; o=o*(1-a)+np.array([.15,.13,.125])*a
    if g.get('lipc'): m=np.exp(-(ax/.0135)**4-((z-P['mz'])/.0042)**4)*k[:,0]; o*=1+(np.array(g['lipc'])-1)*m[:,None]
    if g.get('age'): m=(np.exp(-((ax-.0165-(P['nz']-z)*.45)/.0030)**2)*np.exp(-((z-(P['nz']+P['mz'])/2-.001)/.0065)**2)+np.exp(-((z-P['ez']+.0075+(ax-P['eye'])**2*9)/.0022)**2)*np.exp(-((ax-P['eye'])/.008)**2)*.8)*k[:,0]; o*=1-.17*g['age']*m[:,None]
    if p.get('scar'): m=np.exp(-((x-.028-(z-P['nz']-.006)*.5)/.0011)**2-((z-P['nz']-.006)/.0075)**4)*k[:,0]; o=o*(1-m[:,None]*.55)+np.array([.62,.36,.30])*m[:,None]*.55
    T=t['tex'].copy(); cloth=np.array(p.get('cloth',(1,1,1)))*np.array({'a':(.74,.755,.70),'b':(.94,.95,.95)}[p['k']]); s=skinny(T)[...,None]*0; pos=t['B']['pos']; body=np.ones((N,N,1)); T=T*(cloth*body); T[-60:,:60]=t['tex'][-60:,:60]; keep=np.isfinite(pos[...,0]); kk=skinny(t['tex'])*keep*(np.nan_to_num(pos[...,1])>1.45)*(np.abs(np.nan_to_num(pos[...,0]))<.13); T=T*(1-kk[...,None])+t['tex']*(1-(1-tone))*{'a':.82,'b':.90}[p['k']]*kk[...,None]
    e=(sk*np.clip((z-P['lo'])/.004,0,1))[:,None]; T[iy,ix]=np.clip(T[iy,ix]*(1-e)+o*e,0,1); return np.clip(T,0,1)
def body(t,p):
    k=t['k']; B=t['B']; g=p['face']; A=joints(k); names=[str(a) for a in B['names']]; I={a:i for i,a in enumerate(names)}; w=B['w']; f=B['f']; wide=p.get('wide',1)
    g=dict(g); g['mouthz']=g.get('mouthz',0)*.4+(1.5763/SC[k]-FP[k]['mz']); G0.update(cx=t['cx'],P=t['P']); v=toM(G0['warp'](t['v'],g,t['vs']),k)
    # 얼굴 폭은 체격을 조금 따라간다 (철모까지 함께)
    TT=transforms(A,J,dict(Chest=np.eye(3),Hips=np.eye(3),Head=np.eye(3),FootR=np.eye(3),FootL=np.eye(3))); yaw=spin([0,1,0],np.radians(13)); half=spin([0,1,0],np.radians(5))
    for a in names:
        M,_=TT[a]; h=A[ENDS[a][0]]; d=unit(A[ENDS[a][1]]-h); q=1 if a[:4] in('Head','Neck','Hand','Foot') else wide; q=q if a not in('Hips',) else .4+.6*q
        if a=='Chest': M=yaw@np.diag([wide,1,.5+.5*wide])
        elif a=='Spine': M=half@np.diag([wide,1,.5+.5*wide])*1.0
        elif a=='Hips': M=np.diag([q,1,.5+.5*q])
        elif a=='Head': hw=.72+.28*min(wide,1.05); M=np.diag([hw,1,.4+.6*hw])
        elif q!=1: M=M@(np.outer(d,d)+q**.8*(np.eye(3)-np.outer(d,d)))
        TT[a]=(M,J[ENDS[a][0]]-M@h)
    # 몸통은 관절 사이 길이를 맞춘다
    M,_=TT['Head']; e=np.array([-0.0,1.6547,0]); TT['Head']=(M,np.array([.018,1.6547-1.6547*1,J['head'][2]-(M@A['head'])[2]]))
    q=dqs(v,w,TT,names); e=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); M=coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(len(v),len(v))).tocsr(); M.data[:]=1; M=diags(1/np.maximum(np.asarray(M.sum(1)).ravel(),1))@M; sa,sb=v,q
    for _ in range(10): sa=.5*sa+.5*(M@sa); sb=.5*sb+.5*(M@sb)
    R=[]
    for a in names: u,_,vt=np.linalg.svd(TT[a][0]); R.append(u@np.diag([1,1,np.sign(np.linalg.det(u@vt))])@vt)
    big=np.einsum('vb,bij->vij',w,np.array(R)); u,_,vt=np.linalg.svd(big); m=sb+np.einsum('vij,vj->vi',u@vt,v-sa); K=step(.97,.78,w.max(1))[:,None]*(v[:,1]<1.50)[:,None]; K=np.maximum(K,M@K); q=q*(1-K)+m*K; return q,w,names,f,A,TT
def run(n):
    t0=time.time(); p=CAST[n]; k=p['k']
    if k not in T: T[k]=team(k); T[k]['k']=k
    t=T[k]; im=paint(t,p); Image.fromarray((im*255+.5).astype(np.uint8)).save(f'{OUT}/{n}_Color.png'); q,w,names,f,A,TT=body(t,p); H=np.load(f'{D}/{k}_hands.npz'); U=np.load(f'{D}/{k}_low.npz'); V=[q]; Ws=[w]; Fs=[f]; UV=[t['B']['uv']]; c=len(q)
    for S in 'RL':
        h=H['v'+S]; b=unit(J['fore'+S]-J['hand'+S]); j=J['hand'+S]; h=j+(h-j)*(1.04 if p.get('wide',1)>.88 else .93); s=step(.055,.005,(h-j)@b); wh=np.zeros((len(h),len(names))); wh[:,names.index('Hand'+S)]=s; wh[:,names.index('Forearm'+S)]=1-s; V.append(h); Ws.append(wh); Fs.append(H['f'+S]+c); UV.append(U['uv'+S]); c+=len(h)
    if p.get('hair'):
        # 철모 아래 뒤통수의 묶은 머리 (어두운 칸 하나를 쓴다)
        head=J['head']; at=np.array([.018,1.585,-.115]); pts=[(0,.035,.030,.030),(0,.012,-.004,.034),(0,-.012,-.010,.026)] if p['hair']=='bun' else [(0,.045,.035,.022),(0,.020,-.018,.027),(0,-.035,-.045,.025),(0,-.095,-.050,.018),(0,-.140,-.040,.006)]; pts=[tuple(np.interp(q_,np.linspace(0,1,len(pts)),[p_[j_] for p_ in pts]) for j_ in range(4)) for q_ in np.linspace(0,1,9)]; ring=[at+np.array([a*0+r*np.cos(x),b,z_+r*.85*np.sin(x)]) for a,b,z_,r in pts for x in np.linspace(0,2*np.pi,12,endpoint=False)]; m=len(pts); hf=[[i*12+j,i*12+(j+1)%12,(i+1)*12+(j+1)%12] for i in range(m-1) for j in range(12)]+[[i*12+j,(i+1)*12+(j+1)%12,(i+1)*12+j] for i in range(m-1) for j in range(12)]+[[(m-1)*12,(m-1)*12+j,(m-1)*12+j+1] for j in range(1,11)]
        hv=np.array(ring); hf=np.array(hf); hw=np.zeros((len(hv),len(names))); hw[:,names.index('Head')]=1; V.append(hv); Ws.append(hw); Fs.append(hf+c); UV.append(np.full((len(hf),3,2),.012)); c+=len(hv)
    V=np.concatenate(V); np.savez(f'{D}/p_{n}.npz',v=V,w=np.concatenate(Ws),f=np.concatenate(Fs),uv=np.concatenate(UV),names=names,tall=p.get('tall',1),pack=p.get('pack',''),k=k); print('P',n,'키',V[:,1].max().round(3),'발',V[:,1].min().round(3),round(time.time()-t0,1),flush=True)
[run(n) for n in (who or CAST)]
