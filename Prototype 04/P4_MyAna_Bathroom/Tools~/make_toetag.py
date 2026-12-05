import random, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
random.seed(473)
W,H=512,768
F="Tools~/fonts/"
base=Image.new("RGB",(W,H),(214,193,150))
# paper fibre noise
n=Image.effect_noise((W,H),28).convert("L")
n2=Image.effect_noise((W//4,H//4),40).convert("L").resize((W,H),Image.BICUBIC)
base=Image.composite(Image.new("RGB",(W,H),(196,172,126)),base,ImageChops.multiply(n2,Image.new("L",(W,H),110)))
base=ImageChops.multiply(base,Image.merge("RGB",[n.point(lambda v:225+v//8)]*3))
d=ImageDraw.Draw(base,"RGBA")
# reinforced eyelet ring at top
cx,cy=W//2,78
d.ellipse((cx-46,cy-46,cx+46,cy+46),fill=(201,178,128,255),outline=(168,145,100,255),width=3)
d.ellipse((cx-40,cy-40,cx+40,cy+40),outline=(185,160,112,255),width=2)
d.ellipse((cx-17,cy-17,cx+17,cy+17),fill=(34,28,22,255))
def f(name,s,idx=0):
    return ImageFont.truetype(F+name,s,index=idx)
pr=(52,58,92,215); prl=(52,58,92,150)
hdr=f("Arial Narrow Bold.ttf",34); sm=f("Arial Narrow.ttf",22); lab=f("Arial Narrow Bold.ttf",21)
def ctext(y,t,ft,col):
    w=d.textlength(t,font=ft); d.text(((W-w)/2,y),t,font=ft,fill=col)
ctext(140,"ST. AGNES GENERAL HOSPITAL",lab,pr)
ctext(166,"DEPT. OF PATHOLOGY",sm,prl)
d.line((40,200,W-40,200),fill=pr,width=3)
ctext(210,"IDENTIFICATION",hdr,pr)
ctext(248,"— DECEASED —",sm,pr)
fields=[("NAME",300),("CASE NO.",370),("DATE OF DEATH",440),("TIME",510),("PLACE OF DEATH",580),("PHYSICIAN",650)]
for t,y in fields:
    d.text((40,y),t,font=lab,fill=pr)
    d.line((40,y+52,W-40,y+52),fill=prl,width=2)
ink=(28,34,70,235)
hand=lambda s:f("Bradley Hand Bold.ttf",s)
def hw(x,y,t,s,rot):
    layer=Image.new("RGBA",(W,140),(0,0,0,0)); ld=ImageDraw.Draw(layer)
    ld.text((10,20),t,font=hand(s),fill=ink)
    layer=layer.rotate(rot,resample=Image.BICUBIC,center=(10,70))
    base.paste(layer,(x-10,y-50),layer)
hw(150,300,"Ana",54,3)
hw(170,370,"0473",46,-2)
hw(222,440,"11 / 30",44,2)
hw(110,510,"3:17 am",42,-3)
hw(250,580,"bathroom fl.",38,1)
hw(195,650,"Dr. M. Ve--",36,-4)
d=ImageDraw.Draw(base,"RGBA")
# creases
for _ in range(3):
    y=random.randint(260,700); x0=random.randint(0,60)
    pts=[(x0,y)]
    for k in range(6): pts.append((pts[-1][0]+90,pts[-1][1]+random.randint(-14,14)))
    d.line(pts,fill=(150,126,88,110),width=2); d.line([(x,y+2) for x,y in pts],fill=(235,220,185,90),width=1)
# damp stain + grime blotches
stain=Image.new("L",(W,H),0); sd=ImageDraw.Draw(stain)
for _ in range(40):
    r=random.randint(10,45); x=random.randint(260,480); y=random.randint(560,760)
    sd.ellipse((x-r,y-r,x+r,y+r),fill=random.randint(30,70))
stain=stain.filter(ImageFilter.GaussianBlur(14))
base=Image.composite(Image.new("RGB",(W,H),(122,96,62)),base,stain)
ring=Image.new("L",(W,H),0); rd=ImageDraw.Draw(ring)
rd.ellipse((70,470,250,640),outline=90,width=5); ring=ring.filter(ImageFilter.GaussianBlur(2))
base=Image.composite(Image.new("RGB",(W,H),(140,112,74)),base,ring)
# edge grime / vignette
edge=Image.new("L",(W,H),0); ed=ImageDraw.Draw(edge)
ed.rectangle((0,0,W,H),outline=120,width=26); edge=edge.filter(ImageFilter.GaussianBlur(18))
base=Image.composite(Image.new("RGB",(W,H),(118,96,64)),base,edge)
base.save("Assets/PinkBackrooms/Textures/Bathroom/ana_toetag.png")
print("ok")
