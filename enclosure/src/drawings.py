"""RetroMeter box drawings. Reads sizes from the 3D model's part files, writes a true-scale A4 PDF.
Creator: Sina Jahanbakhsh
Usage: python3 drawings.py MODEL_DIR ISO_PNG OUT.pdf"""
import re,sys,math
from reportlab.pdfgen import canvas
from reportlab.lib.units import mm
from reportlab.lib.colors import HexColor as C
D,ISO,OUT=sys.argv[1:4]
def P(f):
    t=open(f'{D}/{f}.part.txt').read()
    return {a:float(b) for a,b in re.findall(r'param (\w+): \w+ = ([-\d.]+)',t)}
S,F,B,ST,BR,LB,RG,TR=map(P,['side_board','front_panel','back_panel','brass_strip','brand_block','lamp_block','meter_ring','lcd_trim'])
W,H,DP,TD,TH,SH=[S[k] for k in('width','height','depth','top_depth','thick','sheet')]
run=DP-TD;SL=math.atan2(H,run);slant=math.hypot(H,run);PH=F['height'];PT=F['thick'];BH=H;sx=W/2-5.5
mets=[F['window_x']+i*F['window_pitch'] for i in(-1,0,1)];WY=F['window_y'];WD=F['window_d']
LX,LY,LW,LH=F['lcd_x'],F['lcd_y'],F['lcd_w'],F['lcd_h'];TG=(20,21.7);BP=(53.5,24.7,57,17);LP=[(43,10.7),(66,10.7)];SY=41;S1,S2=10,85
c=canvas.Canvas(OUT,pagesize=(297*mm,210*mm));c.setTitle('RetroMeter box drawings');c.setAuthor('Sina Jahanbakhsh')
INK,DIM,CTR,GR=C('#111111'),C('#1f5fa8'),C('#b0413e'),C('#777777')
n=lambda v:('%.1f'%v).rstrip('0').rstrip('.')
class V:
    def __init__(s,ox,oy,k=1):s.ox,s.oy,s.k=ox,oy,k
    def p(s,x,y):return((s.ox+x*s.k)*mm,(s.oy+y*s.k)*mm)
    def poly(s,pts,w=.35,dash=None,close=True,col=INK,fill=None):
        c.setStrokeColor(col);c.setLineWidth(w*mm);c.setDash(dash or [])
        q=c.beginPath();q.moveTo(*s.p(*pts[0]));[q.lineTo(*s.p(*a)) for a in pts[1:]]
        if close:q.close()
        if fill:c.setFillColor(C(fill))
        c.drawPath(q,fill=bool(fill));c.setDash([])
    def line(s,a,b,**k):s.poly([a,b],close=False,**k)
    def rect(s,cx,cy,w,h,r=0,lw=.35,dash=None):
        c.setStrokeColor(INK);c.setLineWidth(lw*mm);c.setDash(dash or []);x,y=s.p(cx-w/2,cy-h/2)
        c.roundRect(x,y,w*s.k*mm,h*s.k*mm,r*s.k*mm);c.setDash([])
    def circ(s,x,y,d,w=.35,cross=True):
        c.setStrokeColor(INK);c.setLineWidth(w*mm);c.circle(*s.p(x,y),d/2*s.k*mm)
        if cross:
            e=d/2+2/s.k;s.line((x-e,y),(x+e,y),w=.13,col=CTR,dash=[4,1,1,1]);s.line((x,y-e),(x,y+e),w=.13,col=CTR,dash=[4,1,1,1])
    def txt(s,x,y,t,size=7.5,al='c',col=DIM,rot=0,bg=True,font='Helvetica'):
        X,Y=s.p(x,y);c.saveState();c.translate(X,Y);c.rotate(rot);w=c.stringWidth(t,font,size)
        x0={'c':-w/2,'l':0,'r':-w}[al]
        if bg:c.setFillColor(C('#ffffff'));c.rect(x0-1,-size*.36-.6,w+2,size*.95,stroke=0,fill=1)
        c.setFillColor(col);c.setFont(font,size);c.drawString(x0,-size*.34,t);c.restoreState()
    def dim(s,a,b,off,t=None,side='h',out=False):
        """aligned dimension between points a,b. off = page mm offset of the line; h/v/al"""
        ax,ay=s.ox+a[0]*s.k,s.oy+a[1]*s.k;bx,by=s.ox+b[0]*s.k,s.oy+b[1]*s.k
        if side=='h':
            y=max(ay,by)+off if off>0 else min(ay,by)+off;p,q=(ax,y),(bx,y);L=abs(b[0]-a[0])
        elif side=='v':
            x=max(ax,bx)+off if off>0 else min(ax,bx)+off;p,q=(x,ay),(x,by);L=abs(b[1]-a[1])
        else:
            l=math.hypot(bx-ax,by-ay);nx,ny=-(by-ay)/l*off,(bx-ax)/l*off;p,q=(ax+nx,ay+ny),(bx+nx,by+ny);L=l/s.k
        c.setStrokeColor(DIM);c.setFillColor(DIM);c.setLineWidth(.13*mm)
        for(u,v),(x,y) in(((ax,ay),p),((bx,by),q)):
            l=math.hypot(x-u,y-v)
            if l>.8:
                g=.8/l;e=1.2/l;c.line((u+(x-u)*g)*mm,(v+(y-v)*g)*mm,(x+(x-u)*e)*mm,(y+(y-v)*e)*mm)
        l=math.hypot(q[0]-p[0],q[1]-p[1]);dx,dy=(q[0]-p[0])/l,(q[1]-p[1])/l;tight=l<7
        if tight:c.line((p[0]-dx*4)*mm,(p[1]-dy*4)*mm,(q[0]+dx*4)*mm,(q[1]+dy*4)*mm)
        else:c.line(p[0]*mm,p[1]*mm,q[0]*mm,q[1]*mm)
        for(x,y),z in((p,1),(q,-1)):
            if tight:z=-z
            h=c.beginPath();h.moveTo(x*mm,y*mm)
            for k in(.45,-.45):h.lineTo((x+dx*z*2-dy*k)*mm,(y+dy*z*2+dx*k)*mm)
            h.close();c.drawPath(h,stroke=0,fill=1)
        ang=math.degrees(math.atan2(dy,dx));ang=ang-180 if ang>91 else ang+180 if ang<-89 else ang
        U=V(0,0);t=t or n(L)
        if tight:
            wd=c.stringWidth(t,'Helvetica',7.5)/mm/2+4.8;U.txt(q[0]+dx*wd,q[1]+dy*wd,t,rot=ang)
        else:U.txt((p[0]+q[0])/2,(p[1]+q[1])/2,t,rot=ang)
    def lead(s,a,b,t,al='l'):
        c.setStrokeColor(DIM);c.setLineWidth(.13*mm);X,Y=s.p(*a);x,y=(s.ox+b[0]*s.k),(s.oy+b[1]*s.k)
        c.line(X,Y,x*mm,y*mm);e=2 if al=='l' else -2;c.line(x*mm,y*mm,(x+e)*mm,y*mm)
        c.setFillColor(DIM);c.circle(X,Y,.4*mm,stroke=0,fill=1)
        for i,q in enumerate(t.split('\n')):V(0,0).txt(x+e*1.4,y-i*3.3,q,al=al)
