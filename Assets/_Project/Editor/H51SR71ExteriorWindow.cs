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
    public sealed class H51SR71ExteriorWindow : EditorWindow
    {
        private const string PrefKey = "Hanger51.Blender.Executable";
        private const string Output = "Assets/_Project/GeneratedAircraft/SR71Exterior";
        private const string ModelPath = Output + "/SR71_Exterior.fbx";
        private const string PrefabPath = Output + "/SR71_Exterior.prefab";
        private const string Script = "Tools/Blender/GenerateSR71Exterior.py";
        private static readonly string[] Parts = { "SR71_Fuselage", "SR71_Chine_L", "SR71_Chine_R", "SR71_Wing_L", "SR71_Wing_R", "SR71_Nacelle_L", "SR71_Nacelle_R", "SR71_Fin_L", "SR71_Fin_R", "SR71_Canopy_Front", "SR71_Canopy_Rear", "SR71_Elevon_L", "SR71_Elevon_R" };
        private const string ScenePath = Output + "/SR71ExteriorWalkaround.unity";
        private static bool launchAfterImport;
        private static readonly StringBuilder Log = new StringBuilder();
        private static Process process;
        private static string runFolder;
        private static double startTime;
        private static string status = "Ready. Set Blender path, then generate the SR-71 exterior.";
        private string blenderPath;
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [MenuItem("Hanger 51/Aircraft Development/Step 193/SR-71 Exterior Workshop")]
        private static void Open() => GetWindow<H51SR71ExteriorWindow>("SR-71 Exterior Workshop");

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
            EditorGUILayout.LabelField("Step 193A / SR-71 visual exterior", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates a full-scale artistic exterior blockout, not engineering geometry. " +
                "Only reserved SR71Exterior assets are regenerated. The main world is not changed.",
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
                    if (GUILayout.Button("Generate, Import & Validate SR-71"))
                    {
                        launchAfterImport=false;
                        blenderPath = CleanPath(blenderPath);
                        EditorPrefs.SetString(PrefKey, blenderPath);
                        Start(blenderPath);
                    }
                    if (GUILayout.Button("Generate, Import & Launch Walkaround"))
                    {
                        blenderPath=CleanPath(blenderPath);
                        EditorPrefs.SetString(PrefKey,blenderPath);
                        launchAfterImport=true;
                        Start(blenderPath);
                    }
                }
                if (GUILayout.Button("Validate Imported SR-71")) ValidateExisting();
                using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling))
                {
                    if(GUILayout.Button("Launch Existing Walkaround"))
                    {
                        try { LaunchWalkaround(); }
                        catch(Exception e){ Debug.LogError("H51 Step 193 walkaround: "+e); }
                    }
                }
            }
            if (process != null && GUILayout.Button("Cancel Blender Run")) Stop("Cancelled.", true);
            EditorGUILayout.HelpBox(status, MessageType.None);
            if (Directory.Exists(runFolder) && GUILayout.Button("Open Blender Source / Run Folder"))
                EditorUtility.RevealInFinder(runFolder);
            if (GUILayout.Button("Select Imported Prefab"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (asset != null) { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
                else Debug.LogWarning("Generate the SR-71 prefab first.");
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
                status = "Blender is generating the SR-71 exterior...";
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
                if (exit != 0 || !stdout.Contains("H51_SR71_EXTERIOR_SUCCESS"))
                    throw new InvalidOperationException("Blender failed (exit " + exit + "). See blender.log in the run folder.");
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    throw new InvalidOperationException("Exited Blender successfully, but Unity is busy. Return to Edit mode and rerun.");
                ImportAndValidate();
                Stop("PASS: generated, imported and validated SR-71 exterior. Visual inspection required.", false);
                if(launchAfterImport)
                {
                    launchAfterImport=false;
                    LaunchWalkaround();
                }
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
            foreach (var window in Resources.FindObjectsOfTypeAll<H51SR71ExteriorWindow>())
                window.Repaint();
        }

        private static void ImportAndValidate()
        {
            string source = Path.Combine(runFolder, "SR71_Exterior.fbx");
            if (PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Exit Prefab mode before importing.");
            if (!File.Exists(source) || new FileInfo(source).Length == 0 ||
                !File.Exists(Path.Combine(runFolder, "manifest.json")) ||
                !File.Exists(Path.Combine(runFolder, "SR71_Exterior.blend")))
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
            H51MaterialPipeline.Build();
            // A preview scene avoids modifying the open gameplay scene.
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = PrefabUtility.InstantiatePrefab(model, preview) as GameObject;
                if (instance == null) throw new InvalidOperationException("Could not instantiate the imported model.");
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                instance.name = "H51_SR71_Exterior";
                var skin=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/GeneratedAircraft/MaterialShowcase/PaintedBlack.mat");
                if(skin==null)throw new InvalidOperationException("Missing Step 189 black paint.");
                var canopy=H51MaterialPipeline.GetOrCreate(new H51MaterialPipeline.Surface(
                    "SR71CanopyOpaque",new Color(.055f,.095f,.12f),.35f,.88f,0));
                foreach (var part in Parts)
                {
                    var target = FindPart(instance, part);
                    var mesh = target.GetComponent<MeshFilter>().sharedMesh;
                    // Nonconvex static collider for accurate walking around this display model.
                    var collider = target.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh=mesh;
                    var renderer=target.GetComponent<MeshRenderer>();
                    var slots=renderer.sharedMaterials;
                    if(slots.Length==0)slots=new Material[1];
                    for(int k=0;k<slots.Length;k++)slots[k]=part.Contains("Canopy")?canopy:skin;
                    renderer.sharedMaterials=slots;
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
                if (requireColliders && part.GetComponent<MeshCollider>() == null)
                    throw new InvalidOperationException("Missing test collider: " + name);
            }
            var bounds=ModelBounds(model);
            var length=Mathf.Max(bounds.size.x,bounds.size.z);
            var span=Mathf.Min(bounds.size.x,bounds.size.z);
            if(Mathf.Abs(length-32.73f)>.15f || Mathf.Abs(span-16.94f)>.12f)
                throw new InvalidOperationException("Unexpected SR-71 scale: "+bounds.size);
            Debug.Log("H51 Step 193 PASS: "+Parts.Length+" separate exterior meshes; length "+
                length.ToString("F2")+" m; span "+span.ToString("F2")+" m. Shape is approximate.");
        }

        private static Bounds ModelBounds(GameObject model)
        {
            bool initialized=false;
            Bounds bounds=default;
            foreach(var name in Parts)
            {
                var part=FindPart(model,name);
                var b=part.GetComponent<MeshFilter>().sharedMesh.bounds;
                var matrix=part.localToWorldMatrix;
                for(int k=0;k<8;k++)
                {
                    var v=matrix.MultiplyPoint3x4(new Vector3(
                        (k&1)==0?b.min.x:b.max.x,(k&2)==0?b.min.y:b.max.y,(k&4)==0?b.min.z:b.max.z));
                    if(!initialized){bounds=new Bounds(v,Vector3.zero);initialized=true;}
                    else bounds.Encapsulate(v);
                }
            }
            return bounds;
        }

        private static void LaunchWalkaround()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                PrefabStageUtility.GetCurrentPrefabStage()!=null) return;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            ValidateModel(prefab,true);
            if(!H51TestWorldNavigation.PrepareToOpenTest())return;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null)
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            else
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var model=PrefabUtility.InstantiatePrefab(prefab,scene) as GameObject;
                if(model==null)throw new InvalidOperationException("Could not place exterior prefab.");
                var b=ModelBounds(model);
                // Display airframe on a raised stand; gear is not yet modeled.
                model.transform.position+=new Vector3(-b.center.x,.85f-b.min.y,-b.center.z);
                b=ModelBounds(model);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name="Exterior inspection apron"; floor.transform.localScale=Vector3.one*8;
                for(int i=0;i<2;i++)
                {
                    var stand=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stand.name="Temporary display stand "+i;
                    stand.transform.position=new Vector3(0,.43f,(i==0?-1:1)*3.5f);
                    stand.transform.localScale=new Vector3(1.2f,.86f,1.2f);
                }
                var player=new GameObject("Aircraft inspection player");
                player.transform.position=new Vector3(-b.extents.x-4f,.05f,-b.extents.z-4f);
                player.transform.rotation=Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(-player.transform.position,Vector3.up));
                var cc=player.AddComponent<CharacterController>();
                cc.height=1.8f;cc.radius=.28f;cc.center=new Vector3(0,.9f,0);
                var camera=new GameObject("Player Camera").AddComponent<Camera>();
                camera.transform.SetParent(player.transform,false);
                camera.transform.localPosition=Vector3.up*1.65f;
                camera.tag="MainCamera";camera.fieldOfView=65;camera.nearClipPlane=.04f;
                camera.gameObject.AddComponent<AudioListener>();
                player.AddComponent<Hanger51.Player.FirstPersonController>();
                camera.gameObject.AddComponent<Hanger51.Player.FirstPersonCameraSmoother>();
                var sun=new GameObject("Inspection Sun").AddComponent<Light>();
                sun.type=LightType.Directional;sun.intensity=1.8f;sun.transform.rotation=Quaternion.Euler(42,-35,0);
                var fill=new GameObject("Inspection Fill").AddComponent<Light>();
                fill.type=LightType.Directional;fill.intensity=.85f;fill.transform.rotation=Quaternion.Euler(35,145,0);
                if(!EditorSceneManager.SaveScene(scene,ScenePath))
                    throw new InvalidOperationException("Failed saving isolated SR-71 walkaround.");
            }
            EditorApplication.isPlaying=true;
        }

        private static void ValidateExisting()
        {
            try
            {
                ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), false);
                ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), true);
                status = "PASS: SR-71 exterior FBX and prefab.";
            }
            catch (Exception e) { status = "FAIL: " + e.Message; Debug.LogError(status); }
        }
    }
}
