from PIL import Image,ImageFilter,ImageDraw,ImageChops
import os
P='/private/tmp/claude-501/s/631256624877/scratchpad/humano/placas/'; D='/private/tmp/claude-501/s/631256624877/scratchpad/prueba/Assets/TercerosMolares/Personas/'; os.makedirs(D,exist_ok=True)
Z=(880,380,1540,1040)
for q,n in (('camila','Camila'),('diego','Diego')):
    b=Image.open(P+q+'_cerrada.png').convert('RGB'); b.save(D+n+'.jpg',quality=94,subsampling=0)
    for e in ('abierta','inflada','parpadeo'):
        im=Image.open(P+f'{q}_{e}.png').convert('RGB')
        if (q,e)==('diego','abierta'):
            # mancha roja bajo el labio: se tapa con la piel de más abajo
            import numpy as np
            a=np.asarray(im).astype(int); m=(a[...,0]-a[...,1]>95)&(a[...,2]<90); m[:700]=0; m[:, :1120]=0; m[:,1280:]=0; ys,xs=np.nonzero(m); print('rojos',len(ys))
            from collections import Counter
            f=[y for y in ys if (y>ys.min())]; 
            lo=[(y,x) for y,x in zip(ys,xs) if not m[max(0,y-40):y-12, x].any() or True]
            yy=max(ys); x0,x1=min(x for y,x in zip(ys,xs) if y>yy-5),max(x for y,x in zip(ys,xs) if y>yy-5); print(yy,x0,x1)
            c=(x0-8,yy-9,x1+8,yy+6); pz=im.crop((c[0],c[1]+18,c[2],c[3]+18)); mk=Image.new('L',pz.size,0); ImageDraw.Draw(mk).ellipse((2,2,pz.width-3,pz.height-3),fill=255); im.paste(pz,c[:2],mk.filter(ImageFilter.GaussianBlur(2)))
        im.crop(Z).save(D+f'{n} {e}.jpg',quality=94,subsampling=0)
    Image.open(P+q+'_mascara.png').convert('L').crop(Z).resize((256,256),Image.LANCZOS).save(D+n+' piel.png')
os.system(f'du -sh "{D}"')