PG=V(0,0);NP=5
def sheet(i,title,scale):
    c.setStrokeColor(INK);c.setLineWidth(.5*mm);c.rect(8*mm,8*mm,281*mm,194*mm)
    c.setLineWidth(.25*mm);c.rect(189*mm,8*mm,100*mm,19*mm);c.line(189*mm,17*mm,289*mm,17*mm);c.line(255*mm,8*mm,255*mm,17*mm);c.line(273*mm,8*mm,273*mm,17*mm)
    PG.txt(192,22,'RetroMeter  -  '+title,11,'l',INK,font='Helvetica-Bold');PG.txt(192,12.5,'Design: Sina Jahanbakhsh.  All sizes in mm.',7.5,'l',INK)
    PG.txt(264,12.5,scale,9,'c',INK,font='Helvetica-Bold');PG.txt(281,12.5,f'Sheet {i}/{NP}',8,'c',INK)
def cap(x,y,t,sub=''):
    PG.txt(x,y,t,9.5,'c',INK,font='Helvetica-Bold')
    if sub:PG.txt(x,y-4.2,sub,7.5,'c',GR)
co,si=math.cos(SL),math.sin(SL)
def yz(s,d=0): # up the slope s (from the panel's lower edge), d out from the wood -> world y,z
    return(s*co-d*si,s*si+d*co)
