"""Blender 5.3 -b --factory-startup --python-exit-code 1 -P Art/Yard50/courtyard.py
Metres. Coordinates below are east, north, altitude. Collisions share the art layout.
"""
import json
import math
import random
from math import cos, sin, tau
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector
import numpy as np

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / "Assets" / "Yard"
SURF = OUT / "Surfaces"
SURF.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
rand = random.Random(51)
U, pick = rand.uniform, rand.choice
materials, solids = {}, []
up = Vector((0, 0, 1))


def palette(key):
    if key not in materials:
        mat = bpy.data.materials.new(key)
        rgb = bytes.fromhex(key.split('_')[-1])
        mat.diffuse_color = (*[(v / 255) ** 2.2 for v in rgb], 1)
        materials[key] = mat
    return materials[key]


class Mesh:
    """A single batched mesh per set piece, rather than one GameObject per detail."""
    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.slots, self.ids = [], [], {}, []

    def add(self, points, faces, surface):
        start = len(self.verts)
        self.verts.extend((-x, -y, z) for x, y, z in points)
        idx = self.slots.setdefault(surface, len(self.slots))
        for face in faces:
            self.faces.append(tuple(start+i for i in face))
            self.ids.append(idx)

    def finish(self, bevel=0, foliage=False):
        if not self.faces:
            return
        m = bpy.data.meshes.new(self.name)
        m.from_pydata(self.verts, [], self.faces)
        for surface in self.slots:
            m.materials.append(palette(surface))
        m.polygons.foreach_set('material_index', self.ids)
        if not foliage:
            bm = bmesh.new()
            bm.from_mesh(m)
            if bevel:
                edges = [e for e in bm.edges if e.is_manifold and e.calc_length() > .028
                         and e.calc_face_angle(0) > 1.25]
                bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, clamp_overlap=True)
            bm.normal_update()
            uv = bm.loops.layers.uv.new('UVMap')
            for face in bm.faces:
                axis = max(range(3), key=lambda i: abs(face.normal[i]))
                for loop in face.loops:
                    x, y, z = loop.vert.co
                    loop[uv].uv = ((-y if axis == 0 else -x), (-y if axis == 2 else z))
            bm.to_mesh(m)
            bm.free()
        m.update()
        obj = bpy.data.objects.new(self.name, m)
        bpy.context.collection.objects.link(obj)
        self.__init__(self.name)


def solid(key, center, size, yaw=0):
    x, y, z = center
    w, d, h = size
    solids.append(dict(name=key, x=x, z=y, y=z, w=w, d=d, h=h, angle=-math.degrees(yaw)))


def box(center, size, mat, yaw=0, collision=None):
    x, y, z = center
    w, d, h = (a*.5 for a in size)
    c, s = cos(yaw), sin(yaw)
    pts = [(x+c*i-s*j, y+s*i+c*j, z+k) for k in (-h, h)
           for i, j in ((-w,-d), (w,-d), (w,d), (-w,d))]
    mesh.add(pts, [(3,2,1,0), (4,5,6,7), (0,1,5,4), (1,2,6,5), (2,3,7,6), (3,0,4,7)], mat)
    if collision:
        solid(collision, center, size, yaw)


def pole(start, end, r, mat, tip=None, n=8):
    a, b = Vector(start), Vector(end)
    v = (b-a).normalized()
    p = v.orthogonal().normalized()
    q = v.cross(p)
    pts = [pos + rad*(cos(i*tau/n)*p + sin(i*tau/n)*q)
           for pos, rad in ((a,r), (b,tip if tip is not None else r)) for i in range(n)]
    mesh.add(pts, [tuple(reversed(range(n))), tuple(range(n,2*n))] +
             [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)], mat)


concrete, pale, dark = 'Cement_C7BFB2', 'Cement_FAF5E1', 'Cement_67655F'
iron, frame, teal = 'Iron_393A34', 'Enamel_E5DFCB', 'Enamel_418580'
wood, red, rust = 'Wood_E2BA82', 'Paint_AC3F27', 'Oxide_763C27'
glass = ['Glass_3E5461','Glass_243135','Glass_485653','Glass_6A797D','Glass_262D35']


