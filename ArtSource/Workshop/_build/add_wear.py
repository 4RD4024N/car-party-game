import ast, bpy, math
from pathlib import Path
from mathutils import Vector
ROOT = Path('/Users/barankoca/car-party-game/ArtSource/Workshop')
scene = bpy.data.scenes['Workshop_04_Design']
collection = scene.collection
hall = scene.objects['Warm_Workshop_4_Bays']
cam = scene.objects['Workshop presentation']
tree = ast.parse((ROOT / '_build/build_workshop.py').read_text())
for node in tree.body:
    if isinstance(node, ast.FunctionDef) or (isinstance(node, ast.Assign) and any(isinstance(t, ast.Name) and t.id in ('cubev','cubef') for t in node.targets)):
        exec(compile(ast.Module(body=[node], type_ignores=[]), '<helpers>', 'exec'))
materials = {m for o in scene.objects if o.type in ('MESH', 'FONT') for m in o.data.materials}
mnode = next(n for n in tree.body if isinstance(n, ast.Assign) and any(isinstance(t,ast.Name) and t.id=='M' for t in n.targets))
M = {k.value: next(m for m in list(materials)+list(bpy.data.materials) if m.name.startswith('WS_'+v.args[0].value)) for k,v in zip(mnode.value.keys,mnode.value.values)}
import random,json
random.seed(72)
if scene.get('wear_v3'):raise RuntimeError('Wear already added; restore pre-wear version to rebuild.')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04_before_wear.blend'),copy=True)
wear=empty('Wear_Detail_Layer',parent=hall)
wear['purpose']='Editable visual decals; convert to Unity decals or atlas at export.'
# Vertex-alpha feathered overlays. No external texture dependencies.
def dirtmat(name,color,opacity,rough):
    m=mat(name,color,rough=rough)
    m.surface_render_method=enum(bpy.types.Material,'surface_render_method','DITHERED')
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    attr=m.node_tree.nodes.new('ShaderNodeVertexColor');attr.layer_name='WearOpacity'
    noise=m.node_tree.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=9;noise.inputs['Detail'].default_value=3
    mul=m.node_tree.nodes.new('ShaderNodeMath');mul.operation=enum(bpy.types.ShaderNodeMath,'operation','MULTIPLY')
    m.node_tree.links.new(attr.outputs['Alpha'],mul.inputs[0]);m.node_tree.links.new(noise.outputs['Fac'],mul.inputs[1])
    gain=m.node_tree.nodes.new('ShaderNodeMath');gain.operation=enum(bpy.types.ShaderNodeMath,'operation','MULTIPLY');gain.inputs[1].default_value=opacity
    m.node_tree.links.new(mul.outputs[0],gain.inputs[0]);m.node_tree.links.new(gain.outputs[0],p.inputs['Alpha'])
    return m
M['oil']=dirtmat('Old oil residue',(.025,.019,.012),.68,.35)
M['dust']=dirtmat('Settled workshop dust',(.16,.12,.075),.32,.95)
M['tread']=dirtmat('Faded rubber transfers',(.025,.027,.023),.38,.85)
M['rust']=dirtmat('Minor fastener oxidation',(.20,.065,.022),.52,.9)
M['scuff']=dirtmat('Paint edge wear',(.28,.28,.25),.65,.65)
M['scratch']=mat('Fine scratch',(.20,.19,.15),.1,.65)
M['crack']=mat('Hairline crack',(.12,.115,.10),rough=.9)

def patch(name,pos,rx,ry,material,parent=wear,rot=None):
    n=20
    jitter=[random.uniform(.78,1.15) for i in range(n)]
    vs=[(0,0,0)];alphas=[1]
    for radius,alpha in [(.65,.85),(1,0)]:
        for i in range(n):
            a=i*math.tau/n;vs.append((math.cos(a)*rx*jitter[i]*radius,math.sin(a)*ry*jitter[i]*radius,0));alphas.append(alpha)
    fs=[(0,1+i,1+(i+1)%n) for i in range(n)]
    fs +=[(1+i,1+n+i,1+n+(i+1)%n,1+(i+1)%n) for i in range(n)]
    ob=mesh(name,vs,fs,material,parent);ob.location=pos
    if rot:ob.rotation_euler=rot
    ca=ob.data.color_attributes.new(name='WearOpacity',type=enum(bpy.types.Attribute,'data_type','FLOAT_COLOR'),domain=enum(bpy.types.Attribute,'domain','CORNER'))
    for poly in ob.data.polygons:
        for li in poly.loop_indices:ca.data[li].color=(1,1,1,alphas[ob.data.loops[li].vertex_index])
    ob['decal_category']=material
    return ob