def ell(v,x,s,dm,d,w=.3):
    v.poly([(x+dm/2*math.cos(t),yz(s+dm/2*math.sin(t),d)[1]) for t in[i*math.pi/24 for i in range(48)]],w)
def fr(v,cx,cy,w,h,d,lw=.3,fill=None):
    v.poly([(cx-w/2,yz(cy-h/2,d)[1]),(cx+w/2,yz(cy-h/2,d)[1]),(cx+w/2,yz(cy+h/2,d)[1]),(cx-w/2,yz(cy+h/2,d)[1])],lw,fill=fill)
def prism(v,cx,cy,w,h,ht):
    a=yz(cy-h/2,PT)[1];v.poly([(cx-w/2,a),(cx+w/2,a),(cx+w/2,yz(cy+h/2,PT+ht)[1]),(cx-w/2,yz(cy+h/2,PT+ht)[1])],.3,fill='#ffffff');fr(v,cx,cy,w,h,PT+ht,.3)
# ---------------------------------------------------------------- 1 overall
sheet(1,'overall sizes','1 : 1.5');k=2/3
f=V(90,132,k);zt=yz(PH,PT)[1];zb=yz(0,PT)[1]
f.poly([(-W/2,0),(W/2,0),(W/2,H),(-W/2,H)],.2);f.poly([(-W/2,zb),(W/2,zb),(W/2,zt),(-W/2,zt)],.4,fill='#ffffff')
s0=SY-ST['width']/2;fr(f,0,SY,W+.6,ST['width'],PT,.3)
for m in mets:ell(f,m,WY,WD+2*RG['width'],PT);ell(f,m,WY,WD,PT)
fr(f,LX,LY,LW+1.6,LH+1.6,PT);fr(f,LX,LY,64.5,14.6,PT,.2);ell(f,*TG,8.6,PT);ell(f,*TG,2.6,PT)
prism(f,*BP,BR['height'])
for x,y in LP:prism(f,x,y,21.4,10.6,LB['height'])
for x in(-sx,sx):
    for y in(S1,S2):ell(f,x,y,5.4,PT)