def ground():
    global mesh, lawn
    mesh = Mesh('RainCourt')
    box((0,0,-.15), (96,96,.3), 'Rain_FFFFFF', collision='Ground')
    mesh.finish()
    # Red: soft road margins, green: water level, blue: tonal variation.
    rng = np.random.default_rng(204)
    n = 1536
    y,x = np.mgrid[-32:32:n*1j,-32:32:n*1j].astype('f')

    def noise(k):
        grid = rng.standard_normal((k+1,k+1)).astype('f')
        t = np.linspace(0,k-.001,n,dtype='f')
        i = t.astype(int)
        t -= i
        t = t*t*(3-2*t)
        row = grid[:,i]*(1-t)+grid[:,i+1]*t
        return row[i,:]*(1-t[:,None])+row[i+1,:]*t[:,None]

    def rect(a,b,w,d):
        return np.maximum(abs(x-a)-w/2, abs(y-b)-d/2)

    rough = noise(36)*.23+noise(96)*.105+noise(248)*.07+noise(768)*.045
    margin = np.minimum.reduce([
        rect(-7,1,25,23), rect(0,-17,8,20), rect(0,15,42,5),
        rect(-11,19,2.8,9),rect(11,19,2.8,9),rect(11,1,10,13)+1.25,
        rect(10,4,3,18), rect(-16,-11,8,5)])
    lawn = np.clip(.46+margin*.96+rough,0,1)
    pools = noise(19)*.62+noise(43)*.38+rough*.8+noise(532)*.042
    pools += 1.21*np.exp(-((x-.3)**2+(y+3.1)**2)*.28)
    buf = np.ones((n,n,4),'f')
    buf[:,:,0] = lawn
    buf[:,:,1] = np.clip(.28+pools*.29,0,1)
    buf[:,:,2] = np.clip(.5+noise(15)*.15+rough*.32,0,1)
    im = bpy.data.images.new('PavementMask',n,n,alpha=False,float_buffer=False)
    im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(buf.ravel())
    im.file_format = 'PNG'
    im.filepath_raw = str(SURF/'PavementMask.png')
    im.save()
    for path in SURF.glob('*.jpg'):
        if '_n.jpg' not in path.name:
            sample = bpy.data.images.load(str(path))
            sample.scale(16,16)
            print(path.stem, 'mean rgb', np.round(np.array(sample.pixels[:]).reshape(-1,4).mean(axis=0)[:3]*255))


def block():
    global mesh
    mesh = Mesh('Khrushchevka')
    box((0,27,7.45),(52,11,14.9),'Brick_F6EFDC',collision='House')
    box((0,21.43,.45),(52,.2,.9),dark)
    for level in range(5):
        z = 1.28+level*2.91
        for j in range(18):
            x = (j-8.5)*2.86
            if level == 0 and min(abs(x-11),abs(x+11))<1.9:
                continue
            w = 1.74 if j%3 else 1.42
            box((x,21.445,z+.78),(w+.14,.13,1.65),dark)
            box((x,21.36,z+.78),(w,.06,1.52),pick(glass))
            trim = pick([frame,frame,'Enamel_999F96','Enamel_776A58'])
            for k in (-.5,.14,.5):
                box((x+k*w,21.30,z+.78),(.065,.09,1.62),trim)
            for h in (.02,1.15,1.55):
                box((x,21.30,z+h),(w,.09,.06),trim)
            box((x,21.21,z-.04),(w+.24,.42,.085),pale)
            if level and j in [1,5,8,12,16]:
                box((x,20.92,z-.29),(2.66,1.32,.16),concrete)
                box((x,20.34,z+.16),(2.56,.1,.9),pick([teal,concrete,dark,'Enamel_877469']))
                for a in (-1,1):
                    box((x+a*1.24,20.9,z+.16),(.09,1.18,.9),concrete)
                box((x,20.32,z+.68),(2.62,.085,.07),iron)
                if rand.random()<.52:
                    box((x,20.37,z+1.53),(2.46,.06,1.7),pick(glass))
                    for k in range(-2,3):
                        box((x+.62*k,20.32,z+1.54),(.065,.08,1.8),trim)
                    box((x,20.91,z+2.41),(2.71,1.45,.08),dark)
    for x in (-11,11):
        box((x,21.24,1.54),(1.9,.4,2.55),teal)
        box((x,21.02,1.54),(1.34,.1,2.33),iron)
        box((x-.41,20.93,1.32),(.065,.12,.34),frame)
        box((x,20.4,2.96),(3.1,2.65,.2),teal)
        for i in range(3):
            h = (i+1)*.146
            box((x,19.15+.45*i,h/2),(2.88,.47,h),concrete,collision='Steps')
        box((x,20.85,.22),(2.88,1.15,.44),concrete,collision='Porch')
        for k in (-1,1):
            a = x+1.35*k
            pole((a,19.15,.15),(a,19.15,.99),.032,teal)
            pole((a,20.32,.42),(a,20.32,2.92),.055,teal)
            pole((a,19.1,.99),(a,20.32,1.32),.04,teal)
            solid('Handrail',(a,20,1.25),(.12,1.8,2.5))
    for x in (-21,-6,5,21):
        pole((x,21.06,.42),(x,21.06,15),.091,dark)
        pole((x,21.06,.45),(x,20.7,.17),.09,dark)
        for j in range(6):
            box((x,21.2,1+j*2.5),(.22,.36,.075),iron)
    box((0,27,14.98),(52.6,11.8,.25),dark)
    mesh.finish(.012)


