"""Hand-authored masks for the bottle, its pressure dial and the two flexible blades."""
from math import pi
import numpy as np
from Weather import clamp, ramp, linear


def ink(x,y):
    return np.maximum(np.abs(x),np.abs(y))<1


def cylinder(t):
    x,y=t.x,t.y
    centre=np.abs(x-.5)
    high=y>.806
    # Primer-red shoulder and two faded inspection bands.
    t.coat(high,'713D2B',.69)
    t.coat((y>.777)&(y<.796),'373832',.65)
    t.coat((y>.752)&(y<.759),'7D5232',.69)
    t.coat(y<.183,'535542',.57)
    t.coat((y>.195)&(y<.206),'555640',.61)
    damage=t.crust+.21*t.blot
    backing=ink((x-.5)/.102,(y-.502)/.156)
    # Serial panel is screen-printed over old enamel. Discontinuities expose the previous colour.
    border=np.maximum(centre/.102,np.abs(y-.502)/.156)
    screen=1-ramp(.56,.82,damage+.40*ramp(.86,1,border))
    t.coat(backing*screen,'44453B',.76,0,.026)
    for line,colour in ((.57,'926138'),(.537,'B8A178')):
        v=np.abs(y-line-((.064-centre)*.57))
        band=(centre<.064)&(v<.010)
        t.coat(band*screen*(1-ramp(.35,.76,damage*.95+v*15)),colour,.71,0,.015)

    def digits(cx,number):
        a=(x-cx)/.030; b=(y-.44)/.056
        seg=[ink(a/.92,(b-.88)/.115),ink((a-.77)/.15,(b-.44)/.41),
             ink((a-.77)/.15,(b+.44)/.41),ink(a/.92,(b+.88)/.115),
             ink((a+.77)/.15,(b+.44)/.41),ink((a+.77)/.15,(b-.44)/.41),
             ink(a/.92,b/.104)]
        return np.logical_or.reduce([seg[j] for j in number])&(np.abs(a-.12)>.070)
    serial=digits(.463,[0,1,6,4,3])|digits(.537,[0,1,2,3,5,6])
    scuff=t.scratches(455,(.009,.080),(.18,.75),angle=.26,spread=.55,cluster=2)
    t.coat(serial*screen*(1-ramp(.38,.67,damage+scuff*.60)),'CEC09C',.71,0,.048)
    for sign in (-1,1):
        rail=np.abs(x-.5-sign*.255)<.010
        marks=(np.mod(100*y,2)<.29)&(np.abs(x-.5-sign*.276)<.009)
        t.coat(rail&(y>.30)&(y<.70),'73533E',.71)
        t.coat(marks&(y>.30)&(y<.70),'514D3F',.74)
    # Zones measured on the profile. The rubber boot ends at 70 mm. Webbing centres at 151/418 mm.
    height=12+570*y
    band=np.minimum(np.abs(height-151),np.abs(height-418))
    lip=np.minimum(np.abs(band-20),np.abs(height-70))
    exposed=ramp(0,4,band-17)
    near=np.exp(-np.abs(lip)/5.5)
    cuff=np.exp(-np.abs(band-19)/2.2)
    boot=np.exp(-np.abs(height-69)/13)
    neck=ramp(552,587,height)
    shoulder=ramp(448,541,height)
    rub=clamp(.15+.48*near+.63*boot+.32*shoulder+.15*t.blot)
    wear=t.noise(43,38,t.coarse)*.4+t.blot*.41+t.grit*.22
    # Salt drips start under the clamp hardware, running down rather than across the shell.
    tracks=clamp(t.noise(183,5,t.noise(8,3)*.10)+t.noise(79,6)*.67-.32)
    weights=np.zeros_like(x)
    for z,az in ((418,.595),(151,.428),(569,.515)):
        dy=z-height
        dx=x-az+.007*t.noise(6,4)
        weights+=np.exp(-(dx/.051)**2)*ramp(-2,6,dy)*np.exp(-np.maximum(0,dy)/57)
    runs=clamp(tracks*(.29+.84*weights))
    t.paint*=np.maximum(.47,1+.12*t.coarse+.13*t.blot+.034*t.grain-.36*runs)[...,None]
    t.rough+=.09*t.coarse+.077*t.blot+.067*t.grit+.05*runs
    t.height+=.019*t.grain+.047*t.grit+.035*t.blot
    t.coat(near*.42,'483A2C',.86,0,-.013)
    # Oxidation is kept under broken enamel, strongest at the boot and the clamp edges.
    t.coat(clamp(runs*(.12+weights*.82)),'6C4129',.82,0,.053)
    t.coat(scuff*.58,'A69D87',.55,0,-.125)
    # Fretting around the strap latches and the neck retaining nut.
    bronze=ramp(.30,.73,t.crust+.21*t.grit+.13*wear)
    rust=clamp(bronze*(.47*runs+.76*near+.63*neck)+.19*weights*runs)
    t.coat(rust,'653A23',.89,0,.074)
    t.coat(clamp(high*shoulder*.48*bronze),'916F55',.79,0,.015)
    t.damage(clamp(.86*rub+.15*wear+.08*weights),scuff*.87,True)
    t.deposit(clamp(.47*cuff+.64*near+.78*boot+.60*neck+.13*runs+.14*weights),.78)
    tide=clamp(t.noise(123,19,t.coarse)*.6+t.grit*.4+.14)
    t.coat(clamp(runs*.36+tide*exposed*near*.52),'D7CAAE',.93,0,.095)
    t.ao*=1-.15*near