f.dim((-W/2,0),(W/2,0),-9);f.dim((-W/2,0),(-W/2,H),-6,side='v')
cap(90,117,'FRONT','as seen level, so the leaning panel looks shorter')
s=V(202,132,k)
s.poly([(0,0),(DP,0),(DP,H),(run,H)],.4)
for z in(SH,H-SH):s.line((run*z/H,z),(DP,z),w=.2)
s.poly([yz(0),yz(0,PT),yz(PH,PT),yz(PH)],.4,fill='#ffffff');s.poly([(DP,0),(DP+3,0),(DP+3,H),(DP,H)],.4)
s.poly([yz(s0,PT),yz(s0,PT+.3),yz(s0+ST['width'],PT+.3),yz(s0+ST['width'],PT)],.2)
tl=yz(21.7,PT+2);tn=yz(21.7,PT+13.6);s.poly([(tl[0]-1*co,tl[1]-1*si),(tn[0]-1.3*co,tn[1]-1.3*si),(tn[0]+1.3*co,tn[1]+1.3*si),(tl[0]+1*co,tl[1]+1*si)],.25)
s.poly([yz(BP[1]-8.5,PT),yz(BP[1]-8.5,PT+BR['height']),yz(BP[1]+8.5,PT+BR['height']),yz(BP[1]+8.5,PT)],.3,fill='#ffffff')
s.poly([yz(5.4,PT),yz(5.4,PT+LB['height']),yz(16,PT+LB['height']),yz(16,PT)],.3)
s.dim((0,0),(DP,0),-9);s.dim((run,H),(DP,H),7);s.dim((DP+3,0),(DP+3,H),6,side='v');s.dim(yz(0,PT),yz(PH,PT),17,side='al')
lo=min(yz(5.4,PT+LB['height'])[0],yz(21.7-1.3,PT+13.6)[0]);s.dim((lo,0),(DP+3,0),-17,t='overall '+n(DP+3-lo))
import cmath
c.setStrokeColor(DIM);c.setLineWidth(.13*mm);X,Y=s.p(0,0);r=17*mm;c.arc(X-r,Y-r,X+r,Y+r,0,math.degrees(SL));s.txt(17,9.5,'%.0f°'%math.degrees(SL),bg=False)
cap(232,109,'RIGHT SIDE')
t=V(90,38,k)
yt=yz(PH,PT)[0]
t.poly([(-W/2,yz(0,PT)[0]),(W/2,yz(0,PT)[0]),(W/2,DP+3),(-W/2,DP+3)],.4)
for y in(run,DP):t.line((-W/2,y),(W/2,y),w=.3)
t.line((-W/2,yt),(W/2,yt),w=.3)
def top(cx,cy,w,h,d,lw=.25):t.poly([(cx-w/2,yz(cy-h/2,d)[0]),(cx+w/2,yz(cy-h/2,d)[0]),(cx+w/2,yz(cy+h/2,d)[0]),(cx-w/2,yz(cy+h/2,d)[0])],lw,fill='#ffffff')
top(0,SY,W+.6,ST['width'],PT)
for m in mets:t.poly([(m+WD/2*math.cos(a),yz(WY+WD/2*math.sin(a),PT)[0]) for a in[i*math.pi/24 for i in range(48)]],.25)
top(LX,LY,LW+1.6,LH+1.6,PT);
for cx,cy,w,h,ht in[(x,y,21.4,10.6,LB['height']) for x,y in LP]+[(*BP,BR['height'])]:
    t.poly([(cx-w/2,yz(cy-h/2,PT+ht)[0]),(cx+w/2,yz(cy-h/2,PT+ht)[0]),(cx+w/2,yz(cy+h/2,PT)[0]),(cx-w/2,yz(cy+h/2,PT)[0])],.25,fill='#ffffff');top(cx,cy,w,h,PT+ht)
t.dim((-W/2,run),(-W/2,DP),-6,side='v')
cap(90,25,'TOP','front edge at the bottom')
c.drawImage(ISO,190*mm,31*mm,97*mm,68*mm,preserveAspectRatio=True,mask='auto')
c.showPage()
# ---------------------------------------------------------------- 2 front panel
sheet(2,'front panel','1 : 1');v=V(128,66)
v.rect(0,PH/2,W,PH,4,.45)
for x in mets:v.circ(x,WY,WD)
v.rect(LX,LY,LW,LH);v.line((LX,LY-LH/2-2),(LX,LY+LH/2+2),w=.13,col=CTR,dash=[4,1,1,1]);v.line((LX-LW/2-2,LY),(LX+LW/2+2,LY),w=.13,col=CTR,dash=[4,1,1,1])
v.circ(*TG,F['toggle_d'])
v.rect(BP[0],BP[1],BP[2],BP[3],.8,.18,[2,1.5]);
for p in LP:v.rect(*p,21.4,10.6,.8,.18,[2,1.5])
for x,y in[(43,10.7),(66,10.7),(53.5,24.7)]:v.circ(x,y,5)
v.line((-W/2,s0),(W/2,s0),w=.18,dash=[2,1.5]);v.line((-W/2,s0+ST['width']),(W/2,s0+ST['width']),w=.18,dash=[2,1.5])
v.txt(-62,SY,'brass strip, '+n(ST['width'])+' wide',al='l',col=GR,size=7);v.txt(BP[0],30,'brand block',col=GR,size=6.5)
for x in(-sx,sx):
    for y in(S1,S2):v.circ(x,y,3)
