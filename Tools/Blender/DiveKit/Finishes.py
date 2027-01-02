"""Dry dock finishes. Weathered steel, moulded polymers, canvas, optics and rubber."""
from math import pi,tau
import numpy as np
from Weather import clamp,ramp,linear


def rubber(t):
    # Dry neoprene, light grey where the skin is abraded. Only grip contact smooths the grain.
    edge=np.exp(-np.abs(t.edge)/.047)
    polish=clamp(.24*t.coarse+.18*t.blot+.48*edge+.22)
    bloom=ramp(.12,.59,t.crust+.18*t.coarse+.13*t.grit)
    t.paint*=np.maximum(.51,1+.17*t.coarse+.13*t.blot+.061*t.grain)[...,None]
    t.rough+=.039*t.coarse+.044*t.grit+.015*t.grain-.123*polish
    t.height+=.083*t.grain+.071*t.grit+.029*t.blot
    t.coat(bloom*.20,'656258',.90,0,.043)
    t.coat(edge*.10,'59564B',.72,0,-.013)
    t.deposit(edge*.33,.41)
    score=t.scratches(164,(.008,.076),(.19,.62),.1,.74,2)
    t.coat(score*.67,'645F52',.67,0,-.21)
    fissure=clamp(t.noise(78,26,t.coarse)*.41+.36*t.grit+.18*t.grain-.36)
    t.coat(fissure*edge,'27251F',.92,0,-.26)


def canvas(t):
    warp=np.sin(t.x*96*tau)
    weft=np.sin(t.y*86*tau)
    check=(np.mod(np.floor(96*t.x)+np.floor(86*t.y),2)-.5)
    cord=(warp+.66*weft)
    raised=clamp(check+warp*.18+.41)
    edge=np.exp(-np.abs(t.edge)/.038)
    t.paint*=(.98+cord*.117+check*.14+.18*t.coarse+.094*t.blot+.042*t.grain)[...,None]
    t.height+=.11*cord+.077*check+.043*t.grain
    t.rough+=.06*t.grit+.056*t.blot
    # Faded thread, broken in a few places. A darker hem follows both sides.
    channel=np.abs(np.abs(t.x-.5)-.412)
    t.coat(np.exp(-(channel/.026)**2)*.49,'39362B',.89,0,-.1)
    seam=(channel<.009)&(np.mod(t.y*39,.999)<.65)&(t.blot>-.9)
    t.coat(seam*(.72+.1*t.grit),'A89976',.86,0,.24)
    fade=clamp(t.blot*.39+.23*t.grit+.29*t.coarse)
    t.coat(fade*raised*.45,'9B9073',.81,0,.065)
    t.deposit(edge*.42,.63)


def lens(t):
    # Dark smoke glass on an opaque world prop. Each eye has its own scratches.
    a=t.x*2-1;b=t.y*2-1
    r=np.sqrt(a*a+b*b)
    bevel=clamp(ramp(.84,1.09,r)*.65+ramp(.86,1.01,np.maximum(np.abs(a),np.abs(b)))*.43)
    cake=np.exp(-np.abs(r-.953)*33)*(.50+t.crust*.54)
    dustline=clamp((bevel*.87+cake*.49)*(.86+.25*t.blot))
    patches=ramp(.1,.82,.22*t.coarse+.13*t.grit+.6*t.blot)
    t.paint*=np.maximum(.61,1+b*.23+.12*t.blot-.13*a*a)[...,None]
    t.rough+=.009*t.coarse+.011*t.blot+.008*t.grit+.19*bevel
    t.height+=.003*t.grain+.004*t.grit
    t.coat(patches*(.009+.044*bevel),'8B8575',.39,0,.014)
    # The centre has been wiped clean. Dried salt only collects next to the gasket.
    t.coat(dustline*.43,'564F3D',.67,0,.044)
    t.coat(dustline*ramp(.28,.65,t.crust+.18)*.58,'B6A88D',.79,0,.083)
    t.ao*=1-.18*dustline
    grit=t.scratches(181,(.008,.15),(.20,.74),None,.45,2)
    wipes=t.scratches(39,(.14,.42),(.18,.49),-.21,.24,2)
    streaks=clamp(grit*.74+wipes*.67)
    fine=clamp(streaks*(.5+.81*bevel+.25*t.blot))
    t.coat(fine*.45,'A59F8D',.60,0,-.21)
    t.rough+=.24*fine
    # Wiping arcs have a different specular response from random hard scratches.
    arc=np.hypot((t.x-.12),t.y+1.14)
    swipes=clamp((np.sin(arc*320)*.37+t.blot*.35+.05)*ramp(.3,.85,t.x))
    t.rough+=swipes*.048
    t.coat(swipes*.012,'A8A08C',.53,0,-.019)


