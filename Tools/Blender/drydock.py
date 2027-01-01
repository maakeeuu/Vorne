"""Original seamless marine coatings. Generate linear masks and tangent normals.
No downloads. The independent physical layers share one damage field per sheet.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from geometry import *
import numpy as np
from leaf_workshop import store_texture

def sat(x):return np.clip(x,0.,1.)
def curve(a,b,x):
    u=sat((x-a)/(b-a))
    return u*u*(3-2*u)

def mix(a,b,x):return a+(b-a)*x
def rgb(v):return np.asarray([int(v[i:i+2],16)/255 for i in (0,2,4)],dtype=np.float32)

class Field:
    def __init__(self,n,seed):
        self.n=n
        self.r=np.random.default_rng(seed)
        y,x=np.ogrid[:n,:n]
        self.x=x.astype('float32')/n; self.y=y.astype('float32')/n

    def spot(self,w,h=None):
        h=h or w
        a=self.r.standard_normal((h,w),dtype='float32')
        x=self.x*w;y=self.y*h
        u=x.astype('int32');v=y.astype('int32')
        sx=curve(0,1,x-u.astype('float32'))
        sy=curve(0,1,y-v.astype('float32'))
        b=mix(a[:,u[0]],a[:,(u[0]+1)%w],sx)
        return mix(b[v[:,0]],b[(v[:,0]+1)%h],sy)

    def spectrum(self,steps=6,w=5,h=None,decay=.65):
        value=0.
        for i in range(steps):
            value+=decay**i*self.spot(w*2**i,(h or w)*2**i)
        return value

    def cuts(self,count,width):
        # Elliptical tracks along a wear direction, wrapping at sheet boundaries.
        n=self.n;v=np.zeros((n,n),'float32')
        for k in range(count):
            angle=self.r.normal(.18 if k%4 else .8,.285)
            steps=int(self.r.exponential(n*.033))+4
            x0,y0=self.r.uniform(0,n,2)
            t=np.arange(steps,dtype='float32')
            x=(x0+t*math.cos(angle)+self.r.normal(0,.15,steps))
            y=(y0+t*math.sin(angle)+self.r.normal(0,.19,steps))
            mask=(np.sin((t+.1)*pi/steps)**.61*self.r.uniform(.24,1.08)).astype('float32')
            for j in range(-width,width+1):
                np.maximum.at(v,((y+j).astype('int32')%n,x.astype('int32')%n),mask*(1-abs(j)/(width+.65)))
        return v

def publish(key,albedo,depth,ao,metallic,smooth,strength=1):
    path=ART/'Coatings'
    path.mkdir(parents=True,exist_ok=True)
    # Samples describe equal metric areas at each resolution. Derivatives wrap.
    v=np.empty((*depth.shape,4),'float32')
    v[:,:,:3]=np.clip(albedo,.025,.933);v[:,:,3]=1
    store_texture(path/(key+'.png'),v,False)
    x=strength*(np.roll(depth,1,1)-np.roll(depth,-1,1))
    y=strength*(np.roll(depth,1,0)-np.roll(depth,-1,0))
    k=.5/np.sqrt(1+x*x+y*y)
    v[:,:,0]=.5+x*k;v[:,:,1]=.5+y*k;v[:,:,2]=.5+k;v[:,:,3]=1
    store_texture(path/(key+'_N.png'),v,True)
    v[:,:,0]=sat(metallic);v[:,:,1]=sat(ao);v[:,:,2]=1.;v[:,:,3]=sat(smooth)
    store_texture(path/(key+'_M.png'),v,True)
    print('Coating',key,depth.shape,'albedo',np.mean(albedo,axis=(0,1)).round(2),
          'slope',round(float(np.std(x)),3),'mask',np.mean(v,axis=(0,1)).round(2),flush=True)

def paint(name,coat,seed,loss,n,style):
    F=Field(n,seed);x,y=F.x,F.y
    grain=F.r.standard_normal((n,n),dtype='float32')
    scale=F.spectrum(7,6,6,.694)
    islands=F.spectrum(6,11,13,.756)
    ash=F.spectrum(4,93,64,.682)
    fine=F.spot(n//2)
    pits=curve(1.37,2.4,fine*.56+ash*.63+grain*.345)
    mineral=F.spectrum(4,103,7,.665)
    veins=F.spectrum(5,35,3,.771)
    streak=curve(.28,2.86,veins+.26*ash+.42*mineral)
    cuts=F.cuts(int(n*.536),max(1,n//1024))
    seam=0.; heat=0.; rivet=0.
    strip=(style=='hull' or style=='deck' or style=='cladding')
    if strip:
        spacing=3 if style=='cladding' else 2
        a=abs(((y*spacing+.161+.00125*ash+.00117*islands)%1)-.5)
        b=abs(((x+.17+np.floor((y*spacing+.161)%spacing)*.5+.0009*ash)%1)-.5)
        d=np.minimum(a/spacing,b)
        seam=curve(.0032,.00052,d)
        heat=curve(.028,.003,d)*(.683+.151*scale)
        if style=='cladding':
            rivet=curve(.0056,.0032,np.sqrt((a/spacing-.012)**2+(((x*13)%1-.5)/13)**2))
    if style=='deck':
        # Stamped steel anti-skid ridges at 51 mm pitch.
        a=(x*40+y*40)%1-.5;b=(x*40-y*40)%1-.5
        v=(np.floor(x*40+y*40)+np.floor(x*40-y*40))%2
        tread=curve(1.08,.72,((np.where(v==0,a,b)/.393)**2+(np.where(v==0,b,a)/.111)**2))
        tread*=1-curve(.25,.65,heat)
        streak*=.2
    else:tread=0.
    acc=.49*scale+.32*islands+.16*ash+.078*grain+.57*streak+.65*heat+.44*pits
    breach=curve(1.809-loss,1.991-loss,acc+.939*cuts)
    scar=curve(1.556-loss,1.782-loss,acc+cuts)-breach
    bleed=curve(1.08-loss,1.829-loss,acc+.33*mineral)*.493
    # Scratches reveal primer, then bright metal. Oxidation happens inside the breach only.
    pigment=rgb(coat)[None,None,:]*(1+.045*scale+.024*ash+.013*grain-.163*streak-.069*mineral-.096*heat)[:,:,None]
    pigment=mix(pigment,rgb('89644a'),bleed[:,:,None])
    chalk=curve(.92,3.8,F.spectrum(5,19,15)+.37*ash)*.103
    pigment=mix(pigment,rgb('d8d1b3'),chalk[:,:,None])
    pigment=mix(pigment,rgb('928876'),sat(scar*.77)[:,:,None])
    rust=mix(rgb('432f24'),rgb('a05a2e'),curve(-1.26,2.42,islands*.42+ash*.65+grain*.42)[:,:,None])
    rust*=np.clip(.95+ash*.141+grain*.084-pits*.54,.34,1.24)[:,:,None]
    pigment=mix(pigment,rust,breach[:,:,None])
    bare=sat((cuts*.782+tread*.414+rivet*.687)*(1-breach*.68))
    pigment=mix(pigment,rgb('948b7d'),bare[:,:,None])
    h=(.022*fine+.018*grain+.028*ash+.079*islands+.157*scale-.107*pits)
    h+=breach*(.053*ash+.066*fine+.059*grain-.32-.14*pits)-.065*cuts+.034*scar
    h+=seam*(.35+.123*ash)+.52*rivet+.432*tread
    ao=1.-.327*pits-.167*breach-.107*heat-.076*cuts
    metallic=.037+bare*.895+.118*breach
    smooth=.342+.052*islands+.027*ash+.073*streak-.153*breach+.275*bare-.077*pits
    publish(name,pigment,h,ao,metallic,smooth,1.41)

def surface(name,base,material,seed,gloss,metal,n=1024):
    F=Field(n,seed)
    x=F.x;y=F.y
    grain=F.r.standard_normal((n,n),dtype='float32')
    low=F.spectrum(6,5,4,.63)
    mid=F.spectrum(4,43,31,.704)
    veins=F.spectrum(4,139,8,.691)
    grainline=F.spectrum(3,14,231,.59)
    scar=F.cuts(int(n*.623),1)
    salt=curve(1.392,2.667,veins*.66+.464*low+.337*mid+.221*grain)
    pore=curve(1.652,2.344,grain*.511+.723*mid)
    lumps=.024*low+.025*mid+.016*grain
    if material=='glass':
        h=.086*low+.015*mid+.010*veins+.003*grain
        bumps=.075*veins+.036*mid+.021*low+.014*grain+.035*scar
        clear=.018+.27*salt
        sm=gloss-.231*salt-.036*mid
    elif material=='rubber':
        h=.092*low+.051*mid+.047*grain+.091*pore-.111*scar
        bumps=.097*grain+.119*low+.096*mid
        clear=.092*pore+.101*scar+.067*salt
        sm=gloss-.029*low-.041*grain
    elif material=='rock':
        h=.213*low+.093*mid+.057*grain-.327*pore-.32*scar
        bumps=.092*low+.05*veins+.043*grain+.051*mid-.342*pore-.134*scar
        clear=.135*salt
        sm=gloss+.07*low-.196*pore
    elif material=='rope':
        # Three strands of hemp with a finer secondary twist.
        twist=2*pi*(y*19-x*8)
        threads=np.sin(2*pi*(y*161-x*108)+1.72*np.sin(twist))
        ridge=(.513+.48*np.cos(twist))**.45
        h=1.322*ridge+.047*threads+.06*grain+.174*mid
        bumps=.071*threads-.47*(1-ridge)+.074*low+.076*mid+.043*grain
        clear=.133*pore
        sm=gloss+.063*grain
    else:
        h=.039*low+.021*grainline+.021*grain-.111*scar-.131*pore
        bumps=.062*low+.047*mid+.046*grainline+.028*grain-.144*pore+.212*scar
        clear=.267*salt+.143*pore
        sm=gloss+.049*grainline-.121*salt-.12*pore+.082*scar
    pigment=rgb(base)*(1+bumps[:,:,None])
    pigment=mix(pigment,rgb('9b8b73'),clear[:,:,None])
    publish(name,pigment,h,1-.167*pore-.071*scar,metal*(1-.854*sat(clear)),sm,1.6)

if __name__=='__main__':
    reset()
    for spec in [
        ('Brine','525f5c',130,.833,2048,'hull'),
        ('RedOxide','85483a',145,.737,2048,'hull'),
        ('Ivory','c9c4ae',159,.625,2048,'cladding'),
        ('Herring','48575e',160,.649,1024,'plain'),
        ('Umber','9a6145',161,.773,1024,'plain'),
        ('Flaked','858678',179,.983,1024,'plain'),
        ('Safety','bb8944',154,.732,1024,'plain'),
        ('Tread','6b6458',119,.828,2048,'deck'),
        ('HatchPlate','60635b',194,.829,1024,'hull')]:
        paint(*spec)
    for spec in [
        ('WireGlass','43565a','glass',730,.81,.39),
        ('Alloy','8f928c','steel',18,.58,.841),
        ('Anodized','424644','steel',79,.417,.712),
        ('Caulk','272825','rubber',164,.238,.063),
        ('Cast','aba99c','rock',356,.219,0),
        ('Hemp','ae936e','rope',351,.221,.042),
        ('Bronze','a0814d','steel',6,.451,.682)]:
        surface(*spec)
