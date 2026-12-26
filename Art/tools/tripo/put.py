import sys,os,shutil; from PIL import Image
D,G=sys.argv[1:]; O=D+'/out'; T=G+'/Art/Textures'; M=G+'/Art/Models'; n=0
for f in sorted(os.listdir(O)):
    p=f'{O}/{f}'
    if f.endswith('.fbx'): shutil.copy(p,f'{M}/{f}')
    elif f.endswith('_Color.png'):
        b=f[:-4]; Image.open(p).save(f'{T}/{b}.jpg',quality=93,subsampling=0); n+=os.path.getsize(f'{T}/{b}.jpg')
        if os.path.exists(f'{T}/{b}.png'): os.remove(f'{T}/{b}.png')
        if os.path.exists(f'{T}/{b}.png.meta'): os.replace(f'{T}/{b}.png.meta',f'{T}/{b}.jpg.meta')
    elif f.endswith('.png'): shutil.copy(p,f'{T}/{f}')
for f in os.listdir(D+'/far'): shutil.copy(f'{D}/far/{f}',f'{G}/War/Models/{f}')
for f in ('ManMom.fbx','Arms.fbx'): shutil.copy(f'{D}/../old/m/{f}',f'{M}/{f}')
for f in ('ManMom_Color','ManMom_Normal','Arms_Color','Arms_Normal','Arms_Mask'): shutil.copy(f'{D}/../old/m/{f}.png',f'{T}/{f}.png')
shutil.copy(D+'/PhoneGrip.bytes',G+'/Resources/PhoneGrip.bytes'); print('색 그림',n//2**20,'MB')
