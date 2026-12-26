"""rig_boss.py for four-legged creatures, by the 3D models thread.  blender -b --python Tools/rig_beast.py -- WORK_FOLDER CREATURE.glb p x"""
import bpy,sys,math,os,numpy as np
from mathutils import Matrix,Vector,Euler,Quaternion
a=sys.argv[sys.argv.index('--')+1:]; OUT_=a[0]; SRC=a[1]; REAL=os.path.basename(SRC)[:-4].replace('et_mon_',''); a=a[1:]; n='lava_lizard' if 'croc' in REAL else 'wolf'; MD='C:/CassAI_Lab/Eternius-Roblox/imports/media/'; W=OUT_+'/shots/'; F=24
V=Vector; sm=lambda pts:{'L':[V((x,y,z)) for x,y,z in pts],'R':[V((-x,y,z)) for x,y,z in pts]}
def two(l,r): return {'L':[V(p) for p in l],'R':[V(p) for p in r]}
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=SRC)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; c=np.array([o.matrix_world@v.co for v in o.data.vertices])
ANG=0
if 'dragon' in REAL:
    ax=0 if np.ptp(c[:,0])>np.ptp(c[:,1]) else 1
    mc=(c[:,ax].max()+c[:,ax].min())/2; head=np.sign(c[c[:,2]>np.percentile(c[:,2],97),ax].mean()-mc)
    ANG=(-90 if head>0 else 90) if ax==0 else (180 if head>0 else 0)
    r=math.radians(ANG); c=c@np.array([[math.cos(r),math.sin(r),0],[-math.sin(r),math.cos(r),0],[0,0,1]])
print('ANG',ANG)
lo,hi=c.min(0),c.max(0); H=hi[2]-lo[2]; L=hi[1]-lo[1]; Wd=hi[0]-lo[0]
mid=c[(c[:,2]>lo[2]+.4*H)]; CX=float(np.median(mid[:,0])); CY=float((lo[1]+hi[1])/2); c-=(CX,CY,lo[2]); x,y,z=c.T; ymin,ymax=y.min(),y.max()
lowm=(z<.07*H)&(np.abs(x)>.07*Wd); cen=np.array([np.percentile(y[lowm],10),np.percentile(y[lowm],90)])
for _ in range(20):
    g=np.abs(y[lowm][:,None]-cen).argmin(1); cen=np.array([y[lowm][g==k].mean() for k in (0,1)])
yf,yb=sorted(cen.tolist()); ym=(yf+yb)/2
def foot(front,s):
    m=lowm&(x*s>0)&((y<ym) if front else (y>=ym)); return float(np.abs(x[m]).mean()),float(y[m].mean())
croc=n=='lava_lizard'; sz=(.45 if croc else .62)*H; top=(.36 if croc else .52)*H
def leg(front,s):
    fx,fy=foot(front,s); k=s
    if front: return [(k*fx*.8,fy+.02*L,top),(k*fx,fy+.05*L,.6*top),(k*fx,fy+.01*L,.2*top),(k*fx,fy-.06*L,.02)]
    return [(k*fx*.8,fy-.03*L,top),(k*fx,fy-.08*L,.6*top),(k*fx,fy+.04*L,.25*top),(k*fx,fy-.03*L,.02)]
hm=y<ymin+.14*L; hz=float(z[hm].mean()); te=y>ymax-.04*L; tz=float(z[te].mean())
t0=(0,yb+.05*L,sz*.95); te_=(0,ymax-.01,tz); tl=[tuple(np.array(t0)+(np.array(te_)-np.array(t0))*k/4) for k in range(5)]
SZ=max(H,L)
T=dict(xc=0,hips=[(0,yb+.03*L,sz),(0,ym,sz)],chest=[(0,ym,sz),(0,yf,sz)],necks=[[(0,yf-.04*L,sz+.02*H),(0,(yf+ymin)/2-.02*L,(sz+hz)/2+.03*H),(0,ymin+.04*L,hz)]],tail=tl,
  legs=[(k,two(leg(k=='F',1),leg(k=='F',-1))) for k in 'FB'],rb=.2*H,rl=.07*H,rn=.17*H,rt=.08*H)
