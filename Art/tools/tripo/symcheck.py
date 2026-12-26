import sys,numpy as np; from scipy.spatial import cKDTree
def rep(p,CX=.018):
    d=np.load(p); names=[str(x) for x in d['names']]; v,f,w=d['v0'],d['f0'],d['w0']; h=w[:,names.index('Head')]; P=[]; k=(h[f].min(1)>.5)&(v[f][:,:,1].min(1)>1.535); q=f[k]; b=np.random.default_rng(0).dirichlet((1,1,1),40); P=np.concatenate([(v[q]*x[None,:,None]).sum(1) for x in b]); t=cKDTree(P); M=P*np.array([-1,1,1])+np.array([2*CX,0,0]); e=t.query(M)[0]*1000
    for n,a,c in (('턱',1.535,1.575),('입',1.565,1.595),('뺨과 코',1.595,1.64),('눈',1.64,1.68),('이마',1.68,1.74)):
        s=(P[:,1]>a)&(P[:,1]<c)&(P[:,2]>.05); print(f'{n}: 평균 {e[s].mean():.2f} mm, 큰 쪽(95%) {np.percentile(e[s],95):.2f}',end=' | ')
    print()
    x=v[:,0]-CX
    for Y in (1.54,1.548,1.556,1.565,1.575,1.585): s=(abs(v[:,1]-Y)<.003)&(h>.5)&(v[:,2]>.03); print(Y,'왼 %.1f 오른 %.1f'%(-x[s].min()*1000,x[s].max()*1000),end='; ')
    s=(v[:,1]<1.545)&(h>.5)&(v[:,2]>.11); print('\n턱끝 x %.2f mm'%(1000*x[s][np.argmax(v[s,2])]))
for p in sys.argv[1:]: print(p); rep(p)
