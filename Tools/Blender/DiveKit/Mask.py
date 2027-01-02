"""27 • Twin lens mask with temporal quick release, wraparound skirt and split strap.
The pivot lies between the lenses. +Y runs toward the crown of the wearer.
"""
from Fabrication import *

def rounded(points,iterations):
    p=[Vector(x) for x in points]
    for _ in range(iterations):
        p=[a.lerp(b,t) for a,b in zip(p,p[1:]+p[:1]) for t in (.26,.74)]
    return p

def mask(g):
    lod=g.lod
    # Teardrop lenses give more downward vision towards the centre of the face.
    eye=rounded([(27,26),(8,29),(-19,27),(-29,23),(-31,11),(-29,0),
                 (-19,-19),(-14,-27),(0,-29),(20,-24),(30,-14),(32,7),(31,20)],g.choose(2,1,0))
    for side in (-1,1):
        turn=rotate(side*11)
        centre=Vector((side*39,0,3))
        def loop(offset,factor,shift=0,curve=0):
            return [centre+turn@Vector((side*(x*factor+shift),offset+curve*(x/32)**2,z*factor))
                    for x,z in eye]
        def layers(mat,profile,solid=False):
            g.shell(mat,[loop(*a) for a in profile],closed=not solid)
        # One continuous return lip behind the rigid frame.
        skirt=[(-5,1.14),(5,1.19),(15,1.24,.6,1),(24,1.29,1,2.4),
               (27,1.31,1.6,2.5),(29,1.3,1.6,2.5),(29.2,1.22,1.6,2.5),
               (23,1.19,1,2.4),(14,1.13,.6,1),(-5,1.02)]
        if lod:skirt=[skirt[k] for k in ([0,2,4,6,8,9] if lod==1 else [0,4,6,9])]
        layers('rubber',skirt)
        frame=[(5.5,1.12),(3,1.205),(-6.3,1.205),(-9,1.155),(-9.5,1.09),
               (-7,1.023),(3.8,1.026)]
        if lod:frame=[frame[k] for k in [1,2,4,6]]
        layers('olive',frame)
        surround=[(-6,1.094),(-10,1.111),(-12,1.085),(-12,1.025),(-10.2,1.003),(-6,1.003)]
        if lod:surround=[surround[k] for k in [0,2,3,5]]
        layers('aged',surround)
        # Sealed opaque visor for the world model, including internal rubber gasket.
        if lod<2:layers('graphite',[(-7,1.025),(-10.4,1.025),(-10.4,.953),(-6.9,.934)])
        layers('lensL' if side==1 else 'lensR',[(-5.3,1.039),(-8.15,1.015),(-8.93,.935)] if lod==0 else [(-5.3,1.039),(-8.67,1.025)],True)
        if lod==0:
            layers('graphite',[(.2,1.194),(.25,1.214),(1.6,1.214),(1.62,1.196)])
        # Buckle projects outward so it can be operated with gloves.
        attach=rotate(side*9)
        g.box('graphite',(side*77,19,4),(25,32,31),6,2,attach@FRONT)
        g.box('oxide',(side*87,22,4),(28,22,10),5,1.6,attach@RIGHT)
        if lod<2:
            g.box('gunmetal',(side*84,37,4),(32,19,12),4,1.3,attach@RIGHT)
            g.disc('steel',(side*92,19,4),5.4,3.8,RIGHT,1,g.choose(20,12,6))
            g.disc('rubber',(side*94,19,4),2.6,2.4,RIGHT,.6,g.choose(10,8,5))
            g.box('aged',(side*79,6,4),(13,22,6),3,1,attach@FRONT)
            if lod==0:
                for k in (-6,0,6):
                    g.box('graphite',(side*78.8,2.9,4+k),(7.7,1.9,1.8),.9,.45,attach@FRONT,sub=1)
                for k in (-1,1):
                    g.box('graphite',(side*90.4,37,4+10*k),(7,12,2.7),2,.5,attach@RIGHT,sub=1)
        g.band('webbing',[(side*82,34,4),(side*88,58,4),(side*91,81,4),
                         (side*92,106,5),(side*90,128,5)],26,4.6,initial=Z)
        if lod<2:
            g.box('olive',(side*91,78,4),(31,15,9),3.7,1,RIGHT)
            g.box('rubber',(side*95,77,4),(22,7,3),2,.75,RIGHT,sub=1)
            g.box('graphite',(side*90,127,5),(30,17,8.5),4,.9,rotate(side*8)@RIGHT)
    # Split soft strap distributes tension across the occiput. Two slices join at each temple.
    for branch in (-1,1):
        path=[(90,122,5+branch*5),(86,146,5+branch*9),
              (72,176,5+branch*16),(50,196,6+branch*21),(25,207,6+branch*24),
              (0,210,6+branch*25)]
        full=path+[(-x,y,z) for x,y,z in path[-2::-1]]
        g.band('rubber',full,14.4,4.2,initial=Z,steps=g.choose(3,2,1))
        if lod==0:
            g.band('olive',[(x*1.019,y+(y-122)*.026,z) for x,y,z in full],3,1.5,initial=Z,steps=3)
    # Flexible pressure equalisation pocket, relieved beneath the bridge.
    shape=[(-42,-9,16,16),(-40,-8,29,25),(-35,-8,35,34),(-29,-9,35,39),
           (-23,-8,34,38),(-13,-6,26,34),(-2,-5,18,30),(10,-3,15,24),(16,-1,12,18)]
    if lod:shape=[shape[k] for k in ([0,2,3,5,7,8] if lod==1 else [0,3,6,8])]
    g.shell('rubber',[[Vector((x*w*.5,cy+y*d*.5,z)) for x,y in circle(g.choose(24,16,9))]
                      for z,cy,w,d in shape])
    bridge=rounded([(18,17),(14,24),(0,26),(-14,24),(-18,17),(-15,8),(-9,5),(0,8),(9,5),(15,8)],g.choose(2,1,0))
    rail=[(6,.9),(-10,1),(-16,1),(-18,.89)] if lod==0 else [(6,.96),(-17,1)]
    g.shell('olive',[[Vector((x*f,y,16+(z-16)*f)) for x,z in bridge] for y,f in rail])
    if lod<2:
        g.box('graphite',(0,-18.5,16),(22,12,4),3.7,1,FRONT)
        g.box('oxide',(0,-20.4,16),(14,6,2.2),1.9,.6,FRONT)
        if lod==0:
            for side in (-1,1):
                g.disc('steel',(side*11,-18.2,20),1.4,3.2,FRONT,.35,10)