def garages():
    global mesh
    for i, shade in enumerate(['945139','768274','8C8D76','3F797A','887361','779497']):
        mesh = Mesh('Garage%02d'%i)
        y = i*4.12-12
        box((-20.42,y,1.39),(6.25,4.05,2.78),concrete,collision='Garage')
        box((-20.42,y,2.83),(6.47,4.19,.14),dark)
        box((-17.26,y,1.21),(.12,3.68,2.43),iron)
        for s in (-1,1):
            mid = y+s*.90
            box((-17.16,mid,1.21),(.12,1.75,2.31),'Gate_'+shade)
            for z in (.14,1.14,2.28):
                box((-17.08,mid,z),(.04,1.72,.052),iron)
            for j in range(14):
                box((-17.086,mid+U(-.8,.8),.1),(.032,U(.02,.11),U(.02,.16)),rust)
            for z in (.4,2.06):
                pole((-17.07,y+s*1.74,z),(-17.07,y+s*1.74,z+.16),.047,rust)
        box((-17.02,y,1.06),(.11,.43,.085),iron)
        box((-17,y+.07,.98),(.15,.115,.15),rust)
        mesh.finish(.01)
    mesh = Mesh('Perimeter')
    for edge in (-1,1):
        for i in range(10):
            y = 5*i-22.5
            box((edge*24.95,y,1.12),(.21,4.94,2.24),concrete,collision='Wall')
            box((edge*24.9,y-2.5,1.23),(.38,.32,2.46),dark)
        for i in range(5):
            x = edge*(6.1+i*4.2)
            box((x,-24.86,1.05),(4.16,.23,2.1),concrete,collision='Wall')
            box((x-2.1*edge,-24.86,1.18),(.31,.34,2.36),dark)
            for h in (.24,1.84):
                box((x,-24.72,h),(4.13,.09,.12),dark)
        for i in range(13):
            box((edge*4,-23.8+i*1.11,.022),(.18,1.08,.11),pale)
    # Outside the playable square the access lane ends at a closed gate.
    for side in (-1,1):
        for i in range(14):
            box((side*(.16+.284*i),-24.89,1.14),(.256,.09,2.12),'Gate_70887B')
        for z in (.3,1.94):
            box((side*2,-24.8,z),(4,.12,.1),iron)
    solid('Gate',(0,-24.89,1.15),(8,.25,2.3))
    mesh.finish(.014)