def dial(t):
    a=t.x-.5;b=t.y-.5
    r=np.hypot(a,b)
    theta=np.mod(np.arctan2(-a,b)+np.deg2rad(130),2*pi)
    arc=theta<np.deg2rad(260)
    worn=(1-.48*ramp(.36,.44,r)*clamp(t.blot+.42))
    t.coat(r>.474,'2A2A24',.60)
    t.coat((r<.452)&(r>.38)&arc,'525538',.57)
    t.coat((r<.452)&(r>.38)&(theta>3.74)&arc,'893A22',.52)
    marks=np.zeros_like(a,dtype=bool)
    for j in range(41):
        alpha=np.deg2rad(260*j/40)
        tick=(r>(.29 if j%5==0 else .341)) & (r<.438)
        marks|=tick&(np.abs(theta-alpha)<(.023 if j%5==0 else .011))
    t.coat(marks*worn,'27251E',.46)
    # Instrument facing, not an air meter for the player.
    t.coat((r<.055)|ink(a/.127,(b+.19)/.031),'302D24',.38)
    t.coat((r>.057)&(r<.073),'806138',.48)
    t.paint*=(.96+.12*t.blot+.046*t.grain)[...,None]
    t.deposit(ramp(.37,.49,r),.72)
    t.coat(t.scratches(35,(.025,.27),(.17,.57))*.39,'CEC6A8',.52,0,-.06)


def blade(t):
    # Parametric channels: v runs from the foot pocket towards the scalloped end.
    q=np.abs(t.x-.5)*2
    y=t.y
    ridge=np.minimum(np.abs(q-(.62+.13*y)),np.abs(q-(.33+.17*y)))
    guide=np.exp(-ridge/.027)*ramp(.18,.36,y)*(1-ramp(.83,.97,y))
    drain=clamp(np.exp(-np.abs(q-.944)/.03)+.85*guide)
    edge=ramp(.83,1,y)
    pocket=np.exp(-((y-.188)/.15)**2)*np.exp(-(q/.65)**2)
    contact=clamp(.23+.56*edge+.20*guide+.40*ramp(.77,1,q))
    grain=t.noise(190,25)
    t.paint*=(1+.097*t.coarse+.12*t.blot+.065*grain+.043*t.grain)[...,None]
    t.rough+=.077*t.blot+.052*t.grit+.033*t.grain
    t.height+=.055*t.grain+.038*t.grit+.063*grain
    t.coat(pocket*.42,'424337',.75)
    # Flexible composite can fade and gouge, never rust.
    fade=clamp(.54*contact+.18*t.coarse+.19*t.blot+.04*grain)
    t.coat(fade*.55,'90896B',.77,0,-.012)
    t.deposit(clamp(.62*drain+pocket*.76+.15*edge),.84)
    track=t.scratches(510,(.033,.32),(.14,.66),pi/2,.132,cluster=2)
    nick=t.scratches(200,(.016,.12),(.25,1.14),.67,.75,cluster=2)
    score=clamp((track*.88+nick)*(.54+contact*1.05))
    t.coat(score*.73,'ADA687',.57,0,-.32)
    abraded=ramp(.39,.89,.53*edge+t.crust+.50*nick)*contact
    t.coat(abraded*.82,'9F9679',.81,0,-.12)
    sand=clamp(ramp(.24,.56,t.crust+.16*grain)*contact*contact)
    t.coat(sand*.47,'C4BAA0',.87,0,.08)
