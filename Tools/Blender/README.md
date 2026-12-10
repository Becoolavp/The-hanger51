# Hanger 51 Blender pipeline — Step 187 (initial smoke test)

This is an opt-in editor-only bridge. It starts a fresh, background Blender process, generates a fictional mechanical test assembly, exports FBX, imports it into Unity and saves a separate prefab with simple per-part colliders. It does not change the playable scene, the P-51, NPCs, inventory, flight or maintenance scripts.

## First run (Windows)

1. Pull the active development branch using GitHub Desktop. Open the existing Unity project and allow compilation.
2. Open **Hanger 51 > Aircraft Development > Blender Pipeline**.
3. Use **Auto-detect Blender** or **Browse** for blender.exe. For a default Windows install, look under C:\Program Files\Blender Foundation\Blender [version]\blender.exe. Save the executable path; it is local EditorPrefs, not Git-tracked. The optional H51_BLENDER_EXE environment variable is also recognized.
4. In Edit mode click **Generate, Import & Validate Test Assembly**. No separate Python install or Blender add-on is required.
5. Wait for the editor status to show PASS, or inspect the Console and the run folder's blender.log if it fails. Select Imported Prefab, inspect the four independently named meshes, and optionally drag the prefab into a disposable test scene. Do not save changes to the main game scene just for this test.
6. Click **Validate Imported Test Assembly** again. Report the status and any errors. Review the generated files and their Unity .meta files in GitHub Desktop before committing.

## Layout and asset contract

- Tools/Blender/GeneratePipelineTest.py: deterministic smoke-test generator using Blender Python. Do not run it in an interactive Blender session; it clears the disposable background scene.
- Assets/_Project/Editor/H51BlenderPipelineWindow.cs: explicit editor-only runner/importer. No shell invocation or automatic execution on startup.
- Library/H51Blender/<run-id>/: generated editable PipelineTest.blend, FBX, manifest.json and blender.log. Library is already ignored by Git. Keep important source models outside Library in future development; Library can be deleted.
- Assets/_Project/GeneratedAircraft/PipelineTest/: generated PipelineTest.fbx and PipelineTest.prefab, with Unity-generated metadata. This folder is reserved for this smoke test; rerunning overwrites the two named assets. Do not customize these generated test files directly.
- Units: meters, 1 Blender unit = 1 meter; FBX export Y-up / -Z forward; Unity scale is checked using a 1 m cube (tolerance 0.01 m).
- Each mesh uses a stable, unique object name. The four parts are base, housing, removable cap and calibration cube. The cap is a separate mesh, not a functioning maintenance interaction yet.
- Colliders are basic box approximations for this test. Materials are imported using Unity's normal FBX importer, not a production material pipeline.

## Acceptance

- Blender exits successfully and writes a nonempty FBX, a .blend source and a manifest.
- Unity imports a model with all four separately named nonempty meshes.
- The calibration cube measures 1 m along each axis.
- A generated prefab contains all four meshes and colliders.
- Re-running preserves the generated asset paths (Unity keeps existing .meta files); no gameplay scene changes.
- Visually check orientation, material appearance, hierarchy and pivots; automated validation does not certify those or actual aircraft accuracy.

## Scope and next steps

The first version is a smoke test, not a production aircraft importer. After local validation, add a reusable component manifest, source asset storage, per-part pivots/attachment points, material and animation rules, and explicit adapters to the existing maintenance/flight architecture. Do not replace working aircraft or generate a real aircraft until the bridge is verified. Git LFS is not changed here; choose tracking rules and storage policy before committing large binary source or production assets. Keep commercial manual scans out of Git unless redistribution rights are confirmed.

Developed against the repository's Unity 6000.2.6f2 project configuration. Blender/Unity execution and visual validation remain pending on the developer's PC.
