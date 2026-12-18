"""Blender 5.3: make the courtyard wanderer, using the Yard50 joint names."""
import bpy
import math
from math import sin, cos, tau
from pathlib import Path

out = Path(__file__).resolve().parents[2]/'Assets/Resources/Yard50'
out.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
palette = {}
for label in 'Coat_955441 Fade_C59064 Ash_B1B495 Shade_656F61 Coal_29252A Denim_464D4D Sole_332E2B Bone_ECE1AE'.split():
    name, code = label.split('_')
    m = bpy.data.materials.new(label)
    m.diffuse_color = (*[(v/255)**2.2 for v in bytes.fromhex(code)],1)
    palette[name] = m

vertices, faces, tones = [], [], []

def rings(tone, x, y, layers, rag=0, count=14):
    start = len(vertices)
    for level,row in enumerate(layers):
        z,w,d,*shift = row
        dx,dy = shift or (0,0)
        for k in range(count):
            a = tau*k/count
            fray = min(layers[1][0]-z-2,rag*(sin(4*a+1.4)+.55*cos(7*a))) if level==0 else 0
            vertices.append(((x+dx+w*cos(a))*.001,(y+dy+d*sin(a))*.001,(z+fray)*.001))
    # The ragged edge is not planar. Cap it explicitly rather than exporting an n-gon.
    vertices.append(tuple(sum(v[q] for v in vertices[start:start+count])/count for q in range(3)))
    hub = len(vertices)-1
    for k in range(count):
        faces.append((hub,start+(k+1)%count,start+k))
    for j in range(len(layers)-1):
        p = start+j*count
        for k in range(count):
            a,b = p+k,p+(k+1)%count
            faces.append((a,b,b+count,a+count))
    faces.append(list(range(hub-count,hub)))
    tones.extend([tone]*(len(faces)-len(tones)))

def oval(tone,x,y,z,w,d,h):
    rings(tone,x,y,[(z+sin(a)*h,w*cos(a),d*cos(a)) for a in (-1.5,-.74,0,.74,1.5)],count=10)

def finish(name):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    keys=list(dict.fromkeys(tones))
    for k in keys: mesh.materials.append(palette[k])
    for face,tone in zip(mesh.polygons,tones):
        face.material_index=keys.index(tone)
        face.use_smooth = len(face.vertices)==4
    bpy.context.collection.objects.link(bpy.data.objects.new(name,mesh))
    vertices.clear()
    faces.clear()
    tones.clear()

oval('Denim',0,0,902,178,126,114)
finish('Hips')
rings('Coat',0,0,[(847,192,152),(929,184,142),(990,168,134),(1060,158,122),
                 (1150,169,129),(1210,175,131),(1365,233,146),(1414,211,117),(1452,124,96)],36,26)
rings('Fade',0,-6,[(1385,140,132),(1453,122,114),(1480,111,97)],17)
rings('Coal',0,-18,[(1458,108,97),(1477,103,93)])
rings('Coat',0,-20,[(920,12,133),(1210,12,117),(1370,13,137)])
for z in (989,1094,1200,1310):
    oval('Coal',12,-144,z,9,6,10)
for s in (-1,1):
    rings('Fade',s*106,-113,[(1204,51,19),(1287,49,23),(1296,46,21)],8)
    rings('Coat',s*106,-121,[(1255,53,23),(1304,51,21)],6)
    oval('Coal',s*108,-144,1270,7,5,7)
for x,z in [(97,1080),(-110,941),(72,1125)]:
    oval('Shade',x,-108,z,27,10,36)
finish('Chest')

rings('Shade',0,-32,[(1421,65,62),(1520,56,57,0,-15),(1578,65,61,0,-18)])
rings('Ash',0,-66,[(1516,45,46,0,-44),(1551,63,66,0,-25),(1614,86,89),
                   (1664,87,102),(1705,84,93),(1742,58,67),(1758,20,29)])
oval('Shade',0,-37,1712,85,87,57)
for i in range(11):
    a = math.pi*i/10
    oval('Coal',78*cos(a),-58+81*sin(a),1697+12*sin(i),17,21,38)
for s in (-1,1):
    oval('Shade',s*83,-52,1606,15,17,32)
    oval('Coal',s*34,-154,1629,31,12,21)
    oval('Bone',s*35,-165,1628,9,5,7)
    oval('Shade',s*50,-138,1584,15,8,22)
oval('Shade',0,-158,1605,14,20,24)
oval('Coal',0,-154,1564,32,9,19)
finish('Head')

for s,k in [(-1,'A'),(1,'B')]:
    x=s*100
    rings('Denim',x,0,[(430,59,63),(483,76,77),(550,81,86),(703,85,99),(871,94,115),(926,80,89)],9)
    oval('Shade',x,-74,508,41,17,46)
    finish('Thigh'+k)
    rings('Denim',x,0,[(94,68,62),(151,64,60),(207,56,60),(361,71,76),(484,74,80),(517,62,69)],23)
    finish('Shin'+k)
    rings('Sole',x,-55,[(1,69,122),(24,80,139),(64,79,136),(89,68,104,0,26),(137,68,68,0,53)])
    rings('Coal',x,-55,[(1,71,129),(23,81,140)])
    finish('Boot'+k)
    x=s*242
    rings('Ash',x,0,[(1027,47,49,20*s,0),(1110,54,55,19*s,0),(1357,59,60)])
    low=1108 if s==1 else 1213
    rings('Coat',x,0,[(low,75,86,14*s,0),(1295,79,89),(1372,87,96),(1421,64,72),(1436,29,32)],29)
    rings('Fade',x+12*s,0,[(low+8,80,89),(low+55,79,89)],21)
    finish('Arm'+k)
    x=s*264
    rings('Ash',x,0,[(775,32,32),(856,35,38),(993,54,58),(1073,48,50),(1101,30,33)])
    if s<0: rings('Shade',x,0,[(852,40,46),(915,50,49)],9)
    oval('Ash',x,0,745,37,48,72)
    for i in range(4):
        oval('Ash',x+5,-32+22*i,673+4*i,12,10,57-3*i)
    oval('Shade',x-31*s,-29,717,14,20,39)
    finish('Forearm'+k)

assert len(bpy.data.objects)==13
bpy.ops.export_scene.fbx(filepath=str(out/'Shambler.fbx'),axis_forward='-Z',axis_up='Y',
                         apply_scale_options='FBX_SCALE_ALL',bake_anim=False,add_leaf_bones=False,use_triangles=True)
