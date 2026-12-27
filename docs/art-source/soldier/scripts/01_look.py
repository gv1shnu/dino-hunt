import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *
R=os.path.dirname(HERE)+'/'
s=scene(); bpy.ops.import_scene.gltf(filepath=R+'soldier-original.glb')
o=[x for x in s.objects if x.type=='MESH'][0]; print(o.name,len(o.data.vertices),len(o.data.polygons),o.dimensions,o.matrix_world.to_translation())
for i in bpy.data.images: print(i.name,i.size[:])
for m in bpy.data.materials: 
    b=m.node_tree.nodes['Principled BSDF']; [m.node_tree.links.remove(l) for l in list(b.inputs['Metallic'].links)]; b.inputs['Metallic'].default_value=0
for n,f in dict(front=(0,-3,0),back=(0,3,0),left=(3,0,0),q=(1.8,-2.2,.6)).items(): shoot(R+'work/orig-%s.png'%n,(0,0,0),f,ortho=1.08)
shoot(R+'work/orig-face.png',(0,0,.4),(.15,-1,.42),ortho=.3,res=(900,900))
