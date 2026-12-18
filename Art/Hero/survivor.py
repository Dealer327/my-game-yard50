"""Blender --background --factory-startup --python survivor.py. Dimensions in mm."""
import bpy, random, re
from math import pi, sin, cos, copysign
from mathutils import Vector
from pathlib import Path

out = Path(__file__).resolve().parent
fbx = out.parents[1] / 'Assets/Models/Survivor.fbx'
fbx.parent.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(14)

def material(name):
    m = bpy.data.materials.new(name)
    rgb = bytes.fromhex(name[-6:])
    m.diffuse_color = [((x/255+.055)/1.055)**2.4 for x in rgb]+[1]
    m.roughness = .82
    return m

coat,trim,denim,boot,sole,skin,beard,hair,locks,cream,bag,edge,flap,strap,metal = map(material,
    'Storm_326469 Welt_214247 Denim_3B3939 Leather_594435 Rubber_2C2521 Skin_BA8263 '
    'Stubble_815748 Hair_2D211C Locks_40302A Tape_E5D8BB Canvas_BB582B Piping_77371F '
    'Pocket_D37238 Webbing_97734D Brass_D1A565'.split())
verts, faces, colors, names = [], [], [], set()

def finish(name):
    names.add(name)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([v*.001 for v in verts], [], faces)
    palette = list(dict.fromkeys(colors))
    for col in palette:
        mesh.materials.append(col)
    for f,c in zip(mesh.polygons,colors):
        f.material_index = palette.index(c)
        f.use_smooth = len(f.vertices)==4
    bpy.context.collection.objects.link(bpy.data.objects.new(name,mesh))
    verts.clear(); faces.clear(); colors.clear()

def sweep(c,rings):
    prev = None
    for ring in rings:
        n = len(ring)
        ids = list(range(len(verts),len(verts)+n))
        verts.extend(ring)
        if prev is None:
            faces.append(ids[::-1])
        else:
            for i in range(n):
                faces.append((prev[i-1],prev[i],ids[i],ids[i-1]))
        prev = ids
    faces.append(ids)
    colors.extend([c]*(len(faces)-len(colors)))

def loft(c,x,y,rows,p=.85,w=0,n=20):
    # Rounded panels with oblique, tapering cloth creases.
    def point(i,z,a,b,dx=0,dy=0):
        t = 2*pi*i/n
        r = 1+w*(.025*sin(5*t+z*.03)+.016*sin(9*t-z*.06))
        def power(v): return copysign(abs(v)**p,v)
        return Vector((x+dx+a*r*power(cos(t)), y+dy+b*r*power(sin(t)),
                       z+w*(5*sin(2*t+z*.046)+3*cos(t-z*.03))))
    sweep(c,([point(i,*row) for i in range(n)] for row in rows))

def oval(c,x,y,z,a,b,h,n=14):
    loft(c,x,y,[(z+h*sin(t),a*cos(t),b*cos(t)) for t in
                (-1.51,-1.18,-.76,-.38,0,.38,.76,1.18,1.51)],1,n=n)

