"""Salvage containers, tide repeater and quartermaster terminal."""
from fittings import *

def latch(g,p,side):
    p=V(p)
    g.box(p,(.092,.157,.045),'Steel',.01)
    g.box(p+NORTH*(side*.022),(.065,.098,.039),'Tin',.009)
    if g.lod:return
    g.box(p+NORTH*(side*.044)+UP*.028,(.029,.023,.009),'Rubber')
    g.pipe(p-RIGHT*.045-UP*.023,p+RIGHT*.045-UP*.023,.017,'Weld',8)

def hardcase(g,w,h,d,mat,trim,deep=False):
    a=V((0,h*.5,0))
    g.box(a-UP*(h*.08),(w-.053,h*.825,d-.05),mat,.042)
    g.box((0,h*.753,0),(w,.066,d),trim,.018)
    g.box((0,h*.813,0),(w-.007,.022,d-.008),'Rubber',.007)
    g.box((0,h*.903,0),(w-.026,h*.177,d-.025),mat,.028)
    g.box((0,h,0),(w*.681,.022,d*.558),trim,.005)
    for s in (-1,1):
        for t in (-1,1):
            p=V((s*(w*.5-.059),h*.476,t*(d*.5-.057)))
            g.box(p,(.114,h*.966,.114),trim,.022)
            if g.lod<2:
                for k in (-1,1):
                    q=p+UP*((.402*h)*k+.022)
                    g.box(q,(.128,.104,.125),'Steel' if deep else 'Rubber',.016)
        if g.lod<2:
            for j in (-1,1):
                latch(g,(j*w*.304,h*.741,s*d*.497),s)
            # Material transitions on the lid continue down the side.
            g.box((s*w*.342,h+.012,0),(.049,.035,d-.04),'Tin' if deep else 'Steel',.008)
            for i in range(7):
                x=w*(i-3)/10
                g.box((x,h*.37,s*(d*.5-.018)),(.043,h*.566,.042),mat,.008)
            p=V((s*(w*.5-.005),h*.526,0))
            g.box(p,(.045,.172,.315),'Graphite',.017)
            g.pipe(p-NORTH*.137,p+NORTH*.137,.024,'Tin',7)
            if not g.lod:
                for j in (-1,1):
                    b=p+NORTH*(.127*j)
                    c=b+RIGHT*(s*.048)-UP*.079
                    g.pipe(b,c,.014,'Steel',8)
                q=p+RIGHT*(s*.048)-UP*.079
                g.pipe(q-NORTH*.127,q+NORTH*.127,.019,'Rubber',9)
    g.socket('Lid',(0,h*.81,d*.5))

def repeater(g,trader):
    color='HullGreen' if trader else 'Engine'
    h=.65 if trader else .59
    hardcase(g,.831,h,.536,color,'Weld')
    p=V((0,h+.053,.071))
    g.box(p,(.662,.074,.338),'Steel',.028)
    g.box(p+UP*.216,(.63,.406,.267),color,.033)
    a=p+UP*.22-NORTH*.153
    g.box(a,(.567,.342,.109),'Carbon',.021)
    g.box(a-NORTH*.056+RIGHT*.052,(.402,.251,.023),'Glass',.009)
    if g.lod<2:
        for i in range(4):
            q=a+UP*(i*.071-.108)-RIGHT*.201
            g.pipe(q,q-NORTH*.069,.023,'Lamp' if i==3 else 'Tin',8)
        q=a+NORTH*.251+UP*.211-RIGHT*.26
        g.pipe(q,q+UP*.289,.03,'Graphite',8)
        g.pipe(q+UP*.213,q+UP*.941,.008,'Steel',6,.005)
        g.pipe(q+UP*.895,q+UP*.939,.013,'Red',7)
        if not g.lod:
            for i in range(6):
                a=p+RIGHT*(.16+.027*i)+UP*.419
                g.box(a,(.009,.013,.141),'Rubber')
            cable(g,p+RIGHT*.286,p-RIGHT*.276-UP*.278-NORTH*.373,.316,.012,'Wire',17)
    if trader:
        g.box((0,.086,0),(1.386,.174,.814),'Pier',.018)
        for k in range(3):
            g.box((-.553,.214+.056*k,0),(.249,.052,.372),'Linen' if k!=1 else 'Leather',.014)
    else:
        a=p+UP*.514+NORTH*.127+RIGHT*.107
        g.pipe(p+UP*.39+RIGHT*.114,a,.04,'Tin',7)
        g.pipe(a,a+UP*.173-NORTH*.189,.087,'Cabin',13,.296)
        g.pipe(a+UP*.174-NORTH*.19,a+UP*.179-NORTH*.193,.274,'Steel',14)
        g.pipe(a,a+UP*.278-NORTH*.296,.029,'Graphite',7)

