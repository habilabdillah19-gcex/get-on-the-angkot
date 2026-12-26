"""ANGKOT portrait HUD: actual 3D render with context-sensitive UI demonstration."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import math,subprocess,os,json
root=Path(__file__).resolve().parent
W,H=1080,1920;FPS=24;N=1080
SCALE=1.5
def scale_px(x):return round(x*SCALE)
def pt(xy):return tuple(scale_px(v) for v in xy)
class ScaledDraw:
    def __init__(self,img):self.raw=ImageDraw.Draw(img)
    def coords(self,xy):return [pt(v) for v in xy] if len(xy) and isinstance(xy[0],(tuple,list)) else pt(xy)
    def line(self,xy,fill=None,width=1,joint=None):return self.raw.line(self.coords(xy),fill=fill,width=max(1,scale_px(width)),joint=joint)
    def ellipse(self,xy,fill=None,outline=None,width=1):return self.raw.ellipse(self.coords(xy),fill=fill,outline=outline,width=max(1,scale_px(width)))
    def arc(self,xy,start,end,fill=None,width=1):return self.raw.arc(self.coords(xy),start,end,fill=fill,width=max(1,scale_px(width)))
    def polygon(self,xy,fill=None,outline=None,width=1):return self.raw.polygon(self.coords(xy),fill=fill,outline=outline,width=max(1,scale_px(width)))
    def rounded_rectangle(self,xy,radius=0,fill=None,outline=None,width=1):return self.raw.rounded_rectangle(self.coords(xy),radius=scale_px(radius),fill=fill,outline=outline,width=max(1,scale_px(width)))
    def rectangle(self,xy,fill=None,outline=None,width=1):return self.raw.rectangle(self.coords(xy),fill=fill,outline=outline,width=max(1,scale_px(width)))
    def text(self,xy,txt,font=None,fill=None,anchor=None):return self.raw.text(pt(xy),txt,font=font,fill=fill,anchor=anchor)
def D(img):return ScaledDraw(img)
fonts='/usr/share/fonts/truetype/artifacts/manrope/Manrope_'
def F(n,b=True):return ImageFont.truetype(fonts+('700Bold.ttf' if b else '400Regular.ttf'),scale_px(n))
f14=F(14);f16=F(16);f18=F(18);f19=F(19);f21=F(21);f23=F(23);f26=F(26);f28=F(28);f32=F(32);f36=F(36);f42=F(42)
cream=(251,247,229,255);forest=(36,38,39,244);deep=(17,19,21,237)
mint=(194,235,93,255);gold=(194,235,93,255);muted=(207,210,201,255);outline=(213,226,195,125)
def rr(d,bb,r,fill,edge=None,w=1):d.rounded_rectangle(tuple(map(round,bb)),radius=r,fill=fill,outline=edge,width=w)
def shadow_text(d,xy,s,f,fill=cream,anchor='lm',width=2):
    # Direct typographic HUD, zero fill and zero stroke; user requested no black borders.
    d.raw.text(pt(xy),s,font=f,anchor=anchor,fill=fill)
def c(d,xy,s,f,fill=cream):shadow_text(d,xy,s,f,fill,'mm',1)
def left(d,xy,s,f,fill=cream):shadow_text(d,xy,s,f,fill,'lm',1)
def circle(d,x,y,r,fill,edge=None,w=1):d.ellipse((x-r,y-r,x+r,y+r),fill=fill,outline=edge,width=w)
def arc(d,x,y,r,a,b,fill,w):d.arc((x-r,y-r,x+r,y+r),a,b,fill=fill,width=w)
def line(d,pts,col,w=3):d.line(pts,fill=col,width=w,joint='curve')
def cup(d,x,y,col=cream,k=1):
    def p(a,b):return (x+a*k,y+b*k)
    d.polygon([p(-14,-10),p(10,-10),p(7,14),p(-10,14)],outline=col,width=max(2,round(3*k)))
    line(d,[p(-17,-13),p(13,-13)],col,max(2,round(3*k)))
    d.arc((*p(8,-8),*p(23,6)),-80,90,fill=col,width=max(2,round(3*k)))
def check(d,x,y,co,w=4):line(d,[(x-9,y),(x-3,y+7),(x+11,y-8)],co,w)
def arrow(d,x,y,s,co):d.polygon([(x,y-s),(x+s*.68,y+s*.15),(x+s*.22,y+s*.15),(x+s*.22,y+s),(x-s*.22,y+s),(x-s*.22,y+s*.15),(x-s*.68,y+s*.15)],fill=co)
def pedal_icon(d,x,y,col=forest):
    # Recognizable bicycle crank + platform pedal, with cage and tread.
    circle(d,x-15,y-21,9,None,col,4)
    line(d,[(x-13,y-12),(x-2,y+10)],col,8)
    # angled pedal platform with side rail, spindle, open slots and traction ribs
    pts=[(x-20,y+2),(x+12,y-7),(x+29,y+7),(x-4,y+17)]
    d.polygon(pts,outline=col,width=4)
    line(d,[pts[-1],(x-4,y+24),(x+28,y+14),pts[2]],col,4)
    line(d,[(x-12,y+1),(x+3,y+13)],col,3)
    line(d,[(x-1,y-2),(x+14,y+10)],col,3)
    line(d,[(x+9,y-5),(x+24,y+6)],col,3)
def brake_icon(d,x,y,col=cream):
    # Handlebar grip and curved cable/lever viewed from above.
    rr(d,(x-22,y-18,x+12,y-8),5,col)
    line(d,[(x+12,y-13),(x+20,y-9),(x+20,y+2)],col,4)
    circle(d,x+10,y-3,4,col)
    line(d,[(x+10,y-3),(x+4,y+9),(x-8,y+16),(x-19,y+18)],col,5)
    circle(d,x-19,y+18,3,col)
def camera_icon(d,x,y,col=cream):
    rr(d,(x-15,y-10,x+8,y+10),5,None,col,3)
    d.polygon([(x+9,y-5),(x+17,y-11),(x+17,y+11),(x+9,y+5)],fill=col)
def camera_switch(d,t,third=False):
    circle(d,664,167,25,deep,gold if third else outline,2)
    camera_icon(d,664,167,cream);c(d,(664,201),'3P' if third else 'POV',f14,gold if third else cream)
def pause(d,x,y):line(d,[(x-6,y-9),(x-6,y+9)],cream,4);line(d,[(x+6,y-9),(x+6,y+9)],cream,4)
def money(n):return 'Rp'+f'{n:,}'.replace(',','.')
def clamp(x):return min(1,max(0,x))
def ease(x):x=clamp(x);return x*x*(3-2*x)
def grad():
    img=Image.new('RGBA',(W,H));d=ImageDraw.Draw(img)
    for y in range(H):
        ly=y/SCALE
        a=round(118*(1-ly/218)) if ly<218 else round(155*((ly-895)/385)**1.3) if ly>895 else 0
        if a>0:d.line((0,y,W,y),fill=(12,13,15,a))
    return img
shade=grad()
import bisect
red=(255,107,93,255);amber=(255,208,100,255);black=(23,26,27,255)
scene_map=json.loads((root.parent/'data/scene_map.json').read_text())
def pos(t):
 p=[(-3.18,-17),(-4.25,-5.8),(-2.77,-1.5),(-4.25,8.8),(-3.6,16.6),(-4.25,21.8),(-3.15,22.6),(-3.15,28.4)]
 for a,b,start,end in [(0,1,0,4.8),(1,2,12,13.2),(2,3,14.4,16.2),(3,4,19,21.05),(4,5,27.8,30.7),(5,6,34,36),(6,7,39,41)]:
  if t<start:return p[a]
  if t<end:
   q=ease((t-start)/(end-start));return tuple(p[a][j]+(p[b][j]-p[a][j])*q for j in (0,1))
 return p[-1]
def speed(t):
 for a,b,v in [(0,4.8,25),(12,13.2,19),(14.4,16.2,23),(19,21.05,27),(27.8,30.7,25),(34,36,14),(39,41,20)]:
  if a<t<b:return round(v*math.sin(math.pi*(t-a)/(b-a)))
 return 0
def mapwidget(layer,t,x=91,y=111,r=68,large=False):
 sz=r*2;scale=sz/71;center=(0,10)
 m=Image.new('RGBA',(scale_px(sz),scale_px(sz)),(38,42,43,255));d=D(m)
 def xy(p):return ((p[0]-center[0])*scale+sz/2,(center[1]-p[1])*scale+sz/2)
 def poly(sh,fill):d.polygon([xy(p) for p in sh],fill=fill)
 for sh in scene_map['shops']+scene_map['background']:poly(sh,(75,77,73,255))
 poly(scene_map['alun_alun'],(65,88,49,255));poly(scene_map['station'],(171,159,124,255))
 for sh in scene_map['sidewalk']:poly(sh,(115,116,108,255))
 for sh in scene_map['road']:poly(sh,(147,148,139,255))
 line(d,[xy(p) for p in scene_map["stop_line"]],cream,2)
 sx,sy=xy(scene_map["traffic_signal"]);circle(d,sx,sy,5 if large else 3,red if t<39 else mint)
 for yy in range(-24,30,4):line(d,[xy((0,yy-.65)),xy((0,yy+.65))],cream,1)
 line(d,[xy(p) for p in [(-3.18,-17),(-4.25,-5.8),(-4.25,8.8),(-3.6,16.6),(-4.25,21.8),(-3.15,22.6),(-3.15,28.4)]],mint,3 if large else 2)
 for s in scene_map['stops']:
  px,py=xy(s['xy']);circle(d,px,py,7 if large else 3,cream,black,1)
  if large:c(d,(px+17,py),s['id'],f16,cream)
 px,py=xy(scene_map['restricted']['xy']);circle(d,px,py,6 if large else 3,red)
 px,py=xy(pos(t));circle(d,px,py,8 if large else 5,mint,black,2)
 arrow(d,px,py-1,5 if large else 3,black)
 mask=Image.new('L',m.size,0);ImageDraw.Draw(mask).ellipse((0,0,m.width-1,m.height-1),fill=255)
 layer.paste(m,pt((x-r,y-r)),mask)
 d=D(layer);circle(d,x,y,r,None,outline,2);arc(d,x,y,r,-90,-90+360*min(1,t/30.7),mint,4)
 if large:
  c(d,(x,y-r+20),'STASIUN',f19,cream);c(d,(x+64,y-25),'ALUN-ALUN',f14,cream)
def icon(d,x,y,typ,col):
 if typ=='wheel':
  circle(d,x,y,19,None,col,4);circle(d,x,y,5,col);line(d,[(x-18,y-3),(x,y),(x+18,y-3)],col,4);line(d,[(x,y),(x,y+17)],col,4)
 elif typ in ('gas','rem'):
  w,h=(10,20) if typ=='gas' else (23,11)
  rr(d,(x-w,y-h,x+w,y+h),5,None,col,3)
  for a in range(-h+5,h,7):line(d,[(x-w+5,y+a),(x+w-5,y+a)],col,2)
 elif typ=='horn':
  d.polygon([(x-16,y-5),(x-6,y-5),(x+7,y-14),(x+7,y+14),(x-6,y+5),(x-16,y+5)],fill=col)
  for a in [12,18]:d.arc((x-a,y-a,x+a,y+a),-48,48,fill=col,width=2)
 elif typ in ('left','right'):
  k=-1 if typ=='left' else 1
  d.polygon([(x+k*17,y),(x+k*2,y-12),(x+k*2,y-5),(x-k*16,y-5),(x-k*16,y+5),(x+k*2,y+5),(x+k*2,y+12)],fill=col)
 elif typ=='door':
  rr(d,(x-14,y-19,x+14,y+19),4,None,col,3);line(d,[(x,y-15),(x,y+15)],col,3);line(d,[(x-8,y+4),(x-4,y+4)],col,3)
def button(d,x,y,r,typ,label,active=False):
 # Actual transparent circular controls, not a filled dashboard card.
 edge=gold if active else (241,239,226,165)
 circle(d,x,y,r,(255,255,255,23) if not active else (194,235,93,45),edge,2)
 icon(d,x,y,typ,gold if active else cream);c(d,(x,y+r+14),label,f14,cream)
def direct(d,xy,txt,font=f21,col=cream):left(d,xy,txt,font,col)
def pump_icon(d,x,y,col):
 rr(d,(x-6,y-9,x+5,y+7),2,None,col,2)
 line(d,[(x-9,y+8),(x+8,y+8)],col,2);line(d,[(x+5,y-5),(x+10,y-4),(x+10,y+5)],col,2)
def route_line(d,t):
 # Real route endpoints; schematic segments, NOT geographic reconstruction.
 xs=[42,126,210,294,378,462,546,628,678];y=182
 line(d,[(42,y),(678,y)],(229,234,232,150),3)
 active=4+min(2,int(t/22))
 line(d,[(42,y),(xs[active],y)],mint,3)
 for k,x in enumerate(xs):
  circle(d,x,y,5,mint if k<=active else (220,220,215,115),(15,17,23,160),1)
 circle(d,xs[active],y,10,None,cream,2)
 for ix in (1,3,7):pump_icon(d,xs[ix],y-19,amber if ix==3 else cream)
 direct(d,(38,207),'BUBULAK',f14,cream);c(d,(358,207),'KAPTEN MUSLIHAT / STASIUN',f14,mint)
 shadow_text(d,(682,207),'BARANANGSIANG',f14,cream,'rm',1)
def hud(t):
 img=Image.new('RGBA',(W,H),(0,0,0,0));d=D(img)
 sc=speed(t);count=9 if t<8 else 10 if t<16.85 else 9 if t<17.6 else 8
 revenue=0 if t<18 else 5000 if t<18.5 else 10000
 expense=30000 if t>=33.2 else 0;cash=60000+revenue-expense
 fuel=1.7-.6*min(t/30.7,1)+(3 if expense else 0)
 side=t>=13.2;rear_damage=t>=21.45
 health=100-12*side-18*rear_damage;repair=12000*side+18000*rear_damage
 patience=90 if t<4.8 else max(27,90-(t-4.8)*9.2) if t<12 else min(70,45+(t-12)*2) if t<21.45 else max(25,50-(t-21.45)*2) if t<27 else min(80,40+(t-27)*2)
 pressure=14 if t<4.8 else min(88,14+(t-4.8)*10) if t<12 else 92 if 13.2<=t<14.4 or 21.45<=t<24 else 30
 minutes=int(17*60+35+t*2.05);time=f'{minutes//60:02d}:{minutes%60:02d}'
 direct(d,(33,42),'03',f42,mint);direct(d,(106,42),'BUBULAK → BARANANGSIANG',f23,cream)
 direct(d,(34,102),time,f32,amber);direct(d,(180,99),money(cash),f26,cream)
 direct(d,(388,94),f'{count}/10 penumpang',f16,amber if count==10 else cream)
 direct(d,(388,120),f'{fuel:.1f} L • ~{fuel*7:.0f} km',f16,amber if fuel<1.5 else cream)
 circle(d,653,101,25,(255,255,255,20),(245,243,230,170),2);pause(d,653,101)
 route_line(d,t)
 rear=(12<=t<16.2 or 19<=t<22 or 27.8<=t<30.7 or 34<=t<45)
 third=(rear or 4.8<=t<8.25 or 10.2<=t<12 or 16.2<=t<19 or 22<=t<27.8 or 30.7<=t<34)
 camera_icon(d,659,254);c(d,(659,280),'KABIN' if 8.25<=t<10.2 else 'BELAKANG' if rear else '3P' if third else 'POV',f14,cream)
 if t<4.8:title,sub,co='Jemput penumpang','Arah Stasiun Bogor',mint
 elif t<8:title,sub,co='Penumpang naik','Berhenti · pintu terbuka',mint
 elif t<8.25:title,sub,co='Kapasitas penuh 10/10','Jangan angkut melebihi batas',amber
 elif t<10.2:title,sub,co='“Pak, berangkat dong!”','Kesabaran penumpang turun',amber
 elif t<12:title,sub,co='Kendaraan belakang mengklakson','Perhatikan spion',amber
 elif t<13.2:title,sub,co='Pindah lajur tanpa sein','Periksa spion dan beri isyarat!',red
 elif t<14.4:title,sub,co='ANGKOT MENABRAK','Bodi samping penyok · berhenti & periksa',red
 elif t<16.2:title,sub,co='Sein kiri aktif','Menepi dengan aman',mint
 elif t<18.5:title,sub,co='Turunkan penumpang','2 penumpang · tarif simulasi',mint
 elif t<19:title,sub,co='+Rp10.000','8 penumpang tersisa',mint
 elif t<21.45:title,sub,co='Berhenti mendadak tanpa isyarat','Kendaraan belakang terlalu dekat',amber
 elif t<22.2:title,sub,co='ANGKOT DITABRAK DARI BELAKANG','Bumper rusak · hentikan kendaraan',red
 elif t<27.8:title,sub,co='Dishub · teguran dan pemeriksaan','Pindah ke tempat aman bila layak jalan',amber
 elif t<30.7:title,sub,co='BBM rendah · pilih SPBU','Veteran dipilih · isi sebelum habis',amber
 elif t<34:title,sub,co='Isi BBM 3 L · Rp30.000','SPBU Veteran (lokasi demo) · harga simulasi',mint
 elif t<36:title,sub,co='Sein kanan aktif','Lihat spion sebelum masuk lajur',mint
 elif t<39:title,sub,co='Lampu merah · berhenti','Tunggu di belakang garis henti',red
 elif t<41:title,sub,co='Lampu hijau · lanjut','Pastikan persimpangan aman',mint
 else:title,sub,co='Laporan sementara','8 penumpang masih onboard',cream
 direct(d,(34,253),title,f21,co);direct(d,(34,286),sub,f16,cream)
 direct(d,(34,323),f'Kesabaran {patience:.0f}%',f16,amber if patience<50 else cream)
 direct(d,(272,323),f'Tekanan jalan {pressure:.0f}%',f16,red if pressure>60 else cream)
 direct(d,(34,353),f'Kondisi angkot {health}%',f18,red if health<90 else mint)
 if repair:direct(d,(34,381),f'Estimasi bengkel {money(repair)}',f16,amber)
 if 26.5<=t<30.7:
  direct(d,(34,418),'PILIH SPBU  •  JARAK SIMULASI',f16,cream)
  for k,(name,distance,selected) in enumerate([('Veteran','0,4 km · dipilih',True),('Pajajaran','3,2 km',False),('Sindang Barang','4,8 km · cadangan tipis',False)]):
   y=452+k*32;co=mint if selected else amber if k==2 else cream;pump_icon(d,44,y,co);direct(d,(65,y),f'{name}  •  {distance}',f18,co)
 elif fuel<1.4 and t<26.5:direct(d,(34,418),'BBM rendah · rencanakan SPBU terdekat',f16,amber)
 # Clear roadway; final accounting remains bare text rather than a card.
 if t>=41:
  y=430
  direct(d,(35,y),'Ongkos +Rp10.000',f21,mint)
  direct(d,(35,y+38),'BBM −Rp30.000',f21,amber)
  direct(d,(35,y+76),'Saldo Rp40.000',f21,cream)
  direct(d,(35,y+114),'Estimasi bengkel Rp30.000',f19,red)
  direct(d,(35,y+151),'Target setoran Rp80.000 · belum tercapai',f16,cream)
  direct(d,(35,y+180),'Biaya bengkel belum dibayar',f14,cream)
 # Controls match reference: translucent circular icons / labels, no cards.
 sigL=t<4.8 or 14.55<=t<16.2 or 28.2<=t<30.7
 sigR=34<=t<36
 blink=int(t*3)%2==0
 button(d,86,961,34,'left','SEIN KIRI',sigL and blink)
 button(d,183,961,34,'right','SEIN KANAN',sigR and blink)
 button(d,117,1095,58,'wheel','SETIR')
 button(d,650,1030,43,'gas','GAS',sc>0)
 button(d,650,1142,43,'rem','REM',sc==0 and t<41)
 button(d,523,1142,39,'horn','KLAKSON',10.2<=t<12)
 if sc==0 and t<19:button(d,281,961,33,'door','PINTU',4.8<=t<11.3 or 16.2<=t<18.6)
 c(d,(359,1178),str(sc),f42,cream);c(d,(359,1210),'km/jam',f14,cream)
 c(d,(360,1253),'DEMO 3D · KORIDOR ILUSTRATIF',f14,cream)
 return img
def frame(base,t):return Image.alpha_composite(base.convert('RGBA'),hud(t)).convert('RGB')
if __name__=='__main__':
 import sys
 if len(sys.argv)>1 and sys.argv[1]=='preview':
  idx=int(sys.argv[2]);src=Path(sys.argv[3]) if len(sys.argv)>3 else root/'frames'/f'{idx:04d}.png'
  frame(Image.open(src),idx/24).save(root.parent/'previews'/f'ANGKOT-03-SenjaMalam-{idx:04d}.png')
 else:
  folder=root/'clean_frames' if (root/'clean_frames').exists() else root/'frames'
  files=sorted(folder.glob('*.png'));ids=[int(f.stem) for f in files];assert ids and ids[0]==0
  out=root.parent/'ANGKOT-03-SenjaMalam-Gameplay-FHD.mp4'
  cmd=['ffmpeg','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1080x1920','-r','24','-i','-','-c:v','libx264','-pix_fmt','yuv420p','-crf','17','-preset','fast','-movflags','+faststart',str(out)]
  proc=subprocess.Popen(cmd,stdin=subprocess.PIPE);last=-1
  for i in range(N):
   j=max(0,bisect.bisect_right(ids,i)-1)
   if j!=last:base=Image.open(files[j]).convert('RGBA');last=j
   proc.stdin.write(frame(base,i/FPS).tobytes())
  proc.stdin.close();assert proc.wait()==0