def cord(c,r,*path):
    pts = list(map(Vector,path))
    axis = (pts[1]-pts[0]).orthogonal()
    rings = []
    for i,q in enumerate(pts):
        tangent = (pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        side = tangent.cross(axis).normalized()
        axis = side.cross(tangent)
        rings.append([q+r*(axis*cos(j*pi/4)+side*sin(j*pi/4)) for j in range(8)])
    sweep(c,rings)

loft(coat,0,0,[(854,192,137),(875,204,142),(909,198,141),(929,205,148),
    (988,190,141),(1005,195,146),(1090,177,137),(1140,185,143),(1162,183,141),
    (1250,202,149),(1350,220,153),(1410,231,140),(1444,215,126),
    (1470,165,104),(1480,108,88)],w=1,n=32)
loft(trim,0,0,[(850,195,139),(858,201,143),(875,203,145)])
cord(trim,8,(0,-145,855),(0,-149,930),(0,-143,1090),(0,-155,1350),(0,-140,1450))
oval(metal,0,-152,1440,6,6,17)
loft(trim,0,28,[(1360,115,108),(1410,157,137),(1490,151,135),(1530,131,119)],w=1)
loft(coat,0,78,[(1320,86,58),(1360,129,96),(1410,161,117),(1440,158,116),
    (1465,164,117),(1520,137,102),(1540,109,78),(1548,60,60)],w=1)
cord(trim,4,(0,139,1545),(0,189,1490),(0,195,1410),(0,173,1360))
for s in (-1,1):
    cord(trim,7,(s*73,-118,1464),(s*121,-75,1523),(s*146,22,1512),(s*133,121,1523))
    cord(trim,6,(s*105,-123,950),(s*160,-84,1070))
    # Shoulder harness, adjustment ladder and waist return
    for d in range(-15,16,10):
        cord(strap,8,(s*138+d,209,1310),(s*165+d,121,1442),(s*172+d,48,1470),
             (s*178+d,-36,1466),(s*182+d,-106,1400),(s*184+d,-110,1310),
             (s*191+d,-79,1205),(s*196+d,-45,1144))
    cord(metal,6,(s*158,-122,1314),(s*207,-122,1314))
    for z in (0,12):
        cord(strap,9,(s*194,-52,1147+z),(s*198,56,1100+z),(s*153,198,1060+z))
    cord(edge,4,(s*125,317,1030),(s*148,301,1080),(s*149,295,1360),(s*128,270,1414))

loft(bag,0,222,[(982,110,66),(993,150,96),(1023,163,108),(1068,169,110),
    (1100,164,107),(1210,161,102),(1224,163,103),(1350,156,91),
    (1402,146,81),(1428,119,62),(1436,80,43)],.49,.66,32)
cord(strap,10,(-51,229,1411),(-42,226,1470),(0,226,1486),(42,226,1470),(51,229,1411))
loft(flap,0,302,[(1024,99,32),(1042,126,53),(1172,129,55),(1194,116,47)],.39,.45)
loft(edge,0,331,[(1142,130,33),(1154,134,35),(1190,128,28)],.4)
loft(flap,0,332,[(1150,133,35),(1160,135,37),(1195,129,28)],.4)
loft(edge,0,272,[(1294,125,51),(1310,142,61),(1390,143,41)],.42)
loft(flap,0,265,[(1302,129,63),(1318,146,70),(1409,148,48),(1439,118,28)],.4,.45)
for s in (-1,1):
    x = s*78
    cord(edge,3,(s*114,344,1180),(s*114,351,1053),(s*93,355,1039),(0,355,1039))
    cord(edge,3,(s*124,315,1400),(s*124,334,1330),(s*105,335,1316),(0,336,1316))
    for dx in (-6,0,6):
        cord(strap,6,(x+dx,322,1313),(x+dx,336,1255),(x+dx,334,1190))
    for z in (1240,1259,1300):
        cord(metal,4,(x-15,344,z),(x+15,344,z))
    cord(strap,7,(x,365,1160),(x,366,1118))
    oval(metal,x,372,1130,5,3,5)
finish('Chest')

oval(skin,0,-25,1530,68,64,106)
loft(skin,0,-42,[(1548,45,58,0,-28),(1580,68,85,0,-12),(1640,83,100),
    (1684,86,104),(1740,78,92),(1771,48,60)])
loft(beard,0,-73,[(1541,36,45),(1551,51,64),(1581,69,72),(1602,72,69)])
cord(hair,2,(-25,-144,1578),(0,-148,1579),(25,-144,1578))
loft(skin,0,-141,[(1602,17,11),(1614,16,24),(1659,9,5)])
for s in (-1,1):
    oval(skin,84*s,-37,1621,16,19,30)
    oval(beard,36*s,-136,1642,21,6,10)
    oval(hair,34*s,-142,1641,12,4,5)
    cord(hair,5,(15*s,-147,1655),(41*s,-143,1661),(61*s,-130,1656))
    oval(hair,76*s,-71,1674,13,26,55)
oval(hair,0,-25,1712,95,109,81,24)
oval(hair,0,23,1661,83,59,86)
for i in range(72):
    t,h = i*2.4,random.uniform(.12,1.55)
    x,y,z = 89*cos(t)*cos(h),-26+108*sin(t)*cos(h),1710+78*sin(h)
    cord(random.choice([hair,locks]),random.uniform(8,14),
         (x-23,y+17,z-14),(x,y,z+4),(x+20,y-19,z+random.uniform(-23,4)))
finish('Head')
oval(denim,0,0,900,185,130,106)
finish('Hips')

for s,k in [(-1,'A'),(1,'B')]:
    x = 100*s
    loft(denim,x,0,[(419,52,57),(447,75,74),(494,79,84),(525,74,78),
        (558,76,82),(692,90,102),(810,97,117),(902,92,103),(944,72,77)],w=1)
    finish('Thigh'+k)
    loft(denim,x,0,[(105,68,76),(139,75,87),(169,68,72),(193,77,83),
        (213,65,73),(241,71,75),(338,71,79,0,10),(396,69,77,0,6),
        (430,76,84),(461,74,81),(499,65,69),(528,42,45)],w=1.25)
    finish('Shin'+k)
    loft(sole,x,-58,[(0,66,132),(12,76,143),(36,77,143),(42,72,139)],.63)
    loft(boot,x,-58,[(37,74,139),(62,74,137),(79,70,125),(98,69,99,0,23),
        (129,69,76,0,48),(186,65,72,0,50)],.72)
    for j in range(4):
        cord(strap,4,(x-38,-133+12*j,93+j*10),(x,-138+12*j,95+j*10),(x+38,-133+12*j,93+j*10))
    finish('Boot'+k)

    x = 242*s
    loft(coat,x,0,[(1022,42,47,21*s),(1054,72,79,21*s),(1095,81,85,19*s),
        (1122,73,79,17*s),(1150,79,83,15*s),(1310,88,93),(1385,86,96),
        (1430,70,77,-9*s),(1457,32,44,-20*s)],w=.94)
    for z in (1227,1270):
        loft(cream,x+7*s,0,[(z,91,95),(z+21,91,96)])
    finish('Arm'+k)
    x = 264*s
    loft(coat,x,0,[(804,62,60),(842,74,74),(877,69,69),(894,76,78),
        (981,75,78),(1001,81,84),(1040,76,77),(1080,70,75),(1120,51,54)],w=1)
    loft(trim,x,0,[(774,56,53),(810,65,63),(820,64,64)])
    oval(skin,x,0,755,36,49,75)
    oval(skin,x-21*s,-39,729,19,27,47)
    for j in range(4):
        oval(skin,x,-32+21*j,684,20,12,48-abs(j-1)*6,10)
    finish('Forearm'+k)

bpy.ops.wm.save_as_mainfile(filepath=str(out/'Survivor.blend'))
bpy.ops.export_scene.fbx(filepath=str(fbx),axis_forward='-Z',axis_up='Y',
                        apply_scale_options='FBX_SCALE_ALL',bake_anim=False,add_leaf_bones=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(fbx))
objects = list(bpy.context.scene.objects)
assert {o.name for o in objects} == names
assert all(re.fullmatch(r'\w+_[A-F0-9]{6}',m.name) for o in objects for m in o.data.materials)
print('Round trip:',sorted(names),sum(len(o.data.polygons) for o in objects),'faces')
print('BBox:',[(min(a),max(a)) for a in zip(*(o.matrix_world@v.co for o in objects for v in o.data.vertices))])