def cache(g,key):
    if key=='Supplies':
        supply(g,0,.323,0,.997,.646,.751)
        g.socket('Lid',(0,.611,.36))
    elif key in ('Trader','Signal'):repeater(g,key=='Trader')
    elif key=='Medical':
        hardcase(g,.857,.547,.528,'Cabin','Petrol')
        for s in (-1,1):
            p=V((0,.272,s*.281))
            g.box(p,(.278,.273,.033),'Petrol',.008)
            g.box(p+NORTH*(s*.017),(.216,.059,.013),'Foam')
            g.box(p+NORTH*(s*.021),(.059,.212,.013),'Foam')
        g.box((0,.568,0),(.276,.031,.072),'Foam')
        g.box((0,.57,0),(.072,.031,.247),'Foam')
    elif key=='Marine':
        hardcase(g,1.176,.621,.717,'HullBlue','HullYard')
        for j in range((5,3,1)[g.lod]):
            ring(g,(.031,.648+.038*j,0),.216,.026,'Rope',UP,19-g.lod*5,6)
    elif key=='DeepCache':
        hardcase(g,1.131,.751,.741,'HullYard','Weld',True)
        for s in (-1,1):
            p=V((s*.48,.496,0))
            g.pipe(p-NORTH*.355,p+NORTH*.355,.116,'Steel',12)
            g.pipe(p-NORTH*.366,p+NORTH*.366,.063,'Weld',12)
        ring(g,(0,.867,0),.187,.027,'Red',UP,18,6)
        g.pipe((0,.739,0),(0,.903,0),.05,'Brass',9)
        for j in range(4):
            p=V((0,.866,0));g.pipe(p,p+radial(j*pi*.5)*.177,.016,'Weld',6)
        g.box((0,.561,-.394),(.315,.091,.053),'Graphite',.012)
        for j in range(3):g.box((j*.094-.094,.561,-.424),(.066,.038,.015),'Lamp' if j==0 else 'Petrol')
    elif key=='Tools':
        g.box((0,.269,0),(.926,.514,.496),'HullRed',.039)
        for i in range(3):
            p=V((0,.099+.145*i,-.253))
            g.box(p,(.852,.134,.042),'Plate',.013)
            g.box(p+UP*.026-NORTH*.032,(.59,.024,.048),'Tin')
        g.box((0,.581,0),(.968,.149,.529),'HullRed',.034)
        g.box((0,.498,0),(.952,.025,.541),'Steel')
        for s in (-1,1):
            latch(g,(s*.349,.493,-.272),-1)
            g.box((s*.163,.697,0),(.036,.104,.097),'Steel',.008)
        g.box((0,.759,0),(.372,.059,.084),'Rubber',.018)
        g.socket('Lid',(0,.52,.264))
    else:
        hardcase(g,.978,.656,.643,'Engine','Graphite')
        for s in (-1,1):
            p=V((0,.343,s*.339))
            g.box(p,(.41,.2,.04),'Carbon',.01)
            for j in range(6):
                g.box(p+NORTH*(s*.022)+RIGHT*(.203-j*.026-.057),(.011,.116,.01),'Steel')
            g.box(p+NORTH*(s*.029)-RIGHT*.11,(.109,.053,.015),'Lamp')
    g.socket('Use',(0,.52,0))
