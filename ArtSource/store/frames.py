from PIL import Image, ImageDraw, ImageFont, ImageFilter
SRC='/mnt/user-data/uploads/Ai_Games/MahjongAbilities/Captures/store/'
F='/mnt/user-data/uploads/Ai_Games/MahjongAbilities/Assets/Resources/Fonts/'
cin=lambda s: ImageFont.truetype(F+'Cinzel-Bold.ttf', s)
inter=lambda s: ImageFont.truetype(F+'Inter-SemiBold.ttf', s)
IVORY=(246,239,222); GOLD=(226,190,110)
shots=[('01_menu','Classic Mahjong Solitaire','No timer, no rush'),
       ('02_level14','Earn abilities','Clear power tiles to collect them'),
       ('05_bomb62','Blast through tiles','Bomb, Seeker, Wild and Sweep'),
       ('04_level118','160 levels','Bigger boards and frozen tiles as you go'),
       ('07_win','Win all three stars','Finish in fewer moves'),
       ('06_levels','16 chapters','From Jade Garden to Heavenly Throne')]
W,H=1080,1920
def bg():
    im=Image.new('RGB',(W,H)); d=ImageDraw.Draw(im)
    top=(20,70,55); bot=(6,30,23)
    for y in range(H):
        t=y/H; d.line([(0,y),(W,y)],fill=tuple(int(top[i]*(1-t)+bot[i]*t) for i in range(3)))
    glow=Image.new('L',(W,H),0); ImageDraw.Draw(glow).ellipse((-200,-500,W+200,600),fill=70)
    glow=glow.filter(ImageFilter.GaussianBlur(120))
    im=Image.composite(Image.new('RGB',(W,H),(60,120,95)),im,glow)
    return im
def centered(d,y,text,font,fill,maxw):
    # wrap
    words=text.split(); lines=[]; cur=''
    for w in words:
        t=(cur+' '+w).strip()
        if d.textlength(t,font=font)<=maxw: cur=t
        else: lines.append(cur); cur=w
    lines.append(cur)
    for ln in lines:
        tw=d.textlength(ln,font=font); d.text(((W-tw)/2,y),ln,font=font,fill=fill); y+=int(font.size*1.18)
    return y
for i,(n,title,sub) in enumerate(shots,1):
    im=bg(); d=ImageDraw.Draw(im)
    y=centered(d,96,title.upper(),cin(70),IVORY,960)
    d.line([(W/2-60,y+14),(W/2+60,y+14)],fill=GOLD,width=3)
    y=centered(d,y+36,sub,inter(40),GOLD,940)
    sc=Image.open(SRC+n+'.png').convert('RGB')
    top=max(y+40,370); sh=H-top-56; sw=int(sh*1080/1920)
    sc=sc.resize((sw,sh),Image.LANCZOS)
    x=(W-sw)//2; r=46
    shadow=Image.new('L',(W,H),0); ImageDraw.Draw(shadow).rounded_rectangle((x-6,top+18,x+sw+6,top+sh+26),r+6,fill=150)
    shadow=shadow.filter(ImageFilter.GaussianBlur(22)); im=Image.composite(Image.new('RGB',(W,H),(0,0,0)),im,shadow)
    d=ImageDraw.Draw(im)
    d.rounded_rectangle((x-5,top-5,x+sw+5,top+sh+5),r+5,fill=GOLD)
    mask=Image.new('L',(sw,sh),0); ImageDraw.Draw(mask).rounded_rectangle((0,0,sw-1,sh-1),r,fill=255)
    im.paste(sc,(x,top),mask)
    im.save(f'screenshot_{i}.png')
    print(i,n,top,sw,sh)
