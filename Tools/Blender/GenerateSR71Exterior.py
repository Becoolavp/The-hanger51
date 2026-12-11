"""H51 Step 193A: visual-only SR-71 exterior blockout for a video game.
Overall length/span from Smithsonian museum listing. All other shape stations
are artistic approximations, not aircraft drawings or aerodynamic engineering.
Run in a disposable Blender background session.
"""
import argparse
import json
import math
import sys
from pathlib import Path
import bpy

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    out = Path(args.output_dir).resolve()
    out.mkdir(parents=True, exist_ok=True)
    if not bpy.app.background:
        raise RuntimeError("Use a disposable Blender background process")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    root = bpy.data.objects.new("SR71_VisualAirframe", None)
    scene.collection.objects.link(root)
    parts = []
    def material(name, color, metallic, roughness):
        m = bpy.data.materials.new(name)
        m.diffuse_color = (*color,1)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*color,1)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        return m
    skin = material("Black painted skin",(.055,.062,.067),.35,.52)
    edge = material("Dark control surfaces",(.071,.077,.083),.3,.55)
    glass = material("Opaque canopy placeholder",(.07,.13,.17),.4,.22)
    def mesh(name,vertices,faces,mat,smooth=False):
        data = bpy.data.meshes.new(name+"_Mesh")
        data.from_pydata(vertices,[],faces)
        data.update()
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        obj.parent=root
        data.materials.append(mat)
        # Recalculate normals on all closed meshes before export.
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        if smooth:
            for polygon in data.polygons:
                polygon.use_smooth=len(polygon.vertices)==4
        parts.append({"objectName":name,"materialId":"PaintedBlack" if mat==skin or mat==edge else "CanopyOpaque"})
        return obj
    def loft(name,stations,mat,xcenter=0,segments=48):
        # Y is longitudinal; nose at negative Y. Cross sections are decorative.
        v=[]; f=[]
        for y,rx,rz,cz in stations:
            for i in range(segments):
                a=2*math.pi*i/segments
                v.append((xcenter+rx*math.cos(a),y,cz+rz*math.sin(a)))
        for j in range(len(stations)-1):
            for i in range(segments):
                k=j*segments+i
                n=j*segments+(i+1)%segments
                f.append((k,n,n+segments,k+segments))
        f.append(tuple(reversed(range(segments))))
        f.append(tuple(range((len(stations)-1)*segments,len(stations)*segments)))
        return mesh(name,v,f,mat,True)
    def panel(name,outline,thickness,mat):
        # Closed slab, tapered by authored outline, not a flight airfoil.
        n=len(outline)
        v=[(x,y,z+thickness/2) for x,y,z in outline]+[(x,y,z-thickness/2) for x,y,z in outline]
        f=[tuple(range(n)),tuple(reversed(range(n,2*n)))]
        f += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        return mesh(name,v,f,mat)
    loft("SR71_Fuselage",[
        (-16.365,.025,.025,0),(-15,.30,.22,0),(-12,.72,.52,.05),
        (-9,1.02,.75,.10),(-5,1.12,.88,.08),(0,1.12,.85,0),
        (5,1.03,.78,0),(10,.80,.60,.02),(14,.43,.30,.04),(16.365,.025,.025,.05)],skin)
    for side,s in (("L",-1),("R",1)):
        def mirror(points): return [(s*x,y,z) for x,y,z in points]
        panel("SR71_Chine_"+side,mirror([
            (.05,-16.28,0),(.65,-13.8,.03),(1.50,-9.5,.05),(2.60,-3,.02),
            (3.75,4,0),(2.6,11,0),(.10,15.8,.05)]),.13,skin)
        panel("SR71_Wing_"+side,mirror([
            (.95,-2.8,.02),(3.2,.4,.06),(5.1,2.5,.08),(8.47,7.15,.13),
            (8.47,10.7,.13),(5.4,10.8,.08),(2.5,10.7,.03),(.85,10.8,0)]),.18,skin)
        panel("SR71_Elevon_"+side,mirror([
            (2.6,10.74,.03),(5.3,10.84,.08),(8.43,10.76,.13),
            (8.43,11.5,.13),(5.3,12.25,.08),(2.6,12.3,.03)]),.15,edge)
        loft("SR71_Nacelle_"+side,[
            (-4.6,.65,.63,0),(-3.6,1.12,1.05,0),(-1,1.25,1.18,0),
            (4,1.27,1.20,0),(9,1.22,1.13,0),(12.5,.98,.91,0),(13.7,.72,.68,0)],skin,xcenter=s*4.75)
        # Solid decorative fin slab. No movable mechanism, no internal equipment.
        outline=mirror([(4.7,5.7,.88),(4.7,12.7,.88),(3.7,12.15,3.85),(3.7,8.5,3.85)])
        n=len(outline)
        v=[(x-.08,y,z) for x,y,z in outline]+[(x+.08,y,z) for x,y,z in outline]
        f=[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        mesh("SR71_Fin_"+side,v,f,edge)
    loft("SR71_Canopy_Front",[(-12,.18,.10,.48),(-10.9,.59,.39,.75),
        (-9.6,.65,.43,.82),(-8.7,.24,.10,.78)],glass)
    loft("SR71_Canopy_Rear",[(-8.5,.20,.12,.77),(-7.8,.61,.39,.84),
        (-6.5,.60,.37,.84),(-5.7,.22,.10,.84)],glass)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active=root
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"SR71_Exterior.blend"))
    bpy.ops.export_scene.fbx(filepath=str(out/"SR71_Exterior.fbx"),
        use_selection=True,object_types={"EMPTY","MESH"},axis_forward="-Z",axis_up="Y",
        global_scale=1.0,apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
    if not (out/"SR71_Exterior.fbx").is_file() or (out/"SR71_Exterior.fbx").stat().st_size==0:
        raise RuntimeError("FBX missing")
    (out/"manifest.json").write_text(json.dumps({
        "schema":1,"aircraftId":"sr71.visual.blockout.v1","units":"meters",
        "lengthMeters":32.73,"spanMeters":16.94,
        "geometryAccuracy":"artistic exterior blockout; only overall length and span targeted",
        "source":"https://airandspace.si.edu/collection-objects/lockheed-sr-71-blackbird/nasm_A19920072000",
        "parts":parts},indent=2),encoding="utf-8")
    print("H51_SR71_EXTERIOR_SUCCESS",flush=True)

if __name__=="__main__":
    main()