# Distinct, restrained marks for each working bay.
for idx in range(4):
    x=(idx-1.5)*4.6
    group=empty('Bay_%02d_Wear'%(idx+1),(x,0,0),wear)
    for k in range(2+idx%2):
        patch('Old oil on dyno deck',(random.uniform(-.5,.5),random.uniform(-.7,.7),.322),random.uniform(.12,.27),random.uniform(.13,.32),'oil',group)
    for k in range(7):
        patch('Small oil drip',(random.uniform(-1.6,1.6),random.uniform(-5.6,-4.1),.004),random.uniform(.012,.045),random.uniform(.018,.05),'oil',group)
    patch('Faint wiped oil stain',(-1.65 if idx%2 else 1.65,random.uniform(.4,2.3),.065),.16,.48,'oil',group)
    # Short interrupted tread traces, only in front of the platforms.
    for side in [-1,1]:
        for k in range(12):
            yy=-6.5+k*.145+idx*.08
            if random.random()<.25:continue
            ob=patch('Faint tire tread',(side*.88+random.uniform(-.015,.015),yy,.004),.14,.045,'tread',group)
            ob.rotation_euler.z=side*.23
    # Chipped safety paint along the entry, not uniformly around the whole border.
    for k in range(6):
        patch('Safety stripe scuff',(random.choice([-1.88,1.88]),random.uniform(-3.8,-2.8),.037),.025,random.uniform(.04,.1),'scuff',group)
    # Toolbox edge rubs and tiny oxidized spots at bottom corners.
    for k in range(9):
        xx=random.choice([-1.27,1.27])+random.uniform(-.015,.015)
        patch('Cabinet edge chip',(xx,6.218,random.uniform(.12,1.2)),random.uniform(.008,.022),random.uniform(.025,.07),'scuff',group,(math.pi/2,0,0))
    for xx in [-1.23,1.23]:patch('Cabinet foot oxidation',(xx,6.214,.10),.035,.04,'rust',group,(math.pi/2,0,0))
    # Fine worktop scratches.
    for k in range(7):
        xx=random.uniform(-1.1,1.1);yy=random.uniform(6.25,6.9)
        ob=box('Workbench scratch',(xx,yy,1.412),(random.uniform(.06,.18),.003,.001),'scratch',group,0);ob.rotation_euler.z=random.uniform(-.5,.5)
    # Dust sits at the base of the wall; walking surfaces remain clear.
    for k in range(3):patch('Back corner dust',(-1.9+k*1.8,7.2,.004),.32,.25,'dust',group)
    # Thin grime along window sills, without darkening the screens.
    for k in range(5):patch('Window sill grime',(-1.5+k*.72,7.30,4.705),.23,.065,'dust',group)
    for xx in [-1.95,1.95]:
        patch('Window frame oxidation',(xx,7.63,4.74),.025,.055,'rust',group,(math.pi/2,0,0))
# Restrained irregular hairline cracks in bare concrete; mesh ribbons lie on the floor.
for start in [(-11,-5.3),(10.9,-3.0),(-3.8,-6.8)]:
    points=[Vector((start[0],start[1],.003))]
    for k in range(5):points.append(points[-1]+Vector((random.uniform(.08,.2),random.uniform(.05,.22),0)))
    vs=[]
    for p in points:vs.extend([tuple(p+Vector((-.003,0,0))),tuple(p+Vector((.003,0,0)))])
    mesh('Concrete hairline',vs,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(len(points)-1)],'crack',wear)
# Low contrast variation in concrete, sharing the original material.
m=M['floor'];p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
noise=m.node_tree.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=.75;noise.inputs['Detail'].default_value=3
tex=m.node_tree.nodes.new('ShaderNodeTexCoord');m.node_tree.links.new(tex.outputs['Object'],noise.inputs['Vector'])
ramp=m.node_tree.nodes.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.15;ramp.color_ramp.elements[0].color=(.205,.198,.18,1)
ramp.color_ramp.elements[1].position=.85;ramp.color_ramp.elements[1].color=(.27,.26,.235,1)
m.node_tree.links.new(noise.outputs['Fac'],ramp.inputs[0]);m.node_tree.links.new(ramp.outputs['Color'],p.inputs['Base Color'])
# A close inspection camera complements the full-room view.
d=bpy.data.cameras.new('Wear detail lens');c=bpy.data.objects.new('Wear detail',d);collection.objects.link(c)
c.location=(.2,-8.5,6.4);c.rotation_euler=(Vector((-2.3,.9,1))-c.location).to_track_quat('-Z','Y').to_euler();d.lens=43
scene['wear_v3']=True
scene.camera=cam
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
p=ROOT/'design_report.json';r=json.loads(p.read_text());r['wear_v3']=True;r['wear_objects']=len(wear.children_recursive);r['objects']=len(scene.objects);r['mesh_triangles']=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in scene.objects if o.type=='MESH');p.write_text(json.dumps(r,indent=2))
print('Subtle editable wear layer saved: '+str(r['wear_objects'])+' objects. Unity decals not yet created.')
# Readability adjustment from close-up review.
for o in scene.objects:
    if o.name.startswith('Old oil on dyno deck'):
        o.scale.x=1.5;o.scale.y=1.5;o.location.z=.326
c.location=(1,-10,8);c.rotation_euler=(Vector((-2.3,-1.8,.5))-c.location).to_track_quat('-Z','Y').to_euler();c.data.lens=40
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
