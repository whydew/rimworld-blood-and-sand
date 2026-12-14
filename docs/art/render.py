"""Run python docs/art/render.py with Pillow 12 and Windows Georgia Bold / Arial Bold."""
from math import cos, sin, tau
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
INK = '#191719'
S = 3


def canvas(w, h, color):
    global im, draw
    im = Image.new('RGBA', (w*S, h*S), color)
    draw = ImageDraw.Draw(im)


def poly(color, points, stroke=0):
    pts = [(round(x*S), round(y*S)) for x, y in points]
    draw.polygon(pts, color)
    if stroke:
        draw.line(pts + pts[:1], INK, stroke*S, joint='curve')


def dot(x, y, r, color):
    draw.ellipse(((x-r)*S, (y-r)*S, (x+r)*S, (y+r)*S), color)


def arc(x, y, radius, start, end, steps=60):
    angles = [start+(end-start)*i/steps for i in range(steps+1)]
    return [(x+radius*cos(a), y+radius*sin(a)) for a in angles]


def helmet():
    # Coordinates on a 512-unit square. Broad facets survive reduction to 64px.
    dark, mid, gold, light = '#76432b', '#b67338', '#e5a949', '#ffe092'
    center = (240, 262)
    def sweep(radius, a, b):
        return arc(*center, radius, a, b)

    poly('#871f21', sweep(244, 3.82, 6.65) + [(434, 321), (446, 361),
         (384, 319)] + sweep(156, 6.48, 3.82), 13)
    for i in range(15):
        a = 3.85+i*.174
        poly('#dc3929' if i < 9 else '#b42a20',
             sweep(236, a, a+.16) + sweep(172+(i%3)*8, a+.13, a+.07))
        if i < 8:
            poly('#fa6740', sweep(236, a, a+.15) + sweep(218, a+.14, a+.03))
    poly(dark, sweep(173, 3.91, 5.65)+sweep(141, 5.65, 3.91), 11)
    poly(light, sweep(165, 3.95, 5.57)+sweep(155, 5.57, 3.95))
    poly(INK, [(92,239),(312,198),(362,334),(285,409),(145,435),(99,367)], 9)
    # Flared neck guard and bronze dome
    poly(dark, [(290,241),(386,242),(397,321),(442,372),(327,394)], 13)
    poly(gold, [(383,316),(406,351),(365,359)])
    poly(mid, arc(231,271,157,3.14,6.28)+[(378,301),(74,282)], 13)
    poly(gold, arc(231,271,149,3.23,5.10)+[(272,198),(240,245),(91,269)])
    poly(light, arc(231,271,148,3.45,4.75)+[(166,153),(132,182)])
    poly(dark, [(341,185),(375,233),(380,274),(319,258)])
    # Face plate, eye opening and cheek vents
    poly(mid, [(97,260),(329,240),(368,354),(306,435),(156,493),
         (112,434),(79,371),(102,324)], 14)
    poly(gold, [(104,284),(289,265),(256,337),(158,480),(122,425),(89,370),(111,325)])
    poly(light, [(110,319),(134,337),(96,370),(151,464),(88,370)])
    poly(dark, [(323,280),(362,352),(301,429),(167,482),(270,402)])
    poly(INK, [(99,274),(285,254),(242,312),(132,341),(101,319)])
    poly('#ff7337', [(131,312),(211,290),(174,314),(146,320)])
    for x, y in [(140,365),(176,354),(212,343),(248,332)]:
        poly(INK, [(x,y),(x+21,y-7),(x+33,y+53),(x+15,y+65)])
    # Brow and pivot
    poly(mid, [(20,250),(307,206),(378,226),(388,257),(305,247),(47,294)], 13)
    poly(light, [(32,255),(305,213),(361,230),(303,226),(44,272)])
    for r, color in [(42,INK),(31,gold),(21,dark),(13,light)]:
        dot(304,256,r,color)
    for x,y in [(219,441),(277,415),(323,373)]:
        dot(x,y,7,INK)
        dot(x-1,y-2,4,light)
    # Scars across the metal
    for x,y in [(180,180),(195,183),(268,374),(289,366)]:
        poly(dark, [(x,y),(x-26,y+43),(x-9,y+22)])
    poly(INK, [(151,248),(182,217),(160,252)])


