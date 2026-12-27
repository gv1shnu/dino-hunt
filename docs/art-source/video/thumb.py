from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageEnhance
import os; S=os.environ.get('DINO_VIDEO','/tmp/dino-video')+'/'
im=Image.open(S+'thumb/26-180-48.jpg').convert('RGB').crop((130,176,1680,176+872)).resize((1280,720),Image.LANCZOS)
im=ImageEnhance.Brightness(ImageEnhance.Contrast(ImageEnhance.Color(im).enhance(1.12)).enhance(1.08)).enhance(1.12)
sh=Image.new('L',im.size,0); g=Image.linear_gradient('L').rotate(-90).resize((800,720)); sh.paste(g.point(lambda v:int(v*.5)),(0,0)); im=Image.composite(Image.new('RGB',im.size,(6,9,14)),im,sh)
F='/System/Library/Fonts/Supplemental/Impact.ttf'; big=ImageFont.truetype(F,262); small=ImageFont.truetype(F,58)
t=Image.new('RGBA',im.size,(0,0,0,0)); d=ImageDraw.Draw(t)
def put(xy,s,f,c,w): d.text(xy,s,font=f,fill=c,stroke_width=w,stroke_fill=(8,10,14,255),anchor='ls')
put((44,330),'DINO',big,(255,255,255,255),7); put((44,590),'HUNT',big,(255,176,46,255),7); put((50,670),'v0.1',small,(255,255,255,255),4)
glow=Image.new('RGBA',im.size,(0,0,0,0)); glow.paste((0,0,0,200),mask=t.split()[3]); im=im.convert('RGBA'); im.alpha_composite(glow.filter(ImageFilter.GaussianBlur(14)),(4,6)); im.alpha_composite(t)
o=S+'dino-hunt-thumbnail-v0.1.jpg'; im.convert('RGB').save(o,quality=94,subsampling=0)
print(im.size,d.textlength('DINO',font=big),d.textlength('HUNT',font=big))
