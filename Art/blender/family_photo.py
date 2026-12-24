import sys
from PIL import Image, ImageDraw, ImageFont, ImageEnhance, ImageFilter
import numpy as np
a=Image.open(sys.argv[1]).convert('RGB').crop((186,54,762,480)).resize((2048,1514),Image.LANCZOS).filter(ImageFilter.UnsharpMask(3,60,2))
x=np.asarray(a).astype(np.float32)/255; r=np.random.default_rng(3); h,w,_=x.shape; x=x**.92; x=.045+x*.93; x*=np.array([1.02,1.0,.95]); yy,xx=np.mgrid[0:h,0:w]; v=1-.22*(((xx/w-.5)**2+(yy/h-.5)**2)*2); x=x*v[...,None]+r.normal(0,.012,(h,w,1))
o=Image.new('RGB',(2048,1600),(236,231,220)); p=Image.fromarray((np.clip(x,0,1)*255).astype(np.uint8)).resize((1936,1431),Image.LANCZOS); o.paste(p.crop((0,0,1936,1400)),(56,56)); d=ImageDraw.Draw(o); f=ImageFont.truetype(sys.argv[2],118); d.text((1960,1520),"수료식 날. 지은이가 찍음",font=f,fill=(52,58,92),anchor="rm"); o.save(sys.argv[3]); print(o.size)