def arena(x, y):
    rng = Random(94)
    for r, color in [(566,'#29282a'),(533,INK),(509,'#413831'),(451,INK),
                     (437,'#a27041'),(421,INK),(405,'#6e4b32'),(344,INK),
                     (334,'#a66838'),(313,'#daa65f')]:
        dot(x,y,r,color)
    for inner, outer, count, palette in [
        (457,501,40,['#57473a','#504237','#483e36']),
        (351,398,32,['#937051','#a68059','#866449'])]:
        for i in range(count):
            a, b = tau*i/count+.007, tau*(i+1)/count-.007
            poly(rng.choice(palette), arc(x,y,outer,a,b)+arc(x,y,inner,b,a))
            poly('#cda06d' if inner==351 else '#73604f',
                 arc(x,y,outer,a,b)+arc(x,y,outer-5,b,a))
    for i in range(16):
        a = tau*i/16
        poly('#efc47b', arc(x,y,309,a-.082,a+.082)+[(x,y)])
        dot(x+429*cos(a),y+429*sin(a),7,INK)
    for r,c in [(279,'#bd8748'),(272,'#f6cd84'),(265,'#d9a15a')]:
        dot(x,y,r,c)
    for i in range(1000):
        a, r = rng.random()*tau, rng.uniform(140,310)
        dot(x+r*cos(a),y+r*sin(a),rng.uniform(.5,3),rng.choice(['#c89050','#f2c478']))
    for dx,dy in [(-164,139),(173,-95)]:
        for i in range(80):
            j = rng.gauss(0,54)
            dot(x+dx+j,y+dy-j*.82+rng.gauss(0,27),rng.uniform(1,5) if i%4 else rng.uniform(6,18),'#992922')


def letters(word, font, x, y, w, h, color, spacing=0):
    face = ImageFont.truetype(font, 480)
    mask = Image.new('L', (int(face.getlength(word))+len(word)*(spacing+30), 700))
    pen = ImageDraw.Draw(mask)
    pos = 10
    for ch in word:
        pen.text((pos,50), ch, font=face, fill=255)
        pos += face.getlength(ch)+spacing
    mask = mask.crop(mask.getbbox()).resize((w*S,h*S),Image.Resampling.LANCZOS)
    for shift, fill in [(6,INK),(0,color)]:
        im.paste(fill,(x*S,(y+shift)*S,(x+w)*S,(y+h+shift)*S),mask)


def poster(w, h, output):
    canvas(w,h,'#202024')
    x,y = round(w*.76),h//2
    arena(x,y)
    # Let the outer seating fade into the type field.
    shade = Image.linear_gradient('L').rotate(90).resize((145*S,h*S))
    field = Image.new('L', im.size, 255)
    field.paste(shade,(int((x-410)*S),0))
    draw_mask = ImageDraw.Draw(field)
    draw_mask.rectangle((0,0,(x-410)*S,h*S),0)
    im.paste('#202024',(0,0,*im.size),field.point(lambda n:255-n))
    im.alpha_composite(crest,((x-256)*S,(y-256)*S))
    left = (x-292-565)//2
    letters('BLOOD','georgiab.ttf',left,y-178,565,132,'#fff0cd')
    letters('&','georgiab.ttf',left,y-16,114,119,'#eb4934')
    letters('SAND','georgiab.ttf',left+132,y-24,433,132,'#efb65f')
    letters('ARENAS OF THE RIM','arialbd.ttf',left+1,y+151,563,39,'#fff0cd',72)
    for side in [-1,1]:
        cy = y+side*231
        cx = left+282
        poly('#bf8e52',[(cx-280,cy),(cx,cy-3),(cx+280,cy),(cx,cy+3)])
        for offset, size in [(-29,6),(0,14),(29,6)]:
            poly('#dd4831' if offset==0 else '#efb65f',
                 arc(cx+offset,cy,size,0,tau,4))
    im.convert('RGB').resize((w,h),Image.Resampling.LANCZOS).save(output,optimize=True)


if __name__ == '__main__':
    canvas(512,512,None)
    helmet()
    crest = im
    crest.resize((64,64),Image.Resampling.LANCZOS).save(ROOT/'About/ModIcon.png')
    poster(1280,720,ROOT/'About/Preview.png')
    poster(1920,620,ROOT/'docs/art/banner.png')
