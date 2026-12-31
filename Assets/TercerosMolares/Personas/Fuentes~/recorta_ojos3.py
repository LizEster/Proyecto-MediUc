# ojo completo que se mueve detrás de los párpados, y mapas de movimiento de la cara
# franjas: 0 abierto, 1 25 %, 2 50 %, 3 75 %, 4 cerrado, 5 ojo solo, 6 hueco de los párpados (abierto, 25, 50), 7 sombra y reflejo
from PIL import Image
import numpy as np
from scipy.ndimage import gaussian_filter as G, map_coordinates as MC
R0='/private/tmp/claude-501/s/631256624877/scratchpad/'; P=R0+'humano/placas/'; D=R0+'prueba/Assets/TercerosMolares/Personas/'
X0,Y0,X1,Y1=970,370,1430,530; w,h=X1-X0,Y1-Y0; Z=(880,380,1540,1040)
ab=lambda f,c:np.asarray(Image.open(P+f+'.png').convert('RGB').crop(c)).astype(np.float32)/255
def masc(f):
    m=ab(f,(X0,Y0,X1,Y1))[...,2]; return np.clip((m-.05)/.9,0,1)
for q,n in (('camila','Camila'),('diego','Diego')):
    c=(X0,Y0,X1,Y1); foto=ab(q+'_cerrada',c); g=ab(q+'_globo',c); L=g.mean(2)
    M=[masc(q+'_relieve'),masc(q+'_masc25'),masc(q+'_masc50')]
    yy,xx=np.mgrid[0:h,0:w].astype(np.float32); ojo=np.zeros_like(g); IR=[]; refl=np.zeros((h,w))
    for lado in (0,1):
        s=slice(0,w//2) if lado==0 else slice(w//2,w); k=np.zeros((h,w),bool); k[:,s]=True
        md=(M[0]>.5)&k; my,mx=np.argwhere(md).mean(0)
        pu=(L<.10)&k&(np.hypot(xx-mx,yy-my)<22); cy,cx=np.argwhere(pu).mean(0)
        r=np.hypot(xx-cx,yy-cy); IRr=r; a=np.arctan2(yy-cy,xx-cx)
        # borde del iris: donde la luz sube más
        prof=[np.median(L[(abs(r-t)<.7)&(yy>cy)&k]) for t in np.arange(10,30)]; ri=10+int(np.argmax(np.diff(prof)))+.5; IR.append(r-ri); print(n,lado,'pupila',round(cx,1),round(cy,1),'iris',ri)
        # iris: se usa la mitad de abajo, sin los brillos pintados en la textura
        ai=np.pi/2-(1-np.abs(2*((np.abs(np.arctan2(np.cos(a),np.abs(np.sin(a))))/(np.pi/2)*1.5)%2-1)))*np.radians(50)*np.sign(np.cos(a)+1e-6); ax=cx+np.cos(ai)*r; ay=cy+np.sin(ai)*r; iris=np.stack([MC(g[...,i],[ay,ax],order=1) for i in range(3)],-1)
        # blanco: color cercano al iris, llevado hacia afuera y suavizado
        an=(r>ri+3)&(r<ri+9)&(yy>cy-4)&k; es=md&(r>ri+3); lu=foto.mean(2); base=np.median(foto[es&(lu>np.percentile(lu[es],55))],0); base=.6*base+.4*base.mean(); base=base/base.max()*max(base.max(),.74); 
        rc=np.minimum(r,ri+9); sy=cy+np.abs(np.sin(a)*rc)*.8; sx=cx+np.cos(a)*rc; bl=np.stack([MC(G(g[...,i],2),[sy,sx],order=1) for i in range(3)],-1); bl=.22*(bl/np.maximum(np.median(bl[an],0),.05))*base+.78*base
        bl*=(1-.20*np.clip((np.abs(xx-mx)-10)/32,0,1)**1.6)[...,None]; bl*=np.array([1,.985,.97])
        t=np.clip((r-ri+1.6)/3.2,0,1); t=(t*t*(3-2*t))[...,None]; o=iris*(1-t)+bl*t
        ojo[k]=o[k]
        for dx,dy,s_,f in ((-5.5,-5.5,1.7,.95),(5,6,2.4,.16)): refl+=f*np.exp(-((xx-cx-dx)**2+(yy-cy-dy)**2)/(2*s_*s_))
    lf,lo=foto.mean(2),ojo.mean(2); iris=np.minimum.reduce(IR); W=(M[0]>.97)*(iris>2.5)*1.; som=G(W*lf*lo,(3,9))/np.maximum(G(W*lo*lo,(3,9)),1e-6); som=np.where(G(W,(3,9))>.01,som,1.); som=G(np.clip(som,.62,1.05),2)
    # el párpado de arriba da una sombra suave sobre el ojo
    for lado in (0,1):
        cols=range(0,w//2) if lado==0 else range(w//2,w)
        for x in cols:
            v=np.nonzero(M[0][:,x]>.5)[0]
            if len(v): som[:,x]=np.minimum(som[:,x],1.02)*(1-.38*np.exp(-np.clip(yy[:,x]-v[0],0,99)/4.))
    som=G(som,.8)
    a=np.zeros((h*8,w,3),np.float32)
    for i,(e,m) in enumerate((('cerrada',M[0]),('ojo25',M[1]),('ojo50',M[2]),('ojo75',None),('parpadeo',None))):
        f=ab(q+'_'+e,c); a[h*i:h*(i+1)]=f if m is None else f*(1-m[...,None])
    a[h*5:h*6]=ojo; a[h*6:h*7]=np.stack(M,-1); a[h*7:]=np.stack([som/1.12,np.clip(refl,0,1),som*0],-1)
    Image.fromarray((np.clip(a,0,1)*255+.5).astype('uint8')).save(D+n+' parpadeo.jpg',quality=96,subsampling=0)
    pr=[]
    for dxy in ((0,0),(11,0),(-11,0),(6,-4)):
        o=np.stack([MC(ojo[...,i],[yy-dxy[1],xx-dxy[0]],order=1) for i in range(3)],-1)*som[...,None]; o=1-(1-o)*(1-.85*np.clip(MC(refl,[yy-.45*dxy[1],xx-.45*dxy[0]],order=1),0,1)[...,None]); m=M[0][...,None]; pr.append(foto*(1-m)+o*m)
    Image.fromarray((np.clip(np.concatenate(pr),0,1)*255).astype('uint8')).resize((w*2,h*8),3).save(R0+f'ojos_{q}.png')
    # movimiento: el valor de la piel se extiende un poco hacia el fondo para que el contorno no se corte
    ch=[]; rel=ab(q+'_relieve',Z); piel=((rel[...,0]+rel[...,1])>.05)*1.
    for f in ('flujo','flujob'):
        v=ab(q+'_'+f,Z)[...,:2]-.5
        for i in (0,1): x=v[...,i]; mv=(np.abs(v).max(2)>.006)*1.; d=G(x*mv,7)/np.maximum(G(mv,7),.02); fu=np.clip(G(mv,9)*2.2,0,1); ch.append(np.where(mv>0,.55*x+.45*d,d)*fu)
    ch=np.stack([G(x,3) for x in ch],-1)+.5
    Image.fromarray((np.clip(ch,0,1)*255+.5).astype('uint8'),'RGBA').resize((330,330),Image.BOX).save(D+n+' flujo.png')