L=-W/2
xs=[L,mets[0],mets[1],mets[2],W/2]
v.dim((L,PH),(mets[0],PH),7);v.dim((mets[0],PH),(mets[1],PH),7);v.dim((mets[1],PH),(mets[2],PH),7);v.dim((mets[2],PH),(W/2,PH),7)
v.dim((L,PH),(W/2,PH),15)
v.dim((L,0),(LX-LW/2,0),-7);v.dim((LX-LW/2,0),(LX+LW/2,0),-7);v.dim((L,0),(TG[0],0),-14);v.dim((L,0),(LP[0][0],0),-21);v.dim((L,0),(BP[0],0),-28);v.dim((L,0),(LP[1][0],0),-35)
v.dim((L,0),(L,LY-LH/2),-7,side='v');v.dim((L,LY-LH/2),(L,LY+LH/2),-7,side='v');v.dim((L,0),(L,s0),-14,side='v');v.dim((L,0),(L,WY),-21,side='v');v.dim((L,0),(L,PH),-28,side='v')
R=W/2
v.dim((R,0),(R,S1),8,side='v');v.dim((R,0),(R,TG[1]),19,side='v');v.dim((R,0),(R,BP[1]),26,side='v');v.dim((R,0),(R,S2),33,side='v')
v.dim((sx,PH),(R,PH),24,t='5.5')
v.lead((mets[2]+WD/2*.707,WY+WD/2*.707),(mets[2]+7,89.5),'3x dia. '+n(WD),al='l');v.lead((TG[0]+2,TG[1]+2.3),(27,35),'dia. '+n(F['toggle_d']))
PG.txt(12,27,'4x screw hole dia. 3. 3x LED hole dia. 5 behind the lamps and brand block (hole places are a guess).',8,'l',INK)
PG.txt(12,22,f'Plywood {n(PT)} thick, corners R4, front edge rounded about 0.8. LCD opening {n(LW)} x {n(LH)}.',8,'l',INK)
PG.txt(12,17,'Dashed lines: parts glued on the front. Outside size as measured by Sina; openings scaled from photos, about 1 mm either way.',8,'l',INK)
PG.txt(12,12,'Print at 100 % (actual size) to use this sheet as a template, and check a size with a ruler first.',8,'l',INK)
c.showPage()
# ---------------------------------------------------------------- 3 back panel
sheet(3,'back panel, seen from behind','1 : 1');v=V(140,72)
v.rect(0,BH/2,W,BH,4,.45);v.circ(-61,17,B['usb_d']);c.setDash([3,2]);c.setLineWidth(.2*mm);c.circle(*v.p(-61,17),7*mm);c.setDash([])
for x in(-sx,sx):
    for y in(13,BH-10):v.circ(x,y,3)
