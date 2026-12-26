"""철모를 벗은 사람: 전에 다듬어 둔 맨머리 몸과 얼굴을 새 병사의 머리 자리에 바로 세운다"""
import sys,numpy as np; from PIL import Image
D,OUT=sys.argv[1:3]; N=2048; J={a:b.astype(float) for a,b in np.load(D+'/../pv/cache/joints.npz').items()}; hj=J['head']
x,y,z=np.radians([8,3,6]); R=np.array([[np.cos(y),0,np.sin(y)],[0,1,0],[-np.sin(y),0,np.cos(y)]])@np.array([[1,0,0],[0,np.cos(x),-np.sin(x)],[0,np.sin(x),np.cos(x)]])@np.array([[np.cos(z),-np.sin(z),0],[np.sin(z),np.cos(z),0],[0,0,1]])
an=np.radians(6.5); Q=np.array([[1,0,0],[0,np.cos(an),-np.sin(an)],[0,np.sin(an),np.cos(an)]]); e0=np.array([0,1.648,.10])
for n,src in dict(ManHeroHome='Sejin',ManOhHome='ManOh').items():
    im=np.asarray(Image.open(f'{D}/../old/m/{src}_Color.png').convert('RGB').resize((N,N),Image.LANCZOS)).astype(np.float32)/255; r,g,b=im[...,0],im[...,1],im[...,2]; sk=np.clip(np.clip((r-b-.08)/.08,0,1)*np.clip((r-g-.03)/.05,0,1)*np.clip((r-.25)/.15,0,1),0,1)[...,None]; im=im*(1-sk)+np.clip(im*np.array([1.04,1.05,1.04]),0,1)*sk; Image.fromarray((im*255+.5).astype(np.uint8)).save(f'{OUT}/{n}_Color.png'); out={}
    for i in range(3):
        e=np.load(f'{D}/home_{src}{i}.npz'); names=[str(a) for a in e['names']]; v=e['v']; b_=np.clip(e['w'][:,names.index('Head')]+.5*e['w'][:,names.index('Neck')],0,1)[:,None]; nv=(((v-hj)@R+np.array([0,1.54,0])-e0)@Q.T)*np.array([1.0,1.03,1.0])+np.array([.018,1.6547,.138]); out.update({f'v{i}':v*(1-b_)+nv*b_,f'f{i}':e['f'],f'uv{i}':e['uv'],f'w{i}':e['w']})
    np.savez(f'{D}/p_{n}.npz',names=names,**out)
for a in ('Normal','Mask'): Image.open(f'{D}/../old/m/Sejin_{a}.png').resize((N,N),Image.LANCZOS).save(f'{OUT}/Home_{a}.png')