S=n=='spider'; xc=T.get('xc',0); dn=V((0,0,T.get('down',0)))
AA=[]
mw=o.matrix_world.copy(); o.modifiers.clear(); o.vertex_groups.clear(); o.parent=None; o.matrix_world=Matrix(); o.data.transform(mw); o.data.transform(Matrix.Rotation(math.radians(ANG),4,'Z'))
if T.get('turn'): o.data.transform(Matrix.Rotation(math.radians(90),4,'Z'))
o.data.transform(Matrix.Translation((-CX,-CY,-lo[2])))
for x in list(bpy.data.objects):
    if x!=o: bpy.data.objects.remove(x)
for x in list(bpy.data.actions): bpy.data.actions.remove(x)
sc=bpy.context.scene; sc.render.fps=F; p3=lambda p:V(p)-dn
B=[('root',None,V((0,0,0)),V((0,0,.1)),0)]
def add(nm,par,h,t,r): B.append((nm,par,p3(h),p3(t),r))
add('hips','root',*T['hips'],T['rb']); add('chest','hips',*T['chest'],T['rb'])
necks=[]
for i,c in enumerate(T['necks']):
    par='chest'; ch=[]
    for j in range(len(c)-1): nm=f'neck{i}_{j}' if j<len(c)-2 else f'head{i}'; add(nm,par,c[j],c[j+1],T['rn']); par=nm; ch.append(nm)
    necks.append(ch)
par='hips'; tails=[]; t=T['tail']
for j in range(len(t)-1): nm=f'tail{j}'; add(nm,par,t[j],t[j+1],T['rt']*(1 if S else 1-.12*j)); par=nm; tails.append(nm)
legs=[]
for k,d in T['legs']:
    for s in 'LR':
        P=d[s]; par='hips' if k=='B' else 'chest'
        for j,m in enumerate(('up','low','foot')): nm=f'{m}{k}.{s}'; add(nm,par,P[j],P[j+1],T['rl']*(1.25 if j==0 and not S else 1)); par=nm
        legs.append((k,s,[p-dn for p in P]))
for s,P in T.get('wings',{}).items(): add('wing.'+s,'chest',P[0],P[1],.05); add('wingtip.'+s,'wing.'+s,P[1],P[2],.12)
names=[b[0] for b in B]; H={b[0]:b[2] for b in B}; par={b[0]:b[1] for b in B}
ar=bpy.data.objects.new(REAL,bpy.data.armatures.new(REAL)); sc.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
for nm,p,h,tt,r in B:
    e=ar.data.edit_bones.new(nm); e.head=h; e.tail=tt; e.parent=ar.data.edit_bones[p] if p else None
bpy.ops.object.mode_set(mode='OBJECT'); rest={b.name:b.matrix_local.copy() for b in ar.data.bones}
co=np.array([v.co for v in o.data.vertices]); N=len(co); X=np.zeros((N,len(B))); x,y,z=co.T; st=lambda v,p,q:np.clip((v-p)/(q-p),0,1)
for i,(nm,p,h,tt,r) in enumerate(B):
    if not r: continue
    h=np.array(h);tt=np.array(tt);d=tt-h; u=np.clip(((co-h)@d)/(d@d),0,1); X[:,i]=(np.linalg.norm(co-h-u[:,None]*d,axis=1)/r+.02)**-6
    if '.' in nm:
        s=1 if nm[-1]=='L' else -1
        if nm[:4]=='wing': X[:,i]*=st((x-xc)*s,.05,.1)*st(z,H['wing.L'][2]-.03,H['wing.L'][2]+.03)*6
        else:
            k=nm.split('.')[0][-1]; h0=[q for q in legs if q[0]==k and q[1]==nm[-1]][0][2][0]
            X[:,i]*=st((x-xc)*s,.0,.03) if not S else st(x*s,.08,.12)
            if not S: X[:,i]*=1-st(z,h0[2]-.01,h0[2]+.07)
    elif nm[:4] in('neck','head') and not S: X[:,i]*=st(-y,-T['chest'][1][1]-(.02 if n!='hound' else .1),-T['chest'][1][1]+.05) if n!='hound' else st(z,.36,.44)
    elif nm[:4]=='tail': X[:,i]*=st(y,t[0][1]-.02,t[0][1]+.05) if n!='drake' else np.where((x-xc>.13)&(z<.17),1,st(y,.18,.26))