v.dim((L,BH),(R,BH),10);v.dim((L,0),(-61,0),-8);v.dim((L,0),(L,17),-8,side='v');v.dim((L,0),(L,BH),-18,side='v')
v.dim((R,0),(R,13),8,side='v');v.dim((R,BH-10),(R,BH),8,side='v');v.dim((sx,0),(R,0),-8,t='5.5');v.dim((-sx,BH),(sx,BH),19)
v.lead((-61+3.9,17+3.9),(-45,33),f"dia. {n(B['usb_d'])}, USB-C socket (about)\ndashed: its flange, dia. 14")
PG.txt(12,27,f"4x screw hole dia. 3. Plywood {n(B['thick'])} thick, corners R4, outer edge rounded about 0.8.",8,'l',INK)
PG.txt(12,22,'Outside size as measured by Sina; holes scaled from photos. Measure the USB-C socket thread before you drill its hole.',8,'l',INK)
PG.txt(12,17,'Print at 100 % (actual size) to use this sheet as a template, and check a size with a ruler first.',8,'l',INK)
c.showPage()
# ---------------------------------------------------------------- 4 boards
sheet(4,'wooden box boards','as marked');ka=run/H;zz=H-2*SH;y0=ka*SH
v=V(36-y0,96);A,Bp,Cc,Dd=(y0,0),(DP,0),(DP,zz),(ka*(H-SH),zz)
v.poly([A,Bp,Cc,Dd],.45)
v.dim(A,Bp,-8);v.dim(Dd,Cc,7);v.dim(Bp,Cc,8,side='v');v.dim(A,Dd,8,side='al')
for sp in(S1,S2):
    a=(sp*co,sp*si-SH);v.line(a,(a[0]+9*si,a[1]-9*co),w=.2,dash=[1.5,1])
for z in(13-SH,H-10-SH):v.line((DP,z),(DP-9,z),w=.2,dash=[1.5,1])
v.dim(Bp,(DP,13-SH),17,side='v');v.dim(Bp,(DP,H-10-SH),26,side='v')
c.setStrokeColor(DIM);c.setLineWidth(.13*mm);X,Y=v.p(*A);r=16*mm;c.arc(X-r,Y-r,X+r,Y+r,0,math.degrees(SL));v.txt(y0+19.5,8,'%.0f°'%math.degrees(SL),bg=False)
f1,f2=S1-SH/si,S2-SH/si
v.lead((S1*co+5*si,S1*si-SH-5*co),(37,22),f'pilot hole, {n(f1)} up the slope');v.lead((S2*co+5*si,S2*si-SH-5*co),(56,54),f'pilot hole, {n(f2)}\nup the slope')
cap(81,80,f'SIDE BOARD, 2x (one mirrored), {n(TH)} thick','1 : 1. Four pilot holes dia. 2, 9 deep, 5.5 in from the outer face')
for(yy,big,small,t,nn) in((140,DP-ka*(H-SH),TD,'TOP BOARD','underneath'),(70,DP,DP-y0,'BOTTOM BOARD','on the inside')):
    v=V(222,yy,.5);lo,hi=(big-small,big)
    v.poly([(-W/2,0),(W/2,0),(W/2,big),(-W/2,big)],.45);v.line((-W/2,big-small),(W/2,big-small),w=.2,dash=None if t[0]=='T' else [2,1.5])
    v.dim((-W/2,big),(W/2,big),7);v.dim((-W/2,0),(-W/2,big),-7,side='v');v.dim((W/2,big-small),(W/2,big),7,side='v')
    cap(222,yy-8,f'{t}, 1x, {n(SH)} thick',f'1 : 2. Front edge beveled to {math.degrees(SL):.0f}°: {n(big)} deep {"underneath" if t[0]=="T" else "outside"}, {n(small)} {"on top" if t[0]=="T" else "inside"}')
for i,q in enumerate(['The side boards stand between the top and bottom boards, flush with their ends.',
 'The front and back panels screw into the side boards.',
 'Sizes and thicknesses as measured by Sina, 1 to 3 mm either way.',
 f'Exact slant for these sizes: {n(slant)}, so the {n(PH)} front panel stands about {n(PH-slant)} proud.']):PG.txt(12,60-i*5,q,8,'l',INK)
