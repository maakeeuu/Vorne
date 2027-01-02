"""Ageing tools for static PBR trim sheets, evaluated in Blender's bundled NumPy.
Colour calculations are linear. Height, roughness and corrosion share their causal masks.
"""
from math import cos, sin, tau
import numpy as np


def clamp(a):
    return np.clip(a,0.,1.)


def ramp(a,b,x):
    t=clamp((x-a)/(b-a))
    return t*t*(3-2*t)


def linear(hex_colour):
    rgb=np.array(tuple(bytes.fromhex(hex_colour)),np.float32)/255
    return np.where(rgb<.04045,rgb/12.92,((rgb+.055)/1.055)**2.4)


def display(c):
    return np.where(c<=.0031308,12.92*c,1.055*np.maximum(c,0)**(1/2.4)-.055)


def blend(a,b,t):
    return a+(b-a)*t


def shell_distance(x,y):
    return np.minimum(np.minimum(x,1-x),np.minimum(y,1-y))


class Surface:
    def __init__(self,w,h,border,seed,colour,rough,metal):
        self.w,self.h,self.border=w,h,border
        self.rng=np.random.default_rng(seed)
        y,x=np.mgrid[:h,:w].astype(np.float32)
        self.u=(x+.5)/w
        self.v=(y+.5)/h
        self.x=(x+.5-border)/(w-2*border)
        self.y=(y+.5-border)/(h-2*border)
        self.paint=np.full((h,w,3),linear(colour),np.float32)
        self.rough=np.full((h,w),rough,np.float32)
        self.metal=np.full((h,w),metal,np.float32)
        self.ao=np.ones((h,w),np.float32)
        self.height=np.zeros((h,w),np.float32)
        self.coarse=self.fractal(5,5)
        self.blot=self.fractal(17,5)
        self.grit=self.noise(round(w*.31),round(h*.31))
        self.grain=self.rng.standard_normal((h,w),dtype=np.float32)
        self.crust=self.blot*.39+self.grit*.29+self.grain*.105+self.coarse*.29
        self.edge=shell_distance(self.x,self.y)

    def noise(self,fx,fy=None,shift=None):
        fy=fy or fx
        w,h=self.w,self.h
        grid=self.rng.uniform(-1,1,(fy+1,fx+1)).astype(np.float32)
        u,v=self.u,self.v
        if shift is not None:
            u=np.mod(u+shift*.027,1)
            v=np.mod(v+shift*.013,1)
        ix=(u*fx).astype(np.int32); iy=(v*fy).astype(np.int32)
        a=u*fx-ix;b=v*fy-iy
        a=a*a*(3-2*a);b=b*b*(3-2*b)
        return ((1-a)*(1-b)*grid[iy,ix]+a*(1-b)*grid[iy,ix+1]+
                (1-a)*b*grid[iy+1,ix]+a*b*grid[iy+1,ix+1]).astype(np.float32)

    def fractal(self,f,octaves,ratio=.64):
        out=np.zeros((self.h,self.w),np.float32)
        for k in range(octaves):
            fx=min(self.w,max(2,int(f*(2**k))))
            fy=min(self.h,max(2,round(fx*self.h/self.w)))
            out+=self.noise(fx,fy)*ratio**k
        return out

    def coat(self,matte,colour=None,rough=None,metal=None,relief=0):
        m=np.asarray(clamp(matte),dtype=np.float32)
        if colour is not None:
            tint=linear(colour) if isinstance(colour,str) else colour
            self.paint+=m[...,None]*(tint-self.paint)
        if rough is not None:self.rough+=m*(rough-self.rough)
        if metal is not None:self.metal+=m*(metal-self.metal)
        if relief:self.height+=m*relief

    def scratches(self,count,length=(.012,.12),radius=(.28,.9),angle=None,spread=.32,cluster=1):
        """Draw broken tapered cuts and secondary parallel traces in local texture space."""
        h,w=self.h,self.w
        layer=np.zeros((h,w),np.float32)
        rnd=self.rng.uniform
        for _ in range(count):
            x0,y0=rnd(.005,.995)*w,rnd(.005,.995)*h
            a=rnd(0,tau) if angle is None else angle+self.rng.normal(0,spread)
            base=rnd(*length)*min(w,h)
            rr=rnd(*radius)
            for k in range(cluster):
                t=a+self.rng.normal(0,.026) if k else a
                dx,dy=cos(t),sin(t)
                span=base*(rnd(.33,1.12) if k else 1)
                offset=self.rng.normal(0,2.1*k)
                x=x0-dy*offset;y=y0+dx*offset
                travel=rr+rnd(.08,.27)
                bend=self.rng.normal(0,1.1)
                wx=abs(dx)*span*.5+travel+abs(bend)+1
                wy=abs(dy)*span*.5+travel+abs(bend)+1
                l=max(0,int(x-wx));r=min(w,int(x+wx)+1)
                b=max(0,int(y-wy));u=min(h,int(y+wy)+1)
                if r<=l or u<=b:continue
                xx=np.arange(l,r,dtype=np.float32)-x
                yy=np.arange(b,u,dtype=np.float32)[:,None]-y
                pos=(dx*xx+dy*yy)/(.5*span)
                profile=np.maximum(0,1-pos*pos)
                distance=np.abs(-dy*xx+dx*yy+bend*profile)
                cut=clamp(.5+(rr*profile**.5-distance)*1.3)*clamp(profile*7)
                power=rnd(.36,1) if not k else rnd(.18,.62)
                tile=layer[b:u,l:r]
                np.maximum(tile,cut*power,out=tile)
        return layer*clamp(.92+self.noise(max(2,w//4))*.65+self.grain*.12)

    def deposit(self,zone,amount=.6):
        """Darker sediment in recesses, interrupted mineral bloom at the drying boundary."""
        field=self.crust+self.blot*.16
        built=clamp(zone*(.75+self.blot*.31)+.17*field)
        self.coat(built*amount,'423B2C',.88,0,.035)
        self.ao*=1-clamp(zone)*.27
        salt=ramp(.26,.65,field+.33*zone)*clamp(zone*1.35)
        self.coat(salt*.69,'C4BAA0',.94,0,.19)

    def damage(self,exposure,scores,metal=True):
        """Primer, chipped topcoat, a broken oxide rim and small polished metal islands."""
        field=self.crust+.18*self.blot+.12*self.noise(39,77,self.blot)
        hit=field+exposure*.66+scores*.94
        primer=ramp(.62,.74,hit)
        base=ramp(.78,.89,hit)
        spall=ramp(.89,.99,hit)
        self.coat(primer,'67503C',.83,0,-.17)
        if metal:
            self.coat(base,'81482A',.88,0,-.07)
            self.coat(spall,'A5A097',.49,1,-.12)
            fresh=clamp((scores-.63)*2.65)*exposure
            self.coat(fresh,'C0BBAE',.37,1,-.058)
        else:
            self.coat(base,'A0957D',.76,0,-.10)
            self.coat(spall,'B5AE9E',.63,0,-.08)

    def wrap(self,axes):
        """Continue trim maps around closed shells, including the first derivative for normals.
        Both sides share a 2*border crossfade in their padding. No shader-side wrapping.
        """
        p=self.border
        t=ramp(0,1,(np.arange(p*2,dtype=np.float32)+.5)/(p*2))
        for value in (self.paint,self.rough,self.metal,self.ao,self.height):
            for axis in axes:
                view=np.moveaxis(value,axis,0)
                shared=blend(view[-2*p:],view[:2*p],t.reshape((-1,)+(1,)*(view.ndim-1)))
                view[:2*p]=shared
                view[-2*p:]=shared

    def finish(self,strength):
        # Materials are binary conductors / insulators. BC filtering handles the physical boundary.
        ai=clamp(self.paint)
        albedo=display(ai)
        rubber_floor=30/255
        albedo=np.clip(albedo,rubber_floor,240/255)
        rough=np.clip(self.rough,.055,.975)
        self.metal=(self.metal>=.53).astype(np.float32)
        mask=np.stack((self.metal,clamp(self.ao),np.zeros_like(rough),1-rough),axis=2)
        dy,dx=np.gradient(self.height)
        normal=np.stack((-dx*strength,-dy*strength,np.ones_like(dx)),axis=-1)
        normal/=np.linalg.norm(normal,axis=-1,keepdims=True)
        return albedo,mask,normal*.5+.5
