"""Step 193B: photograph-inspired SR-71 exterior for visual game use only.
The visible contours are artistic estimates; no functional propulsion geometry,
aircraft drawings, or aerodynamic design data. Run in background Blender.
"""
import argparse
import json
import math
import sys
from pathlib import Path
import bpy
from mathutils import Vector

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--output-dir",required=True)
    args=p.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    out=Path(args.output_dir).resolve()
    out.mkdir(parents=True,exist_ok=True)
    if not bpy.app.background:
        raise RuntimeError("Run in disposable background Blender")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1.0
    root=bpy.data.objects.new("SR71_RefinedVisual",None)
    scene.collection.objects.link(root)
    parts=[]
    def mat(name,color,metal,rough):
        m=bpy.data.materials.new(name)
        m.diffuse_color=(*color,1)
        m.use_nodes=True
        bs=m.node_tree.nodes.get("Principled BSDF")
        bs.inputs["Base Color"].default_value=(*color,1)
        bs.inputs["Metallic"].default_value=metal
        bs.inputs["Roughness"].default_value=rough
        return m
    skin=mat("Skin",(.047,.052,.058),.30,.50)
    edge=mat("Control",(.057,.061,.067),.22,.57)
    glass=mat("Glazing",(.045,.082,.11),.35,.14)
    metal=mat("Rim",(.16,.17,.18),.72,.38)
    heat=mat("Heat tint",(.12,.103,.091),.70,.47)
    shadow=mat("Shadow",(.008,.009,.011),0,.96)
    seam=mat("Seam",(.020,.023,.026),0,.70)
    red=mat("Muted red trim",(.29,.035,.028),0,.66)
    def mesh(name,v,f,m,smooth=False,closed=True):
        data=bpy.data.meshes.new(name+"_Mesh")
        data.from_pydata(v,[],f)
        data.update()
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        obj.parent=root
        data.materials.append(m)
        # A simple metre-based projected UV set for repeatable material texture mapping.
        uv=data.uv_layers.new(name="SurfaceUV")
        for poly in data.polygons:
            n=poly.normal
            axis=max(range(3),key=lambda i:abs(n[i]))
            axes=[i for i in range(3) if i!=axis]
            for idx in poly.loop_indices:
                co=data.vertices[data.loops[idx].vertex_index].co
                uv.data[idx].uv=(co[axes[0]],co[axes[1]])
            poly.use_smooth=smooth and len(poly.vertices)==4
        if closed:
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active=obj
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_all(action="SELECT")
            bpy.ops.mesh.normals_make_consistent(inside=False)
            bpy.ops.object.mode_set(mode="OBJECT")
        parts.append({"objectName":name,"materialId":m.name})
        return obj
    def interp(rows,t):
        if t<=rows[0][0]:return rows[0][1:]
        if t>=rows[-1][0]:return rows[-1][1:]
        j=next(i for i in range(len(rows)-1) if rows[i][0]<=t<=rows[i+1][0])
        a,b=rows[j],rows[j+1]
        u=(t-a[0])/(b[0]-a[0])
        # Shape-preserving cubic Hermite interpolation to avoid station kinks.
        vals=[]
        for k in range(1,len(a)):
            slope=(b[k]-a[k])/(b[0]-a[0])
            prev=(a[k]-rows[j-1][k])/(a[0]-rows[j-1][0]) if j else slope
            nex=(rows[j+2][k]-b[k])/(rows[j+2][0]-b[0]) if j+2<len(rows) else slope
            def tangent(x,y):return 2*x*y/(x+y) if x*y>0 else 0
            ma,mb=tangent(prev,slope),tangent(slope,nex)
            h=b[0]-a[0]
            vals.append((2*u**3-3*u*u+1)*a[k]+(u**3-2*u*u+u)*h*ma+
                        (-2*u**3+3*u*u)*b[k]+(u**3-u*u)*h*mb)
        return vals
    def samples(rows,n):
        return [rows[0][0]+(rows[-1][0]-rows[0][0])*i/n for i in range(n+1)]
    def rings(name,rings,m,cap=True,smooth=True,reverse=False):
        n=len(rings[0]);v=[v for ring in rings for v in ring]
        f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i)
           for j in range(len(rings)-1) for i in range(n)]
        if cap:
            f += [tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))]
        if reverse:
            f=[tuple(reversed(face)) for face in f]
        return mesh(name,v,f,m,smooth,closed=cap)
    def tubes(name,paths,radius,m):
        # Thin surface seam/paint accents. Build batched low-sided tube meshes.
        v=[];f=[]
        for path in paths:
            if len(path)<2:continue
            start=len(v); n=6
            for j,point in enumerate(path):
                a=Vector(path[max(0,j-1)]);b=Vector(path[min(len(path)-1,j+1)])
                tangent=(b-a).normalized()
                ref=Vector((0,0,1)) if abs(tangent.z)<.9 else Vector((1,0,0))
                u=tangent.cross(ref).normalized()
                w=tangent.cross(u).normalized()
                for k in range(n):
                    angle=2*math.pi*k/n
                    v.append(tuple(Vector(point)+radius*(u*math.cos(angle)+w*math.sin(angle))))
            for j in range(len(path)-1):
                for k in range(n):
                    a=start+j*n+k;b=start+j*n+(k+1)%n
                    f.append((a,b,b+n,a+n))
        return mesh(name,v,f,m,False,False)

    # Continuous sculpted central shell: chine edge is part of the section, not
    # a flat slab crossing a separate round tube. Artistic surface stations.
    body=[(-16.365,.012,.012,.012),(-15.7,.30,.12,.10),(-14.6,.78,.27,.22),
          (-13,1.40,.48,.35),(-11,1.85,.68,.48),(-8,2.0,.82,.62),
          (-4,2.05,.92,.72),(0,2.15,.94,.75),(5,2.20,.88,.67),
          (9,1.85,.72,.52),(12,1.25,.48,.34),(14.5,.65,.24,.18),(16.365,.015,.015,.015)]
    def body_pt(y,a,offset=0):
        w,top,bottom=interp(body,y)
        ca,sa=math.cos(a),math.sin(a)
        # Flatten out toward the chine tips while preserving a rounded spine.
        z=(top if sa>=0 else bottom)*math.copysign(abs(sa)**1.55,sa)
        return ((w+offset)*ca,y,z+offset*sa)
    rings("SR71_Fuselage",[[body_pt(y,2*math.pi*i/96) for i in range(96)]
                          for y in samples(body,150)],skin)
    # Restrained circumferential panel seams, not actual maintenance boundaries.
    tubes("SR71_Nose_Seams",[[body_pt(y,.06+math.pi*i/64,.005) for i in range(65)]
                           for y in (-13.3,-10.0,-5.2,-.5,4.3,8.5,12.8)],.008,seam)
    tubes("SR71_Nose_Trim",[[body_pt(y,a,.009) for y in (-12.7,-12.3,-11.8,-11.4)]
                          for a in (.66,math.pi-.66)],.013,red)

    # Framed, low-profile tandem canopy surfaces. The tinted faces are distinct
    # from surrounding black fairing; no transparent interior is implied.
    def canopy(label,rows):
        # Each station describes x-halfwidth, base height and ridge height.
        def pos(y,t):
            width,base,peak=interp(rows,y)
            return (width*t,y,base+(peak-base)*(1-abs(t)**1.5))
        grid=[-1,-.72,-.38,0,.38,.72,1]
        ys=samples(rows,36)
        v=[pos(y,t) for y in ys for t in grid]
        n=len(grid)
        f=[(j*n+i,j*n+i+1,(j+1)*n+i+1,(j+1)*n+i) for j in range(len(ys)-1) for i in range(n-1)]
        # Close underside with narrow skirt and end faces.
        off=len(v)
        v += [(x,y,z-.07) for x,y,z in v]
        f += [tuple(reversed(tuple(k+off for k in face))) for face in f[:]]
        for j in range(len(ys)-1):
            for k in (0,n-1):
                a=j*n+k;b=(j+1)*n+k
                f.append((a,b,b+off,a+off))
        for j in (0,len(ys)-1):
            for k in range(n-1):
                a=j*n+k;b=a+1
                f.append((a,b,b+off,a+off))
        mesh("SR71_Canopy_"+label+"_Frame",v,f,skin)
        # Inset angular window patches on both sides with black perimeter bars.
        vv=[];ff=[]
        for side in (-1,1):
            for begin,end,lo,hi in ((.18,.40,.16,.76),(.45,.82,.22,.79)):
                a=rows[0][0]+(rows[-1][0]-rows[0][0])*begin
                b=rows[0][0]+(rows[-1][0]-rows[0][0])*end
                k=len(vv)
                for q in range(9):
                    y=a+(b-a)*q/8
                    for t in (lo,(lo+hi)/2,hi):
                        x,yy,z=pos(y,side*t)
                        vv.append((x+side*.012,yy,z+.018))
                for j in range(8):
                    for i in range(2):
                        z=k+j*3+i
                        face=(z,z+1,z+4,z+3)
                        ff.append(face if side==1 else tuple(reversed(face)))
        mesh("SR71_Canopy_"+label+"_Glass",vv,ff,glass,False,False)
    canopy("Front",[(-12.15,.10,.47,.49),(-11.1,.55,.58,1.02),(-10.3,.63,.62,1.19),
                    (-9.4,.59,.68,1.16),(-8.8,.20,.76,.79)])
    canopy("Rear",[(-8.65,.14,.76,.79),(-8.0,.55,.77,1.12),(-7.0,.55,.80,1.13),
                   (-6.25,.42,.82,.99),(-5.6,.10,.86,.87)])

    for label,s in (("L",-1),("R",1)):
        # Sculpted wing skin. Leading and trailing edges close to a narrow edge
        # instead of a uniformly thick plate. Shape is visual, not flight data.
        wing=[(.82,-4.6,12.0,.02,.41),(2.2,-3.6,11.9,.03,.35),
              (3.8,-.6,11.9,.05,.32),(5.3,1.2,11.8,.07,.27),
              (6.4,2.8,11.65,.08,.20),(7.5,4.65,11.35,.09,.12),
              (8.2,5.95,10.85,.10,.065),(8.47,6.9,10.0,.10,.018)]
        def wing_pt(x,u,top=True,offset=0):
            lead,trail,z,h=interp(wing,x)
            thickness=h*(math.sin(math.pi*max(0,min(1,u)))**.70)
            return (s*x,lead+(trail-lead)*u,z+(1 if top else -1)*thickness+offset)
        # Main wing ends at .86 chord; separately named inner/outer control skins.
        def wing_shell(name,xa,xb,ua,ub,m,n=50):
            rows=[]
            for j in range(n+1):
                x=xa+(xb-xa)*j/n
                # Thin gap at control boundaries, rounded outer cross-section.
                rr=[wing_pt(x,ua+(ub-ua)*(1-math.cos(math.pi*k/30))/2,True) for k in range(31)]
                rr += [wing_pt(x,ua+(ub-ua)*(1-math.cos(math.pi*k/30))/2,False) for k in range(29,0,-1)]
                rows.append(rr)
            return rings(name,rows,m)
        wing_shell("SR71_Wing_"+label,.82,8.47,0,.862,skin)
        wing_shell("SR71_Elevon_Inner_"+label,.84,4.1,.866,.997,edge,30)
        wing_shell("SR71_Elevon_Outer_"+label,5.55,8.47,.866,.997,edge,30)
        # seam and restrained red outline accents follow the modeled skin.
        paths=[]
        for x in (2.2,3.1,6.1,7.25,8.0):
            paths.append([wing_pt(x,u,True,.006) for u in [i*.83/36+.02 for i in range(37)]])
        for u in (.32,.64,.84):
            paths.append([wing_pt(x,u,True,.006) for x in [1.2+i*7.1/55 for i in range(56)]])
        tubes("SR71_Wing_Seams_"+label,paths,.007,seam)
        tubes("SR71_Wing_Trim_"+label,[
            [wing_pt(2.15,u,True,.012) for u in [.18+i*.60/36 for i in range(37)]],
            [wing_pt(x,.78,True,.012) for x in [2.15+i*1.5/28 for i in range(29)]]],.012,red)
        # Decorative nacelle silhouette and shallow visual recesses. These are
        # not a modeled engine, duct or functional inlet/exhaust mechanism.
        xc=s*4.75
        pod=[(-3.8,1.00),(-3.6,1.06),(-2.8,1.15),(-1,1.24),(2,1.29),
             (5,1.28),(8,1.23),(10.5,1.14),(12.6,1.01),(13.45,.91)]
        def circle(y,r,n=96):
            return [(xc+r*math.cos(2*math.pi*k/n),y,r*math.sin(2*math.pi*k/n)) for k in range(n)]
        def radial(name,profile,m,cap=False,reverse=True):
            # With this X/Z ring order, increasing Y needs reversed winding
            # for outward-facing normals; the forward return lip runs backward.
            return rings(name,[circle(y,r) for y,r in profile],m,cap,reverse=reverse)
        radial("SR71_Nacelle_"+label,[(y,interp(pod,y)[0]) for y in samples(pod,108)],skin)
        # Return lip normals are defined by the ordered loop; render both sides
        # in the Unity visual material for the thin decorative recess surfaces.
        radial("SR71_Inlet_Lip_"+label,[(-3.61,1.065),(-3.82,1.015),(-3.87,.96),
                                        (-3.82,.89),(-3.58,.86),(-3.39,.86)],metal,reverse=False)
        radial("SR71_Inlet_Cone_"+label,[(-5.35,.012),(-5.1,.16),(-4.62,.40),(-4.0,.66),
                                         (-3.43,.75)],skin,True)
        radial("SR71_Inlet_Shadow_"+label,[(-3.38,.87),(-3.36,.86)],shadow,True)
        radial("SR71_Exhaust_Rim_"+label,[(13.25,.94),(13.5,.92),(13.72,.89),
                                          (13.78,.85),(13.73,.79),(13.48,.78)],heat)
        radial("SR71_Exhaust_Shadow_"+label,[(13.40,.79),(13.42,.79)],shadow,True)
        # Short exterior heat-toned strips suggest segmented nozzle appearance.
        # No interior details or real mechanism.
        v=[];f=[]
        for k in range(20):
            a=2*math.pi*k/20+.012;b=2*math.pi*(k+1)/20-.012
            start=len(v)
            for y,r in ((12.95,.97),(13.38,.93),(13.70,.895)):
                for j in range(5):
                    t=a+(b-a)*j/4
                    v.append((xc+r*math.cos(t),y,r*math.sin(t)))
            for j in range(2):
                for i in range(4):
                    q=start+j*5+i;f.append((q,q+5,q+6,q+1))
        mesh("SR71_Exhaust_Petals_"+label,v,f,heat,True,False)
        tubes("SR71_Nacelle_Seams_"+label,
              [[(xc+(interp(pod,y)[0]+.006)*math.cos(2*math.pi*i/96),y,
                 (interp(pod,y)[0]+.006)*math.sin(2*math.pi*i/96)) for i in range(97)]
               for y in (-2.6,.3,4.2,8.3,11.7)],.009,seam)
        # Sculpted canted fin with tapered edges and subtle panel seam.
        fin=[(0,4.8,12.95,.17),(0.25,5.7,12.80,.14),(0.60,7.2,12.28,.085),
             (0.91,8.35,11.80,.045),(1,8.62,11.55,.016)]
        def fin_pt(t,u,side=1,off=0):
            le,te,h=interp(fin,t)
            return (s*(4.75-1.05*t+side*(h*math.sin(math.pi*u)**.65+off)),
                    le+(te-le)*u,1.01+3.0*t)
        rings("SR71_Fin_"+label,[
            [fin_pt(t,k/30,1) for k in range(31)]+[fin_pt(t,k/30,-1) for k in range(29,0,-1)]
            for t in [i/48 for i in range(49)]],edge)
        tubes("SR71_Fin_Seam_"+label,[[fin_pt(t,.73,side,.007) for t in [i/40 for i in range(41)]]
                                    for side in (-1,1)],.008,seam)

    # Validate names and actual extent before the FBX is produced.
    all_points=[obj.matrix_world @ v.co for obj in root.children if obj.type=="MESH" for v in obj.data.vertices]
    size=[max(v[i] for v in all_points)-min(v[i] for v in all_points) for i in range(3)]
    if abs(size[1]-32.73)>.15 or abs(size[0]-16.94)>.12:
        raise RuntimeError("Unexpected visual extent "+str(size))
    if len(parts)!=37 or len({p["objectName"] for p in parts})!=len(parts):
        raise RuntimeError("Unexpected visual mesh list")
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active=root
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"SR71_Exterior.blend"))
    bpy.ops.export_scene.fbx(filepath=str(out/"SR71_Exterior.fbx"),use_selection=True,
        object_types={"EMPTY","MESH"},axis_forward="-Z",axis_up="Y",global_scale=1.0,
        apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
    if not (out/"SR71_Exterior.fbx").is_file() or (out/"SR71_Exterior.fbx").stat().st_size==0:
        raise RuntimeError("FBX missing or empty")
    (out/"manifest.json").write_text(json.dumps({"schema":1,"aircraftId":"sr71.visual.refinement.v2",
        "units":"meters","lengthMeters":32.73,"spanMeters":16.94,"meshCount":len(parts),
        "accuracy":"Photo-inspired visual estimates only; no functional internals",
        "references":["https://www.nasa.gov/gallery/sr-71-blackbird/",
            "https://airandspace.si.edu/collection-objects/lockheed-sr-71-blackbird/nasm_A19920072000",
            "https://www.af.mil/News/Photos.aspx?igphoto=2000030912"],"parts":parts},indent=2),encoding="utf-8")
    print("H51_SR71_EXTERIOR_SUCCESS",flush=True)

if __name__=="__main__":
    main()