def furniture():
    global mesh
    mesh = Mesh('Playground')
    for x,y in ((4.32,-2.65),(6.6,8.1),(-14,-7.9)):
        for d in (-.79,.79):
            pole((x-.2,y+d,0),(x-.2,y+d,.47),.036,iron)
            pole((x+.19,y+d,0),(x+.29,y+d,.98),.035,iron)
            pole((x-.28,y+d,.43),(x+.24,y+d,.43),.033,iron)
        for j in range(4):
            box((x-.2+j*.13,y,.477),(.123,2.07,.052),pick([wood,'Blue_476E87','Blue_527887']))
        for j in range(3):
            box((x+.24+j*.015,y,.65+j*.135),(.055,2.07,.115),'Blue_44728A')
        solid('Bench',(x,y,.24),(.55,2.04,.48))
        solid('Backrest',(x+.245,y,.49),(.1,2.05,.98))
    for x in (8,13):
        for side in (-1,1):
            pole((x,4+side*1.14,0),(x,4,2.88),.061,red)
            solid('Support',(x,4+side*.72,.76),(.14,.75,1.52))
        pole((x,3.22,.95),(x,4.78,.95),.044,red)
    pole((7.91,4,2.86),(13.09,4,2.86),.074,red)
    for x,y in ((9.34,4.04),(11.66,3.8)):
        for s in (-.34,.34):
            pole((x+s,4,2.83),(x+s,y,.5),.016,iron)
            pole((x+s,4,2.74),(x+s,4,2.91),.043,rust)
        box((x,y,.49),(.82,.36,.076),wood,collision='Swing')
    for i in (-1,1):
        box((9+i*1.25,-2,.16),(.11,2.48,.32),'Paint_D39336',collision='Sandpit')
        box((9,-2+i*1.25,.16),(2.62,.11,.32),'Paint_D39336',collision='Sandpit')
    box((9,-2,.05),(2.37,2.37,.10),'Cement_E6C383',collision='Sand')
    # Fallen concrete lighting column, low enough to clear at the peak of a jump.
    pole((-.56,3,.17),(3.82,3,.17),.177,concrete,.13,12)
    solid('LowPost',(1.63,3,.175),(4.36,.32,.35))
    for x in (-.39,-.24,3.64):
        pole((x,3,.17),(x+.05,3,.17),.18,iron)
    for x,y in ((-6.2,10),(6,-8),(-8,-14)):
        pole((x,y,0),(x,y,6.3),.12,dark,.063)
        pole((x,y,0),(x,y,.7),.18,iron)
        pole((x,y,6.22),(x-.89,y,6.42),.045,iron)
        box((x-1.02,y,6.4),(.61,.32,.13),dark)
        box((x-1.02,y,6.33),(.54,.27,.07),frame)
        solid('Lamp',(x,y,3),(.3,.3,6))
    mesh.finish(.006)
    mesh = Mesh('Freight')
    for x,y in ((-3.5,-5.66),(-13,5),(-11.46,5.23)):
        solid('Crate',(x,y,.51),(1.32,1.24,1.02))
        box((x,y,.51),(1.19,1.12,.96),'Wood_A0734B')
        for i in range(7):
            box((x-.54+i*.18,y,.985),(.171,1.18,.054),wood)
        for s in (-1,1):
            for i in range(6):
                z=.122+i*.156
                box((x,y+s*.57,z),(1.22,.047,.147),wood)
                box((x+s*.604,y,z),(.041,1.16,.147),wood)
            for t in (-1,1):
                box((x+s*.57,y+t*.59,.51),(.14,.068,1),wood)
                box((x+s*.636,y+t*.47,.51),(.055,.14,1),wood)
                for z in (.12,.9):
                    pole((x+s*.56,y+t*.62,z),(x+s*.56,y+t*.637,z),.017,iron)
            for z in (.091,.941):
                box((x,y+s*.6,z),(1.05,.048,.118),wood)
            box((x+s*.42,y,1.015),(.033,1.25,.015),iron)
    mesh.finish(.006)


def birch(index,x,y,h):
    global mesh
    mesh=Mesh('Birch%02d'%index)
    base = Vector((x,y,0))
    solid('Birch',(x,y,1.6),(.36,.36,3.2))
    lean = Vector((U(-.07,.07),U(-.07,.07),1))
    def trunk(t):
        return base+lean*t+Vector((.085*sin(t*1.3),.06*sin(t*2),0))
    for j in range(14):
        a=j/14
        pole(trunk(h*a),trunk(h*(a+1/14)),.205-.165*a,
             'Bark_D6CFB7' if j>0 else 'Bark_766E57',.208-.165*(a+1/14),9)
    for j in range(69):
        t=U(.2,h*.81)
        a=U(0,tau)
        p=trunk(t)+Vector((cos(a),sin(a),0))*(.194-.165*t/h)
        box(p,(U(.025,.14),.029,U(.012,.057)),iron,a+tau/4)
    tops=[]
    for j in range(21):
        a=j*2.4
        branch=trunk(h*(.27+j*.03))
        step=Vector((cos(a),sin(a),U(.38,.94)))*U(1.15,2.65)*(1-j*.023)
        knee=branch+step*.53+up*.31
        pole(branch,knee,.068,'Bark_787364',.037,6)
        for side in (-1,1):
            end=branch+step+Vector((-sin(a)*side*.52,cos(a)*side*.52,U(.26,.94)))
            pole(knee,end,.038,'Bark_4D4438',.009,5)
            tops.append(end)
    mesh.finish()
    mesh=Mesh('Crown%02d'%index)
    for pos in tops:
        for i in range(58):
            a=U(0,tau)
            v=U(0,1)**.5
            p=pos+Vector((v*cos(a),v*sin(a),U(-.77,.76)-v*.35))
            col=pick(['Leaf_6F7930','Leaf_A9A341','Leaf_82853A','Leaf_657436','Leaf_C1A846'])
            d=Vector((U(-.19,.19),U(-.19,.19),U(-.15,.18)))
            l=Vector((-d.y,d.x,U(-.18,.18)))
            mesh.add([p-d,p+l*.66,p+d,p-l*.66,p+d*.22+up*.077],
                     [(1,0,4),(2,1,4),(3,2,4),(0,3,4)],col)
    mesh.finish(foliage=True)


