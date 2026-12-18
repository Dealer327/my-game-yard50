import bpy as b, bmesh, random
from math import sin,cos,pi
from mathutils import Vector
from pathlib import Path

root=Path(__file__).resolve().parents[2]
random.seed(50)
U=random.uniform
def mat(s):
    m=b.data.materials.get(s) or b.data.materials.new(s)
    m.diffuse_color=[(int(s[i:i+2],16)/255)**2.2 for i in (-6,-4)]+[(int(s[-2:],16)/255)**2.2,1]
    return m
rub,steel,dark,glass,rust,mud,red,amber,white,trim=map(mat,
    'Tyre_282625 Steel_948C7E Seal_393634 Glass_304045 Oxide_894527 Dirt_766048 Lens_822923 Turn_C07833 Lamp_DDD4B7 Chrome_B9B7AC'.split())
def mesh(m,v,f,r=0):
    d=b.data.meshes.new('Part')
    d.from_pydata(v,[],f)
    d.materials.append(m)
    bm=bmesh.new()
    bm.from_mesh(d)
    if len(f)>1:
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if r:
        bmesh.ops.bevel(bm,geom=list(bm.edges),offset=r,segments=3 if r>.02 else 2,clamp_overlap=True)
    for e in bm.edges:
        e.smooth=e.calc_face_angle(pi)<.9
    for p in bm.faces:p.smooth=True
    bm.to_mesh(d)
    bm.free()
    o=b.data.objects.new('Part',d)
    b.context.collection.objects.link(o)
    return o
def loft(m,a,c,r=0):
    n=len(a)
    return mesh(m,a+c,[list(range(n)),list(range(n,n*2))]+
        [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],r)
