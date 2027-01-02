"""30 • Sealed lamp. Palm datum at the origin; emitter along -Y.
No real light, emission or power state is baked into this static piece of equipment.
"""
from Fabrication import *

def lamp(g):
    lod=g.lod
    n=g.choose(32,16,10)
    m=g.choose(16,12,8)
    def disk(mat,h,r,t,b=0,sides=None):
        g.disc(mat,(0,-h,0),r,t,FRONT,b,sides or n)
    def turn(mat,profile,closed=False,sides=None):
        g.lathe(mat,(0,0,0),profile,sides or n,FRONT,closed)
    def rim(mat,h,w,r,d,bevel=.6):
        a=h-w*.5;b=h+w*.5
        form=[(a,r-bevel),(a+bevel,r),(b-bevel,r),(b,r-bevel),(b,r-d),(a,r-d)]
        if lod or w<5:form=[(a,r),(b,r),(b,r-d),(a,r-d)]
        turn(mat,form,True)
    # Continuous waterproof tube and rear battery cap.
    core=[(-72,16.3),(-69,19.5),(-60,19.5),(-58.5,19),(-51,19),(38,19.4),
          (41,21.4),(62,21.4),(65,19.5)]
    if lod:core=[core[i] for i in [0,1,5,6,8]]
    turn('olive',core)
    disk('gunmetal',-69,21.3,11,1.9)
    disk('rubber',-74.7,18.3,4,1)
    if lod<2:
        rim('aged',-62.8,3,21.3,3)
        rim('graphite',-56.9,5.6,20.8,2.4)
    grip=[(-52,19),(-51,21.1),(-48,21.9),(-42,21.1),(26,21.4),(31,22.3),(34,21.6),(35,18.3),(-52,18.5)]
    if lod:grip=[grip[k] for k in (1,2,5,7,8)]
    turn('rubber',grip,True)
    if lod<2:
        for i in range(10 if lod==0 else 8):
            rot=rotate(i*(36 if lod==0 else 45),'Y')
            g.box('graphite',rot@Vector((0,8,21.2)),(7.4,67,2.42),3,1.05,rot,sub=1)
        for h in (-46,30):
            rim('olive',h,4.1,22.6,2.2)
        if lod==0:
            for h in (-29,-10,9):
                rim('rubber',h,2.25,22.98,2.1,.4)
    # Oxide red magnetic switch with a tactile ridge and guarded shoulders.
    disk('olive',45,23.5,23,1.6)
    if lod<2:rim('aged',38,3,23.96,2)
    g.box('graphite',(0,-44,22),(25,26,10),7,1.3,sub=2)
    g.box('oxide',(0,-43,27),(17,18,6),4.8,1.8,sub=2)
    if lod==0:
        for s in (-1,1):
            g.box('gunmetal',(s*12.3,-45,24),(4.1,26,7.3),2,1,sub=1)
        for y in (-40,-44,-48):
            g.box('oxide',(0,y,30.1),(11,2.1,1.3),.75,.4,sub=1)
    # Flaring head, torque flats and double protective bezel.
    head=[(52,21.4),(54,25),(59,27.5),(70,32.2),(76,34),(92,34),(96,32),
          (96,28.6),(91,27.9),(73,19.3),(67,9.3),(65,7),(58,7),(58,19)]
    if lod:head=[head[k] for k in [0,2,4,5,7,9,10,12,13]]
    turn('olive',head,True)
    if lod<2:
        for h,rad in ((57,28.2),(63,30.8),(69,33.2)):
            rim('gunmetal',h,3.8,rad,4.9)
        rim('aged',76.5,5,34.4,2.8)
        if lod==0:
            rim('brass',72.3,2,34.8,3.4,.42)
    rim('oxide',87,15,36.5,4.7,1.4)
    if lod<2:
        for i in range(12):
            rot=rotate(30*i,'Y')
            g.box('oxide',rot@Vector((0,-87,36.5)),(7.1,12.4,3.4),2.6,.9,rot,sub=1)
    rim('rubber',98.2,9.8,35.8,7.8,1.25)
    rim('steel',100.1,4.5,29.3,3.0,.62)
    if lod==0:
        for i in range(6):
            rot=rotate(i*60,'Y')
            g.box('graphite',rot@Vector((0,-103,32.5)),(10,6,5),2,1,rot,sub=1)
    # Recessed cold mirror. Reflector is visible in an unlit state in the world mesh.
    mirror=[(97,28.8),(99,27.5),(99.5,26.8),(96,26.2),(91,25.8),
            (85,23.1),(80,20.6),(76,17),(72,12),(71,9.2),(69,8.5),
            (68,12),(76,20),(90,28)]
    if lod:mirror=[mirror[k] for k in (0,2,4,6,8,10,11,13)]
    turn('silver',mirror,True)
    disk('gunmetal',69.6,11.3,6,1.35,m)
    disk('aged',73.5,8,3.6,.65,m)
    if lod<2:
        g.box('brass',(0,-75.5,0),(9,9,1.9),1,.4,FRONT,sub=1)
        g.box('aged',(0,-76.4,0),(6,6,1.7),.8,.4,FRONT,sub=1)
        g.torus('steel',(0,-95.7,0),26.3,.92,FRONT,n)
    # Recessed eye, doubled shock cord and an oxide red spring lock. No hanging loose geometry.
    g.torus('gunmetal',(0,78,-7),7,2.9,I,g.choose(18,12,8))
    cord=[(5.3,82.6,-7),(4.5,88,-13),(4,95,-18),(9,115,-26),(11,136,-34),
          (4,150,-42),(-7,151,-44),(-16,140,-40),(-12,117,-31),(-4,96,-22),(-4.4,88,-15),(-5.3,82.6,-7)]
    if lod==2:cord=[cord[k] for k in [0,2,4,6,8,10,11]]
    g.tube('rubber',cord,2.4,n=g.choose(8,6,5),steps=g.choose(3,2,1))
    g.box('oxide',(0,97,-20),(18,13,13),4,1.5,rotate(-24,'X'),sub=g.choose(3,1,0))
    if lod<2:
        g.disc('graphite',(10,97,-20),5.4,4.8,RIGHT,1.3,m)