if n=='drake':
    zo=z+.148; mane=((zo>.6)&(y<-.125))|((zo>.54)&(y<-.24)); oth=[i for i,m in enumerate(names) if m[:4] not in('neck','head')]
    for i,(nm,p,h,tt,r_) in enumerate(B):
        if nm[:4] in('neck','head'):
            h=np.array(h);tt=np.array(tt);d=tt-h; u=np.clip(((co-h)@d)/(d@d),0,1); X[mane,i]=((np.linalg.norm(co-h-u[:,None]*d,axis=1)/r_+.02)**-6)[mane]
        elif nm[:4]!='root': X[mane,i]=0
        if nm[:4] in('neck','head'): X[(~mane)&(np.abs(x-xc)>.09)&(y>-.2),i]=0
if n=='drake':
    tl=(x-xc>.17)&(z+.148<.3)&(y<.32); X[np.ix_(tl,[i for i,m in enumerate(names) if m[:4]!='tail'])]=0
if T.get('rigid'):
    hi=(z>.29)|((np.abs(x)<.2)&(y>-.24)&(y<.15)&(z>.2)); X[hi]=0; X[hi,names.index('hips')]=1
    X[:,names.index('hips')]+=X[:,names.index('chest')]; X[:,names.index('chest')]=0
X/=X.sum(1,keepdims=True)
_,inv=np.unique(np.round(co,4),axis=0,return_inverse=True); inv=inv.ravel(); M=inv.max()+1; Y=np.zeros((M,len(B))); np.add.at(Y,inv,X); Y/=np.bincount(inv,minlength=M)[:,None]
E=np.array([e.vertices[:] for e in o.data.edges]); E=inv[E]; E=np.concatenate([E,E[:,::-1]]); dg=np.bincount(E[:,0],minlength=M)[:,None]
for _ in range(5 if S or T.get('rigid') else 10):
    Z=np.zeros_like(Y); np.add.at(Z,E[:,0],Y[E[:,1]]); Y=np.where(dg>0,.5*Y+.5*Z/np.maximum(dg,1),Y)
X=Y[inv]; k=np.sort(X,1)[:,-4][:,None]; X=np.where(X>=k,X,0); X=np.round(X/X.sum(1,keepdims=True),2)
for i,nm in enumerate(names):
    g=o.vertex_groups.new(name=nm)
    for lv in np.unique(X[:,i]):
        if lv>0: g.add(np.nonzero(X[:,i]==lv)[0].tolist(),float(lv),'REPLACE')
X/=X.sum(1,keepdims=True); o.parent=ar; ar_m=o.modifiers.new('rig','ARMATURE'); ar_m.object=ar
# ---- pose solver: body, then planted feet by two-bone reach
sn=math.sin; TP=2*math.pi; rad=math.radians; eu=lambda r:Euler([rad(v) for v in r],'XYZ').to_matrix(); piv=(H['hips']+B[2][3])/2
def solve(d):
    RR=eu(d.get('root',(0,0,0))); Rb=eu(d.get('body',(0,0,0))); off=V(d.get('off',(0,0,0))); R={'root':Matrix.Identity(3)}; P={'root':V((0,0,0))}
    R['hips']=Rb; P['hips']=piv+off+Rb@(H['hips']-piv)
    for nm in names[2:]:
        if nm[:2] in('up','lo','fo'): continue
        p=par[nm]; P[nm]=P[p]+R[p]@(H[nm]-H[p]); R[nm]=R[p]@eu(d.get(nm,(0,0,0)))
    lim=d.get('limp',0)
    for k,s,J in legs:
        u,l,f=f'up{k}.{s}',f'low{k}.{s}',f'foot{k}.{s}'; p=par[u]; hp=P[p]+R[p]@(J[0]-H[p]); fo=d.get(k+s,(0,0,0,0)); tg=J[2]+V(fo[:3])
        if lim: lo=V(d.get('curl'+k,(0,0,0))); lo.x*=1 if s=='L' else -1; tg=tg.lerp(P[p]+R[p]@(J[2]+lo-H[p]),lim)
        l1=(J[1]-J[0]).length; l2=(J[2]-J[1]).length; dv=tg-hp; ds=min(max(dv.length,abs(l1-l2)*1.02+1e-4),(l1+l2)*.998); ax=dv.normalized()
        pole=R[p]@((J[1]-J[0])-(J[2]-J[0]).normalized()*((J[1]-J[0])@(J[2]-J[0]).normalized()) if (J[2]-J[0]).length>0 else V((0,1,0))); pole=(pole-ax*(pole@ax)).normalized()
        c=(l1*l1+ds*ds-l2*l2)/(2*ds); kn=hp+ax*c+pole*math.sqrt(max(l1*l1-c*c,0)); an=hp+ax*ds
        P[u]=hp; R[u]=(R[p]@(J[1]-J[0])).rotation_difference(kn-hp).to_matrix()@R[p]
        P[l]=kn; R[l]=(R[u]@(J[2]-J[1])).rotation_difference(an-kn).to_matrix()@R[u]
        P[f]=an; R[f]=(eu((fo[3] if len(fo)>3 else 0,0,0)).to_quaternion().slerp(R[l].to_quaternion(),lim)).to_matrix()
    Mx={}
    for nm in names: Mx[nm]=(RR.to_4x4()@Matrix.Translation(P[nm])@R[nm].to_4x4()@Matrix.Translation(-H[nm]))
    return Mx
