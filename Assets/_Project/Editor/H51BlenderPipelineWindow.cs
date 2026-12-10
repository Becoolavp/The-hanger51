using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hanger51.EditorTools
{
    // Explicitly launched smoke test. No automatic work on startup or scene changes.
    public sealed class H51BlenderPipelineWindow : EditorWindow
    {
        private const string PrefKey = "Hanger51.Blender.Executable";
        private const string Output = "Assets/_Project/GeneratedAircraft/PipelineTest";
        private const string ModelPath = Output + "/PipelineTest.fbx";
        private const string PrefabPath = Output + "/PipelineTest.prefab";
        private const string Script = "Tools/Blender/GeneratePipelineTest.py";
        private static readonly string[] Parts = { "H51_TestBase", "H51_TestHousing",
            "H51_TestRemovableCap", "H51_CalibrationBlock" };
        private static readonly StringBuilder Log = new StringBuilder();
        private static Process process;
        private static string runFolder;
        private static double startTime;
        private static string status = "Ready. Set Blender path, then run the smoke test.";
        private string blenderPath;
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [MenuItem("Hanger 51/Aircraft Development/Blender Pipeline")]
        private static void Open() => GetWindow<H51BlenderPipelineWindow>("Blender Pipeline");

        private void OnEnable()
        {
            blenderPath = EditorPrefs.GetString(PrefKey, "");
            if (!File.Exists(blenderPath))
                blenderPath = Detect();
        }

        private static string Detect()
        {
            var env = Environment.GetEnvironmentVariable("H51_BLENDER_EXE");
            if (File.Exists(env)) return env;
            try
            {
                string root = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.ProgramFiles), "Blender Foundation");
                if (Directory.Exists(root))
                    return Directory.GetDirectories(root).OrderByDescending(p => p)
                        .Select(p => Path.Combine(p, "blender.exe")).FirstOrDefault(File.Exists) ?? "";
            }
            catch (Exception e) { Debug.LogWarning("H51 Blender discovery: " + e.Message); }
            return "";
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Hanger 51 / Blender Pipeline", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates a fictional test assembly in a dedicated generated folder. " +
                "Does not change the current scene or existing aircraft. Re-running replaces only the test FBX and prefab.",
                MessageType.Info);
            using (new EditorGUI.DisabledScope(process != null))
            {
                EditorGUILayout.BeginHorizontal();
                blenderPath = EditorGUILayout.TextField("Blender executable", blenderPath ?? "");
                if (GUILayout.Button("Browse", GUILayout.Width(70)))
                {
                    var selected = EditorUtility.OpenFilePanel("Select blender.exe", "", "exe");
                    if (!string.IsNullOrEmpty(selected)) blenderPath = selected;
                }
                EditorGUILayout.EndHorizontal();
                if (GUILayout.Button("Auto-detect Blender")) blenderPath = Detect();
                if (GUILayout.Button("Save executable path"))
                    EditorPrefs.SetString(PrefKey, CleanPath(blenderPath));
                using (new EditorGUI.DisabledScope(!File.Exists(CleanPath(blenderPath)) ||
                    EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                {
                    if (GUILayout.Button("Generate, Import & Validate Test Assembly"))
                    {
                        blenderPath = CleanPath(blenderPath);
                        EditorPrefs.SetString(PrefKey, blenderPath);
                        Start(blenderPath);
                    }
                }
                if (GUILayout.Button("Validate Imported Test Assembly"))
                    ValidateExisting();
            }
            if (process != null && GUILayout.Button("Cancel Blender Run")) Stop("Cancelled.", true);
            EditorGUILayout.HelpBox(status, MessageType.None);
            if (Directory.Exists(runFolder) && GUILayout.Button("Open Blender Source / Run Folder"))
                EditorUtility.RevealInFinder(runFolder);
            if (GUILayout.Button("Select Imported Prefab"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (asset != null) { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
                else Debug.LogWarning("Generate the test prefab first.");
            }
            if (process != null) Repaint();
        }

        private static string CleanPath(string value) => (value ?? "").Trim().Trim('"');
        private static string Quote(string value) => "\"" + value + "\"";

        private static void Append(string line)
        {
            if (line == null) return;
            lock (Log)
            {
                if (Log.Length < 60000) Log.AppendLine(line);
            }
        }

        private static void Start(string executable)
        {
            try
            {
                string script = Path.Combine(ProjectRoot, Script);
                if (!File.Exists(script)) throw new FileNotFoundException("Blender generator missing", script);
                runFolder = Path.Combine(ProjectRoot, "Library", "H51Blender", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(runFolder);
                lock (Log) Log.Clear();
                var info = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = "--background --factory-startup --python-exit-code 1 --python " +
                        Quote(script) + " -- --output-dir " + Quote(runFolder),
                    WorkingDirectory = ProjectRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                process = new Process { StartInfo = info };
                process.OutputDataReceived += (_, e) => Append(e.Data);
                process.ErrorDataReceived += (_, e) => Append(e.Data);
                if (!process.Start()) throw new InvalidOperationException("Blender did not start.");
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                startTime = EditorApplication.timeSinceStartup;
                status = "Blender is generating the test assembly...";
                EditorApplication.update += Poll;
                AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
                EditorApplication.quitting += BeforeReload;
            }
            catch (Exception e) { Stop("Could not start Blender: " + e.Message, true); }
        }

        private static void Poll()
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited)
                {
                    if (EditorApplication.timeSinceStartup - startTime > 180)
                        Stop("Blender timed out after 180 seconds.", true);
                    return;
                }
                process.WaitForExit(); // flush asynchronous stdout/stderr after process exit
                int exit = process.ExitCode;
                string stdout;
                lock (Log) stdout = Log.ToString();
                File.WriteAllText(Path.Combine(runFolder, "blender.log"), stdout);
                if (exit != 0 || !stdout.Contains("H51_PIPELINE_TEST_SUCCESS"))
                    throw new InvalidOperationException("Blender failed (exit " + exit + "). See blender.log in the run folder.");
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    throw new InvalidOperationException("Exited Blender successfully, but Unity is busy. Return to Edit mode and rerun.");
                ImportAndValidate();
                Stop("PASS: generated, imported and validated test assembly. Select the prefab to inspect it.", false);
            }
            catch (Exception e) { Stop("FAIL: " + e.Message, true); }
        }

        private static void BeforeReload() => Stop("Stopped for Unity reload or shutdown.", true);

        private static void Stop(string message, bool failed)
        {
            EditorApplication.update -= Poll;
            AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
            EditorApplication.quitting -= BeforeReload;
            if (process != null)
            {
                try { if (!process.HasExited) process.Kill(); }
                catch (Exception e) { Append(e.Message); }
                process.Dispose();
                process = null;
            }
            status = message;
            string stdout;
            lock (Log) stdout = Log.ToString();
            try
            {
                if (Directory.Exists(runFolder))
                    File.WriteAllText(Path.Combine(runFolder, "blender.log"), stdout);
            }
            catch (Exception e) { Debug.LogWarning("H51 Blender log: " + e.Message); }
            if (failed) Debug.LogError("H51 Blender Pipeline: " + message + "\n" + stdout);
            else Debug.Log("H51 Blender Pipeline: " + message);
            foreach (var window in Resources.FindObjectsOfTypeAll<H51BlenderPipelineWindow>())
                window.Repaint();
        }

        private static void ImportAndValidate()
        {
            string source = Path.Combine(runFolder, "PipelineTest.fbx");
            if (!File.Exists(source) || new FileInfo(source).Length == 0 ||
                !File.Exists(Path.Combine(runFolder, "manifest.json")) ||
                !File.Exists(Path.Combine(runFolder, "PipelineTest.blend")))
                throw new InvalidOperationException("Generator did not produce the required files.");
            Directory.CreateDirectory(Path.Combine(ProjectRoot, Output));
            File.Copy(source, Path.Combine(ProjectRoot, ModelPath), true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Unity did not recognize the FBX.");
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            ValidateModel(model, false);
            // A preview scene avoids modifying the open gameplay scene.
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = PrefabUtility.InstantiatePrefab(model, preview) as GameObject;
                if (instance == null) throw new InvalidOperationException("Could not instantiate the imported model.");
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                instance.name = "H51_PipelineTest";
                foreach (var part in Parts)
                {
                    var target = FindPart(instance, part);
                    var mesh = target.GetComponent<MeshFilter>().sharedMesh;
                    var collider = target.gameObject.AddComponent<BoxCollider>();
                    collider.center = mesh.bounds.center;
                    collider.size = mesh.bounds.size;
                }
                if (PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath) == null)
                    throw new InvalidOperationException("Prefab could not be saved.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
            ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), true);
        }

        private static Transform FindPart(GameObject model, string name)
        {
            var matches = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("Expected one independent object named " + name);
            var mesh = matches[0].GetComponent<MeshFilter>();
            if (mesh == null || mesh.sharedMesh == null || mesh.sharedMesh.vertexCount == 0)
                throw new InvalidOperationException("No mesh on " + name);
            return matches[0];
        }

        private static void ValidateModel(GameObject model, bool requireColliders)
        {
            if (model == null) throw new InvalidOperationException("Test model or prefab is missing.");
            foreach (var name in Parts)
            {
                var part = FindPart(model, name);
                if (requireColliders && part.GetComponent<BoxCollider>() == null)
                    throw new InvalidOperationException("Missing test collider: " + name);
            }
            var cube = FindPart(model, "H51_CalibrationBlock");
            var b = cube.GetComponent<MeshFilter>().sharedMesh.bounds;
            Matrix4x4 matrix = cube.localToWorldMatrix;
            var bounds = new Bounds(matrix.MultiplyPoint3x4(b.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                bounds.Encapsulate(matrix.MultiplyPoint3x4(p));
            }
            if (Mathf.Abs(bounds.size.x - 1f) > .01f || Mathf.Abs(bounds.size.y - 1f) > .01f ||
                Mathf.Abs(bounds.size.z - 1f) > .01f)
                throw new InvalidOperationException("Calibration cube is not 1 meter on each axis: " + bounds.size);
            Debug.Log("H51 Blender validation: four separate meshes; 1 m cube; " +
                (requireColliders ? "four prefab colliders." : "FBX scale check passed."));
        }

        private static void ValidateExisting()
        {
            try
            {
                ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), false);
                ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), true);
                status = "PASS: imported FBX and prefab.";
            }
            catch (Exception e) { status = "FAIL: " + e.Message; Debug.LogError(status); }
        }
    }
}
