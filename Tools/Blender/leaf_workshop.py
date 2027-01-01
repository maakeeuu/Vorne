"""Make original cut-out branch and grass cards. Run under Blender.
Each blade has a tapered outline, bending, veins, directional gloss normal,
a growth gradient and dry tips. Source is a parametric plant, no input image.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from geometry import *
import numpy as np

def rng_colour(seed):
    return random.Random(seed)

def linear(x):
    return np.where(x < .04045,x/12.92,((x+.055)/1.055)**2.4)

def store_texture(path,data,raw):
    height,width,_=data.shape
    image=bpy.data.images.new(path.stem,width=width,height=height,float_buffer=False,alpha=True)
    if raw:image.colorspace_settings.name='Non-Color'
    image.alpha_mode='STRAIGHT'
    image.pixels.foreach_set(np.ascontiguousarray(data,dtype=np.float32).ravel())
    image.filepath_raw=str(path)
    image.file_format='PNG'
    image.save()
    bpy.data.images.remove(image)

def paint(name,size,draw,seed):
    rng=random.Random(seed)
    grain=np.random.default_rng(seed)
    ink=np.zeros((size,size,4),dtype='float32')
    normal=np.zeros_like(ink)
    normal[:,:,:]=(.5,.5,1,1)
    def stamp(start,end,width,color,curve=0.,power=.7,style='blade',scale=1.):
        x0,y0=start;x1,y1=end
        span=width*(1.55+abs(curve))
        left=max(0,int((min(x0,x1)-span)*size))
        low=max(0,int((min(y0,y1)-span)*size))
        right=min(size,int((max(x0,x1)+span)*size)+2)
        high=min(size,int((max(y0,y1)+span)*size)+2)
        if left>=right or low>=high:return
        x,y=np.meshgrid((np.arange(left,right,dtype='float32')+.5)/size-x0,(np.arange(low,high,dtype='float32')+.5)/size-y0)
        dx,dy=x1-x0,y1-y0
        length=math.hypot(dx,dy)
        a,b=dx/length,dy/length
        t=np.clip((x*a+y*b)/length,-.01,1.01)
        u=(y*a-x*b)/width-curve*4*t*(1-t)
        h=np.abs(u)
        freq=rng.uniform(14,32)
        interior=(t>=0)&(t<=1)
        if style=='twig':
            w=(1.03-t*.74)
        elif style=='lance':
            w=np.maximum(.0001,(1-t**3)*(.64+.36*np.sin(3*t)))*(1+.045*np.sin(t*86+u*5))
        else:
            w=np.maximum(.00001,np.sin(np.pi*t))**power*(.98+.13*t+.019*np.sin(t*135+u*5)+.07*np.sin(12*t+u))
        eligible=interior&(h<=w)
        if not eligible.any():return
        t,u,h,w=[a[eligible] for a in (t,u,h,w)]
        jitter=grain.normal(0,.026,t.shape)
        d=np.minimum(h/w,1)
        v=np.sin(5.1*t+u*2+rng.random()*7)
        if style=='twig':
            value=(1-.19*d+.10*np.cos(17*d))*scale
            slopes=-u*.65
        else:
            var=(.015+.025*np.cos(17*t+u*3)+jitter)
            midrib=.23*np.exp(-h*39)
            veins=np.maximum(0,np.cos((t-h*.16-.045*u*u)*freq*np.pi))**18
            sheen=(.092*np.sign(u)*v+.098*np.sin(t*13+2*u))
            value=scale*(.77+.34*t+.12*d+.07*veins+midrib+sheen+var)
            slopes=-u*.34+.13*np.sign(u)*v+.19*np.sin(u*12+t*7)*d+.1*veins
        value+=jitter
        rgb=np.array(color,dtype='float32')[None,:]*value[:,None]/255.
        if style!='twig':
            stain=(np.sin(t*51+4*u)*np.cos(t*28-u*15)>.79)*.082
            dry=np.maximum(.0,d-.955)*4+np.power(t,17)*.2
            rgb[:,0]+=.074*t+stain+dry*.35
            rgb[:,1]-=stain*.37
        dest=ink[low:high,left:right]
        dest[eligible,:3]=np.clip(rgb,.01,1)
        dest[eligible,3]=1
        n=normal[low:high,left:right]
        along=.17*np.sin(np.pi*t*2)
        nx=a*along-b*slopes
        ny=b*along+a*slopes
        n[eligible,0]=nx*.5+.5
        n[eligible,1]=ny*.5+.5
        n[eligible,2]=np.sqrt(np.maximum(.01,1-nx*nx-ny*ny))*.5+.5
    draw(rng,stamp)
    # Mip bleed for albedo. Alpha is untouched, including the split gaps.
    valid=ink[:,:,3]>.1
    print(name,'coverage',round(float(valid.mean()),3))
    for k in range(7):
        for axis,shift in ((0,1),(0,-1),(1,1),(1,-1)):
            extend=np.roll(valid,shift,axis)&~valid
            ink[extend,:3]=np.roll(ink[:,:,:3],shift,axis)[extend]
            valid|=extend
    ink[~valid,:3]=(.245,.368,.12)
    path=ART/'Botany'
    path.mkdir(parents=True,exist_ok=True)
    store_texture(path/(name+'.png'),ink,False)
    store_texture(path/(name+'_N.png'),normal,True)

def spray(rng,stamp):
    def point(p,a,length):
        return p[0]+sin(a)*length,p[1]+cos(a)*length
    origin=(.5,.008)
    colors=((53,93,36),(74,113,36),(86,119,42),(50,97,46),(83,121,55),(85,126,56),(117,139,57))
    tips=[]
    def grow(start,angle,length,level):
        end=point(start,angle,length)
        stem=(88,79,49) if level==0 else (94,104,56)
        stamp(start,end,(.011,.0056,.0023)[level],stem,rng.uniform(-.35,.35),style='twig')
        qty=(11,6,6)[level]
        for j in range(qty):
            sign=1 if j%2==0 else -1
            r=.12 if level==0 else .03
            t=r+(.96-r)*(j+rng.uniform(.25,.97))/qty
            p=point(start,angle,t*length)
            turn=angle+sign*rng.uniform(.5,1.09)*(1.14-.35*t)
            if level<2:
                side=length*rng.uniform(.4,.55)*(1.25-t*.65)
                grow(p,turn,side,level+1)
            else:
                l=rng.uniform(.063,.153)
                tip=point(p,turn,l)
                if min(*tip,1-tip[0],1-tip[1])<.034:continue
                tips.append((p,tip,l*.17*rng.uniform(.63,1.35),rng.choice(colors),rng.uniform(-1,1),rng.uniform(.74,1.29)))
        if level==2:
            tip=point(end,angle,.1)
            if min(*tip,1-tip[0],1-tip[1])>.026:
                tips.append((end,tip,.023,rng.choice(colors),.35,1.17))
    grow(origin,rng.uniform(-.035,.035),.858,0)
    rng.shuffle(tips)
    for p,q,w,c,r,s in tips:stamp(p,q,w,c,r,scale=s*(.8+q[1]*.28))

def palm(rng,stamp):
    stamp((.5,.006),(.495,.986),.014,(138,150,69),-.2,style='twig')
    for s in (-1,1):
        for i in range(74):
            t=.063+i/81+rng.uniform(-.002,.002)
            length=(.09+.37*sin(t*pi)**.66)*rng.uniform(.78,1.04)*(1-.18*t)
            rise=rng.uniform(.042,.23)*(1-t)**.54
            x=.5-.005*t
            tip=(x+s*length,min(.994,t+rise))
            c=rng.choice(((64,112,46),(68,116,43),(83,128,55),(56,106,42),(96,139,59)))
            if i<9 and rng.random()<.54:c=(142,132,65)
            stamp((x,t),tip,rng.uniform(.003,.008),c,rng.uniform(-2,2),style='lance',scale=.91+.16*t)
    stamp((.5,.006),(.495,.986),.0077,(153,165,83),-.17,style='twig')

def grass(rng,stamp):
    for k in range(51):
        x=rng.triangular(.16,.84,.492)
        h=rng.uniform(.21,.88)*(1-.59*abs(x-.5))
        q=(max(.045,min(.955,x+(x-.5)*.216+rng.uniform(-.236,.236))),h)
        c=rng.choice(((128,153,67),(124,141,54),(99,133,58),(154,151,82),(126,156,77),(169,169,94)))
        if k<2:
            h=rng.uniform(.74,.97)
            q=(x+rng.uniform(-.2,.2),h)
            stamp((x,.001),q,.0038,(152,139,78),0,style='twig')
            stamp((q[0]-.01,q[1]-.11),q,.011,(175,162,100),.36)
        else:
            stamp((x,.003),q,rng.uniform(.003,.0093),c,rng.uniform(-4.3,4.3),style='lance',scale=rng.uniform(.74,1.12))

def fern(rng,stamp):
    stamp((.5,.004),(.5,.978),.008,(127,161,68),0,style='twig')
    for s in (-1,1):
        for i in range(25):
            t=.067+i*.036+rng.uniform(-.006,.006)
            span=.45*(1-t**1.7)
            p=(.5,t)
            end=(.5+s*span,min(.992,t+.107*(1-t**5)))
            stamp(p,end,.008,(78,128,46),0,style='twig')
            for j in range(15):
                f=.045+.064*j
                side=1 if j%2 else -1
                root=(p[0]+(end[0]-p[0])*f,p[1]+(end[1]-p[1])*f)
                tip=(root[0]+s*(.026+.024*(1-t)),root[1]+side*.035*(1-f*.47)+.009)
                stamp(root,tip,.014*(1-f*.39),rng.choice(((56,108,33),(90,146,49),(67,124,39))),.27)
if __name__=='__main__':
    reset()
    paint('BayLaurel',1024,spray,36)
    paint('Camphor',1024,spray,468)
    paint('FanPalm',1024,palm,16)
    paint('Sedge',512,grass,5)
    paint('Bracken',1024,fern,180)
