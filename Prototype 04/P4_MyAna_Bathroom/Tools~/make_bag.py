from PIL import Image, ImageDraw, ImageFont, ImageFilter
W,H=512,768
F="Tools~/fonts/"
img=Image.new("RGB",(W,H),(206,208,204))
d=ImageDraw.Draw(img,"RGBA")
lvl=300
# milky formula with soft meniscus, slightly yellowed and sedimented at bottom
for y in range(lvl,H):
    t=(y-lvl)/(H-lvl)
    c=(int(236-22*t),int(226-26*t),int(196-30*t))
    d.line((0,y,W,y),fill=c)
d.line((0,lvl,W,lvl),fill=(250,246,232),width=4)
d.line((0,lvl+5,W,lvl+5),fill=(200,190,160),width=2)
# hang tab hole
d.ellipse((W//2-22,22,W//2+22,66),fill=(30,30,30))
d.rounded_rectangle((W//2-48,8,W//2+48,80),18,outline=(170,172,168),width=4)
pur=(98,54,150,235)
f=lambda n,s:ImageFont.truetype(F+n,s)
def ct(y,t,ft,col):
    w=d.textlength(t,font=ft); d.text(((W-w)/2,y),t,font=ft,fill=col)
ct(100,"ENTERAL USE ONLY",f("Arial Narrow Bold.ttf",40),pur)
ct(146,"NOT FOR IV USE",f("Arial Narrow Bold.ttf",26),pur)
ct(178,"FEEDING SET  1000 mL",f("Arial Narrow.ttf",24),pur)
# graduation scale on right side
for i,ml in enumerate(range(100,1001,100)):
    y=int(H-50-(ml/1000)*(H-260))
    d.line((W-70,y,W-30,y),fill=pur,width=3)
    d.text((W-128,y-12),str(ml),font=f("Arial Narrow.ttf",20),fill=pur)
    if ml<1000:
        y2=int(H-50-((ml+50)/1000)*(H-260)); d.line((W-50,y2,W-30,y2),fill=pur,width=2)
# patient sticker
sx0,sy0,sx1,sy1=60,420,330,640
d.rectangle((sx0+4,sy0+5,sx1+4,sy1+5),fill=(0,0,0,40))
d.rectangle((sx0,sy0,sx1,sy1),fill=(244,242,236),outline=(190,186,176),width=2)
lab=f("Arial Narrow Bold.ttf",20); ink=(30,34,72,235); hand=f("Bradley Hand Bold.ttf",34)
rows=[("PATIENT","Ana"),("ID","0473"),("RATE","— mL/hr"),("HUNG","11/30  3:00")]
for k,(a,b) in enumerate(rows):
    y=sy0+16+k*54
    d.text((sx0+14,y+8),a,font=lab,fill=(60,60,70))
    d.text((sx0+100,y),b,font=hand,fill=ink)
    d.line((sx0+96,y+44,sx1-14,y+44),fill=(170,170,170),width=1)
# plastic sheen streaks
sh=Image.new("L",(W,H),0); sd=ImageDraw.Draw(sh)
sd.line((90,40,40,740),fill=90,width=26); sd.line((150,30,120,700),fill=40,width=10)
sh=sh.filter(ImageFilter.GaussianBlur(10))
img=Image.composite(Image.new("RGB",(W,H),(255,255,255)),img,sh)
img.save("Assets/PinkBackrooms/Textures/Bathroom/ana_bag.png"); print("ok")
