"""Give a still Tripo figure a skeleton and moves, free. Made by the 3D models thread; this copy adds wings and tails.
blender -b --python Tools/rig_boss.py -- WORK_FOLDER FIGURE.glb...   writes WORK_FOLDER/out/<name>.glb and a picture in shots."""
import bpy,sys,math,os,numpy as np
from mathutils import Matrix,Vector,Euler
a=sys.argv[sys.argv.index('--')+1:]
OUT=a[0]+'/out/'; W=a[0]+'/shots/'; a=a[1:]; F=24
os.makedirs(OUT,exist_ok=True); os.makedirs(W,exist_ok=True)
V=Vector; TP=math.tau; sn=math.sin
def ease(p,ks):
    for (t0,v0),(t1,v1) in zip(ks,ks[1:]):
        if p<=t1: u=(p-t0)/(t1-t0); u=u*u*(3-2*u); return v0+(v1-v0)*u
    return ks[-1][1]
# rotations are in world axes: character faces -y. x<0 swings a hanging limb forward, x>0 leans the body forward.
def idle(p):
    b=sn(TP*p)
    return {'spine':(1.2*b,0,0),'chest':(1.2*b,0,0),'head':(-1.5*b,0,3*sn(TP*p+1.6)),'upperarm.L':(0,-2.5*b,0),'upperarm.R':(0,2.5*b,0),'forearm.L':(-6-2*b,0,0),'forearm.R':(-6-2*b,0,0),'_z':.004*b}
def gait(p,run):
    d={}; A=42 if run else 26; K=75 if run else 45
    for s,o in(('L',0),('R',.5)):
        c=sn(TP*(p+o)); lift=max(0,math.cos(TP*(p+o)))
        d['thigh.'+s]=(-A*c,0,0); d['shin.'+s]=(8+K*lift,0,0); d['foot.'+s]=(-.3*K*lift,0,0)
        d['upperarm.'+s]=(A*.75*c,(8 if s=='L' else -8),0); d['forearm.'+s]=((-55 if run else -18)-10*max(0,-c),0,0)
    d['pelvis']=(0,0,(9 if run else 6)*sn(TP*p)); d['spine']=(12 if run else 3,0,0); d['chest']=(2*sn(TP*2*p),0,(-13 if run else -9)*sn(TP*p))
    d['head']=(-8 if run else -2,0,(4 if run else 3)*sn(TP*p)); d['_z']=(.025 if run else .012)*abs(math.cos(TP*p))
    return d
def slash(p):
    w=ease(p,[(0,0),(.32,1),(.46,0),(1,0)]); h=ease(p,[(0,0),(.32,0),(.46,1),(.62,.85),(1,0)])
    return {'chest':(-8*w+14*h,0,28*w-34*h),'spine':(-4*w+12*h,0,10*w-12*h),'head':(4*w-12*h,0,-18*w+22*h),
      'upperarm.R':(-125*w-45*h,-35*w+10*h,0),'forearm.R':(-60*w-8*h,0,0),'upperarm.L':(20*h-25*w,-10*h,0),'forearm.L':(-25*(w+h),0,0),
      'thigh.L':(-28*h,0,0),'shin.L':(30*h,0,0),'thigh.R':(10*h,0,0),'shin.R':(14*h,0,0),'_y':.05*w-.09*h,'_z':-.02*h}
def cast(p):
    u=ease(p,[(0,0),(.3,1),(.48,1),(.6,0),(1,0)]); t=ease(p,[(0,0),(.48,0),(.6,1),(.78,1),(1,0)]); v=sn(TP*p*7)*u
    return {'chest':(-9*u+11*t,0,3*v),'spine':(-4*u+6*t,0,0),'head':(-10*u+4*t,0,0),
      'upperarm.L':(-105*u-85*t+3*v,-20*u,0),'upperarm.R':(-105*u-85*t-3*v,20*u,0),'forearm.L':(-55*u-8*t,0,0),'forearm.R':(-55*u-8*t,0,0),
      'thigh.L':(-18*t,0,0),'shin.L':(18*t,0,0),'thigh.R':(8*t,0,0),'shin.R':(8*t,0,0),'_y':.03*u-.05*t}
