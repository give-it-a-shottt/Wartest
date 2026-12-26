import numpy as np, neck as K
from PIL import Image,ImageDraw
for n in ('ManHeroHome','ManOhHome'):
    im=np.asarray(Image.open(f'out/{n}_Color.png').convert('RGB')).astype(int); d=np.load(f'q_{n}.npz'); U=Image.new('L',(2048,2048)); g=ImageDraw.Draw(U); v,f,uv=d['v0'],d['f0'],d['uv0'].reshape(-1,3,2); c=v[f].mean(1); t,r=K.polar(c); mid=uv.mean(1); xy=np.c_[mid[:,0]*2048,(1-mid[:,1])*2048].astype(int).clip(0,2047); col=im[xy[:,1],xy[:,0]]; ins=(xy[:,0]>=K.PX)&(xy[:,0]<K.PX+K.PW)&(xy[:,1]>=K.PY)&(xy[:,1]<K.PY+K.PH)
    print(n,'속목 조각',ins.sum(),'다른 조각이 쓰나',(np.abs(r-K.loft(t,c[:,1]))[ins]>.001).sum())
    for a in (90,110,130,150,175):
        q=np.abs(np.abs(np.degrees(t))-a)<8; h=(c[:,1]>1.553)&(c[:,1]<1.580); print(a,'속',col[q&h&ins].mean(0).round(),'겉',np.median(col[q&h&~ins&(np.abs(r-K.loft(t,c[:,1]))<.001)],0))
