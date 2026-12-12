"""Step 193C5B5: parked visual proportion candidate, photograph-inspired SR-71 exterior for visual game use only.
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
    stencil=mat("Stencil paint",(.60,.62,.63),0,.68)
    inner=mat("Decorative recess",(.047,.043,.040),.16,.81)
    accent=mat("Warm metal accent",(.19,.15,.12),.48,.51)
    lamp_red=mat("Red lens",(.36,.025,.025),.12,.24)
    lamp_green=mat("Green lens",(.025,.23,.10),.12,.24)
    panel=mat("Dark hatch",(.056,.062,.067),.08,.70)
    thermal=mat("Subtle skin line",(.065,.070,.075),.10,.72)
    tire=mat("Dark nose rubber",(.045,.047,.049),0,.88)
    silver_tire=mat("Silver-grey main rubber",(.31,.32,.33),.10,.78)
    gear_metal=mat("Gear painted metal",(.47,.49,.50),.38,.46)
    chrome=mat("Bright rod and hubs",(.65,.67,.69),.65,.28)
    bay=mat("Shadowed service cavity",(.083,.087,.09),.1,.78)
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

    def text_patch(name,body,project,material=stencil):
        curve=bpy.data.curves.new(name+"_Font","FONT")
        curve.body=body;curve.align_x="CENTER";curve.align_y="CENTER"
        obj=bpy.data.objects.new(name+"_Temp",curve)
        scene.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        bpy.ops.object.convert(target="MESH")
        obj=bpy.context.object
        data=obj.data
        xs=[v.co.x for v in data.vertices];ys=[v.co.y for v in data.vertices]
        xmin,xmax=min(xs),max(xs);ymin,ymax=min(ys),max(ys)
        vv=[project((v.co.x-xmin)/(xmax-xmin),(v.co.y-ymin)/(ymax-ymin))
            for v in data.vertices]
        ff=[tuple(face.vertices) for face in data.polygons]
        bpy.data.objects.remove(obj,do_unlink=True)
        mesh(name,vv,ff,material,False,False)

    def painted_paths(name, paths, width, project, material):
        # Thin fitted ribbon faces, not cylindrical raised piping. Path points
        # live in an artistic 2D decal domain and are sampled on the skin.
        vv=[]; ff=[]
        for path in paths:
            for a,b in zip(path,path[1:]):
                dx,dy=b[0]-a[0],b[1]-a[1]
                length=math.hypot(dx,dy)
                if length<1e-7:continue
                nx,ny=-dy/length*width/2,dx/length*width/2
                n=max(1,math.ceil(length/.055))
                k=len(vv)
                for j in range(n+1):
                    t=j/n; x=a[0]+t*dx; y=a[1]+t*dy
                    vv.extend((project(x+nx,y+ny),project(x-nx,y-ny)))
                for j in range(n):
                    q=k+j*2;ff.append((q,q+1,q+3,q+2))
        return mesh(name,vv,ff,material,False,False)

    def surface_patch(name, project, material, nx=16,ny=24):
        vv=[project(i/nx,j/ny) for j in range(ny+1) for i in range(nx+1)]
        n=nx+1
        ff=[(j*n+i,j*n+i+1,(j+1)*n+i+1,(j+1)*n+i)
            for j in range(ny) for i in range(nx)]
        return mesh(name,vv,ff,material,False,False)

    # Continuous sculpted central shell: chine edge is part of the section, not
    # a flat slab crossing a separate round tube. Artistic surface stations.
    body=[(-16.365,.012,.012,.012),(-15.8,.40,.10,.08),(-14.6,1.02,.22,.17),
          (-13,1.55,.39,.28),(-11,1.97,.62,.42),(-8,2.32,.80,.53),
          (-4,2.65,.90,.62),(0,2.80,.92,.68),(5,2.63,.86,.64),
          (9,2.10,.70,.49),(12,1.48,.47,.32),(14.5,.79,.23,.17),(16.365,.015,.015,.015)]
    def body_pt(y,a,offset=0):
        w,top,bottom=interp(body,y)
        ca,sa=math.cos(a),math.sin(a)
        # Flatten out toward the chine tips while preserving a rounded spine.
        # A sharper chine and rounded central crown, blended continuously.
        z=(top if sa>=0 else bottom)*math.copysign(abs(sa)**2.35,sa)
        return ((w+offset)*ca,y,z+offset*sa)
    # Generic game-art rectangular trim: partition a polygon by successive
    # halfplanes, retaining only pieces outside the rectangle. Shared cut
    # vertices are welded in the source mesh. Upper skin is never trimmed.
    def trim_rectangle(vertices,face,xmin,xmax,ymin,ymax,cache):
        poly=[tuple(vertices[k]) for k in face]
        if max(q[0] for q in poly)<=xmin or min(q[0] for q in poly)>=xmax or max(q[1] for q in poly)<=ymin or min(q[1] for q in poly)>=ymax:
            return [face]
        def split(points,axis,limit,sign):
            inside=[];outside=[]
            for a,b in zip(points,points[1:]+points[:1]):
                da=(a[axis]-limit)*sign;db=(b[axis]-limit)*sign
                (inside if da>=0 else outside).append(a)
                if (da>=0)!=(db>=0):
                    t=da/(da-db)
                    q=tuple(a[i]+t*(b[i]-a[i]) for i in range(3))
                    inside.append(q);outside.append(q)
            return inside,outside
        result=[]
        def index(q):
            key=tuple(round(t,8) for t in q)
            if key not in cache:
                cache[key]=len(vertices);vertices.append(q)
            return cache[key]
        for axis,limit,sign in ((0,xmin,1),(0,xmax,-1),(1,ymin,1),(1,ymax,-1)):
            if len(poly)<3:break
            poly,outer=split(poly,axis,limit,sign)
            if len(outer)>=3:
                ids=list(dict.fromkeys(index(q) for q in outer))
                if len(ids)>=3:result.append(tuple(ids))
        return result
    # Keep exactly the previous body surface, but detach selected rectangular
    # grid patches as separate hinged visual service panels. These are artistic
    # game access locations, not real SR-71 maintenance access documentation.
    ys=samples(body,150)
    n=96
    bv=[body_pt(y,2*math.pi*i/n) for y in ys for i in range(n)]
    groups={"L":[],"R":[],"Forward_L":[],"Forward_R":[],"NoseBay":[],"MainArt_L":[],"MainArt_R":[]}
    body_count=len(bv)
    body_cache={tuple(round(t,8) for t in q):i for i,q in enumerate(bv)}
    bay_edges={}
    bay_mounts={}
    shell=[]
    for j in range(len(ys)-1):
        y=(ys[j]+ys[j+1])/2
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n
            # Outward winding for the longitudinal ring order.
            face=(a,a+n,b+n,b)
            if -9.95<y<-8.45 and 4<=i<12:
                groups["R"].append(face)
            elif -9.95<y<-8.45 and 36<=i<44:
                groups["L"].append(face)
            elif -13.25<y<-11.55 and 3<=i<11:
                groups["Forward_R"].append(face)
            elif -13.25<y<-11.55 and 37<=i<45:
                groups["Forward_L"].append(face)
            elif -11.65<y<-8.55 and 65<=i<79:
                groups["NoseBay"].append(face)
            elif i>=48:
                pieces=trim_rectangle(bv,face,1.05,3.68,3.25,7.65,body_cache)
                for piece in pieces:
                    shell.extend(trim_rectangle(bv,piece,-3.68,-1.05,3.25,7.65,body_cache))
            else:
                shell.append(face)
    shell.extend([tuple(range(n)),tuple(reversed(range(body_count-n,body_count)))])
    mesh("SR71_Fuselage",bv,shell,skin,True,False)
    def patch_data(vertices,faces):
        used=sorted({k for f in faces for k in f})
        ids={k:i for i,k in enumerate(used)}
        verts=[vertices[k] for k in used]
        fs=[tuple(ids[k] for k in f) for f in faces]
        edges={}
        for f in fs:
            for a,b in zip(f,f[1:]+f[:1]):
                key=tuple(sorted((a,b)))
                edges[key]=edges.get(key,0)+1
        boundary=[key for key,num in edges.items() if num==1]
        if not boundary:raise RuntimeError("Missing opening boundary")
        return verts,fs,boundary
    def recess(name,vertices,faces,depth_direction,roof_fn=None):
        verts,fs,boundary=patch_data(vertices,faces)
        back=[roof_fn(q) if roof_fn else tuple(Vector(q)+Vector(depth_direction)) for q in verts]
        count=len(verts)
        wall=[tuple(reversed(tuple(k+count for k in f))) for f in fs]
        wall += [(a,b,b+count,a+count) for a,b in boundary]
        mesh(name,verts+back,wall,bay,False,False)
        return verts,fs,boundary,back
    def extract_patch(label,faces,depth_direction):
        verts,fs,boundary,back=recess("SR71_Service_Cavity_"+label,bv,faces,depth_direction)
        mesh("SR71_Access_Door_"+label,verts,fs,skin,True,False)
        outward=Vector(depth_direction).normalized()*-.009
        tubes("SR71_Access_Seam_"+label,
              [[tuple(Vector(verts[k])+outward) for k in (a,b)] for a,b in boundary],
              .006,seam)
        # A few decorative structural strips at the back; reserve the center
        # for future gameplay modules instead of inventing actual equipment.
        back_center=sum((Vector(q) for q in back),Vector((0,0,0)))/len(back)
        ymin=min(q[1] for q in back); ymax=max(q[1] for q in back)
        tubes("SR71_Access_Frame_"+label,
              [[(back_center.x,y,back_center.z-.09),(back_center.x,y,back_center.z+.09)]
                for y in (ymin+.14,ymax-.14)],.022,gear_metal)

    def gear_well(label,vertices,faces,depth,roof_fn=None,display_mount=None):
        # Matched doors use exactly the same skin patches as the cutout.
        # Opened poses are artistic display poses, not retraction geometry.
        name="SR71_Service_Cavity_NoseBay" if label=="N" else "SR71_Gear_Bay_"+label
        if not faces:raise RuntimeError("Empty visual gear opening "+label)
        verts,fs,boundary,back=recess(name,vertices,faces,(0,0,depth),roof_fn)
        xmin=min(q[0] for q in verts);xmax=max(q[0] for q in verts)
        ymin=min(q[1] for q in verts);ymax=max(q[1] for q in verts)
        if xmax-xmin<.45 or ymax-ymin<1:
            raise RuntimeError("Visual opening too small: "+label)
        mid=(xmin+xmax)/2
        covered=0
        hinge_paths=[]
        for side,tag in ((-1,"A"),(1,"B")):
            select=[f for f in fs if
                (sum(verts[k][0] for k in f)/len(f)<mid)==(side<0)]
            covered+=len(select)
            dv,df,db=patch_data(verts,select)
            # Reject a disconnected door sheet at source rather than passing
            # several overlapping patches off as a single door object.
            if label!="N":
                adjacency={k:set() for k in range(len(dv))}
                for f in df:
                    for a,b in zip(f,f[1:]+f[:1]):
                        adjacency[a].add(b);adjacency[b].add(a)
                seen={0};todo=[0]
                while todo:
                    for k in adjacency[todo.pop()]-seen:
                        seen.add(k);todo.append(k)
                if len(seen)!=len(dv):
                    raise RuntimeError("Disconnected visual door "+label+tag)
            edge_x=xmin if side<0 else xmax
            # Approximate an edge pivot from actual cut-edge vertices.
            edge_verts=sorted(dv,key=lambda q:abs(q[0]-edge_x))[:max(2,len(dv)//10)]
            z=sum(q[2] for q in edge_verts)/len(edge_verts)
            pivot=Vector((edge_x,(ymin+ymax)/2,z))
            angle=math.radians(-side*82)
            def open_door(q):
                x,y,z=Vector(q)-pivot
                return tuple(pivot+Vector((x*math.cos(angle)+z*math.sin(angle),y,
                    -x*math.sin(angle)+z*math.cos(angle))))
            # Add thickness and a visible inner skin to each matching door.
            count=len(dv)
            # Export the exact closed skin patch. The isolated game preview
            # applies a reversible artistic rotation in Unity.
            vv=list(dv)+[(q[0],q[1],q[2]+.035) for q in dv]
            ff=df+[tuple(reversed(tuple(k+count for k in f))) for f in df]
            ff += [(a,b,b+count,a+count) for a,b in db]
            mesh("SR71_Gear_Door_"+label+"_"+tag,vv,ff,skin,True,True)
            # Fixed decorative knuckles near the authored preview axis.
            # A small hidden mesh records the game-only pivot after FBX import.
            px,py,pz=pivot
            q=.012
            mesh("SR71_Gear_PreviewPivot_"+label+"_"+tag,
                [(px-q,py-q,pz-q),(px+q,py-q,pz-q),(px,py+q,pz-q),
                 (px,py,pz+q),(px-q,py+q,pz+q),(px+q,py+q,pz+q)],
                [(0,1,2),(0,3,1),(0,4,3),(1,3,5),(2,1,5),(2,5,4),(2,4,0),(3,4,5)],
                gear_metal,False,False)
            rim_points=[verts[k] for edge in boundary for k in edge]
            for t in (.16,.50,.84):
                yy=ymin+(ymax-ymin)*t
                anchor=min(rim_points,key=lambda q:abs(q[1]-yy)*3+abs(q[0]-edge_x))
                # Compact interior decorative knuckles, not external bars
                # bridging the gap across the closed outer skin.
                hx,hy,hz=anchor
                hinge_paths.append([(hx,hy-.04,hz+.065),(hx,hy+.04,hz+.065)])
        tubes("SR71_Gear_DoorHinges_"+label,hinge_paths,.016,bay)
        if covered!=len(fs):raise RuntimeError("Door patches do not cover opening "+label)
        # Frame follows the permanent cut boundary; reserve empty volume.
        tubes("SR71_Gear_WellFrame_"+label,
              [[tuple(Vector(verts[k])+Vector((0,0,.045))) for k in (a,b)]
               for a,b in boundary],.012,bay)
        # Generic interior stiffening accents, not actual hardware layout.
        forename="SR71_Gear_WellRibs_"+label
        paths=[]
        for t in (.18,.48,.80):
            y=ymin+(ymax-ymin)*t
            if label!="N" and roof_fn:
                # Follow the curved art roof instead of straight decorative
                # bars crossing two overlapping skin levels.
                path=[]
                for i in range(25):
                    x=xmin+(xmax-xmin)*(.08+.84*i/24)
                    q=roof_fn((x,y,-10))
                    path.append((q[0],q[1],q[2]-.025))
                paths.append(path)
            else:
                rows=sorted(back,key=lambda q:abs(q[1]-y))[:max(4,len(back)//12)]
                if rows:
                    l=min(rows,key=lambda q:q[0]);h=max(rows,key=lambda q:q[0])
                    paths.append([tuple(Vector(l)-Vector((0,0,.025))),tuple(Vector(h)-Vector((0,0,.025)))])
        tubes(forename,paths,.032,gear_metal)
        bay_mounts[label]=display_mount or (mid,(ymin+ymax)/2,max(q[2] for q in back)-.035)
    def original_mount(vertices,faces,depth):
        points=[vertices[k] for k in sorted({k for f in faces for k in f})]
        return ((min(q[0] for q in points)+max(q[0] for q in points))/2,
                (min(q[1] for q in points)+max(q[1] for q in points))/2,
                max(q[2] for q in points)+depth-.035)
    def body_roof(x,y):
        w,_,_=interp(body,y)
        return body_pt(y,math.acos(max(-1,min(1,x/w))))[2]

    extract_patch("L",groups["L"],(.52,0,-.07))
    extract_patch("R",groups["R"],(-.52,0,-.07))
    extract_patch("Forward_L",groups["Forward_L"],(.36,0,-.035))
    extract_patch("Forward_R",groups["Forward_R"],(-.36,0,-.035))
    # Preserve the deployed display gear and outer shell. The roof follows
    # the existing art crown rather than being an arbitrary flat offset.
    gear_well("N",bv,groups["NoseBay"],.64,
        lambda q:(q[0],q[1],max(q[2]+.015,body_roof(q[0],q[1])-.045)),
        original_mount(bv,groups["NoseBay"],.64))
    # Restrained circumferential panel seams, not actual maintenance boundaries.
    # Keep thin lines above the tessellated skin to avoid coplanar flicker.
    # Restrict crossings to the exposed crown rather than intersecting wing roots.
    tubes("SR71_Nose_Seams",[[body_pt(y,.30+(math.pi-.60)*i/96,.018) for i in range(97)]
                           for y in (-13.3,-10.2,-5.2,-.5,4.3,8.5,12.8)] +
          [[body_pt(y,a,.019) for y in [lo+(hi-lo)*i/70 for i in range(71)]]
           for a in (.67,math.pi-.67) for lo,hi in ((-14,-10.2),(-8.2,13))],.005,seam)
    tubes("SR71_Nose_Trim",[[body_pt(y,a,.025) for y in (-12.7,-12.3,-11.8,-11.4)]
                          for a in (.66,math.pi-.66)],.010,red)

    # Decorative markings, not measured maintenance or refueling geometry.
    # Project all paint/hatch faces onto the existing rounded upper shell.
    def crown(x,y,lift=.024):
        w,top,_=interp(body,y)
        a=math.acos(max(-.995,min(.995,x/w)))
        _,_,z=body_pt(y,a)
        return (x,y,z+lift)
    def rectangle(x0,x1,y0,y1):
        return [(x0,y0),(x1,y0),(x1,y1),(x0,y1),(x0,y0)]
    body_trim=[]
    for side in (-1,1):
        body_trim.append([(side*.83,-10.4),(side*1.15,-7.9),(side*1.33,-5.1),
                          (side*1.78,-2.1),(side*1.96,2.3),(side*1.70,5.8),
                          (side*1.13,9.0)])
        body_trim.append([(side*1.33,-5.1),(side*.75,-4.65),(side*.75,-2.15),
                          (side*1.78,-2.1)])
    painted_paths("SR71_Body_Trim",body_trim,.042,lambda x,y:crown(x,y,.032),red)
    # Subtle longitudinal ridges inspired by the visual rhythm of skin panels.
    # Not actual corrugation dimensions, engineering joints or heat simulation.
    thermal_paths=[]
    for side in (-1,1):
        for x in (1.13,1.30,1.47,1.64,1.81):
            thermal_paths.append([(side*x,y) for y in [-3.5+i*9.6/110 for i in range(111)]])
    painted_paths("SR71_Body_Expansion",thermal_paths,.014,
                  lambda x,y:crown(x,y,.021),thermal)

    # Closed painted hatch approximation and visual callout on upper fuselage
    # behind the cockpits. No opening, mating interface or tanker functionality.
    surface_patch("SR71_Refuel_Panel",
        lambda a,b:crown(-.43+.86*a,-3.90+1.00*b,.029),panel)
    painted_paths("SR71_Refuel_Trim",[
        rectangle(-.46,.46,-3.94,-2.86),
        [(-.98,-3.55),(-.58,-3.40),(-.98,-3.25)],
        [( .98,-3.55),( .58,-3.40),( .98,-3.25)],
        [(-.98,-3.40),(-.58,-3.40)],[(.98,-3.40),(.58,-3.40)]],
        .045,lambda x,y:crown(x,y,.048),red)
    text_patch("SR71_Refuel_Stencil","REFUEL",
        lambda a,b:crown(.64-1.28*a,-4.13-.20*b,.043))
    for label,side in (("L",-1),("R",1)):
        # Readable rescue-style text near the canopy shoulder.
        text_patch("SR71_Rescue_Stencil_"+label,"RESCUE",
            lambda a,b:crown(side*(1.14+.25*b),-10.0+1.00*(1-a if side<0 else a),.038))
        painted_paths("SR71_Rescue_Trim_"+label,[
            [(side*1.48,-9.77),(side*.92,-9.77)],
            [(side*1.08,-9.90),(side*.92,-9.77),(side*1.08,-9.64)]],
            .041,lambda x,y:crown(x,y,.035),red)

    # Framed, low-profile tandem canopy surfaces. The tinted faces are distinct
    # from surrounding black fairing; no transparent interior is implied.
    def canopy(label,rows):
        # Each station describes x-halfwidth, base height and ridge height.
        def pos(y,t):
            width,base,peak=interp(rows,y)
            # More angular canopy cross-section; defined center ridge and shoulders.
            a=abs(t)
            factor=1-.34*a if a<=.38 else (1-.34*.38)*(1-a)/.62
            return (width*t,y,base+(peak-base)*factor)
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
            for begin,end,lo,hi in (((.14,.38,.08,.80),(.43,.83,.26,.88)) if label=="Front" else ((.30,.73,.48,.89),)):
                a=rows[0][0]+(rows[-1][0]-rows[0][0])*begin
                b=rows[0][0]+(rows[-1][0]-rows[0][0])*end
                k=len(vv)
                for q in range(9):
                    y=a+(b-a)*q/8
                    for t in (lo,(lo+hi)/2,hi):
                        x,yy,z=pos(y,side*t)
                        vv.append((x+side*.016,yy,z+.030))
                for j in range(8):
                    for i in range(2):
                        z=k+j*3+i
                        face=(z,z+1,z+4,z+3)
                        ff.append(face if side==1 else tuple(reversed(face)))
        mesh("SR71_Canopy_"+label+"_Glass",vv,ff,glass,False,False)
    canopy("Front",[(-12.15,.12,.48,.50),(-11.3,.48,.55,.95),(-10.65,.63,.64,1.28),
                    (-9.55,.64,.69,1.26),(-8.80,.40,.77,.94),(-8.55,.17,.79,.80)])
    canopy("Rear",[(-8.48,.16,.79,.80),(-7.95,.51,.80,1.08),(-7.25,.57,.83,1.16),
                   (-6.55,.51,.85,1.13),(-5.7,.18,.89,.92)])

    for label,s in (("L",-1),("R",1)):
        # Sculpted wing skin. Leading and trailing edges close to a narrow edge
        # instead of a uniformly thick plate. Shape is visual, not flight data.
        wing=[(.82,-6.2,12.8,.02,.36),(2.2,-4.9,12.75,.03,.32),
              (3.8,-1.8,12.55,.05,.29),(5.3,.45,12.42,.07,.24),
              (6.4,2.1,12.23,.08,.18),(7.5,3.85,11.98,.09,.105),
              (8.2,5.1,11.76,.10,.053),(8.47,5.85,11.55,.10,.012)]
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
                # Include BOTH lower cut-edge vertices for a clean vertical
                # hinge closure, skipping only coincident full-chord endpoints.
                k_start=30 if ub<.999999 else 29
                k_end=-1 if ua>.000001 else 0
                rr += [wing_pt(x,ua+(ub-ua)*(1-math.cos(math.pi*k/30))/2,False)
                       for k in range(k_start,k_end,-1)]
                rows.append(rr)
            return rings(name,rows,m)
        # Split the lower wing skin into a genuine visual opening and the
        # original skin. This is a game-art well, not a dimensional reconstruction.
        rows=[]
        for j in range(101):
            x=.82+(8.47-.82)*j/100
            rr=[wing_pt(x,.862*(1-math.cos(math.pi*k/60))/2,True) for k in range(61)]
            rr += [wing_pt(x,.862*(1-math.cos(math.pi*k/60))/2,False) for k in range(60,0,-1)]
            rows.append(rr)
        nv=len(rows[0])
        wv=[q for row in rows for q in row]
        wing_count=len(wv)
        wing_cache={tuple(round(t,8) for t in q):i for i,q in enumerate(wv)}
        wf=[];cut=[];old_cut=[]
        for j in range(len(rows)-1):
            for i in range(nv):
                a=j*nv+i;b=j*nv+(i+1)%nv
                face=(a,b,b+nv,a+nv)
                center=sum((Vector(wv[k]) for k in face),Vector((0,0,0)))/4
                if i>=61 and 2.78<abs(center.x)<3.68 and 3.25<center.y<7.65:
                    old_cut.append(face)
                if i>=61:
                    x0,x1=sorted((s*1.05,s*3.68))
                    wf.extend(trim_rectangle(wv,face,x0,x1,3.25,7.65,wing_cache))
                else:wf.append(face)
        # Ring runs leading-to-trailing on top, then back along bottom.
        # The right-side face order above points inward; mirror swaps winding.
        # End caps follow the same initial inward convention.
        wf.extend([tuple(reversed(range(nv))),tuple(range(wing_count-nv,wing_count))])
        if s>0:
            wf=[tuple(reversed(f)) for f in wf];cut=[tuple(reversed(f)) for f in cut]
        mesh("SR71_Wing_"+label,wv,wf,skin,True,False)
        # A single continuous projected lower art envelope replaces the two
        # overlapping sheets. Each grid column has exactly one lower point.
        original=original_mount(wv,old_cut,.38)
        x0,x1=sorted((s*1.05,s*3.68))
        def lower_art(x,y):
            lead,trail,_,_=interp(wing,abs(x))
            u=max(0,min(1,(y-lead)/(trail-lead)))
            z=wing_pt(abs(x),u,False)[2]
            w,_,_=interp(body,y)
            if abs(x)<w:
                a=2*math.pi-math.acos(max(-1,min(1,x/w)))
                z=min(z,body_pt(y,a)[2])
            return (x,y,z)
        nx,ny=48,80
        combined=[lower_art(x0+(x1-x0)*i/nx,3.25+4.40*j/ny)
                  for j in range(ny+1) for i in range(nx+1)]
        stride=nx+1
        opening=[(j*stride+i,j*stride+i+stride,j*stride+i+stride+1,j*stride+i+1)
                 for j in range(ny) for i in range(nx)]
        def visual_roof(q):
            x,y,z=q
            lead,trail,_,_=interp(wing,abs(x))
            u=max(0,min(1,(y-lead)/(trail-lead)))
            upper=wing_pt(abs(x),u,True)[2]
            w,_,_=interp(body,y)
            if abs(x)<w:upper=max(upper,body_roof(x,y))
            return (x,y,max(z+.015,upper-.045))
        gear_well(label,combined,opening,.38,visual_roof,original)
        wing_shell("SR71_Elevon_Inner_"+label,.84,4.1,.865,.997,edge,30)
        wing_shell("SR71_Elevon_Outer_"+label,5.55,8.47,.865,.997,edge,30)
        # Continuous finish strips beneath the pod and narrow intentional hinge gap.
        wing_shell("SR71_Wing_Fairing_"+label,4.08,5.57,.864,.997,skin,20)
        # Don't run surface seams through the central body or nacelle.
        paths=[]
        for x in (3.0,6.18,7.25,8.0):
            paths.append([wing_pt(x,u,True,.020) for u in [i*.78/60+.05 for i in range(61)]])
        for u in (.34,.65,.84):
            for a,b in ((2.93,3.42),(6.15,8.25)):
                paths.append([wing_pt(a+(b-a)*i/65,u,True,.020) for i in range(66)])
        tubes("SR71_Wing_Seams_"+label,paths,.0045,seam)
        # Subdued no-step style perimeter, fitted to exposed surface.
        tubes("SR71_Wing_Trim_"+label,[
            [wing_pt(x,.78,True,.025) for x in [6.2+i*1.85/60 for i in range(61)]],
            [wing_pt(6.2,u,True,.025) for u in [.52+i*.26/32 for i in range(33)]],
            [wing_pt(8.05,u,True,.025) for u in [.52+i*.26/32 for i in range(33)]]],.009,red)
        # Small fictional stencil, projected onto the upper wing, not a claimed
        # serial-specific livery. Uses Blender's bundled vector font.
        # Orient both top-side markings for a nose-up overhead inspection.
        if label=="R":
            text_patch("SR71_Wing_Stencil_"+label,"USAF",
                       lambda a,b:wing_pt(6.28+1.52*(1-a),.59-.12*b,True,.035))
        else:
            # Simplified subdued star-and-bar inspired decal, not serial-specific.
            vv=[];ff=[]
            def decal(a,b):
                return wing_pt(7.05+.72*a,.54-.075*b,True,.036)
            vv.append(decal(0,0))
            for k in range(10):
                angle=math.pi/2+k*math.pi/5
                radius=.55 if k%2==0 else .24
                vv.append(decal(radius*math.cos(angle),radius*math.sin(angle)))
            ff.extend((0,1+k,1+(k+1)%10) for k in range(10))
            for sign in (-1,1):
                i=len(vv)
                vv.extend(decal(sign*a,b) for a,b in ((.40,-.16),(.99,-.16),(.99,.16),(.40,.16)))
                ff.append((i,i+1,i+2,i+3))
            mesh("SR71_Wing_Stencil_"+label,vv,ff,stencil,False,False)
        text_patch("SR71_Wing_Warning_Stencil_"+label,"NO STEP",
            lambda a,b:wing_pt(6.44+1.36*(a if s<0 else 1-a),.71-.066*b,True,.040))
        # Visual-only fine longitudinal/chordwise line rhythm inside the wing outline.
        wing_exp=[]
        for x in (6.34,6.53,6.72,6.91,7.10,7.29,7.48,7.67,7.86,8.05):
            wing_exp.append([(x,.16+j*.25/30) for j in range(31)])
        # UV-domain u is not a metre; small ribbon width is an art parameter.
        painted_paths("SR71_Wing_Expansion_"+label,wing_exp,.012,
            lambda x,u:wing_pt(x,u,True,.022),thermal)
        # Keep existing red perimeter, add brighter flat red paint on exposed skin.
        painted_paths("SR71_Wing_Red_Trim_"+label,[
            [(6.20,.50),(6.20,.78),(8.08,.78),(8.08,.50),(6.20,.50)],
            [(3.03,.23),(3.03,.76),(3.35,.76)]],
            .026,lambda x,u:wing_pt(x,u,True,.033),red)
        # Small coloured tip lens within the existing span, for exterior inspection only.
        x=8.43
        lead,trail,z,h=interp(wing,x)
        rings("SR71_Tip_Lens_"+label,[[(s*(x+.022*math.cos(2*math.pi*k/20)),
                y,z+.018*math.sin(2*math.pi*k/20)) for k in range(20)]
                for y in (lead+.13,lead+.20,lead+.27)],lamp_red if label=="L" else lamp_green)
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
        # Exterior appearance only: decorative shadow cup with no through-flow,
        # no mechanism and no modeled engine. A deep-looking dark background
        # replaces the previous almost-flush circular face.
        radial("SR71_Exhaust_Rim_"+label,[(13.24,.953),(13.48,.935),(13.69,.912),
                                          (13.77,.875),(13.76,.826),(13.67,.797)],heat)
        radial("SR71_Exhaust_Recess_"+label,[(13.67,.797),(13.39,.775),
                                             (13.04,.753),(12.77,.705)],inner,reverse=True)
        radial("SR71_Exhaust_Shadow_"+label,[(12.73,.705),(12.76,.705)],shadow,True)
        # Concentric ornamental bands on the existing false recess, solely
        # for visible depth cues. No functional nozzle/engine structure.
        tubes("SR71_Exhaust_Decor_Rings_"+label,
            [[(xc+radius*math.cos(2*math.pi*i/128),y,radius*math.sin(2*math.pi*i/128))
                for i in range(129)] for y,radius in ((13.55,.765),(13.24,.735),(12.94,.704))],
            .016,accent)
        # Decorative overlapping-looking outer plates, visibly separated by narrow
        # gaps. Stylised geometry for the game, not an actual nozzle assembly.
        for group,material in (("Petals",heat),("Accent",accent)):
            v=[];f=[]
            for k in range(24):
                if (k%3==0)!=(group=="Accent"):continue
                a=2*math.pi*k/24+.019;b=2*math.pi*(k+1)/24-.019
                start=len(v)
                for y,radius in ((12.95,1.005),(13.23,.976),(13.49,.953),(13.69,.925)):
                    for j in range(7):
                        t=a+(b-a)*j/6
                        r=radius+.008*math.sin(math.pi*j/6)
                        v.append((xc+r*math.cos(t),y,r*math.sin(t)))
                for j in range(3):
                    for i in range(6):
                        q=start+j*7+i;f.append((q,q+7,q+8,q+1))
            mesh("SR71_Exhaust_"+group+"_"+label,v,f,material,True,False)
        radial("SR71_Exhaust_Band_"+label,[(12.83,1.008),(12.90,1.008),
                                            (12.96,1.003)],metal)
        tubes("SR71_Nacelle_Seams_"+label,
              [[(xc+(interp(pod,y)[0]+.020)*math.cos(2*math.pi*i/96),y,
                 (interp(pod,y)[0]+.020)*math.sin(2*math.pi*i/96)) for i in range(97)]
               for y in (-2.6,.3,4.2,8.3,11.7)],.0045,seam)
        # Very shallow long exterior seam accents on the visible nacelle crown.
        tubes("SR71_Nacelle_Expansion_"+label,
            [[(xc+(interp(pod,y)[0]+.018)*math.cos(a),y,
                (interp(pod,y)[0]+.018)*math.sin(a))
              for y in [-2.4+i*13.2/125 for i in range(126)]]
             for a in (.94,1.13,2.01,2.20)],.0035,thermal)
        # Sculpted canted fin with tapered edges and subtle panel seam.
        fin=[(0,4.8,12.95,.17),(0.25,5.8,12.68,.14),(0.60,7.55,12.10,.085),
             (0.91,8.80,11.55,.041),(1,9.02,11.40,.016)]
        def fin_pt(t,u,side=1,off=0):
            le,te,h=interp(fin,t)
            return (s*(4.75-.6431*t+side*(h*math.sin(math.pi*u)**.65+off)),
                    le+(te-le)*u,1.01+2.4*t)
        rings("SR71_Fin_"+label,[
            [fin_pt(t,k/30,1) for k in range(31)]+[fin_pt(t,k/30,-1) for k in range(29,0,-1)]
            for t in [i/48 for i in range(49)]],edge)
        tubes("SR71_Fin_Seam_"+label,[[fin_pt(t,.73,side,.020) for t in [i/40 for i in range(41)]]
                                    for side in (-1,1)],.0045,seam)
        text_patch("SR71_Fin_Stencil_"+label,"U.S. AIR FORCE",
            lambda a,b:fin_pt(.46+.13*b,.24+.54*(1-a if s<0 else a),1,.028))

    # Deployed display gear: separate visual wheel/tire/hub groups, fixed
    # struts, gear doors and dark bay surrounds. Art proportions only.
    # No load-bearing model, retraction geometry or hydraulic mechanism.
    # Visual stance candidate only; not a measured or load-bearing strut configuration.
    ground=-2.23
    def tube_between(name,a,b,r,material):
        av,bv2=Vector(a),Vector(b)
        direction=(bv2-av).normalized()
        u=direction.cross(Vector((1,0,0)))
        if u.length<.001:u=direction.cross(Vector((0,1,0)))
        u.normalize()
        w=direction.cross(u)
        return rings(name,[[tuple(q+r*(u*math.cos(2*math.pi*k/40)+w*math.sin(2*math.pi*k/40)))
            for k in range(40)] for q in (av,bv2)],material)
    def box_mesh(name,center,size,material,angle=0):
        cx,cy,cz=center; sx,sy,sz=[x/2 for x in size]
        vv=[]
        for x,y,z in ((-sx,-sy,-sz),(sx,-sy,-sz),(sx,sy,-sz),(-sx,sy,-sz),
                      (-sx,-sy,sz),(sx,-sy,sz),(sx,sy,sz),(-sx,sy,sz)):
            vv.append((cx+x*math.cos(angle)+z*math.sin(angle),cy+y,
                       cz-x*math.sin(angle)+z*math.cos(angle)))
        return mesh(name,vv,[(0,3,2,1),(4,5,6,7),(0,1,5,4),
                           (1,2,6,5),(2,3,7,6),(3,0,4,7)],material)
    def wheel(label,x,y,r,w,main):
        z=ground+r
        # Rounded visual tire with central hole; no physical tire specification.
        profile=[(-.50,.57),(-.50,.79),(-.44,.91),(-.27,.98),(0,1),
                 (.27,.98),(.44,.91),(.50,.79),(.50,.57),(.30,.54),
                 (-.30,.54),(-.50,.57)]
        rings("SR71_Gear_Tire_"+label,
            [[(x+w*t,y+r*f*math.cos(2*math.pi*k/64),z+r*f*math.sin(2*math.pi*k/64))
              for k in range(64)] for t,f in profile],silver_tire if main else tire,False,True)
        # Closed decorative hub cylinder with stepped faces and separate center cap.
        rings("SR71_Gear_Hub_"+label,
            [[(x+w*t,y+r*f*math.cos(2*math.pi*k/48),z+r*f*math.sin(2*math.pi*k/48))
              for k in range(48)] for t,f in ((-.53,.51),(-.50,.56),(.50,.56),(.53,.51))],
            gear_metal)
        rings("SR71_Gear_Cap_"+label,
            [[(x+w*t,y+r*f*math.cos(2*math.pi*k/40),z+r*f*math.sin(2*math.pi*k/40))
              for k in range(40)] for t,f in ((-.58,.24),(.58,.24))],chrome)
        # Small visual bolt dots on both hub faces, no actual fastener spec.
        vv=[];ff=[]
        for side in (-1,1):
            for k in range(7):
                a=2*math.pi*k/7
                yy=y+r*.39*math.cos(a);zz=z+r*.39*math.sin(a)
                idx=len(vv)
                vv.extend((x+side*w*.542,yy+.018*math.cos(2*math.pi*i/8),
                           zz+.018*math.sin(2*math.pi*i/8)) for i in range(8))
                ff.append(tuple(range(idx,idx+8)))
        mesh("SR71_Gear_HubDetail_"+label,vv,ff,chrome,False,False)
    gear=[("N",.35,.22,[-.15,.15]),("L",.54,.30,[-.34,0,.34]),("R",.54,.30,[-.34,0,.34])]
    for label,radius,width,offsets in gear:
        x,y,top=bay_mounts[label]
        z=ground+radius
        for i,dx in enumerate(offsets):
            wheel(label+str(i+1),x+dx,y,radius,width,label!="N")
        tube_between("SR71_Gear_Upper_"+label,(x,y,top),(x,y,z+.69),.15,gear_metal)
        tube_between("SR71_Gear_Rod_"+label,(x,y,z+.76),(x,y,z+.12),.085,chrome)
        tube_between("SR71_Gear_Axle_"+label,(x+offsets[0]-width*.55,y,z),
                     (x+offsets[-1]+width*.55,y,z),.105,gear_metal)
        # Decorative bands, brace and generic hose silhouette; fixed display,
        # no engineered geometry, load calculation or hydraulic connectivity.
        tube_between("SR71_Gear_Collar_"+label,(x,y,z+.70),(x,y,z+.88),.175,chrome)
        tube_between("SR71_Gear_Brace_"+label,(x,y+.52,top-.08),(x,y,z+.87),.065,gear_metal)
        # Generic visual brake-like assemblies on the main wheels only.
        # Nonfunctional art meshes; the nose gear no longer has a dangling line.
        if label=="N":
            tubes("SR71_Gear_Line_"+label,[[(x+.17,y+.06,top-.15),
                   (x+.20,y+.09,z+1.12),(x+.18,y+.12,z+.83),
                   (x+.12,y+.08,z+.80)]],.021,bay)
        else:
            line_paths=[]
            for i,dx in enumerate(offsets):
                # Separate decorative disc and raised cap behind each wheel.
                bx=x+dx+width*.57
                rings("SR71_Gear_BrakeDisc_"+label+str(i+1),
                    [[(bx+u,y+radius*.48*math.cos(2*math.pi*k/48),
                       z+radius*.48*math.sin(2*math.pi*k/48)) for k in range(48)]
                     for u in (-.027,.027)],chrome)
                box_mesh("SR71_Gear_BrakeCover_"+label+str(i+1),
                         (bx,y+radius*.36,z+radius*.22),(.085,.18,.19),gear_metal)
                # Decorative line terminates at the visible cover, no working circuit.
                line_paths.append([(x+.17,y+.06,top-.15),(x+.20,y+.13,z+1.10),
                    (x+.21,y+.25,z+.66),(bx,y+.29,z+.34),
                    (bx,y+radius*.36,z+radius*.22)])
            tubes("SR71_Gear_Line_"+label,line_paths,.018,bay)
    # Validate names and actual extent before the FBX is produced.
    all_points=[obj.matrix_world @ v.co for obj in root.children if obj.type=="MESH" for v in obj.data.vertices]
    size=[max(v[i] for v in all_points)-min(v[i] for v in all_points) for i in range(3)]
    if abs(size[1]-32.73)>.15 or abs(size[0]-16.94)>.12:
        raise RuntimeError("Unexpected visual extent "+str(size))
    if abs(size[2]-5.64)>.04:
        raise RuntimeError('Unexpected parked visual height '+str(size[2]))
    print('H51 C5B2 visual extent (span, length, parked height): '+str(size),flush=True)
    tires=[obj for obj in root.children if obj.name.startswith("SR71_Gear_Tire_")]
    if len(tires)!=8 or any(abs(min(v.co.z for v in obj.data.vertices)-ground)>.002 for obj in tires):
        raise RuntimeError("Expected eight tire meshes at common display ground plane")
    if len(parts)!=172 or len({p["objectName"] for p in parts})!=len(parts):
        raise RuntimeError("Unexpected visual mesh list")
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active=root
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"SR71_Exterior.blend"))
    bpy.ops.export_scene.fbx(filepath=str(out/"SR71_Exterior.fbx"),use_selection=True,
        object_types={"EMPTY","MESH"},axis_forward="-Z",axis_up="Y",global_scale=1.0,
        apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
    if not (out/"SR71_Exterior.fbx").is_file() or (out/"SR71_Exterior.fbx").stat().st_size==0:
        raise RuntimeError("FBX missing or empty")
    (out/"manifest.json").write_text(json.dumps({"schema":1,"aircraftId":"sr71.visual.grounddisplay.c5b5",
        "units":"meters","lengthMeters":32.73,"spanMeters":16.94,"parkedHeightMeters":size[2],"meshCount":len(parts),
        "accuracy":"C5B2 upper silhouette preserved; continuous projected game-art doors and cavity surfaces; trim boundary and local fit unverified; no functional aircraft mechanisms",
        "references":["https://www.nasa.gov/gallery/sr-71-blackbird/",
            "https://airandspace.si.edu/collection-objects/lockheed-sr-71-blackbird/nasm_A19920072000",
            "https://www.af.mil/News/Photos.aspx?igphoto=2000030912",
            "https://www.airhistory.net/photo/875718/61-7972/17972",
            "https://commons.wikimedia.org/wiki/File:Lockheed_SR-71_Blackbird_being_refueled.jpg"],"parts":parts},indent=2),encoding="utf-8")
    print("H51_SR71_EXTERIOR_SUCCESS",flush=True)

if __name__=="__main__":
    main()