c.showPage()
# ---------------------------------------------------------------- 5 small parts
sheet(5,'front parts and cut list','1 : 1')
v=V(48,168);v.circ(0,0,WD+2*RG['width']);v.circ(0,0,WD-.2,cross=False);v.dim((-WD/2-RG['width'],0),(WD/2+RG['width'],0),-23);v.txt(0,7,'inside dia. '+n(WD-.2));cap(48,139,'METER RING, 3x',f"brass, {n(RG['height'])} high")
v=V(125,170);v.rect(0,0,LW+1.6,LH+1.6,1);v.rect(0,0,LW,LH);v.dim((-LW/2-.8,LH/2),(LW/2+.8,LH/2),8);v.dim((LW/2+.8,-LH/2-.8),(LW/2+.8,LH/2+.8),7,side='v');v.txt(0,0,f'inside {n(LW)} x {n(LH)}');cap(125,150,'LCD TRIM, 1x','brass, 1 high')
v=V(217,172);v.rect(0,0,57,17,.8);v.rect(0,0,51,11,0,.2,[2,1.5]);v.dim((-28.5,8.5),(28.5,8.5),8);v.dim((28.5,-8.5),(28.5,8.5),7,side='v');v.txt(0,0,'hollow 51 x 11 behind');cap(217,155,'BRAND BLOCK, 1x',f"beech, {n(BR['height'])} high, label 56 x 16")
v=V(48,117);v.rect(0,0,21.4,10.6,.8);v.rect(0,0,17,7);v.dim((-10.7,5.3),(10.7,5.3),7);v.dim((10.7,-5.3),(10.7,5.3),7,side='v');cap(48,104,'LAMP BLOCK, 2x',f"beech, {n(LB['height'])} high, open 17 x 7, labels 20 x 10")
x0=-W/2-PT-.3;wl=W+2*PT+.6;v=V(188,118,.7);v.rect(0,0,wl,ST['width']);
for q in(-1,1):v.line((q*W/2,-ST['width']/2),(q*W/2,ST['width']/2),w=.18,dash=[2,1.5])
v.dim((-wl/2,4.2),(wl/2,4.2),7);v.dim((wl/2,-4.2),(wl/2,4.2),7,side='v');cap(188,107,'BRASS STRIP, flat, 1x',f"scale 1 : 1.43. {n(ST['thick'])} thick, both ends fold back over the panel's edge")
rows=[('Part','Qty','Material','Size (mm)'),
('Front panel','1','Plywood, painted mustard',f'{n(W)} x {n(PH)} x {n(PT)}'),('Back panel','1','Plywood, painted mustard',f"{n(W)} x {n(BH)} x {n(B['thick'])}"),
('Side board','2','Beech',f'{n(DP-y0)} x {n(zz)} x {n(TH)}, front cut to {math.degrees(SL):.0f}°'),('Top board','1','Beech faced, 3 mm',f'{n(W)} x {n(DP-ka*(H-SH))} x {n(SH)}, front beveled'),
('Bottom board','1','Beech faced, 3 mm',f'{n(W)} x {n(DP)} x {n(SH)}, front beveled'),
('Brand block','1','Beech',f"57 x 17 x {n(BR['height'])}"),('Lamp block','2','Beech',f"21.4 x 10.6 x {n(LB['height'])}"),('Strip, rings, LCD trim','1 + 3 + 1','Brass','see above'),('Pan head screw','8','Steel','about 2.9 x 9.5')]
y=92
for i,r in enumerate(rows):
    for xx,q in zip((14,62,82,128),r):PG.txt(xx,y,q,8,'l',INK,font='Helvetica-Bold' if i==0 else 'Helvetica',bg=False)
    c.setStrokeColor(GR);c.setLineWidth(.1*mm);c.line(13*mm,(y-2.6)*mm,184*mm,(y-2.6)*mm);y-=6
c.showPage();c.save()