low=np.unique(np.concatenate([np.argsort(z)[:900],np.random.default_rng(1).choice(N,5000,replace=False)])); hc=np.c_[co[low],np.ones(len(low))]; wx=X[low]
bodyv=wx[:,[names.index('hips'),names.index('chest')]].sum(1)>.55
def lowest(Mx,body=False):
    q=sum(wx[:,i]*(hc@np.array(Mx[nm])[2]) for i,nm in enumerate(names))
    if body: q=np.sort(q[bodyv]); return float(q[len(q)//100])
    k=int(np.argmin(q)); lowest.who=names[int(np.argmax(wx[k]))]; return float(np.sort(q)[4])
def ease(p,ks):
    for (t0,v0),(t1,v1) in zip(ks,ks[1:]):
        if p<=t1: u=(p-t0)/(t1-t0); u=u*u*(3-2*u); return v0+(v1-v0)*u
    return ks[-1][1]
L0=min(q[2][0][2] for q in legs) # leg height
base=[(8,0,0),(0,0,0),(-36,0,0),(-14,0,0),(10,0,0),(14,0,0)] if n=='drake' else [(0,0,0)]*9
def tail(d,fn):
    for j,nm in enumerate(tails): b=base[j]; v=fn(j); d[nm]=(b[0]+v[0],b[1]+v[1],b[2]+v[2])
def neck(d,r,h=None,each=None):
    for i,ch in enumerate(necks):
        k=each(i) if each else 1
        for nm in ch[:-1]: d[nm]=tuple(v*k/(len(ch)-1) for v in r)
        d[ch[-1]]=tuple(v*k for v in (h or (0,0,0)))
def wings(d,out,sweep=0):
    if 'wings' in T: d['wing.L']=(sweep,out,0); d['wing.R']=(sweep,-out,0); d['wingtip.L']=(0,out*.35,0); d['wingtip.R']=(0,-out*.35,0)
def feet(d,p,ph,duty,stride,lift):
    for k,s,J in legs:
        q=(p+ph[k+s])%1
        if q<duty: yy=-stride/2+stride*q/duty; zz=0; fp=0
        else: u=(q-duty)/(1-duty); e=u*u*(3-2*u); yy=stride/2-stride*e; zz=lift*sn(math.pi*u); fp=(-28 if S==0 else 0)*sn(math.pi*u)*(1-u)
        d[k+s]=(0,yy,zz,-fp)
W4={'BL':0,'FL':.25,'BR':.5,'FR':.75}; G4={'BL':0,'BR':.12,'FL':.5,'FR':.62}; T4={'BL':0,'FR':0,'BR':.5,'FL':.5}; S8={'1L':0,'2R':0,'3L':0,'4R':0,'1R':.5,'2L':.5,'3R':.5,'4L':.5}
slow=n in('crystal_tortoise',); ST={'wolf':.2,'hound':.19,'drake':.13,'crystal_tortoise':.08,'lava_lizard':.12,'spider':.13}[n]
def idle(p):
    b=sn(TP*p); c=sn(TP*p+.9); d={'off':(0,0,.006*b*L0/.35),'body':(.6*b,0,0),'chest':(.8*b,0,0)}
    neck(d,(2*c,0,3*sn(TP*p+2)),(-2*b,0,4*sn(TP*p+2.4)),(lambda i:(1,-.8,.9)[i]) if n=='hound' else None)
    tail(d,(lambda j:(2*b,0,0)) if S else (lambda j:(1.5*b,0,5*sn(TP*p-.7*j)))); wings(d,4+4*b)
    if S: d['1L']=(0,-.01*max(0,b),.03*max(0,sn(TP*p*2))*(p<.5)); 
    return d
def gait(p,run):
    d={}; s2=sn(TP*2*p); c1=sn(TP*p)
    if S: feet(d,p,S8,.55,ST*(1.35 if run else 1),.05); d['off']=(0,0,.006*s2); d['body']=(0,1.5*c1,2*c1); tail(d,lambda j:(2*s2,0,-3*c1)); neck(d,(4*s2,0,0)); return d
    if run and not slow and n!='lava_lizard' and n!='drake':
        feet(d,p,G4,.38,ST*1.7,.09); g=sn(TP*p+.6); d['off']=(0,0,.03*sn(TP*p-1)); d['body']=(6*g,0,0); d['chest']=(-7*g,0,0); neck(d,(6-5*g,0,0),(-6+3*g,0,0)); tail(d,lambda j:(12*(j==0)+5*sn(TP*p-.6*j),0,2*c1)); return d
    feet(d,p,T4 if run else W4,.52 if run else .66,ST*(1.35 if run else 1),(.035 if slow else .055)*(1.3 if run else 1)); w=(8 if n=='lava_lizard' else 3)*(.4 if slow else 1)
    d['off']=(0,0,(.008 if run else .004)*s2); d['body']=(.8*s2,1.5*c1,-w*.5*c1); d['chest']=(0,0,w*c1); neck(d,(2*s2+(4 if run else 0),0,-w*.6*c1),(-2*s2,0,0)); tail(d,lambda j:(0,0,(6 if n=='lava_lizard' else 4)*sn(TP*p-.8*j))); wings(d,8+5*s2 if not run else 16+10*s2)
    return d
def slash(p):
    w=ease(p,[(0,0),(.3,1),(.44,0),(1,0)]); h=ease(p,[(0,0),(.3,0),(.44,1),(.58,.85),(1,0)]); d={}
    if S:
        d['body']=(-26*w-12*h,0,0); d['off']=(0,.03*w-.07*h,.03*w); u=ease(p,[(0,0),(.3,1),(.44,.0),(1,0)]); r=ease(p,[(0,0),(.3,0),(.44,1),(.6,.8),(1,0)])
        for s,k in(('L',1),('R',-1)): d['1'+s]=(-.05*k*u-.09*k*r,-.05*u-.13*r,.24*u+.03*r)
        tail(d,lambda j:(14*w-6*h,0,0)); neck(d,(-25*w+20*h,0,0)); return d
    k={'wolf':1,'hound':1,'drake':.9,'crystal_tortoise':.55,'lava_lizard':.7}[n]
    d['off']=(0,(.06*w-.11*h)*k,(-.05*w-.005*h)*k*L0/.35); d['body']=((7*w-5*h)*k,0,0); d['chest']=((5*w-6*h)*k,0,0)
    if n=='hound':
        for i,ch in enumerate(necks):
            t0=.30+.09*i; wi=ease(p,[(0,0),(t0-.08,1),(t0+.05,0),(1,0)]); hi=ease(p,[(0,0),(t0-.08,0),(t0+.05,1),(t0+.18,.7),(1,0)]); tw=(0,-22,-48)[i]*hi
            d[ch[0]]=(-16*wi+14*hi,0,tw); d[ch[1]]=(-20*wi+18*hi,0,tw*.5)
    elif n=='drake': neck(d,(-22*w+58*h,0,0),(14*w-34*h,0,0)); wings(d,34*w+20*h)
    else: neck(d,(-20*w+16*h,0,0),(-14*w+20*h*(1 if n!='crystal_tortoise' else .4),0,(18*sn(TP*p*3)*h*(1-h*.4) if n=='wolf' else 0)))
    for s,q in(('L',1),('R',-1)):
        if n in('wolf','lava_lizard'): d['F'+s]=(0,-.06*h*k,.0,0)
    tail(d,lambda j:((4*w+2*h) if n in('lava_lizard','drake') else (4*w-3*h),0,(22 if n=='lava_lizard' else 6)*(w-h)*(1-.1*j))); return d
def cast(p):
    u=ease(p,[(0,0),(.32,1),(.72,1),(1,0)]); w=ease(p,[(0,0),(.25,1),(.4,0),(1,0)]); v=sn(TP*p*6)*u; d={}
    if S: d['body']=(16*u,0,0); d['off']=(0,-.01*u,.02*u); tail(d,lambda j:(26*u+2*v,0,0)); neck(d,(-10*u,0,0)); return d
    if n=='drake': d['body']=(-9*w-3*u,0,0); d['off']=(0,.05*w-.03*u,-.02*w); neck(d,(-24*w+34*(u-w if u>w else 0),0,4*v),(10*w-16*u,0,2*v)); wings(d,46*u+3*v); tail(d,lambda j:(0,0,5*u)); return d
    if n=='crystal_tortoise': q=ease(p,[(0,0),(.35,1),(.5,-.6),(.6,0),(1,0)]); d['body']=(-9*max(q,0),1.2*v*(p>.45),0); d['off']=(0,0,.035*q); neck(d,(-14*u,0,0),(-10*u,0,0)); tail(d,lambda j:(3*v,0,0)); return d
    d['body']=(-4*u,0,0); d['off']=(0,.02*u,-.01*u); neck(d,(-30*u+1.5*v,0,0),(-24*u+v,0,0),(lambda i:(1,.8,.6)[i]) if n=='hound' else None); tail(d,lambda j:((3 if j==0 else 1)*u if n=='lava_lizard' else -5*u,0,2*v)); return d
def death(p):
    k=ease(p,[(0,0),(.12,.12),(.4,1),(1,1)]); f=ease(p,[(0,0),(.25,0),(.6,1),(.68,.95),(.75,1),(1,1)]); st_=sn(TP*p*3)*max(0,1-p/.4); d={'limp':f}
    if S:
        d['root']=(0,178*f,0); d['off']=(0,0,-.05*k*(1-f)); r=ease(p,[(0,0),(.04,0),(.34,1),(1,1)]); d['limp']=r
        for q,v in(('1',(-.1,.13,.04)),('2',(-.22,.07,.05)),('3',(-.27,.0,.05)),('4',(-.18,-.09,.05))): d['curl'+q]=tuple(c*r for c in v[:2])+(-.08*r,)
        return d
    if n in('crystal_tortoise','drake'):
        g=(.095 if n[0]=='c' else .15); d['off']=(0,0,-g*k); d['limp']=0; d['body']=(2*st_,(4 if n[0]=='c' else 9)*f+3*st_,0)
        for kk,s,J in legs: q=1 if s=='L' else -1; d[kk+s]=(q*.05*k,(-.03 if kk=='F' else .04)*k,0,0)
        if n=='drake': neck(d,(-12*k*(1-f)+100*f,0,26*f),(-10*k-62*f,0,14*f)); wings(d,30*k*(1-f)+62*f); tail(d,lambda j:(-13*f*(j==2)+4*f*(j==1),0,-2*f))
        else: neck(d,(-10*k*(1-f)+20*f,0,0),(-8*f,0,10*f)); tail(d,lambda j:((4,0,-4)[min(j,2)]*f,0,0))
        return d
    d['off']=(0,0,-.09*k*(1-f)*L0/.35); d['root']=(0,(-84 if n=='hound' else 86)*f,0); d['body']=(6*k*(1-f),3*st_,0); neck(d,(16*k*(1-f)-6*f,0,(12 if n!='hound' else -4)*f),(8*k*(1-f),0,8*f)); tail(d,lambda j:(0,0,-(10 if j==0 else 4)*f))
    d['curlF']=(0,.03,.03); d['curlB']=(0,-.05,.03); return d
CL=[('idle',2.6,idle),('walk',1.0 if not slow else 1.5,lambda p:gait(p,0)),('run',.55 if not slow else .95,lambda p:gait(p,1)),('slash',1.0,slash),('cast',1.6,cast),('death',1.8,death)]
ar.animation_data_create(); acts={}; info=[]
for nm,sec,fn in CL:
    act=bpy.data.actions.new(nm); act.use_fake_user=True; ar.animation_data.action=act; nf=round(sec*F); lp=nm in('idle','walk','run'); last={}; mn=[]
    for f in range(nf+1):
        Mx=solve(fn((f%nf if lp else f)/nf)); lo=lowest(Mx); mn.append((lo,lowest.who)); fz=min(1,max(0,(f/nf-.45)/.2)) if nm=='death' and n in('wolf','hound','lava_lizard') else 0; lo=lo*(1-fz)+lowest(Mx,True)*fz
        if nm=='death' and n!='drake':
            for b in names: Mx[b]=Matrix.Translation((0,0,-lo if (f/nf>.15 or lo<0) else 0))@Mx[b]
        for b in names:
            q=par[b]; A=Mx[b]@rest[b]; bs=rest[b].inverted()@A if not q else (rest[q].inverted()@rest[b]).inverted()@(Mx[q]@rest[q]).inverted()@A
            l,r,_=bs.decompose(); pb=ar.pose.bones[b]; pb.rotation_mode='QUATERNION'
            if b in last and last[b].dot(r)<0: r=-r
            last[b]=r; pb.rotation_quaternion=r; pb.keyframe_insert('rotation_quaternion',frame=f)
            if b in('root','hips'): pb.location=l; pb.keyframe_insert('location',frame=f)
    acts[nm]=(act,nf); info.append(f'{nm} {min(mn)[0]:.3f} {min(mn)[1]}')
print('RES',n,'lowest before floor fix:',' '.join(info))
if 'p' in a[1:]:
    R=230; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=sc.render.resolution_y=R; sc.view_settings.view_transform='Standard'
    wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; wd.node_tree.nodes['Background'].inputs[0].default_value=(.75,.78,.85,1)
    ln=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); ln.data.energy=3.5; ln.rotation_euler=(.9,0,-.5); sc.collection.objects.link(ln); bpy.ops.mesh.primitive_plane_add(size=6); pl=bpy.context.object
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=1.8*SZ
    dr=V((-1,-.75,.35)).normalized(); cam.location=V((0,-.02,.28 if n!='drake' else .36))+dr*4; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler(); rows=[]
    for nm,(act,nf) in acts.items():
        ar.animation_data.action=act; Q=[]
        for i in range(6):
            sc.frame_set(round(nf*i/(6 if nm in('idle','walk','run') else 5)) if nm!='slash' else round(nf*(0,.15,.3,.44,.6,.85)[i])); sc.render.filepath=W+REAL+'_t.png'; bpy.ops.render.render(write_still=True)
            im=bpy.data.images.load(W+REAL+'_t.png',check_existing=False); q=np.empty(R*R*4,np.float32); im.pixels.foreach_get(q); Q.append(q.reshape(R,R,4))
        rows.append(np.concatenate(Q,1))
    im=bpy.data.images.new('m',R*6,R*6); im.pixels.foreach_set(np.concatenate(rows[::-1],0).ravel()); im.filepath_raw=W+REAL+'_q.png'; im.file_format='PNG'; im.save()
    for q in(pl,cam,ln): bpy.data.objects.remove(q)
if 'x' in a[1:]:
    ar.animation_data.action=acts['idle'][0]; sc.frame_set(0); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); ar.select_set(True); bpy.context.view_layer.objects.active=ar
    bpy.ops.export_scene.gltf(filepath=OUT_+'/out/'+REAL+'.glb',use_selection=True,export_format='GLB',export_animation_mode='ACTIONS',export_force_sampling=True,export_skins=True)
