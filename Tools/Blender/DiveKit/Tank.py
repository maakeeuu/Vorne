"""Bottle 29. Back-plate to +Y, spectacle side to -Y. Dimensions in millimetres."""
from Fabrication import *

def tank(g):
    lod=g.lod
    n=g.choose(44,24,12)
    head=g.choose(24,14,8)
    # Rolled shoulder, continuous profile. Side UV seam is hidden against the back plate.
    shape=[(12,61),(19,76),(31,85),(49,88),(495,88),(514,86.9),
           (533,82),(550,73),(564,60),(575,44),(582,25)]
    if lod==1: shape=[shape[i] for i in [0,2,3,4,6,8,10]]
    if lod==2: shape=[shape[i] for i in [0,3,4,7,10]]
    g.lathe('tank',(0,0,0),shape,n,heights=[(z-12)/570 for z,r in shape],ends=('olive','oxide'))
    boot=[(0,86),(4,92.5),(13,93),(18,91),(65,91),(70,89),(70,84),(5,84)]
    if lod: boot=[(0,92),(68,91),(68,84),(0,84)]
    g.lathe('rubber',(0,0,0),boot,n,closed=True)
    g.disc('graphite',(0,0,6),87,10,bevel=2,n=n)
    if lod<2:
        for h in (24,51):
            g.lathe('graphite',(0,0,h),[(-3,90),(-2,93),(2,93),(3,90)],n,closed=True)
    if lod==0:
        for i in range(14):
            angle=2*pi*i/14
            m=Matrix.Rotation(angle,3,'Z')
            g.box('rubber',m@Vector((0,-91.8,37)),(12,4,20),2,1,m,sub=1)
    # Padded mounting spine. The two carriers slide into the same attachment points.
    g.box('graphite',(0,90,281),(144,400,29),18,5,FRONT)
    g.box('rubber',(0,105,281),(121,379,17),18,4,FRONT)
    for side in (-1,1):
        g.box('gunmetal',(side*54,78,284),(23,331,33),8,3,FRONT)
        if lod<2:
            g.box('webbing',(side*62,103,309),(30,343,15),7,1.3,FRONT)
            g.band('webbing',[(side*56,90,450),(side*97,103,411),(side*110,100,322),
                              (side*106,101,220),(side*58,91,157)],35,8,initial=X)
            g.box('steel',(side*105,91,259),(34,22,17),4,2,FRONT,sub=1)
    for h in (151,418):
        g.lathe('rubber',(0,0,h),[(-20,87),(-19,91),(19,91),(20,87)],n,closed=True)
        g.lathe('webbing',(0,0,h),[(-16,90),(-16,94),(16,94),(16,90)],n,closed=True)
        clasp=rotate(-26 if h==151 else 35)
        g.box('steel',clasp@Vector((0,-96.8,h)),(47,35,10),4,1.7,clasp@FRONT,sub=1)
        if lod<2:
            g.box('graphite',clasp@Vector((0,-101,h)),(33,26,6),3,1,clasp@FRONT,sub=1)
            g.box('oxide',clasp@Vector((0,-105,h)),(23,13,5),2,1,clasp@FRONT,sub=1)
            if lod==0:
                for s in (-1,1):
                    g.disc('gunmetal',clasp@Vector((s*19,-100.8,h)),2.9,3,clasp@FRONT,.6,8)
            g.box('steel',(-93,6,h),(15,39,45),4,1.5,RIGHT,sub=1)
            g.box('rubber',(-101,6,h),(19,25,11),3,1.5,RIGHT,sub=1)

    g.disc('gunmetal',(0,0,582),33,18,bevel=3,n=head)
    g.disc('brass',(0,0,599),23,28,bevel=2,n=10)
    g.box('brass',(0,0,619),(49,42,38),8,3)
    g.disc('steel',(0,-27,619),19,26,FRONT,3,head)
    g.disc('graphite',(0,-40,619),15,7,FRONT,1,head)
    g.disc('steel',(35,0,620),13,42,RIGHT,2,head)
    g.disc('oxide',(66,0,620),24,32,RIGHT,3,head)
    g.disc('gunmetal',(-37,0,619),14,33,RIGHT,2,12)
    g.disc('brass',(-56,0,619),11,14,RIGHT,1.5,8)
    if lod==0:
        for i in range(10):
            a=rotate(36*i,'X')
            g.box('oxide',Vector((66,0,620))+a@Vector((0,0,23)),(25,6,5),2,1,a,sub=1)
        g.disc('aged',(82,0,620),13,3,RIGHT,.6,16)
        g.disc('steel',(84.6,0,620),5,4,RIGHT,.6,8)
        g.disc('brass',(0,-45,619),9,7,FRONT,1.7,12)
    # Carry handle and captive port protection.
    arc_count=g.choose(7,4,2)
    half=[(-59,58,469),(-65,58,536),(-65,46,600)]
    for j in range(arc_count+1):
        a=j*pi/(2*arc_count)
        half.append((-38-27*cos(a),40,636+27*sin(a)))
    g.tube('graphite',half+[(-x,y,z) for x,y,z in half[::-1]],10,steps=1)
    g.disc('oxide',(0,40,663),13,72,RIGHT,2.4,g.choose(18,10,6))
    # A clipped high-pressure hose returns to the dial instead of hanging in space.
    g.tube('rubber',[(-58,0,619),(-87,-3,613),(-112,-14,579),(-117,-24,516),
                     (-110,-31,423),(-102,-45,371),(-91,-61,342)],6.5)
    dial=rotate(-29,'Z')
    mount=Vector((-85,-68,318))
    g.disc('rubber',mount,34,29,dial@FRONT,4,g.choose(32,18,10))
    g.disc('gunmetal',mount+dial@Vector((0,-15,0)),30,9,dial@FRONT,1.6,head)
    g.disc('aged',mount+dial@Vector((0,-20.4,0)),25,3,dial@FRONT,n=head,ends=('aged','dial'))
    if lod<2:
        g.torus('brass',mount+dial@Vector((0,-21,0)),26,2.1,dial@FRONT,head)
        needle=dial@FRONT@rotate(-38)
        g.box('graphite',mount+needle@Vector((0,8.0,22.3)),(2.4,21,1.8),.6,.32,needle,sub=1)
        g.disc('brass',mount+dial@Vector((0,-23,0)),3.3,3,dial@FRONT,.4,10)
    # A second line is routed around the shoulder; regulator clipped to the lower band.
    g.disc('brass',(0,0,646),12,21,bevel=1.5,n=10)
    g.tube('rubber',[(0,0,651),(13,-1,679),(59,0,686),(110,8,655),(125,9,561),
                     (116,4,393),(120,-15,211),(111,-46,166),(93,-59,149)],8.8)
    ring=rotate(39,'Z')
    lower=Vector((71,-77,149))
    g.disc('graphite',lower,37,35,ring@FRONT,5,g.choose(32,16,10))
    g.disc('olive',lower+ring@Vector((0,-19,0)),31,9,ring@FRONT,1.7,head)
    if lod<2:
        g.disc('rubber',lower+ring@Vector((0,-24,0)),23,7,ring@FRONT,1.6,head)
        g.disc('oxide',lower+ring@Vector((0,-28,0)),14,4,ring@FRONT,.9,head)
        g.torus('steel',lower+ring@Vector((0,-22,0)),30,1.6,ring@FRONT,head)
        g.box('rubber',lower+Vector((0,0,-36)),(51,26,18),7,3,ring)
        if lod==0:
            for j in range(8):
                mat=ring@FRONT@rotate(j*45)
                g.box('gunmetal',lower+mat@Vector((0,18,27)),(3.2,6,2.4),.9,.45,mat,sub=1)
        for h in (150,418):
            g.box('gunmetal',(99,9,h),(46,33,23),6,2)
            g.box('oxide',(119,7,h),(23,28,28),6,2)
