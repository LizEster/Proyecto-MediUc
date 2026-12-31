# junta las tarjetas: 256 x 256, centradas
from PIL import Image,ImageDraw,ImageFilter
import numpy as np,random
S='/private/tmp/claude-501/s/631256624877/scratchpad/'; T=S+'rb/tarj/'; D=S+'prueba/Assets/TercerosMolares/Personas/Ingreso/'
def pon(im,n):
    im=im.crop(im.split()[3].point(lambda v:255 if v>12 else 0).getbbox()); k=236/max(im.size); im=im.resize((round(im.width*k),round(im.height*k)),Image.LANCZOS)
    o=Image.new('RGBA',(256,256)); o.paste(im,((256-im.width)//2,(256-im.height)//2)); o.save(D+'tarjeta_'+n+'.png')
A=lambda n:Image.open(T+n+'.png').convert('RGBA')
for a,n in (('bata','bata'),('gorro','gorro'),('lentes','lentes'),('mascarilla','mascarilla'),('p_bata','paciente_bata'),('p_cubrecalzado','cubrecalzado'),('p_gorro','paciente_gorro')): pon(A(a),n)
def par(izq): # dos manos juntas
    b=izq.crop(izq.split()[3].getbbox()); o=Image.new('RGBA',(b.width*2+int(b.width*.10),b.height)); o.paste(b,(0,0)); o.paste(b.transpose(Image.FLIP_LEFT_RIGHT),(o.width-b.width,0)); return o
g=A('guantes'); pon(par(g.crop((0,0,256,512)).resize((1024,2048),Image.LANCZOS)),'guantes')
a=np.asarray(A('lavado')).astype(int).copy(); R,G,B=a[...,0],a[...,1],a[...,2]
piel=(R>G+12); al=Image.fromarray(np.where(piel,a[...,3],0).astype('uint8')).filter(ImageFilter.MedianFilter(9)); h=np.asarray(al).copy(); h[:,:130]=0
from PIL import ImageOps
im=A('lavado'); im.putalpha(Image.fromarray(h).filter(ImageFilter.GaussianBlur(.8))); m=par(im).transpose(Image.FLIP_LEFT_RIGHT); b=par(im)
random.seed(7); K=3; L=Image.new('RGBA',(b.width*K,b.height*K)); d=ImageDraw.Draw(L); p=b.split()[3].load(); n=0
while n<64:
    x,y=random.uniform(0,b.width-1),random.gauss(b.height*.50,b.height*.17); r=random.uniform(9,28)
    if not(r<x<b.width-r and b.height*.22<y<b.height-r) or p[int(x),int(y)]<200: continue
    n+=1
    def e(u,v,q,c): d.ellipse([(u-q)*K,(v-q)*K,(u+q)*K,(v+q)*K],fill=c)
    e(x,y,r,(190,222,236,235)); e(x-r*.07,y-r*.07,r*.86,(244,251,255,245)); e(x-r*.35,y-r*.38,r*.24,(255,255,255,255))
pon(Image.alpha_composite(b,L.resize(b.size,Image.LANCZOS)),'lavado')
pon(Image.open(D+'sillon.png').convert('RGBA'),'sillon')