def rect(x,y,z,w,l):
    return [(x+i*w/2,y+j*l/2,z) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
def box(m,x,y,z,w,l,h,r=0):
    return loft(m,*[rect(x,y,z+i*h/2,w,l) for i in [-1,1]],r)
def disk(m,x,y,z,r,t,k=24,bevel=0):
    return loft(m,*[[(x+s*t/2,y+r*cos(i*2*pi/k),z+r*sin(i*2*pi/k)) for i in range(k)] for s in [-1,1]],bevel)
def line(m,r,*points):
    for a,c in zip(points,points[1:]):
        v=Vector(c)-Vector(a)
        p=box(m,0,0,0,r*2,r*2,v.length+r)
        p.location=Vector(a)+v/2
        p.rotation_euler=v.to_track_quat('Z','Y').to_euler()
def panel(m,*pts):
    mesh(m,pts,[tuple(range(len(pts)))])

for van in [True,False]:
    b.ops.object.select_all(action='SELECT')
    b.ops.object.delete()
    if van:
        name,W,L,H,T,A,B,C,D,R,Y='Van',.99,2.55,1.30,2.2,-1.97,2.55,-1.39,2.49,.36,1.61
        paint,shade=map(mat,['VanPaint_CEBFA9','Cream_BBAA94'])
    else:
        name,W,L,H,T,A,B,C,D,R,Y='Sedan',.86,2.15,.9,1.42,-1.03,1.42,-.46,.91,.30,1.31
        paint,shade=map(mat,['Blue_385878','Faded_486889'])
    taper=.09 if van else .15
    Z=R-.045
    profile=[(-L,H),(L,H),(L,Z)]
    for y in [Y,-Y]:
        profile.extend([(y+(R+.07)*cos(i*pi/18),Z+(R+.13)*sin(i*pi/18)) for i in range(19)])
    profile.append((-L,Z))
    body=loft(paint,*[[(s*W,y,z) for y,z in profile] for s in [-1,1]],.038)
    box(rub,0,0,.48,W*2-.48,L*2-.16,.46,.04)
    loft(paint,rect(0,(A+B)/2,H-.012,W*2,B-A),rect(0,(C+D)/2,T-.022,2*(W-taper),D-C),.062)
    box(paint,0,(C+D)/2,T-.053,2*(W-taper)+.014,D-C,.106,.052)
    for i in range(1,8 if van else 3):
        y=C+(D-C)*i/(8 if van else 3)
        box(shade,0,y,T,2*(W-taper)-.21,.045,.014,.006)
    if van:
        box(dark,-.57,-.93,T+.009,.235,.17,.024,.01)
        box(steel,-.57,-.93,T+.021,.175,.12,.01)
    for s in [-1,1]:
        for y in [-Y,Y]:
            for m,x,r,t,k,e in [(rub,W-.116,R,.216,32,.037),(steel,W-.012,R*.62,.036,24,.012),
                    (dark,W+.008,R*.51,.012,24,0),(steel,W+.017,R*.445,.016,24,.005),
                    (dark,W+.031,.065,.028,16,.01)]:
                disk(m,s*x,y,R,r,t,k,e)
            for i in range(8):
                a=i*pi/4
                disk(rub,s*(W+.026),y+R*.34*cos(a),R+R*.34*sin(a),.024,.006,8)
            line(shade,.022,*[(s*W,y+(R+.091)*cos(i*pi/18),Z+(R+.152)*sin(i*pi/18)) for i in range(19)])
        def side(y,u,off=.009):
            return (s*(W-taper*u+off),y,H+(T-H-.022)*u-.012)
        split=-.66 if van else .14
        for a,c,d,f in [(A+.15,split,split,C+.05)]+([] if van else [(split+.07,B-.18,D-.06,split+.07)]):
            pts=[side(a,.1),side(c,.1),side(d,.89),side(f,.89)]
            if s<0:pts.reverse()
            panel(glass,*pts)
            line(rub,.019,*pts,pts[0])
        if van:
            for y in [split+.085,1.08]:
                line(mud,.006,side(y,0),side(y,.96))
            line(shade,.011,side(-.53,.12),side(2.4,.12))
            line(dark,.01,side(-1.27,.1),side(-1.27,.89))
        x=W*s
        for y in ([split+.085,1.08] if van else [-.88,split+.032,.89]):
            box(dark,x,y,(H+Z+.08)/2,.009,.012,H-Z-.08)
        for y in ([split-.06,-.45] if van else [.02,.78]):
            box(rub,x,y,H-.12,.065,.17,.055,.018)
            box(steel,x+s*.032,y,H-.106,.013,.144,.012)
        y=A+.37
        box(rub,x+s*.041,y,H+.09,.21,.045,.045)
        box(dark,x+s*.125,y,H+.17,.12,.115,.23 if van else .14,.035)
        box(steel,x+s*.125,y+.058,H+.17,.087,.009,.17 if van else .093,.004)
        box(shade if van else steel,x,0,H-.24,.028,2*L-.14,.038,.009)
        for i in range(125):
            y=U(-L+.06,L-.06)
            z=Z+.04+.21*random.random()**3
            if abs(abs(y)-Y)<R+.11:continue
            a=U(.006,.063)
            p=x+s*U(.001,.004)
            pts=[(p,y-a,z),(p,y,z-U(.003,.025)),(p,y+a,z+.003),(p,y,z+U(.002,.019))]
            panel(rust if i%5==0 else mud,*(pts if s>0 else pts[::-1]))
        for i in range(22):
            y=U(C+.1,D-.1)
            x=s*U(.17,W-taper-.11)
            z=T+U(.0005,.002)
            panel(shade,(x-.008,y-.08,z),(x+.01,y,z),(x,y+.09,z))
        box(rub,0,s*(L-.05),Z+.097,W*2+.018,.208,.163,.047)
        box(steel,0,s*(L+.055),Z+.116,W*2-.08,.012,.033)
        box(dark,0,s*L,Z+.22,.5,.04,.13,.01)
        box(white,0,s*(L+.023),Z+.22,.438,.01,.094)
        box(red,W*s*.88,L,.73 if van else .68,.19,.064,.39 if van else .17,.023)
        box(amber,W*s*.88,L+.035,.76 if van else .71,.18,.016,.057)
        box(white,W*s*.77,-L,H-.157,.32,.072,.162,.028)
        box(amber,W*s*.94,-L,H-.157,.069,.08,.15,.013)
        line(shade,.009,(s*W*.71,-L+.083,H+.009),(s*W*.71,A,H+.009))
        line(steel,.013,side(C+.08,.968),side(D-.08,.968))
        if van:
            x=s*.779
            line(mud,.009,(x,L,.59),(x,L,H),(x,D+.014,T-.107),(0,D+.014,T-.107))
            for z in [.68,1.16,1.76]:
                box(steel,x,L-.06*(z-H)/.9 if z>H else L,z,.115,.055,.052,.009)
            box(shade,s*.401,L-.028,1.672,.672,.024,.615,.011).rotation_euler.x=.067
            # Rotate around panel centre instead of the origin.
            o=b.context.collection.objects[-1]
            center=Vector((s*.401,L-.028,1.672))
            o.location=center-o.rotation_euler.to_matrix()@center
        else:
            line(shade,.008,(s*.73,B,H+.006),(s*.73,L-.06,H+.006))
        if not van or s<0:
            def pane(q,u):
                y=(A+(C-A)*u if s<0 else B+(D-B)*u)+s*.014
                return (q*(W-taper*u-.09),y,H-.012+(T-H-.022)*u)
            pts=[pane(-1,.09),pane(1,.09),pane(1,.9),pane(-1,.9)]
            if s>0:pts.reverse()
            panel(glass,*pts)
            line(rub,.018,*pts,pts[0])
            if s<0:
                for q in [-.85,.04]:
                    line(rub,.011,pane(q,.11),pane(q+.72,.23))
    if van:
        line(dark,.009,(0,L,.58),(0,L,H),(0,D+.013,T-.09))
        box(rub,.103,L,1.01,.096,.072,.167,.012)
    box(rub,0,-L,H-.168,W*1.11,.052,.21,.02)
    for i in range(4):
        box(steel,0,-L-.028,H-.247+i*.05,W*1.08,.012,.015)
    box(trim,0,-L-.045,H-.17,.112,.032,.085,.014)
    b.ops.object.select_all(action='SELECT')
    b.context.view_layer.objects.active=body
    b.ops.object.join()
    body.name=name
    # Planar metres for a continuous film of grime across adjacent panels.
    uv=body.data.uv_layers.new(name='Weather')
    for poly in body.data.polygons:
        axis=max(range(3),key=lambda i:abs(poly.normal[i]))
        for index in poly.loop_indices:
            x,y,z=body.data.vertices[body.data.loops[index].vertex_index].co
            uv.data[index].uv=(y if axis==0 else x, y if axis==2 else z)
    mod=body.modifiers.new('Normals','WEIGHTED_NORMAL')
    mod.keep_sharp=True
    b.ops.object.modifier_apply(modifier=mod.name)
    path=root/'Assets'/'Models'/f'{name}.fbx'
    path.parent.mkdir(exist_ok=True)
    b.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',use_triangles=True)
    b.ops.object.delete()
    b.ops.import_scene.fbx(filepath=str(path))
    ob=b.context.selected_objects[0]
    print(name,tuple(ob.dimensions),min((ob.matrix_world@v.co).z for v in ob.data.vertices),len(ob.data.polygons))
