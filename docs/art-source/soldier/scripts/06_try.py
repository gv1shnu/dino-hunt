import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; from poses import *; from moves import *
R=os.path.dirname(HERE)+'/'; bpy.ops.wm.open_mainfile(filepath=R+'work/rig.blend'); s=bpy.context.scene; rig=Rig(bpy.data.objects['Rig']); bpy.data.objects['SoldierFar'].hide_render=True
rf=prop('rf',rifle(),(.02,.022,.025,1)); ps=prop('ps',pistol(),(.02,.022,.025,1)); eg=prop('eg',egg(),(.6,.53,.4,1)); s.cycles.samples=10
T=dict(aim=(aim(),'r'),up=(aim(35),'r'),down=(aim(-35),'r'),ready=(ready(),'r'),egg=(eggy(),'e'))
for k,(p,w) in T.items():
    P,D,m=rig.set(p); print(k,{a:round(float(b),3) for a,b in m.items() if abs(b)>.001})
    rf.hide_render=w!='r'; ps.hide_render=eg.hide_render=w!='e'; rf.matrix_world=ps.matrix_world=Matrix(gunframe(P,D).tolist()); eg.matrix_world=Matrix(eggframe(P,D).tolist())
    for q,(at,f,o) in dict(a=((0,-.15,.95),(1.6,-2.4,1.7),2.05),b=((0,-.2,1.3),(-2.4,-1.0,1.6),1.0),c=((.1,-.25,1.3),(1.5,-2.4,1.4),.8),d=((0,-.1,1.2),(1.4,1.8,1.6),1.2)).items(): shoot(R+'work/t-%s-%s.png'%(k,q),at,f,ortho=o,res=(560,560))
