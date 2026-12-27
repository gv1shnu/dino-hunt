import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; import bmesh, numpy as np
R=os.path.dirname(HERE)+'/'
s=scene(); bpy.ops.import_scene.gltf(filepath=R+'soldier-original.glb'); o=[x for x in s.objects if x.type=='MESH'][0]; o.name='High'
bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM'); bpy.ops.object.transform_apply()
bm=bmesh.new(); bm.from_mesh(o.data); n0=len(bm.verts); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); print('verts',n0,'->',len(bm.verts))
bm.verts.ensure_lookup_table(); seen=set(); parts=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); c=[]
    while st:
        q=st.pop(); c.append(q)
        for e in q.link_edges:
            w=e.other_vert(q)
            if w not in seen: seen.add(w); st.append(w)
    parts.append(c)
parts.sort(key=len,reverse=True); print('pieces',len(parts),[len(p) for p in parts[:30]])
for p in parts[1:40]:
    co=np.array([v.co for v in p]); print(len(p),co.min(0).round(3),co.max(0).round(3))
kill=[v for p in parts if len(p)<40 for v in p]; bmesh.ops.delete(bm,geom=kill,context='VERTS'); 
k=1.8/ (max(v.co.z for v in bm.verts)-min(v.co.z for v in bm.verts)); lo=min(v.co.z for v in bm.verts)
for v in bm.verts: v.co=Vector((v.co.x*k,v.co.y*k,(v.co.z-lo)*k))
bm.to_mesh(o.data); bm.free(); print('scale',k,'removed',len(kill),'left',len(o.data.vertices),len(o.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=R+'work/clean.blend')
V=np.array([v.co for v in o.data.vertices])
def sl(name,m): 
    q=V[m]
    if len(q): print(name,len(q),'x',q[:,0].min().round(3),q[:,0].max().round(3),'y',q[:,1].min().round(3),q[:,1].max().round(3),'mid',((q.min(0)+q.max(0))/2).round(3))
for z in np.arange(.02,1.8,.06):
    a=abs(V[:,2]-z)<.012
    if z<.84: sl('legL z%.2f'%z,a&(V[:,0]>0)&(V[:,0]<.33)); 
    else: sl('trunk z%.2f'%z,a&(abs(V[:,0])<.2))
for x in np.arange(.2,.53,.03): sl('armL x%.2f'%x,(abs(V[:,0]-x)<.01)&(V[:,2]>.8+0*x)&(V[:,2]>1.55-1.7*(x-.05)-.25)); sl('armR x%.2f'%x,(abs(V[:,0]+x)<.01)&(V[:,2]>.8)&(V[:,2]>1.55-1.7*(x-.05)-.25))
