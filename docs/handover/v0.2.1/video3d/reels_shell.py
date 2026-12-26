"""Original S26-style device/IDE presentation mockup, not an emulator screenshot."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import sys
root=Path(__file__).resolve().parent
W,H=1080,1920
# 9:16 game content retained inside a taller phone illustration.
GX,GY,GW,GH=43,278,756,1344
# The status/navigation areas intentionally sit outside game content.
im=Image.new('RGBA',(W,H),(24,27,33,255));d=ImageDraw.Draw(im)
sans='/usr/share/fonts/truetype/artifacts/manrope/Manrope_'
mono='/usr/share/fonts/truetype/artifacts/dm-mono/DMMono_400Regular.ttf'
if not Path(mono).exists():mono='/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf'
def F(n,b=True):return ImageFont.truetype(sans+('700Bold.ttf' if b else '400Regular.ttf'),n)
def M(n):return ImageFont.truetype(mono,n)
white=(238,242,245,255);muted=(151,164,177,255);cyan=(194,235,93,255);orange=(236,232,208,255)
def rr(bb,r,fill,outline=None,w=1):d.rounded_rectangle(bb,radius=r,fill=fill,outline=outline,width=w)
def left(xy,txt,font,col=white):d.text(xy,txt,font=font,anchor='lm',fill=col)
def center(xy,txt,font,col=white):d.text(xy,txt,font=font,anchor='mm',fill=col)
# Header: IDE-inspired, with clear mockup designation.
d.rectangle((0,0,W,91),fill=(39,43,51,255))
rr((25,20,77,72),14,(42,49,29,255));d.ellipse((37,30,65,57),outline=cyan,width=3);d.line((42,64,62,64),fill=cyan,width=3)
left((92,45),'ANGKOT',F(30));left((232,46),'main',F(22,False),muted)
rr((366,16,825,76),13,(52,57,66,255));left((385,46),'Samsung Galaxy S26',F(26));center((800,46),'⌄',F(24),muted)
rr((841,17,1049,76),13,(56,64,73,255));center((945,46),'MOCKUP',F(22),cyan)
d.rectangle((0,91,W,164),fill=(29,33,41,255))
left((28,129),'Running Devices',F(25,False),white);d.rectangle((25,156,260,161),fill=cyan)
left((842,129),'AngkotState.cs',F(21,False),white);d.rectangle((837,156,1079,161),fill=cyan)
# Right code panel, genuine conceptual C# pseudocode from design handover, clearly illustrative.
d.rectangle((828,165,1080,1716),fill=(19,23,29,255))
d.line((828,165,828,1716),fill=(62,69,79,255),width=2)
left((845,192),'// konsep',M(16),(122,176,134,255))
lines=[('12', 'class AngkotState'), ('13', '{'), ('14', '  void Drive()'), ('15', '  {'), ('16', '    Signal.Check();'), ('17', '    Mirrors.Check();'), ('18', '    Traffic.Tick();'), ('19', '    Fuel.Consume();'), ('20', '  }'), ('21', ''), ('22', '  // collision'), ('23', '  Contact.Resolve();'), ('24', '  Damage.Apply();'), ('25', '  Brake.Stop();'), ('26', '  Safety.Inspect();'), ('27', '  Workshop.Repair();'), ('28', ''), ('29', '  // route 03'), ('30', '  BoardIfSpace();'), ('31', '  Door.Close();'), ('32', '  DropAtStop();'), ('33', '  Fare.Commit();'), ('34', ''), ('35', '  // senja-malam'), ('36', '  Clock.Advance();'), ('37', '  Light.Toggle();'), ('38', '  Rule.Check();'), ('39', '  Ledger.Add();'), ('40', '  Camera.Switch();'), ('41', '}')]
for i,(num,txt) in enumerate(lines):
 col=cyan if i%3==0 else white
 y=227+i*38;left((840,y),num,M(14),(99,112,122,255));left((877,y),txt,M(16),col)
# Device frame: metallic charcoal rim + black inner inset, punch-hole camera and status strip.
rr((25,196,817,1700),64,(108,118,136,255),outline=(191,198,210,255),w=2)
rr((29,200,813,1696),61,(12,14,18,255),outline=(65,76,89,255),w=3)
rr((36,207,806,1689),54,(5,12,18,255),outline=(28,39,49,255),w=2)
# physical side keys
rr((816,465,822,566),3,(111,119,132,255));rr((816,592,822,668),3,(111,119,132,255))
# display with transparent aperture. Source 9:16 is retained without crop.
d.rectangle((GX,GY,GX+GW-1,GY+GH-1),fill=(0,0,0,0))
# status bar and front camera
left((66,247),'19:13',F(24));d.ellipse((410,229,433,252),fill=(0,0,0,255),outline=(36,46,56,255),width=2)
for j,h in enumerate([9,15,21,28]):rr((694+j*9,251-h,700+j*9,251),2,white)
rr((740,229,782,252),11,white);center((761,241),'86',F(17),(14,24,33,255))
# bottom bar
rr((336,1660,506,1669),5,(180,190,202,255))
# footer on main canvas, not game HUD
d.rectangle((0,1730,W,H),fill=(21,27,34,255))
d.line((26,1731,1055,1731),fill=(72,97,113,255),width=1)
left((36,1777),'ANGKOT',F(49),white)
left((36,1831),'TRAYEK 03  •  SENJA–MALAM',F(22),cyan)
left((36,1875),'45 DETIK  /  RENDER 3D  /  S26-STYLE MOCKUP',F(18,False),muted)
rr((803,1756,1041,1804),24,(43,47,37,255));center((922,1780),'DEV PREVIEW',F(18),orange)
im.save(root/'reels_shell.png')
if len(sys.argv)>1:
 bg=Image.new('RGBA',(W,H),(9,12,15,255));game=Image.open(sys.argv[1]).convert('RGBA').resize((GW,GH),Image.Resampling.LANCZOS);bg.paste(game,(GX,GY));bg.alpha_composite(im)
 bg.convert('RGB').save(root/'ANGKOT-S26-Reels-Preview.jpg',quality=94)
