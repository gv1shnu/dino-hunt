from skel import *; import bpy, bmesh
from mathutils import Matrix, Vector
def M4(R_,p): m=np.eye(4); m[:3,:3]=R_; m[:3,3]=p; return m
class Rig:
    def __init__(s,rig):
        s.rig=rig; s.rest={b:np.array(rig.data.bones[b].matrix_local) for b in ORDER}
        for b in rig.pose.bones: b.rotation_mode='QUATERNION'
    def basis(s,P,D):
        out={}; pose={}
        for b in ORDER:
            pose[b]=M4(D[b]@s.rest[b][:3,:3],P[b]); par=L[b][2]
            base=s.rest[b] if par is None else pose[par]@np.linalg.inv(s.rest[par])@s.rest[b]; out[b]=np.linalg.inv(base)@pose[b]
        return out
    def set(s,p):
        P,D,miss=solve(p)
        for b,m in s.basis(P,D).items(): s.rig.pose.bones[b].matrix_basis=Matrix(m.tolist())
        bpy.context.view_layer.update(); return P,D,miss
def slab(bm,out,half,mi):
    a=[bm.verts.new((x,-half,y)) for x,y in out]; b=[bm.verts.new((x,half,y)) for x,y in out]; f=[bm.faces.new(a),bm.faces.new(b[::-1])]+[bm.faces.new((a[i],b[i],b[(i+1)%len(a)],a[(i+1)%len(a)])) for i in range(len(a))]
def rifle():
    bm=bmesh.new(); pr=lambda *q:[(q[i],q[i+1]) for i in range(0,len(q),2)]
    slab(bm,pr(-.14,.037,.16,.037,.16,.08,.145,.094,-.125,.094,-.14,.08),.0205,0); slab(bm,pr(-.13,0,.03,-.004,.03,.034,-.14,.034),.0175,0); slab(bm,pr(.026,-.048,.104,-.048,.114,.034,.026,.034),.019,0); slab(bm,pr(-.098,-.112,-.052,-.118,-.014,.002,-.07,.002),.0155,0)
    slab(bm,pr(.16,.035,.42,.036,.42,.089,.16,.09),.030,0); slab(bm,pr(.42,.054,.612,.054,.612,.07,.42,.07),.009,0); slab(bm,pr(-.03,.105,.034,.105,.034,.155,-.03,.155),.019,0); slab(bm,pr(-.36,-.058,-.336,-.062,-.205,.026,-.205,.078,-.36,.084),.0175,0); slab(bm,pr(-.3,.047,-.14,.047,-.14,.077,-.3,.077),.0155,0); slab(bm,pr(.034,-.03,.098,-.03,.125,-.2,.06,-.215),.0125,0)
    return bm
def pistol():
    bm=bmesh.new(); pr=lambda *q:[(q[i],q[i+1]) for i in range(0,len(q),2)]
    slab(bm,pr(-.098,-.108,-.052,-.114,-.012,.004,-.074,.004),.0145,0); slab(bm,pr(-.074,.002,.108,.006,.116,.052,-.082,.05),.0135,0); return bm
def egg():
    bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=24,v_segments=16,radius=1); [setattr(v,'co',Vector((v.co.x*.11,v.co.y*.11,v.co.z*.154))) for v in bm.verts]; return bm
def prop(name,bm,color):
    me=bpy.data.meshes.new(name); bm.to_mesh(me); o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o); m=bpy.data.materials.new(name); m.use_nodes=True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=color; me.materials.append(m); return o
def gunframe(P,D): # x forward, z up, y = left
    O=P['Gun']; f=n(P['GunMuzzle']-O); u=n(P['GunUp']-O); return M4(np.stack([f,np.cross(u,f),u],1),O)
def eggframe(P,D):
    O=P['Egg']; u=n(P['EggUp']-O); f=n(P['EggFront']-O); return M4(np.stack([f,np.cross(u,f),u],1),O)
