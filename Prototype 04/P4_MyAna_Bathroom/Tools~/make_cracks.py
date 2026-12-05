import random, math
from PIL import Image, ImageDraw
W,H=512,640
random.seed(3)
cx,cy=W*0.47,H*0.42   # where the fist lands, about face height
def crack_path(ang,length,jit=0.35,step=14):
    pts=[(cx,cy)]; a=ang; x,y=cx,cy; L=0
    while L<length:
        a+=random.uniform(-jit,jit)*0.5
        x+=math.cos(a)*step; y+=math.sin(a)*step; L+=step
        pts.append((x,y))
    return pts
radials=[]
for i in range(16):
    ang=i/16*2*math.pi+random.uniform(-0.15,0.15)
    radials.append((ang,random.uniform(0.5,1.0)))
branches=[]
for ang,f in radials:
    for k in range(2):
        branches.append((ang+random.uniform(-0.6,0.6),random.uniform(0.15,0.45),random.uniform(0.25,0.8)))
def draw_stage(n):
    img=Image.new("RGBA",(W,H),(0,0,0,0)); d=ImageDraw.Draw(img)
    reach=[0.28,0.6,1.25][n]
    count=[7,12,16][n]
    paths=[]
    for ang,f in radials[:count]:
        p=crack_path(ang,f*reach*W*0.75); paths.append(p)
        d.line(p,fill=(235,240,245,255),width=3)
        d.line([(x+1,y+1) for x,y in p],fill=(40,40,45,255),width=1)
    if n>=1:
        for r in ([28,60] if n==1 else [28,60,105,160]):
            pts=[]
            for t in range(0,361,12):
                a=math.radians(t); rr=r*random.uniform(0.85,1.15)
                pts.append((cx+math.cos(a)*rr,cy+math.sin(a)*rr))
            for i in range(0,len(pts)-1,2):
                d.line(pts[i:i+2],fill=(225,230,238,255),width=2)
        for (ang,start,ln) in branches[: (10 if n==1 else 30)]:
            sx=cx+math.cos(ang)*start*W*reach*0.6; sy=cy+math.sin(ang)*start*W*reach*0.6
            a=ang+random.choice([-1,1])*random.uniform(0.4,1.0); x,y=sx,sy; p=[(x,y)]
            for _ in range(int(ln*8)):
                a+=random.uniform(-0.3,0.3); x+=math.cos(a)*12; y+=math.sin(a)*12; p.append((x,y))
            d.line(p,fill=(220,226,232,255),width=2)
    # crushed centre
    rad=[10,22,40][n]
    for _ in range([20,50,110][n]):
        a=random.uniform(0,2*math.pi); r1=random.uniform(0,rad); r2=r1+random.uniform(4,14)
        d.line([(cx+math.cos(a)*r1,cy+math.sin(a)*r1),(cx+math.cos(a+0.2)*r2,cy+math.sin(a+0.2)*r2)],fill=(245,248,250,255),width=2)
    if n>=1:
        # blood from the knuckles, smeared down
        for _ in range(14 if n==1 else 30):
            a=random.uniform(0,2*math.pi); r=random.uniform(0,rad*1.6)
            x=cx+math.cos(a)*r; y=cy+math.sin(a)*r; s=random.uniform(2,6)
            d.ellipse((x-s,y-s,x+s,y+s),fill=(92,6,10,255))
        for _ in range(3 if n==1 else 6):
            x=cx+random.uniform(-25,25); y=cy+random.uniform(0,15); L=random.uniform(30,140 if n==2 else 70)
            d.line([(x,y),(x+random.uniform(-4,4),y+L)],fill=(80,4,8,255),width=random.choice([2,3,4]))
    if n==2:
        # whole pieces gone: black holes where the glass fell out
        for k in range(5):
            a=random.uniform(0,2*math.pi); r=random.uniform(40,150)
            px,py=cx+math.cos(a)*r,cy+math.sin(a)*r
            poly=[(px+random.uniform(-38,38),py+random.uniform(-38,38)) for _ in range(4)]
            d.polygon(poly,fill=(8,8,10,255),outline=(230,235,240,255))
    return img
for n in range(3):
    draw_stage(n).save(f"Assets/PinkBackrooms/Textures/Bathroom/mirror_crack_{n+1}.png")
# preview on grey
prev=Image.new("RGB",(W*3,H),(70,70,80))
for n in range(3):
    im=Image.open(f"Assets/PinkBackrooms/Textures/Bathroom/mirror_crack_{n+1}.png"); prev.paste(im,(n*W,0),im)
prev.save("Tools~/previews/cracks.png"); print("ok")
