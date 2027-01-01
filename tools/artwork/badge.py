# SPDX-License-Identifier: GPL-3.0-only
"""Render the SMT icon directly at the pixel density of each target."""
import io
from pathlib import Path
from struct import pack
import numpy as np
from PIL import Image, ImageDraw

assets = Path(__file__).resolve().parents[2]/'Desktop'/'Assets'
sizes = (16,20,24,28,32,36,40,44,48,56,60,64,72,80,96,128,160,192,224,256)
def rgb(x):
    return np.array(tuple(bytes.fromhex(x)),dtype='float32')
def sat(x):return np.clip(x,0,1)
def mix(a,b,t):
    return a+(b-a)*sat(t)[...,None]

def render(n,tile=True,light=False):
    ss=max(3, min(28, 690//n))
    if n>=512:ss=2
    side=n*ss
    y,x=np.mgrid[:side,:side].astype('float32')
    x=(x+.5)*2/side-1
    y=(y+.5)*2/side-1
    def peak(cx,cy,w,h):
        return np.exp(-((x-cx)/w)**2-((y-cy)/h)**2)
    def img(a):
        return Image.fromarray(np.round(a.clip(0,255)).astype('uint8'))
    def paint(clr,alpha):
        layer=img(clr);layer.putalpha(img(255*alpha))
        return layer
    im=Image.new('RGBA',(side,side))
    if tile:
        radius=.49 if n>=32 else .41
        a=np.absolute(x)-(1-radius)
        b=np.absolute(y)-(1-radius)
        dist=radius-np.hypot(np.maximum(a,0),np.maximum(b,0))
        wall=mix(rgb('091932'),rgb('224C78'),(.34-.39*y-.24*x))
        wall=mix(wall,rgb('060F28'),peak(.12,.22,.77,.62)*.7)
        wall=mix(wall,rgb('187783'),peak(.68,-.55,.97,.69)*.43)
        wall=mix(wall,rgb('254AA3'),peak(-.54,.91,.83,.41)*.44)
        edgeWidth=.013 if n>=64 else .026
        edge=sat(1-dist/edgeWidth)
        wall=mix(wall,rgb('AACDEE'),edge*(.32-y*.2-x*.035))
        im=paint(wall,(dist>=.002).astype(float))
    size=.795 if tile else .995
    small=sat((40-n)/24)
    size+=small*.07 if tile else 0.
    u=x/size;v=y/size
    if tile:
        glow=peak(0,0,.32,.32)
        im=Image.alpha_composite(im,paint(np.broadcast_to(rgb('5FBEFF'),(side,side,3)),glow*.36))
    r=np.hypot(u,v)
    ang=np.arctan2(-v,u)
    # A pair of tidal arms curling around the central star.
    for i in (0,1):
        t=(ang-.37-np.pi*i)%(np.pi*2)
        w=t/(np.pi*1.26)
        outer=1.02-.06*w-(.451-.098*small)*w**2.15
        inner=outer-(.343+.034*small)*(sat(np.sin(np.pi*sat(w)))**.91)*(1.08-.22*w)
        band=sat((r-inner)/(outer-inner+.000001))
        clr=mix(rgb('275AB3' if not light else '164996'),rgb('84C5FF' if not light else '3F97CA'),.5-.5*np.cos(6*w)) if i else mix(rgb('0C899B' if not light else '07607D'),rgb('6FF6E1' if not light else '00A798'),.5-.5*np.cos(6*w))
        clr=mix(clr,rgb('B6EAFF' if i else 'C8FFF3'),.38*band**4*(1-small)*np.sin(np.pi*sat(w)))
        clr=mix(clr,rgb('1B448B' if i else '0D4E93'),.45*(1-band)**2*(1-small))
        valid=(w<1)&(r<outer)&(r>inner)
        im=Image.alpha_composite(im,paint(clr,valid.astype(float)))
    h=(.57-small*.055)
    k=(.442-small*.017)
    p=.595+small*.16
    shape=(np.abs(u)/k)**p+(np.abs(v)/h)**p
    star=mix(rgb('A4D9FF' if not light else '184081'),rgb('FFFFFF' if not light else '132B47'),.88-v*1.1-u*.27)
    if n>=40:
        star=mix(star,rgb('C4E6FF' if not light else '21577A'),.6*((v>u*h/k)^(v>-u*h/k))*(.46+u))
    im=Image.alpha_composite(im,paint(star,(shape<=1).astype(float)))
    return im.resize((n,n),Image.Resampling.LANCZOS)

def save():
    # ICO files store separately rendered images, even for fractional DPI.
    images=[]
    for n in sizes:
        buf=io.BytesIO()
        render(n).save(buf,format="PNG",compress_level=9)
        images.append(buf.getvalue())
    offset=6+16*len(images)
    with (assets/'smt.ico').open('wb') as ico:
        ico.write(pack('<HHH',0,1,len(images)))
        for n,blob in zip(sizes,images):
            ico.write(pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(blob),offset))
            offset+=len(blob)
        for blob in images:ico.write(blob)
    render(512).save(assets/'icon.png')
    for suffix in ('day','night'):
        render(256,False,suffix=='day').save(assets/f'logo-{suffix}.png')

def sheet():
    canvas=Image.new('RGB',(814,280),'#101D2E')
    ImageDraw.Draw(canvas).rectangle((407,0,814,280),fill='#E6EEF5')
    for i,d in enumerate((False,True)):
        for xx,yy,n,tile in [(28,26,140,True),(207,26,140,False),(28,194,16,True),(64,194,20,True),(106,194,24,True),(150,194,32,True),(207,194,40,True),(275,194,48,True),(339,194,44,False)]:
            ic=render(n,tile,d if not tile else False)
            canvas.paste(ic,(xx+i*407,yy),ic)
    canvas.save(Path(__file__).parent/'icon-check.png')
if __name__=='__main__':
    import sys
    if "--proof" not in sys.argv:save()
    sheet()
