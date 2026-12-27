import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *
R=os.path.dirname(HERE)+'/'
bpy.ops.wm.open_mainfile(filepath=R+'work/clean.blend'); s=bpy.context.scene
for m in bpy.data.materials:
    b=m.node_tree.nodes['Principled BSDF']; [m.node_tree.links.remove(l) for l in list(b.inputs['Metallic'].links)]; b.inputs['Metallic'].default_value=0
h=(.475,0,.93)
for n,f in dict(front=(.475,-1,.93),out=(1.4,0,1.1),inn=(-.3,0,.75),back=(.475,1,.93),low=(.7,-.2,0)).items():
    s.cycles.samples=12; shoot(R+'work/hand-%s.png'%n,h,f,ortho=.3,res=(600,600))
shoot(R+'work/hand-r.png',(-.475,0,.93),(-1.4,0,1.1),ortho=.3,res=(600,600))