def death(p):
    k=ease(p,[(0,0),(.3,1),(1,1)]); f=ease(p,[(0,0),(.2,0),(.68,1),(.76,.95),(.84,1),(1,1)])
    return {'_fall':-88*f,'chest':(-14*k*(1-f),0,6*k),'head':(-22*k+10*f,0,14*f),'upperarm.L':(-30*k-20*f,-25*k,0),'upperarm.R':(-30*k-20*f,25*k,0),
      'forearm.L':(-30*k,0,0),'forearm.R':(-30*k,0,0),'thigh.L':(-35*k*(1-f)-8*f,0,0),'shin.L':(65*k*(1-f)+14*f,0,0),'thigh.R':(-20*k*(1-f),0,0),'shin.R':(45*k*(1-f)+4*f,0,0)}
def jump(p):
    c=ease(p,[(0,0),(.22,1),(.34,0),(.72,0),(.84,.8),(1,0)]); a=ease(p,[(0,0),(.22,0),(.36,1),(.68,1),(.8,0),(1,0)])
    up=ease(p,[(0,0),(.22,0),(.5,1),(.78,0),(1,0)])
    return {'spine':(14*c,0,0),'head':(-8*c,0,0),'thigh.L':(-40*c-35*a,0,0),'thigh.R':(-40*c-12*a,0,0),'shin.L':(70*c+55*a,0,0),'shin.R':(70*c+30*a,0,0),
      'upperarm.L':(25*c-60*a,-20*a,0),'upperarm.R':(25*c-60*a,20*a,0),'forearm.L':(-20-20*a,0,0),'forearm.R':(-20-20*a,0,0),'_up':.16*up}
def swing(p):
    # right arm goes up over the shoulder, then cuts down and across the body
    w=ease(p,[(0,0),(.32,1),(.46,0),(1,0)]); h=ease(p,[(0,0),(.32,0),(.46,1),(.62,.85),(1,0)])
    return {'chest':(-6*w+10*h,0,-28*w+32*h),'spine':(-3*w+8*h,0,-10*w+12*h),'head':(3*w-8*h,0,30*w-34*h),
      'upperarm.R':(-135*w-55*h,30*w,55*h),'forearm.R':(-55*w-15*h,0,0),'upperarm.L':(15*h-20*w,-6*w,0),'forearm.L':(-12-20*(w+h),0,0)}
CL=[('idle',2.4,idle,1),('walk',1.0,lambda p:gait(p,0),1),('run',.62,lambda p:gait(p,1),1),('slash',.9,slash,0),('cast',1.5,cast,0),('death',1.7,death,0)]

MAN={'janus_v2':dict(L=[(475,252),(528,315),(562,385),(575,428)],R=[(322,252),(266,315),(224,385),(208,425)],prop=(135,268,365,468)),
     'ravana_v2':dict(L=[(458,275),(497,350),(524,438),(536,482)],R=[(342,275),(303,350),(274,438),(264,482)])}
WINGS={'darkgod_odin':[(.14,.77),(.21,.63),(.275,.505),(.31,.458)],'darkgod_sigyn':[(.085,.755),(.147,.60),(.235,.473),(.28,.427)],
       'darkgod_hecate':[(.08,.72),(.14,.60),(.195,.505),(.22,.45)],'darkgod_iris':[(.0875,.736),(.14,.62),(.195,.517),(.235,.48)]}