def metal(t,kind):
    brass=kind=='brass'
    mirror=kind=='silver'
    edge=np.exp(-np.abs(t.edge)/.09)
    brushing=t.noise(9,round(t.h*.8))
    t.paint*=np.maximum(.6,.95+.089*t.coarse+.092*t.blot+.042*brushing+.024*t.grain)[...,None]
    t.rough+=.067*t.blot+.055*brushing+.036*t.grit
    t.height+=.031*brushing+.017*t.grain+.022*t.grit
    nicks=t.scratches(158,(.007,.205),(.13,.74),.17,.71,2)
    if mirror:
        t.coat(nicks*.43,'D1C9B7',.38,1,-.068)
        t.deposit(edge*.29,.49)
        return
    if kind=='gunmetal':
        # The dark phosphate surface is a non-conducting layer on steel.
        t.rough+=.09*t.coarse
        t.damage(clamp(.076+edge*.68+.21*t.blot),nicks*.68,True)
        t.deposit(edge*.47,.52)
        return
    pitting=ramp(.43,.64,t.crust+.3*edge+.12*t.coarse)
    oxide=ramp(.48,.62,t.crust+.45*edge+.21*t.blot)
    t.coat(pitting,'756954' if brass else '7A6B57',.72,0,-.21)
    t.coat(oxide,'625E45' if brass else '754027',.91,0,.12)
    t.coat(nicks*.83,'D7B072' if brass else 'C9C6BA',.39,1,-.17)
    t.deposit(edge*.43,.69)


def polymer(t,kind):
    # Scuffed rubberised ABS, aged injection moulding or an oxidised painted fitting.
    phosphate=kind=='paint'
    aged=kind=='aged'
    graphite=kind=='graphite'
    seam=np.exp(-np.maximum(0,t.edge)/.023)
    roll=np.exp(-np.abs(t.edge-.057)/.047)
    speck=t.noise(190,71,t.coarse)
    uv_fade=clamp(.23+.23*t.coarse+.17*t.blot+.04*t.grit+.21*roll)
    t.paint*=np.maximum(.55,1+.147*t.coarse+.12*t.blot+.041*t.grain+.045*speck)[...,None]
    t.rough+=.074*t.blot+.037*t.grit+.018*t.grain+.05*uv_fade
    t.height+=.05*t.grit+.042*t.grain+.035*speck
    faded={'aged':'B49D75','graphite':'615F55','oxide':'975E40','olive':'8F8A69','paint':'988B6F'}[kind]
    t.coat(uv_fade*.19,faded,.79,0,-.014)
    abrasions=t.scratches(326,(.008,.12),(.2,.82),.22,.92,2)
    rash=t.scratches(57,(.02,.16),(.23,1.23),-.57,.25,3)
    wear=clamp(.11+.26*t.blot+.66*roll+.17*seam)
    nicks=clamp((.88*abrasions+.69*rash)*(.62+wear))
    # No bare steel inside the plastic fin channel, mask or switch.
    if phosphate:
        t.damage(wear,nicks,True)
    else:
        stain='9C825B' if aged else '645842'
        chip='C6B89C' if aged else ('827E70' if graphite else 'AE9874')
        t.coat(clamp(.21+t.coarse*.28)*.17,stain,.87,0,-.038)
        t.coat(nicks*.83,chip,.56,0,-.28)
        t.coat(ramp(.62,.92,t.crust+.41*wear)*.49,chip,.81,0,-.126)
    if aged:
        # UV degradation and grime embedded in the matte surface, without exposed metal.
        yellow=ramp(.29,.80,.36*t.coarse+.25*t.blot+.27*t.grit+.26*roll)
        t.coat(yellow*.63,'806132',.85,0,-.013)
        dirt=ramp(.32,.68,.26*t.blot+.39*t.grit+.18*roll+.22*nicks)
        t.coat(dirt*.76,'554837',.89,0,.033)
    t.deposit(clamp(.64*seam+.11*roll+.07*t.blot),.66)
