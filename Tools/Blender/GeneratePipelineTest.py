"""Hanger 51 Blender -> Unity smoke test. Run only in a disposable Blender session."""
import argparse
import json
import sys
from pathlib import Path
import bpy

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = Path(args.output_dir).resolve()
    out.mkdir(parents=True, exist_ok=True)
    # The launcher always passes --factory-startup --background. Do not use this
    # generator from an interactive session containing unsaved work.
    if not bpy.app.background:
        raise RuntimeError("Run this generator in a disposable background Blender process.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = 'METERS'
    root = bpy.data.objects.new("H51_PipelineTest", None)
    scene.collection.objects.link(root)

    def material(name, rgba, metallic, roughness):
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = rgba
        mat.use_nodes = True
        shader = mat.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
        return mat

    steel = material("H51_TestSteel", (0.32, 0.39, 0.48, 1), 0.7, 0.36)
    orange = material("H51_TestOrange", (0.8, 0.24, 0.04, 1), 0.15, 0.45)
    green = material("H51_TestCalibration", (0.08, 0.48, 0.25, 1), 0.0, 0.5)
    parts = []

    def finish(obj, name, mat):
        obj.name = name
        obj.data.name = name + "_Mesh"
        obj.parent = root
        obj.data.materials.append(mat)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        parts.append(name)
        return obj

    def box(name, location, dimensions, mat):
        bpy.ops.mesh.primitive_cube_add(size=1, location=location)
        obj = bpy.context.object
        obj.dimensions = dimensions
        return finish(obj, name, mat)

    def cylinder(name, location, radius, depth, mat):
        bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=radius, depth=depth, location=location)
        return finish(bpy.context.object, name, mat)

    # Fictional generic service assembly; intentionally not real aircraft hardware.
    box("H51_TestBase", (0.5, 0, 0.06), (0.8, 0.6, 0.12), steel)
    cylinder("H51_TestHousing", (0.5, 0, 0.27), 0.20, 0.30, steel)
    cylinder("H51_TestRemovableCap", (0.5, 0, 0.45), 0.23, 0.06, orange)
    box("H51_CalibrationBlock", (-0.65, 0, 0.5), (1, 1, 1), green)
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = root
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "PipelineTest.blend"))
    bpy.ops.export_scene.fbx(filepath=str(out / "PipelineTest.fbx"),
        use_selection=True, object_types={'EMPTY', 'MESH'},
        axis_forward='-Z', axis_up='Y', global_scale=1.0,
        apply_unit_scale=True, bake_anim=False, add_leaf_bones=False)
    if not (out / "PipelineTest.fbx").is_file() or (out / "PipelineTest.fbx").stat().st_size == 0:
        raise RuntimeError("FBX was not written")
    (out / "manifest.json").write_text(json.dumps({
        "schema": 1, "units": "meters", "calibrationCubeMeters": 1.0,
        "parts": parts, "blenderVersion": bpy.app.version_string,
        "purpose": "Fictional pipeline smoke test, not aircraft geometry"
    }, indent=2), encoding="utf-8")
    print("H51_PIPELINE_TEST_SUCCESS", flush=True)

if __name__ == "__main__":
    main()
