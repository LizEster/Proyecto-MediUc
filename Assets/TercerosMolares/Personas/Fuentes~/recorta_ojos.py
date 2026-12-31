# tira de ojos (25, 50, 75 y 100 % cerrados + mapa del globo ocular) y relieve para la malla
from PIL import Image,ImageFilter
import numpy as np
P='/private/tmp/claude-501/s/631256624877/scratchpad/humano/placas/'; D='/private/tmp/claude-501/s/631256624877/scratchpad/prueba/Assets/TercerosMolares/Personas/'
O=(970,370,1430,530); w,h=O[2]-O[0],O[3]-O[1]
for q,n in (('camila','Camila'),('diego','Diego')):
    base=np.asarray(Image.open(P+q+'_cerrada.png').convert('RGB')).astype(int); fin=np.asarray(Image.open(P+q+'_parpadeo.png').convert('RGB')).astype(int)
    ys,xs=np.nonzero(abs(base-fin).max(2)>14); print(n,'cambia en',np.percentile(xs,[.5,99.5]),np.percentile(ys,[.5,99.5]))
    a=Image.new('RGB',(w,h*5))
    for i,e in enumerate(('ojo25','ojo50','ojo75','parpadeo')): a.paste(Image.open(P+f'{q}_{e}.png').convert('RGB').crop(O),(0,h*i))
    r=np.asarray(Image.open(P+q+'_relieve.png').convert('RGB')).copy()
    m=Image.fromarray(np.where(r[...,2]>128,255,0).astype('uint8')); m=m.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(2.5)); m=m.point(lambda v:max(0,min(255,int((v-110)*255/145)))); a.paste(m.crop(O).convert('RGB'),(0,h*4))
    a.save(D+n+' parpadeo.jpg',quality=94,subsampling=0)
    R,G=[Image.fromarray(r[...,k]) for k in (0,1)]; cu=Image.fromarray(np.where(r[...,0]+r[...,1]>0,255,0).astype('uint8'))
    out=[]
    for c in (R,G,cu): out.append(c.filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.GaussianBlur(6)).resize((600,260),Image.BOX))
    Image.merge('RGB',out).save(D+'Fuentes~/'+n+' relieve.png')
