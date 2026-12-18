"""Decorative single-mesh silhouette for the Yard50 arcade prototype."""
from pathlib import Path
import bpy
import bmesh

bpy.ops.wm.read_factory_settings(use_empty=True)
out = Path(__file__).resolve().parents[2]/'Assets/Resources/Yard50'
out.mkdir(parents=True, exist_ok=True)
mesh = bpy.data.meshes.new('StageProp')
colors = ['252B31','555C5C','A14A25','D08441','16191D','947D5A']
for i, color in enumerate(colors):
    m = bpy.data.materials.new('Tone_'+color)
    m.diffuse_color = (*[(x/255)**2.2 for x in bytes.fromhex(color)],1)
    mesh.materials.append(m)
verts, faces, slots = [], [], []

def shape(color, width, profile):
    start, n = len(verts), len(profile)
    verts.extend((side*width*.0005,-x*.001,y*.001)
                 for side in [-1,1] for x,y in profile)
    faces.extend([list(range(start,start+n)),list(range(start+n,start+2*n))])
    for i in range(n):
        a,b = start+i, start+(i+1)%n
        faces.append((a,b,b+n,a+n))
    slots.extend([color]*(n+2))

def band(tint, width, x, y, dx, dy):
    shape(tint,width,[(x,y),(x+dx,y),(x+dx,y+dy),(x,y+dy)])

shape(2,76,[(-182,-64),(-181,31),(-132,40),(12,29),(20,-10),(-56,-26),(-121,-62)])
band(4,80,-187,-66,15,101)
shape(3,78,[(-147,21),(-90,26),(-28,21),(-114,14)])
shape(0,88,[(-8,-37),(-8,54),(76,74),(284,63),(314,38),(294,-40)])
shape(1,63,[(10,54),(66,80),(260,74),(283,56)])
shape(2,60,[(12,-19),(59,-27),(39,-138),(-15,-128)])
shape(4,69,[(113,-29),(185,-24),(199,-104),(223,-151),(258,-187),
            (198,-224),(151,-163),(127,-106)])
shape(1,71,[(133,-46),(145,-52),(166,-143),(205,-193),(196,-198),(154,-145)])
band(1,92,72,4,114,13)
band(5,93,201,1,18,20)
shape(2,94,[(281,-27),(285,58),(431,56),(466,31),(455,-15),(405,-32)])
band(3,74,305,45,125,20)
for x in (323,355,387):
    band(4,96,x,18,16,16)
band(0,70,445,-11,165,43)
band(1,43,447,31,99,20)
band(4,97,440,-22,19,81)
band(4,41,605,-5,138,28)
shape(0,49,[(667,10),(694,68),(711,68),(711,3)])
band(1,52,718,-10,48,40)
mesh.from_pydata(verts,[],faces)
mesh.polygons.foreach_set('material_index',slots)
bm=bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
bmesh.ops.bevel(bm,geom=list(bm.edges),offset=.003,segments=2,clamp_overlap=True)
bm.to_mesh(mesh)
bm.free()
obj=bpy.data.objects.new('YardProp',mesh)
bpy.context.collection.objects.link(obj)
bpy.ops.export_scene.fbx(filepath=str(out/'YardProp.fbx'),axis_forward='-Z',axis_up='Y',
                         apply_scale_options='FBX_SCALE_ALL',bake_anim=False)