def understory():
    global mesh
    for a in range(-3,3):
        for b in range(-3,3):
            mesh = Mesh('Meadow_%s_%s'%(a+3,b+3))
            for i in range(1100):
                x,y = (a+rand.random())*9,(b+rand.random())*9
                t=lawn[int((y+32)*24),int((x+32)*24)]
                if t<.19 or y>21 or (x<-17 and -14<y<14):
                    continue
                height=U(.09,.39)*t*(1+.42*sin(x*2.6)*cos(y*2.8))
                col=pick(['Grass_818533','Grass_B29D4C','Grass_8D933B','Grass_5A6627','Grass_687935'])
                for j in range(7):
                    angle=j*2.4+i
                    dx,dy=cos(angle),sin(angle)
                    h=height*U(.66,1.26)
                    l=U(.38,.97)*h
                    cx,cy=x+dx*.055,y+dy*.055
                    w=U(.012,.034)
                    mesh.add([(cx-w*dy,cy+w*dx,0),(cx+w*dy,cy-w*dx,0),
                              (cx+l*dx,cy+l*dy,h)],[(0,1,2)],col)
                if i%11==0:
                    for k in range(4):
                        p=Vector((x+U(-.08,.08),y+U(-.08,.08),height*U(.8,1.1)))
                        r=U(.019,.037)
                        mesh.add([p+Vector((r*cos(j*tau/5),r*sin(j*tau/5),.012*(j%2)))
                                  for j in range(5)],[(0,1,2,3,4)],'Seed_E0CA90')
            mesh.finish(foliage=True)
    mesh=Mesh('ScatteredLeaves')
    for i in range(4100):
        x,y=U(-17,14),U(-21,18)
        if i%2:
            x,y=pick([(4.9,-1),(-5,-5),(-10,8),(2,10)])
            x+=rand.gauss(0,2.54)
            y+=rand.gauss(0,2.34)
        p=Vector((x,y,U(.005,.012)))
        a,r=U(0,tau),U(.019,.075)
        v=Vector((r*cos(a),r*sin(a),0))
        w=Vector((-v.y*.57,v.x*.57,.005))
        mesh.add([p-v,p+w,p+v,p-w+up*.009],[(3,2,1,0)],
                 pick(['Leaf_C5943D','Leaf_98642B','Leaf_DEB34F','Leaf_906832']))
    mesh.finish(foliage=True)


ground()
block()
garages()
furniture()
for i, p in enumerate([(5.74,-.46,8.6),(8,-7,9),(16,10,10),(-8,11.2,9),
                       (3,17.9,10),(-12,-15,8),(-6,-10.44,8.5),(16,-12,10),
                       (-15,16,9),(21,-4,9),(7,-19,10),(-16,-21,10),
                       (24,18,11),(20,-22,9),(-22,18,9),(17,16,8)]):
    birch(i,*p)
understory()
print('Meshes:',len(bpy.data.objects),'Faces:',sum(len(m.polygons) for m in bpy.data.meshes))
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Courtyard.blend'),compress=True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Courtyard.fbx'), object_types={'MESH'},
                         axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                         bake_anim=False, use_mesh_modifiers=False, path_mode='STRIP')
(OUT/'Solids.json').write_text(json.dumps({'boxes':solids},indent=1),encoding='utf-8')
