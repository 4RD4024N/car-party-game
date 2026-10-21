import bpy, math, ast
s=bpy.context.scene
assert not bpy.data.collections.get('Mall_Details_v07'), 'Detail pass already exists'
C=bpy.data.collections.new('Mall_Details_v07');s.collection.children.link(C);cache={}
for node in ast.parse(open('/Users/barankoca/car-party-game/ArtSource/Parking/enclose_mall_parking.py').read()).body:
 if isinstance(node,ast.FunctionDef) and node.name in ['box','text']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<helpers>','exec'))
white=bpy.data.materials['Paint | ivory'];dark=bpy.data.materials['Rubber | charcoal'];teal=bpy.data.materials['Zone A | signature'];orange=bpy.data.materials['Zone B | signature'];blue=bpy.data.materials['Zone C | signature'];steel=bpy.data.materials['Galvanised steel']
glow=white.copy();glow.name='Lobby | warm lettering';p=next(n for n in glow.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Emission Color'].default_value=(1,.79,.52,1);p.inputs['Emission Strength'].default_value=.8
ob=bpy.data.objects['Mall_Name'];ob.data=ob.data.copy();ob.data.body='MAGAZALAR   /   YEMEK   /   SINEMA';ob.data.size=.27
# Entrance fascia faces the parking hall, below the lintel.
box('Lobby_Fascia',(22.5,22.89,4.62),(7.8,.16,1.05),dark)
text('Lobby_Brand','N O V A',(22.5,22.79,4.57),.65,glow)
text('Lobby_Tagline','AVM   /   ALISVERIS & YASAM',(22.5,22.78,4.29),.17,white)
box('Lobby_FasciaLight',(22.5,22.78,5.07),(7.5,.04,.035),glow)
# Flat graphic posters, mounted to the existing north wall, clear of travel lanes.
for x,title,subtitle,ma in [(12,'YENI SEZON','KESFET  /  KAT 1',orange),(33,'BIR MOLA','KAHVE  /  KAT 2',teal)]:
 box('Lobby_AdFrame',(x,22.68,2.65),(2.4,.14,2.75),dark)
 box('Lobby_AdFace',(x,22.59,2.65),(2.22,.025,2.57),ma)
 text('Lobby_AdTitle',title,(x,22.565,3.45),.27,white)
 text('Lobby_AdFooter',subtitle,(x,22.56,1.65),.15,white)
 # Abstract architectural poster motif with stacked blocks.
 for j,w in enumerate([1.55,1.2,.85]):box('Lobby_AdGraphic',(x,22.55,2.15+j*.32),(w,.02,.19),white)
# Relocate the previously hidden carts from behind the solid north wall into the lobby alcove.
for o in list(s.objects):
 if o.name.startswith(('CartLeg','CartRail','CartWheel','BasketRim','BasketWire','CartHandle')):o.location.x-=16.5
box('Lobby_CartBay_Base',(17.4,25,.315),(3.7,2,.025),teal)
for x in [15.6,19.2]:
 for y in [24.2,25.8]:box('Lobby_CartBay_Post',(x,y,.85),(.065,.065,1.1),steel)
 box('Lobby_CartBay_Rail',(x,25,1.15),(.065,1.65,.065),steel)
text('Lobby_CartBay_Sign','ARABA NOKTASI',(17.4,26.75,2.2),.22,white)
# Warm wall strips make the recessed entrance readable.
for x in [19.65,25.35]:box('Lobby_DoorLight',(x,26.38,2.0),(.045,.055,3.1),glow)
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_144_v07_Details.blend')
print('Entrance fascia, two posters and visible cart alcove saved.')