def rig(rel):
    n=os.path.basename(rel)[:-4].replace('et_','')
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=rel)
    ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active=ms[0]
    if len(ms)>1: bpy.ops.object.join()
    o=bpy.context.view_layer.objects.active; mw=o.matrix_world.copy(); o.parent=None; o.matrix_world=Matrix(); o.data.transform(mw); o.vertex_groups.clear()
    for q in list(bpy.data.objects):
        if q!=o: bpy.data.objects.remove(q)
    co=np.array([v.co for v in o.data.vertices]); lo,hi=co.min(0),co.max(0); H=hi[2]-lo[2]
    torso=co[(co[:,2]>lo[2]+.55*H)&(co[:,2]<lo[2]+.7*H)]; cx=float(np.median(torso[:,0])); cy=float(np.median(torso[:,1]))
    o.data.transform(Matrix.Translation((-cx,-cy,-lo[2]))); co-=np.array((cx,cy,lo[2])); x,y,z=co.T
    def centre(mask,default):
        return V(co[mask].mean(0).tolist()) if mask.sum()>15 else V(default)
    J={}
    for s,k in(('L',1),('R',-1)):
        sx=x*k
        # hand: the outermost part of the arm, below the head so horns and crowns are ignored
        arm=(z<.8*H)&(z>.25*H)&(sx>0)
        reach=np.percentile(sx[arm],99.7) if arm.sum()>50 else .3*H
        hand=centre(arm&(sx>reach-.05*H),(k*.3*H,0,.45*H))
        shx=min(.15*H,.55*abs(hand.x)); sh=V((k*shx,0,.75*H))
        el=sh.lerp(hand,.48); el=centre((np.abs(sx-abs(el.x))<.025*H)&(np.abs(z-el.z)<.07*H),el)
        wr=sh.lerp(hand,.84)
        foot=centre((z<.07*H)&(sx>.02*H)&(sx<.3*H)&(y<.12*H),(k*.1*H,0,.03*H))
        hx=min(max(abs(foot.x)*.75,.06*H),.13*H); hip=V((k*hx,0,.48*H))
        kn=hip.lerp(V((foot.x,0,.05*H)),.5); kn=centre((np.abs(sx-abs(kn.x))<.07*H)&(np.abs(z-kn.z)<.03*H),kn)
        an=V((foot.x,foot.y+.02*H,.06*H))
        J[s]=dict(sh=sh,el=el,wr=wr,hand=sh.lerp(hand,1.04),hip=hip,kn=kn,an=an,toe=V((foot.x,foot.y-.08*H,.02*H)))
    mn=MAN.get(n); cls=n.startswith('class_')
    if mn:
        for s in 'LR':
            def pt(q):
                X_=(q[0]-400)*.0015*H; Z=(.5-(q[1]-400)*.0015)*H; m=((x-X_)**2+(z-Z)**2)<(.03*H)**2
                return V((X_,float(np.percentile(y[m],35)) if m.sum()>3 else 0.0,Z))
            p=[pt(q) for q in mn[s]]; J[s].update(sh=p[0],el=p[1],wr=p[2],hand=p[3])
    wing=WINGS.get(n)
    if wing:
        for s,k in(('L',1),('R',-1)):
            def pt(q):
                m=((x-k*q[0]*H)**2+(z-q[1]*H)**2)<(.03*H)**2
                return V((k*q[0]*H,float(np.percentile(y[m],35)) if m.sum()>3 else 0.0,q[1]*H))
            p=[pt(q) for q in wing]; J[s].update(sh=p[0],el=p[1],wr=p[2],hand=p[3])
    h=lambda v:V((0,0,v*H))
    B=[('root',None,V((0,0,0)),h(.08),0),('pelvis','root',h(.48),h(.56),.11),('spine','pelvis',h(.56),h(.66),.12),('chest','spine',h(.66),h(.8),.13),('head','chest',h(.8),h(.97),.12)]
    for s in 'LR':
        q=J[s]; B+=[('upperarm.'+s,'chest',q['sh'],q['el'],.055),('forearm.'+s,'upperarm.'+s,q['el'],q['wr'],.05),('hand.'+s,'forearm.'+s,q['wr'],q['hand'],.05),
                   ('thigh.'+s,'pelvis',q['hip'],q['kn'],.075),('shin.'+s,'thigh.'+s,q['kn'],q['an'],.06),('foot.'+s,'shin.'+s,q['an'],q['toe'],.055)]
    names=[b[0] for b in B]; head={b[0]:b[2] for b in B}; par={b[0]:b[1] for b in B}
    ar=bpy.data.objects.new(n,bpy.data.armatures.new(n)); sc=bpy.context.scene; sc.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
    for nm,p,hh,t,r in B:
        e=ar.data.edit_bones.new(nm); e.head=hh; e.tail=t
        if p: e.parent=ar.data.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT'); rest={b.name:b.matrix_local.copy() for b in ar.data.bones}
    N=len(co); X=np.zeros((N,len(B))); st=lambda v,p,q:np.clip((v-p)/(q-p),0,1)
    for i,(nm,p,hh,t,r) in enumerate(B):
        if not r: continue
        hh=np.array(hh);t=np.array(t);d=t-hh; u=np.clip(((co-hh)@d)/(d@d),0,1); X[:,i]=(np.linalg.norm(co-hh-u[:,None]*d,axis=1)/(r*H)+.05)**-6
        if '.' in nm:
            s=nm[-1]; k=1 if s=='L' else -1; sx=x*k
            if nm[:4] in('uppe','fore','hand'): X[:,i]*=st(sx,abs(J[s]['sh'].x)*.75,abs(J[s]['sh'].x)*1.15)
            else: X[:,i]*=st(sx,-.005*H,.025*H)*(1-st(z,.45*H,.56*H))
    if mn or cls or wing:
        near={}
        for i,(nm,p,hh,t,r) in enumerate(B):
            if '.' not in nm or ((cls or wing) and not mn and nm[:4] not in ('uppe','fore','hand')): continue
            a_=np.array(hh);b_=np.array(t);d_=b_-a_; u=np.clip(((co-a_)@d_)/(d_@d_),0,1); dist=np.linalg.norm(co-a_-u[:,None]*d_,axis=1)/H
            lim={'uppe':.065,'fore':.06,'hand':.065,'thig':.065,'shin':.055,'foot':.07}[nm[:4]]
            near[i]=np.clip((lim*1.25-dist)/(lim*.25),0,1)
        if mn and 'prop' in mn:
            x0,x1,y0,y1=mn['prop']; px=x/(.0015*H)+400; pz=400+(.5-z/H)/.0015
            inbox=(px>x0)&(px<x1)&(pz>y0)&(pz<y1); ih=names.index('hand.R'); near[ih][inbox]=1; X[inbox]=0; X[inbox,ih]=1
        def gate(W_):
            for i,g_ in near.items(): W_[:,i]*=g_
            W_[W_.sum(1)<=1e-9,names.index('chest')]=1
            W_/=W_.sum(1,keepdims=True)
        gate(X)
    legs=np.full(N,9.0) # how far each point is from the lower legs: a heel is not a tail
    for nm,p,hh,t,r in B:
        if nm[:4] in('shin','foot'):
            a_=np.array(hh);d_=np.array(t)-a_; u=np.clip(((co-a_)@d_)/(d_@d_),0,1); legs=np.minimum(legs,np.linalg.norm(co-a_-u[:,None]*d_,axis=1)/H)
    if wing: # the wings go with the chest
        far=(sum(X[:,names.index(b+s)] for b in('upperarm.','forearm.','hand.') for s in 'LR')<1e-6)&((np.abs(x)>.17*H)|(y>.13*H))&(legs>.1); X[far]=0; X[far,names.index('chest')]=1
    tail=(y>.12*H)&(z<.5*H)&(legs>.15)&n.endswith(('apep','jormungandr','vritra','first_hunger','scarab_raider','gale_talon')) # tails and cloaks go with the hips
    X[tail]=0; X[tail,names.index('pelvis')]=1
    if n.endswith(('apep','jormungandr','vritra')): # the far end of a tail lies on the floor, whatever the hips do
        lie=np.clip((y/H-.14)/.2,0,1)*tail; lie=lie*lie*(3-2*lie); X[tail,names.index('root')]=lie[tail]; X[tail,names.index('pelvis')]=1-lie[tail]
    # big hands hang beside the hips: follow the skin down from the forearm, so every finger goes with its own arm
    _,iv=np.unique(np.round(co,4),axis=0,return_inverse=True); iv=iv.ravel(); ed=np.array([e.vertices[:] for e in o.data.edges]); ed=iv[ed]
    for s,k in(('L',1),('R',-1)):
        if wing or mn: break
        q=J[s]; near_=np.full(N,9.0)
        for a_,b_ in((q['el'],q['wr']),(q['wr'],q['hand'])):
            a_=np.array(a_);d_=np.array(b_)-a_; u=np.clip(((co-a_)@d_)/(d_@d_),0,1); near_=np.minimum(near_,np.linalg.norm(co-a_-u[:,None]*d_,axis=1)/H)
        ok=(x*k>.5*abs(q['wr'].x))&(z<q['el'].z+.01*H)&(legs>.09); W1=iv.max()+1
        good=np.zeros(W1,bool); good[iv[ok]]=True; on=np.zeros(W1,bool); on[iv[ok&(near_<.05)]]=True; e2=ed[good[ed].all(1)]
        for _ in range(400):
            n0=on.sum(); on[e2[on[e2[:,0]],1]]=True; on[e2[on[e2[:,1]],0]]=True
            if on.sum()==n0: break
        arm_=on[iv]; keep=[names.index('forearm.'+s),names.index('hand.'+s)]
        X[np.ix_(arm_,[i for i in range(len(B)) if i not in keep])]=0
        lost=arm_&(X.sum(1)<=1e-9); X[lost,keep[1]]=1
    # skirts and robes hanging between the legs move with the pelvis
    robe=(z<.48*H)&(z>.2*H)&(np.abs(x)<.045*H); ip=names.index('pelvis'); X[robe,ip]+=X[robe].sum(1)*1.5
    X[X.sum(1)<=0,ip]=1; X/=X.sum(1,keepdims=True)
    _,inv=np.unique(np.round(co,4),axis=0,return_inverse=True); inv=inv.ravel(); Mm=inv.max()+1
    Y=np.zeros((Mm,len(B))); np.add.at(Y,inv,X); Y/=np.bincount(inv,minlength=Mm)[:,None]
    E=np.array([e.vertices[:] for e in o.data.edges]); E=inv[E]; E=np.concatenate([E,E[:,::-1]]); dg=np.bincount(E[:,0],minlength=Mm)[:,None]
    for _ in range(6):
        Z=np.zeros_like(Y); np.add.at(Z,E[:,0],Y[E[:,1]]); Y=np.where(dg>0,.5*Y+.5*Z/np.maximum(dg,1),Y)
    X=Y[inv]
    if mn or cls or wing: gate(X)
    kth=np.sort(X,1)[:,-4][:,None]; X=np.where(X>=kth,X,0); X=np.round(X/X.sum(1,keepdims=True),2)
    for i,nm in enumerate(names):
        g=o.vertex_groups.new(name=nm)
        for lv in np.unique(X[:,i]):
            if lv>0: g.add(np.nonzero(X[:,i]==lv)[0].tolist(),float(lv),'REPLACE')
    X/=X.sum(1,keepdims=True); o.parent=ar; md=o.modifiers.new('rig','ARMATURE'); md.object=ar
    pick=np.random.default_rng(1).choice(N,min(N,4000),replace=False); hc=np.c_[co[pick],np.ones(len(pick))]; wx=X[pick]
    low_={}
    if cls:
        keep=14 if 'mage' in n else 11   # degrees left between arm and body, more over the robes
        for s_,k_ in (('L',1),('R',-1)):
            q_=J[s_]; v_=q_['wr']-q_['sh']; out_=math.degrees(math.atan2(v_.x*k_,-v_.z))
            low_['upperarm.'+s_]=Matrix.Rotation(math.radians(k_*max(0,out_-keep)),3,'Y')
            print('ARM',n,s_,round(out_))
    def solve(d):
        R={'root':Matrix.Identity(3)}; P={'root':V((0,0,0))}
        for nm in names[1:]:
            p=par[nm]; P[nm]=P[p]+R[p]@(head[nm]-head[p])
            if nm=='pelvis': P[nm]+=V((0,d.get('_y',0)*H,d.get('_z',0)*H))
            R[nm]=R[p]@Euler([math.radians(v) for v in d.get(nm,(0,0,0))],'XYZ').to_matrix()
            if nm in low_: R[nm]=R[nm]@low_[nm]
        fall=Matrix.Rotation(math.radians(-d.get('_fall',0)*-1),4,'X')
        return {nm:fall@Matrix.Translation(P[nm])@R[nm].to_4x4()@Matrix.Translation(-head[nm]) for nm in names}
    def lowest(Mx):
        q=sum(wx[:,i]*(hc@np.array(Mx[nm])[2]) for i,nm in enumerate(names)); return float(np.percentile(q,.5))
    ar.animation_data_create(); acts={}; sc.render.fps=F
    for nm,sec,fn,loop in CL+([('jump',.9,jump,0)] if cls else []):
        act=bpy.data.actions.new(nm); act.use_fake_user=True; ar.animation_data.action=act; nf=round(sec*F); last={}
        for f in range(nf+1):
            d=fn((f%nf if loop else f)/nf)
            if cls:
                p_=(f%nf if loop else f)/nf
                if nm=='idle':
                    b_=sn(TP*p_); d.update({'upperarm.L':(2,-1.5*b_,0),'upperarm.R':(2,1.5*b_,0),'forearm.L':(-12-2*b_,0,0),'forearm.R':(-12-2*b_,0,0)})
                if nm in ('walk','run'):
                    for s_ in 'LR': d['upperarm.'+s_]=(d['upperarm.'+s_][0],0,0)
                if nm=='slash': d.update(swing(p_))
                if nm=='death':
                    k_=ease(p_,[(0,0),(.3,1),(1,1)]); f_=ease(p_,[(0,0),(.2,0),(.68,1),(1,1)]); u_=k_*(1-f_)
                    d.update({'upperarm.L':(-35*u_+6*f_,-28*f_-10*u_,0),'upperarm.R':(-35*u_+6*f_,28*f_+10*u_,0),'forearm.L':(-30*u_-4*f_,0,0),'forearm.R':(-30*u_-4*f_,0,0)})
            if mn:
                for b_ in ('upperarm.L','upperarm.R'):
                    if b_ in d: d[b_]=(d[b_][0]*.6,d[b_][1]*.6,d[b_][2])
            Mx=solve(d); low=lowest(Mx)
            # keep the feet (or the fallen body) on the floor
            lift=-low if (nm!='run' or low<0) else -low*.5
            lift+=d.get('_up',0)*H
            Mx={b:Matrix.Translation((0,0,lift))@Mx[b] for b in names}
            for b in names:
                q=par[b]; A=Mx[b]@rest[b]
                bs=rest[b].inverted()@A if not q else (rest[q].inverted()@rest[b]).inverted()@(Mx[q]@rest[q]).inverted()@A
                l,r,_=bs.decompose(); pb=ar.pose.bones[b]; pb.rotation_mode='QUATERNION'
                if b in last and last[b].dot(r)<0: r=-r
                last[b]=r; pb.rotation_quaternion=r; pb.keyframe_insert('rotation_quaternion',frame=f)
                if b in('root','pelvis'): pb.location=l; pb.keyframe_insert('location',frame=f)
        acts[nm]=(act,nf)
    ar.animation_data.action=acts['idle'][0]; sc.frame_set(0); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); ar.select_set(True); bpy.context.view_layer.objects.active=ar
    os.makedirs(os.path.dirname(OUT+n),exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=OUT+n+'.glb',use_selection=True,export_format='GLB',export_animation_mode='ACTIONS',export_force_sampling=True,export_skins=True)
    # check picture: rest, walk, run, slash, cast, death
    R=520 if mn else 360 if cls else 260; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=sc.render.resolution_y=R; sc.view_settings.view_transform='Standard'
    wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; wd.node_tree.nodes['Background'].inputs[0].default_value=(.75,.78,.85,1)
    ln=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); ln.data.energy=3; ln.rotation_euler=(.9,0,-.5); sc.collection.objects.link(ln)
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=1.75*H
    def aim(v_):
        dr=V(v_).normalized(); cam.location=V((0,0,.5*H))+dr*5*H; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler()
    aim((-.8,-1,.3)); Q=[]
    if cls:
        for tag,view in (('front',(-.25,-1,.15)),('back',(.3,1,.25))):
            aim(view); Q=[]
            for nm,frac in(('idle',0),('walk',.25),('run',.25),('slash',.32),('slash',.5),('cast',.62),('death',1)):
                act,nf=acts[nm]; ar.animation_data.action=act; sc.frame_set(round(nf*frac)); sc.render.filepath=W+n+'_t.png'; bpy.ops.render.render(write_still=True)
                im=bpy.data.images.load(W+n+'_t.png',check_existing=False); q=np.empty(R*R*4,np.float32); im.pixels.foreach_get(q); Q.append(q.reshape(R,R,4)); bpy.data.images.remove(im)
            im=bpy.data.images.new('m'+tag,R*7,R); im.pixels.foreach_set(np.concatenate(Q,1).ravel()); im.filepath_raw=W+n+'_'+tag+'.png'; im.file_format='PNG'; im.save()
        ar.animation_data.action=acts['idle'][0]; mixamo(n); print('DONE',n,len(o.data.polygons),flush=True); return
    for nm,frac in(('idle',0),('walk',.25),('run',.25),('slash',.3),('slash',.5),('cast',.62),('death',1)):
        act,nf=acts[nm]; ar.animation_data.action=act; sc.frame_set(round(nf*frac)); sc.render.filepath=W+n+'_t.png'; bpy.ops.render.render(write_still=True)
        im=bpy.data.images.load(W+n+'_t.png',check_existing=False); q=np.empty(R*R*4,np.float32); im.pixels.foreach_get(q); Q.append(q.reshape(R,R,4)); bpy.data.images.remove(im)
    im=bpy.data.images.new('m',R*7,R); im.pixels.foreach_set(np.concatenate(Q,1).ravel()); im.filepath_raw=W+n+'.png'; im.file_format='PNG'; im.save()
    mixamo(n)
    print('DONE',n,len(o.data.polygons),flush=True)

def mixamo(n):
    # same file with Mixamo bone names for Unity, left in Downloads
    import struct,json
    d=open(OUT+n+'.glb','rb').read(); jl=struct.unpack('<I',d[12:16])[0]; j=json.loads(d[20:20+jl]); rest_=d[20+jl:]
    mp={'pelvis':'Hips','spine':'Spine','chest':'Spine1','head':'Head'}
    for s_,L in (('L','Left'),('R','Right')):
        for a_,b_ in (('upperarm','Arm'),('forearm','ForeArm'),('hand','Hand'),('thigh','UpLeg'),('shin','Leg'),('foot','Foot')): mp[a_+'.'+s_]=L+b_
    for nd in j['nodes']: nd['name']=mp.get(nd.get('name'),nd.get('name'))
    b=json.dumps(j,separators=(',',':')).encode(); b+=b' '*(-len(b)%4)
    out=OUT+n+'.glb'
    open(out,'wb').write(struct.pack('<4sII',b'glTF',2,20+len(b)+len(rest_))+struct.pack('<I4s',len(b),b'JSON')+b+rest_)
for rel in a:
    try: rig(rel)
    except Exception as e:
        import traceback; traceback.print_exc(); print('FAIL',rel,e,flush=True)
