# SPDX-License-Identifier: GPL-3.0-only
"""Original orbital fingerprint artwork for the native UI. Only needed to regenerate the PNGs."""
from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np, math as m, random
from scipy.ndimage import gaussian_filter
out=Path(__file__).resolve().parents[2]/'Desktop'/'Assets'
S=3
def c(hex):return np.array(list(bytes.fromhex(hex)),float)
def xy(pt):return tuple(round(v*S) for v in pt)
def circ(draw,x,y,r,fill=None,outline=None,w=.6):
    draw.ellipse(xy([x-r,y-r,x+r,y+r]),fill,outline,max(1,round(S*w)))
def trace(d,pts,col,w=.65):
    d.line(list(map(xy,pts)),fill=col,width=max(1,round(w*S)),joint='curve')
def make(day):
    gen=random.Random(425)
    rng=np.random.default_rng(403)
    H,W=210,595
    cx,cy=400,106
    rad=78
    y,x=np.mgrid[:H*S,:W*S].astype('float32')/S
    def clip(x):return x.clip(0,1)
    def mix(a,b,t):return a+(b-a)*clip(t)[...,None]
    def glow(x0,y0,w,h):return np.exp(-((x-x0)/w)**2-((y-y0)/h)**2)
    X,Y=(x-cx)/rad,(y-cy)/rad
    r=np.hypot(X,Y)
    z=np.sqrt(clip(1-r*r))
    bg=c("FFF0DB" if day else "302440")
    tint=c("ED8A64" if day else "754460")
    pale=c("E47233" if day else "FFA16B")
    gold="#AF5E19" if day else "#FFBB76"
    def noise(scale):
        n=gaussian_filter(rng.normal(size=x.shape).astype('float32'),scale*S)
        return n/n.std()
    field=noise(5)*.36+noise(1)*.18+noise(16)*.6
    arc=np.exp(-((Y+X*.53+.12*np.sin(X*3.1)+field*.07)*1.85)**2)
    rgb=mix(bg,tint, .55*glow(cx,cy,246,172)+arc*(.20+.058*field))
    rgb=mix(rgb,pale,.3*np.exp(-abs(r-1)*7)+.055*np.exp(-abs(r-1)*2))
    # A warm terminator and a cooler, distant nebula.
    dawn=glow(cx-50,cy-56,84,49)
    rgb=mix(rgb,c('9296ED' if day else '454993'),glow(cx+97,cy+58,176,95)*.68)
    rgb=mix(rgb,c('FFAC59' if day else 'FF8557'),dawn*.76)
    rgb=mix(rgb,c('FFF5C4'),glow(cx-52,cy-58,38,21)*.75)
    # Spherical fingerprint projection. Whorls converge at the shadowed limb.
    a,b=.90*X-.436*Y, .436*X+.9*Y
    u=a+.28*z; v=b+.25*z
    u+=.22*np.sin(v*3.3+.55*np.cos(2*u))+.05*np.sin(6*v-2*u)
    v+=.21*np.sin(3.7*u+.4*np.sin(4*v))+.045*np.sin(5.6*u-v*4)
    phase=np.sqrt(u**2+(v*.8)**2+.006)*21.0+z*2.3+.09*field
    shade=clip(-X*.61-Y*.79+.53*z)
    rim=np.exp(-abs(r-1)*20)
    sea=mix(c('553263' if day else '241D47'),c('FFAC75' if day else 'DF7258'),.85*shade+.1*field)
    furrow=clip((np.cos(phase*2*np.pi)-.26)*3)*clip(z*4)
    sea=mix(sea,c('FFFFFF' if day else 'FFF7C5'),furrow*(.17+.54*shade+.13*field))
    sea=mix(sea,c('FFFABE' if day else 'FFE7A2'),rim*(.25+.75*shade))
    sea=mix(sea,c('F2FFFF'),np.exp(-abs(r-1)*65)*(.3+shade))
    sea=mix(sea,c("7798EE"),clip((X+Y)*.7)*(.08+.75*rim+.15*furrow))
    sea=mix(sea,c("FFF9DE"),glow(cx-49,cy-58,26,15)*.66)
    name='day' if day else 'night'
    def layer(data,alpha):
        img=Image.fromarray(data.clip(0,255).astype('uint8'))
        img.putalpha(Image.fromarray((clip(alpha)*255).astype('uint8')))
        return img
    def save(img,suffix):
        img.resize((W*2,H*2),Image.Resampling.LANCZOS).save(out/(name+suffix+'.png'))
    planet=layer(sea, (1-r)*230)
    save(planet,'-planet')
    im=Image.fromarray((rgb+rng.normal(size=r.shape)[...,None]*1.5).clip(0,255).astype('uint8'))
    d=ImageDraw.Draw(im,'RGBA')
    col=(119,60,95) if day else (255,226,183)
    for xx in range(cx%26,W,26):
        for yy in range(cy%26,H,26):
            if m.hypot(xx-cx,yy-cy)>rad+3:circ(d,xx,yy,.42,col+(60,))
    for _ in range(445):
        xx,yy=gen.uniform(0,W),gen.uniform(0,H)
        if m.hypot(xx-cx,yy-cy)<rad+3:continue
        circ(d,xx,yy,gen.uniform(.1,.86),col+(gen.randint(24,158),))
    for xx,yy,k in [(224,116,3),(302,40,4),(536,128,5),(137,71,1.6),(346,185,2.8),(550,39,2.5),(267,166,3)]:
        trace(d,[(xx-k,yy),(xx+k,yy)],col+(185,),.4)
        trace(d,[(xx,yy-k),(xx,yy+k)],col+(185,),.4)
        circ(d,xx,yy,.9,col+(255,))
    def orb(t,a,b,rot):
        return (cx+a*m.cos(t)*m.cos(rot)-b*m.sin(t)*m.sin(rot),cy+a*m.cos(t)*m.sin(rot)+b*m.sin(t)*m.cos(rot))
    for ra in [91,100,136]:
        circ(d,cx,cy,ra,None,col+((78 if ra==91 else 41),),.5)
    for i in range(144):
        ti=i*m.pi/72
        trace(d,[orb(ti,95,95,0),orb(ti,101 if i%6==0 else 97,101 if i%6==0 else 97,0)],col+(136 if i%6==0 else 70,),.6)
    # Separate the half-orbits so that the planet always occludes the far arc.
    front=Image.new('RGBA',im.size)
    overlay=ImageDraw.Draw(front)
    for a,b,angle in [(163,38,-.376),(168,42,-.376),(126,50,.61)]:
        for painter,start in [(d,m.pi),(overlay,0)]:
            trace(painter,[orb(t,a,b,angle) for t in np.linspace(start,start+m.pi,400)],
                  col+(210 if a==163 else 87,),1.12 if a==163 else .66)
    for t,a,b,rot,rr in [(2.48,163,38,-.376,3.2),(.82,163,38,-.376,2.7),(5.55,126,50,.61,2.2)]:
        xx,yy=orb(t,a,b,rot)
        painter=overlay if t<m.pi else d
        circ(painter,xx,yy,rr+3,None,gold,.55)
        circ(painter,xx,yy,rr,'#F77030' if day else '#FFE4A4')
    # Small tracking marks.
    for a,b,di in [(275,34,1),(531,174,-1)]:
        trace(d,[(a,b+8*di),(a,b),(a+di*8,b)],col+(137,),.77)
    alpha=clip((x-54)/216)
    im.putalpha(Image.fromarray((alpha**2*(3-2*alpha)*255).astype('uint8')))
    save(im,'-sky')
    save(front,'-orbit')
    save(Image.alpha_composite(Image.alpha_composite(im,planet),front),'')
if __name__=="__main__":
    from badge import save
    for day in (True,False):
        make(day)
    save()
