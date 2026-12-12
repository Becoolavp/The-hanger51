using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Hanger51.AircraftFramework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hanger51.EditorTools
{
    // Explicitly launched smoke test. No automatic work on startup or scene changes.
    public sealed class H51SR71GroundWorkshop : EditorWindow
    {
        private const string PrefKey = "Hanger51.Blender.Executable";
        private const string Output = "Assets/_Project/GeneratedAircraft/SR71GroundDisplayC5B5";
        private const string ModelPath = Output + "/SR71_Exterior.fbx";
        private const string PrefabPath = Output + "/SR71_Exterior.prefab";
        private const string Script = "Tools/Blender/GenerateSR71GroundDisplayC5B5.py";
        private static readonly string[] Parts = { "SR71_Fuselage", "SR71_Canopy_Front_Frame", "SR71_Canopy_Front_Glass", "SR71_Canopy_Rear_Frame", "SR71_Canopy_Rear_Glass", "SR71_Nose_Seams", "SR71_Nose_Trim", "SR71_Wing_L", "SR71_Elevon_Inner_L", "SR71_Elevon_Outer_L", "SR71_Nacelle_L", "SR71_Inlet_Lip_L", "SR71_Inlet_Cone_L", "SR71_Inlet_Shadow_L", "SR71_Exhaust_Rim_L", "SR71_Exhaust_Petals_L", "SR71_Exhaust_Shadow_L", "SR71_Fin_L", "SR71_Fin_Seam_L", "SR71_Wing_Seams_L", "SR71_Wing_Trim_L", "SR71_Nacelle_Seams_L", "SR71_Wing_R", "SR71_Elevon_Inner_R", "SR71_Elevon_Outer_R", "SR71_Nacelle_R", "SR71_Inlet_Lip_R", "SR71_Inlet_Cone_R", "SR71_Inlet_Shadow_R", "SR71_Exhaust_Rim_R", "SR71_Exhaust_Petals_R", "SR71_Exhaust_Shadow_R", "SR71_Fin_R", "SR71_Fin_Seam_R", "SR71_Wing_Seams_R", "SR71_Wing_Trim_R", "SR71_Nacelle_Seams_R", "SR71_Wing_Fairing_L", "SR71_Wing_Stencil_L", "SR71_Tip_Lens_L", "SR71_Exhaust_Recess_L", "SR71_Exhaust_Accent_L", "SR71_Exhaust_Band_L", "SR71_Wing_Fairing_R", "SR71_Wing_Stencil_R", "SR71_Tip_Lens_R", "SR71_Exhaust_Recess_R", "SR71_Exhaust_Accent_R", "SR71_Exhaust_Band_R", "SR71_Body_Trim", "SR71_Body_Expansion", "SR71_Refuel_Panel", "SR71_Refuel_Trim", "SR71_Refuel_Stencil", "SR71_Rescue_Stencil_L", "SR71_Rescue_Stencil_R", "SR71_Rescue_Trim_L", "SR71_Rescue_Trim_R", "SR71_Wing_Warning_Stencil_L", "SR71_Wing_Expansion_L", "SR71_Wing_Red_Trim_L", "SR71_Exhaust_Decor_Rings_L", "SR71_Nacelle_Expansion_L", "SR71_Fin_Stencil_L", "SR71_Wing_Warning_Stencil_R", "SR71_Wing_Expansion_R", "SR71_Wing_Red_Trim_R", "SR71_Exhaust_Decor_Rings_R", "SR71_Nacelle_Expansion_R", "SR71_Fin_Stencil_R", "SR71_Service_Cavity_L", "SR71_Service_Cavity_R", "SR71_Service_Cavity_NoseBay", "SR71_Access_Door_L", "SR71_Access_Door_R", "SR71_Gear_Tire_N1", "SR71_Gear_Hub_N1", "SR71_Gear_Cap_N1", "SR71_Gear_HubDetail_N1", "SR71_Gear_Tire_N2", "SR71_Gear_Hub_N2", "SR71_Gear_Cap_N2", "SR71_Gear_HubDetail_N2", "SR71_Gear_Upper_N", "SR71_Gear_Rod_N", "SR71_Gear_Axle_N", "SR71_Gear_Door_N_A", "SR71_Gear_Door_N_B", "SR71_Gear_Tire_L1", "SR71_Gear_Hub_L1", "SR71_Gear_Cap_L1", "SR71_Gear_HubDetail_L1", "SR71_Gear_Tire_L2", "SR71_Gear_Hub_L2", "SR71_Gear_Cap_L2", "SR71_Gear_HubDetail_L2", "SR71_Gear_Tire_L3", "SR71_Gear_Hub_L3", "SR71_Gear_Cap_L3", "SR71_Gear_HubDetail_L3", "SR71_Gear_Upper_L", "SR71_Gear_Rod_L", "SR71_Gear_Axle_L", "SR71_Gear_Bay_L", "SR71_Gear_Door_L_A", "SR71_Gear_Door_L_B", "SR71_Gear_Tire_R1", "SR71_Gear_Hub_R1", "SR71_Gear_Cap_R1", "SR71_Gear_HubDetail_R1", "SR71_Gear_Tire_R2", "SR71_Gear_Hub_R2", "SR71_Gear_Cap_R2", "SR71_Gear_HubDetail_R2", "SR71_Gear_Tire_R3", "SR71_Gear_Hub_R3", "SR71_Gear_Cap_R3", "SR71_Gear_HubDetail_R3", "SR71_Gear_Upper_R", "SR71_Gear_Rod_R", "SR71_Gear_Axle_R", "SR71_Gear_Bay_R", "SR71_Gear_Door_R_A", "SR71_Gear_Door_R_B", "SR71_Access_Seam_L", "SR71_Access_Seam_R", "SR71_Service_Cavity_Forward_L", "SR71_Service_Cavity_Forward_R", "SR71_Access_Door_Forward_L", "SR71_Access_Door_Forward_R", "SR71_Access_Seam_Forward_L", "SR71_Access_Seam_Forward_R", "SR71_Access_Frame_L", "SR71_Access_Frame_R", "SR71_Access_Frame_Forward_L", "SR71_Access_Frame_Forward_R", "SR71_Gear_WellFrame_N", "SR71_Gear_WellRibs_N", "SR71_Gear_Collar_N", "SR71_Gear_Brace_N", "SR71_Gear_Line_N", "SR71_Gear_WellFrame_L", "SR71_Gear_WellRibs_L", "SR71_Gear_Collar_L", "SR71_Gear_Brace_L", "SR71_Gear_Line_L", "SR71_Gear_WellFrame_R", "SR71_Gear_WellRibs_R", "SR71_Gear_Collar_R", "SR71_Gear_Brace_R", "SR71_Gear_Line_R", "SR71_Gear_DoorHinges_N", "SR71_Gear_DoorHinges_L", "SR71_Gear_DoorHinges_R", "SR71_Gear_BrakeDisc_L1", "SR71_Gear_BrakeCover_L1", "SR71_Gear_BrakeDisc_L2", "SR71_Gear_BrakeCover_L2", "SR71_Gear_BrakeDisc_L3", "SR71_Gear_BrakeCover_L3", "SR71_Gear_BrakeDisc_R1", "SR71_Gear_BrakeCover_R1", "SR71_Gear_BrakeDisc_R2", "SR71_Gear_BrakeCover_R2", "SR71_Gear_BrakeDisc_R3", "SR71_Gear_BrakeCover_R3", "SR71_Gear_PreviewPivot_N_A", "SR71_Gear_PreviewPivot_N_B", "SR71_Gear_PreviewPivot_L_A", "SR71_Gear_PreviewPivot_L_B", "SR71_Gear_PreviewPivot_R_A", "SR71_Gear_PreviewPivot_R_B" };
        private const string ScenePath = Output + "/SR71GroundWalkaroundC5B5.unity";
        private static bool launchAfterImport;
        private static readonly StringBuilder Log = new StringBuilder();
        private static Process process;
        private static string runFolder;
        private static double startTime;
        private static string status = "Ready. Set Blender path, then generate the SR-71 exterior.";
        private string blenderPath;
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [MenuItem("Hanger 51/Aircraft Development/Step 193/SR-71 Landing Gear and Access Workshop")]
        private static void Open() => GetWindow<H51SR71GroundWorkshop>("SR-71 Landing Gear and Access Workshop");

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
            EditorGUILayout.LabelField("Step 193C5B5 / continuous visual doors", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Preserves the C5B2 upper silhouette with continuous lower art door surfaces; not engineering geometry. " +
                "Only reserved SR71GroundDisplayC5B5 assets are regenerated. Earlier models and main world are preserved.",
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
            foreach (var window in Resources.FindObjectsOfTypeAll<H51SR71GroundWorkshop>())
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
            // Runtime visual-only sampling reads the imported tire vertices.
            importer.isReadable = true;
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
                // Versioned materials preserve the earlier inspection assets.
                var skin=Surface("SR71C5B5_Skin",new Color(.042f,.047f,.054f),.09f,.31f,.045f);
                var controls=Surface("SR71C5B5_Controls",new Color(.050f,.056f,.063f),.08f,.28f,.045f);
                var canopy=Surface("SR71C5B5_Glazing",new Color(.035f,.059f,.078f),.23f,.72f,0);
                var rim=Surface("SR71C5B5_Rim",new Color(.12f,.13f,.14f),.58f,.36f,.07f);
                var heat=Surface("SR71C5B5_Heat",new Color(.105f,.085f,.069f),.53f,.29f,.11f);
                var shadow=Surface("SR71C5B5_Shadow",new Color(.003f,.004f,.005f),0,0,0);
                var seam=Surface("SR71C5B5_Seam",new Color(.026f,.029f,.033f),0,.23f,0);
                var trim=Surface("SR71C5B5_RedTrim",new Color(.54f,.061f,.044f),0,.25f,0);
                var stencil=Surface("SR71C5B5_Stencil",new Color(.69f,.71f,.70f),0,.22f,0);
                var recess=Surface("SR71C5B5_Recess",new Color(.028f,.025f,.023f),.05f,.15f,.04f);
                var accent=Surface("SR71C5B5_Accent",new Color(.22f,.175f,.13f),.38f,.38f,.06f);
                var redLens=Surface("SR71C5B5_RedLens",new Color(.36f,.026f,.026f),.1f,.65f,0);
                var greenLens=Surface("SR71C5B5_GreenLens",new Color(.025f,.23f,.10f),.1f,.65f,0);
                var hatch=Surface("SR71C5B5_Hatch",new Color(.062f,.068f,.075f),.08f,.27f,.025f);
                var thermal=Surface("SR71C5B5_Thermal",new Color(.069f,.075f,.081f),.09f,.22f,0);
                var tire=Surface("SR71C5B5_NoseRubber",new Color(.045f,.047f,.049f),0,.19f,.035f);
                var silverTire=Surface("SR71C5B5_MainRubber",new Color(.32f,.33f,.34f),.07f,.22f,.05f);
                var gearMetal=Surface("SR71C5B5_GearMetal",new Color(.46f,.48f,.50f),.38f,.46f,.035f);
                var chrome=Surface("SR71C5B5_HubsRod",new Color(.65f,.67f,.69f),.65f,.72f,.02f);
                var bay=Surface("SR71C5B5_Bay",new Color(.075f,.08f,.085f),.1f,.20f,0);
                // Preserve a dark, matte false recess while leaving ornamental
                // ring highlights readable from the rear inspection view.
                // Thin visual surfaces may be seen from either side.
                foreach(var mat in new[]{skin,controls,canopy,rim,heat,shadow,seam,trim,stencil,recess,accent,redLens,greenLens,hatch,thermal,tire,silverTire,gearMetal,chrome,bay})
                    if(mat.HasProperty("_Cull"))
                    {
                        mat.SetFloat("_Cull",0);
                        EditorUtility.SetDirty(mat);
                    }
                foreach (var part in Parts)
                {
                    var target = FindPart(instance, part);
                    var mesh = target.GetComponent<MeshFilter>().sharedMesh;
                    // Nonconvex static collider for accurate walking around this display model.
                    if(NeedsCollider(part))
                    {
                        var collider=target.gameObject.AddComponent<MeshCollider>();
                        collider.sharedMesh=mesh;
                    }
                    var renderer=target.GetComponent<MeshRenderer>();
                    var slots=renderer.sharedMaterials;
                    if(slots.Length==0)slots=new Material[1];
                    var material=part.Contains("_Gear_Tire_")?(part.Contains("_Tire_N")?tire:silverTire):
                        part.Contains("_Gear_HubDetail_")||part.Contains("_Gear_Cap_")||part.Contains("_Gear_Rod_")||part.Contains("_Gear_Collar_")?chrome:
                        part.Contains("_Gear_Hub_")||part.Contains("_Gear_Upper_")||part.Contains("_Gear_Axle_")||
                        part.Contains("_Gear_WellRibs_")||
                        part.Contains("_Gear_Brace_")||part.Contains("_Access_Frame_")||
                        part.Contains("_Gear_BrakeCover_")?gearMetal:
                        part.Contains("_Gear_DoorHinges_")||part.Contains("_Gear_WellFrame_")?bay:
                        part.Contains("_Gear_BrakeDisc_")?chrome:
                        part.Contains("_Service_Cavity_")||part.Contains("_Gear_Bay_")||part.Contains("_Gear_Line_")?bay:
                        part.Contains("_Glass")?canopy:
                        part.Contains("_Shadow")?shadow:part.Contains("_Seam")?seam:
                        part.Contains("_Trim")?trim:part.Contains("_Stencil")?stencil:
                        part.Contains("_Tip_Lens")?(part.EndsWith("_L")?redLens:greenLens):
                        part.Contains("_Refuel_Panel")?hatch:part.Contains("_Expansion")?thermal:
                        part.Contains("_Exhaust_Recess")?recess:
                        part.Contains("_Exhaust_Accent")||part.Contains("_Exhaust_Decor_Rings")?accent:
                        part.Contains("_Inlet_Lip")||part.Contains("_Exhaust_Band")?rim:
                        part.Contains("_Exhaust_")?heat:
                        part.Contains("_Elevon_")||part.Contains("_Fin_")?controls:skin;
                    for(int k=0;k<slots.Length;k++)slots[k]=material;
                    renderer.sharedMaterials=slots;
                    if(part.Contains("_PreviewPivot_"))renderer.enabled=false;
                }
                if (PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath) == null)
                    throw new InvalidOperationException("Prefab could not be saved.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
            ValidateModel(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), true);
        }

        private static Material Surface(string id,Color color,float metal,float smooth,float grain)
            =>H51MaterialPipeline.GetOrCreate(new H51MaterialPipeline.Surface(id,color,metal,smooth,grain));

        private static bool NeedsCollider(string name)
            => !name.Contains("_Seam") && !name.Contains("_Trim") && !name.Contains("_Glass") &&
               !name.Contains("_Shadow") && !name.Contains("_Petals") &&
               !name.Contains("_Stencil") && !name.Contains("_Lens") &&
               !name.Contains("_Exhaust_Recess") && !name.Contains("_Exhaust_Accent") &&
               !name.Contains("_Exhaust_Band") && !name.Contains("_Expansion") &&
               !name.Contains("_Refuel_Panel") && !name.Contains("_Exhaust_Decor_Rings") &&
               !name.Contains("_Gear_HubDetail_") && !name.Contains("_Gear_Cap_") &&
               !name.Contains("_Service_Cavity_") && !name.Contains("_Gear_WellFrame_") &&
               !name.Contains("_Gear_WellRibs_") && !name.Contains("_Access_Frame_") &&
               !name.Contains("_Gear_Line_") && !name.Contains("_Gear_DoorHinges_") &&
               !name.Contains("_Gear_BrakeDisc_") && !name.Contains("_Gear_BrakeCover_") &&
               !name.Contains("_PreviewPivot_");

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
                if (requireColliders && NeedsCollider(name) && part.GetComponent<MeshCollider>() == null)
                    throw new InvalidOperationException("Missing test collider: " + name);
            }
            var bounds=ModelBounds(model);
            var length=Mathf.Max(bounds.size.x,bounds.size.z);
            var span=Mathf.Min(bounds.size.x,bounds.size.z);
            if(Mathf.Abs(length-32.73f)>.15f || Mathf.Abs(span-16.94f)>.12f || Mathf.Abs(bounds.size.y-5.64f)>.08f)
                throw new InvalidOperationException("Unexpected SR-71 scale: "+bounds.size);
            int tires=0;
            foreach(var name in Parts.Where(n=>n.StartsWith("SR71_Gear_Tire_",StringComparison.Ordinal)))
            {
                var part=FindPart(model,name);
                var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                var mb=mesh.bounds;
                float minY=float.PositiveInfinity;
                for(int k=0;k<8;k++)
                {
                    var point=part.localToWorldMatrix.MultiplyPoint3x4(new Vector3(
                        (k&1)==0?mb.min.x:mb.max.x,(k&2)==0?mb.min.y:mb.max.y,(k&4)==0?mb.min.z:mb.max.z));
                    minY=Mathf.Min(minY,point.y);
                }
                if(Mathf.Abs(minY-bounds.min.y)>.04f)
                    throw new InvalidOperationException("Tire ground contact mismatch: "+name);
                tires++;
            }
            if(tires!=8)throw new InvalidOperationException("Expected eight tire meshes.");
            Debug.Log("H51 Step 193C5B5 PASS: "+Parts.Length+" separate meshes, eight tire contact bounds; length "+
                length.ToString("F2")+" m; span "+span.ToString("F2")+" m; parked height "+bounds.size.y.ToString("F2")+" m. Visual envelope only; local contours and gear clearance are not validated.");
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
                // Unity does not permit reparenting a child of a linked prefab instance.
                // Unpack only this newly created isolated scene instance.
                PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var b=ModelBounds(model);
                // Tire bottoms define the ground plane, no temporary stands.
                model.transform.position+=new Vector3(-b.center.x,.01f-b.min.y,-b.center.z);
                b=ModelBounds(model);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name="Exterior inspection apron"; floor.transform.localScale=Vector3.one*8;
                floor.GetComponent<Renderer>().sharedMaterial=Surface("SR71B_Apron",
                    new Color(.28f,.30f,.32f),0,.17f,.12f);
                var player=new GameObject("Aircraft inspection player");
                var nose=FindPart(model,"SR71_Canopy_Front_Frame").GetComponent<Renderer>().bounds.center;
                var direction=Vector3.ProjectOnPlane(nose-b.center,Vector3.up).normalized;
                var sideDirection=Vector3.Cross(Vector3.up,direction);
                player.transform.position=b.center+direction*12f+sideDirection*13f;
                player.transform.position=new Vector3(player.transform.position.x,.05f,player.transform.position.z);
                player.transform.rotation=Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(b.center-player.transform.position,Vector3.up));
                var cc=player.AddComponent<CharacterController>();
                cc.height=1.8f;cc.radius=.28f;cc.center=new Vector3(0,.9f,0);
                var camera=new GameObject("Player Camera").AddComponent<Camera>();
                camera.transform.SetParent(player.transform,false);
                camera.transform.localPosition=Vector3.up*1.65f;
                camera.tag="MainCamera";camera.fieldOfView=65;camera.nearClipPlane=.04f;
                camera.gameObject.AddComponent<AudioListener>();
                player.AddComponent<Hanger51.Player.FirstPersonController>();
                var inspection=player.AddComponent<H51SR71PhotoInspection>();
                inspection.Configure(camera,model.transform,"STEP 193C5B5 — Visual fold comparison",true);
                var service=player.AddComponent<H51GroundPanelInteractor>();
                service.Configure(camera);
                foreach(string side in new[]{"L","R","Forward_L","Forward_R"})
                {
                    var door=FindPart(model,"SR71_Access_Door_"+side);
                    var db=door.GetComponent<Renderer>().bounds;
                    var outward=Vector3.ProjectOnPlane(db.center-b.center,Vector3.up);
                    outward-=Vector3.Dot(outward,direction)*direction;
                    outward.Normalize();
                    // Derive the visual hinge axis from the actual upper end
                    // vertices, not the approximate world AABB. Use the same
                    // axis for the visible hinge knuckles and the rotation.
                    var points=door.GetComponent<MeshFilter>().sharedMesh.vertices
                        .Select(q=>door.TransformPoint(q)).ToArray();
                    float min=points.Min(q=>Vector3.Dot(q,direction));
                    float max=points.Max(q=>Vector3.Dot(q,direction));
                    float band=Mathf.Max(.03f,(max-min)*.08f);
                    var endA=points.Where(q=>Vector3.Dot(q,direction)<=min+band)
                        .OrderByDescending(q=>q.y).First();
                    var endB=points.Where(q=>Vector3.Dot(q,direction)>=max-band)
                        .OrderByDescending(q=>q.y).First();
                    var axis=(endB-endA).normalized;
                    if(axis.sqrMagnitude<.5f)throw new InvalidOperationException("Invalid hinge axis: "+side);
                    var pivot=new GameObject("Access hinge "+side).transform;
                    pivot.position=(endA+endB)*.5f;
                    pivot.rotation=Quaternion.LookRotation(axis,Vector3.up);
                    for(int h=1;h<=3;h++)
                    {
                        float t=h*.25f;
                        var knuckle=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        knuckle.name="Visual access hinge knuckle "+h;
                        knuckle.transform.SetParent(pivot,false);
                        knuckle.transform.position=Vector3.Lerp(endA,endB,t);
                        knuckle.transform.rotation=Quaternion.FromToRotation(Vector3.up,axis);
                        knuckle.transform.localScale=new Vector3(.065f,.065f,.065f);
                        knuckle.GetComponent<Renderer>().sharedMaterial=Surface("SR71C5B5_AccessHinge",
                            new Color(.28f,.30f,.32f),.48f,.44f,0);
                        DestroyImmediate(knuckle.GetComponent<Collider>());
                    }
                    // Keep the generated renderer itself, not a duplicate.
                    door.SetParent(pivot,true);
                    if(door.parent!=pivot)throw new InvalidOperationException("Panel reparent failed: "+side);
                    var panel=door.gameObject.AddComponent<H51GroundAccessPanel>();
                    float sign=Vector3.Dot(Vector3.Cross(axis,db.center-pivot.position),outward)>=0?1:-1;
                    panel.Configure(pivot,sign,side.Replace('_',' ')+" access panel");
                    // Verify visible mesh motion, not just an animation flag.
                    var probe=door.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    var closedWorld=door.TransformPoint(probe);
                    var closedRotation=pivot.rotation;
                    pivot.rotation=closedRotation*Quaternion.AngleAxis(sign*105f,Vector3.forward);
                    var displacement=Vector3.Distance(closedWorld,door.TransformPoint(probe));
                    pivot.rotation=closedRotation;
                    if(displacement<.08f)throw new InvalidOperationException("Panel visual did not move: "+side);
                    Debug.Log("H51 C5B5 panel mesh motion verified in setup: "+side+" "+displacement.ToString("F2")+" m");
                    // Fixed opening target stays reachable when the panel is raised.
                    var target=new GameObject("Access opening target "+side);
                    target.transform.position=db.center+outward*.07f;
                    var trigger=target.AddComponent<BoxCollider>();
                    trigger.isTrigger=true;
                    trigger.size=new Vector3(Mathf.Max(.16f,db.size.x),Mathf.Max(.16f,db.size.y),
                        Mathf.Max(.16f,db.size.z));
                     var proxy=target.AddComponent<H51GroundPanelTarget>();
                    proxy.Configure(panel);
                }
                // A portable inspection stair is a separate scene object, not part
                // of the aircraft mesh or the production-world inventory.
                var stairs=H51InspectionStairs.Build(
                    new Vector3(b.center.x,0,b.center.z)+direction*9f+sideDirection*8f,
                    Quaternion.LookRotation(-sideDirection,Vector3.up),
                    Surface("SR71C5B5_StairFrame",new Color(.70f,.50f,.12f),.2f,.35f,0),
                    Surface("SR71C5B5_StairTread",new Color(.17f,.19f,.20f),.35f,.28f,0),
                    Surface("SR71C5B5_StairRubber",new Color(.045f,.045f,.045f),0,.12f,0));
                player.AddComponent<H51InspectionStairControls>().Configure(camera,stairs);
                // The animation is an independent artistic rig in this test scene.
                // It does not drive flight physics, hydraulics or production aircraft.
                var previewRig=new GameObject("C5B5 visual bay and door comparison");
                var preview=previewRig.AddComponent<H51GearContinuousDoorPreview>();
                var assemblies=new System.Collections.Generic.List<H51GearContinuousDoorPreview.Assembly>();
                foreach(string label in new[]{"N","L","R"})
                {
                    var a=new H51GearContinuousDoorPreview.Assembly();
                    a.label=label;
                    var upper=FindPart(model,"SR71_Gear_Upper_"+label).GetComponent<Renderer>().bounds;
                    var gear=new GameObject("Visual gear group "+label).transform;
                    gear.SetParent(previewRig.transform,true);
                    gear.position=new Vector3(upper.center.x,upper.max.y,upper.center.z);
                    a.gear=gear;
                    a.foldAxis=sideDirection;
                    a.foldAngle=90f;
                    // Game-only visual alternative: turn toward the model
                    // centerline (main groups) or toward the nose (front group).
                    // Not derived from real mounting points or linkages.
                    Vector3 visualToward=label=="N"?direction:
                        -Mathf.Sign(Vector3.Dot(gear.position-b.center,sideDirection))*sideDirection;
                    a.alternativeAxis=Vector3.Cross(Vector3.down,visualToward).normalized;
                    if(a.alternativeAxis.sqrMagnitude<.5f)
                        throw new InvalidOperationException("Missing visual comparison direction "+label);
                    // Only the moving visual gear pieces, not bay skin or doors.
                    var types=new[]{"Tire","Hub","Cap","HubDetail","Upper","Rod","Axle",
                        "Collar","Brace","Line","BrakeDisc","BrakeCover"};
                    foreach(string part in Parts)
                    {
                        if(!types.Any(k=>part.StartsWith("SR71_Gear_"+k+"_"+label,StringComparison.Ordinal)))continue;
                        var piece=FindPart(model,part);
                        piece.SetParent(gear,true);
                    }
                    a.tires=gear.GetComponentsInChildren<MeshFilter>()
                        .Where(m=>m.name.StartsWith("SR71_Gear_Tire_",StringComparison.Ordinal)).ToArray();
                    if(a.tires.Length!=(label=="N"?2:3))throw new InvalidOperationException("Incorrect preview wheel grouping.");
                    a.bay=FindPart(model,label=="N"?"SR71_Service_Cavity_NoseBay":"SR71_Gear_Bay_"+label).GetComponent<Renderer>();
                    // Cavity collider is used for the visual surface check only.
                    a.bayCollider=a.bay.GetComponent<MeshCollider>();
                    if(a.bayCollider==null)
                    {
                        a.bayCollider=a.bay.gameObject.AddComponent<MeshCollider>();
                        a.bayCollider.sharedMesh=a.bay.GetComponent<MeshFilter>().sharedMesh;
                    }
                    a.doors=new Transform[2];a.openAngles=new float[2];
                    a.doorColliders=new MeshCollider[2];
                    var links=new System.Collections.Generic.List<H51GearContinuousDoorPreview.VisualLink>();
                    for(int i=0;i<2;i++)
                    {
                        string tag=i==0?"A":"B";
                        var door=FindPart(model,"SR71_Gear_Door_"+label+"_"+tag);
                        var marker=FindPart(model,"SR71_Gear_PreviewPivot_"+label+"_"+tag);
                        var pivot=new GameObject("Visual door axis "+label+" "+tag).transform;
                        pivot.SetParent(previewRig.transform,true);
                        pivot.position=marker.TransformPoint(marker.GetComponent<MeshFilter>().sharedMesh.bounds.center);
                        pivot.rotation=Quaternion.LookRotation(direction,Vector3.up);
                        var center=door.GetComponent<Renderer>().bounds.center;
                        float sign=Vector3.Cross(direction,center-pivot.position).y<0?1:-1;
                        a.doorColliders[i]=door.GetComponent<MeshCollider>();
                        if(a.doorColliders[i]==null)throw new InvalidOperationException("Missing visual door collider: "+label);
                        a.doors[i]=pivot;
                        a.openAngles[i]=sign*82f;
                        door.SetParent(pivot,true);
                        if(door.parent!=pivot)throw new InvalidOperationException("Preview door parent mismatch.");
                        // Nose-only cosmetic hinge straps join the actual
                        // closed door edge to the moving edge. No gear logic.
                        if(label=="N")
                        {
                            var verts=door.GetComponent<MeshFilter>().sharedMesh.vertices
                                .Select(q=>door.TransformPoint(q)).ToArray();
                            float lo=verts.Min(q=>Vector3.Dot(q-pivot.position,direction));
                            float hi=verts.Max(q=>Vector3.Dot(q-pivot.position,direction));
                            foreach(float t in new[]{.22f,.50f,.78f})
                            {
                                Vector3 station=pivot.position+direction*Mathf.Lerp(lo,hi,t);
                                Vector3 edge=verts.OrderBy(q=>(q-station).sqrMagnitude).First();
                                var strap=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                                strap.name="Nose door interior visual hinge "+tag;
                                strap.transform.SetParent(previewRig.transform,true);
                                strap.GetComponent<Renderer>().sharedMaterial=Surface("SR71C5B5_NoseHinge",new Color(.13f,.14f,.15f),.35f,.3f,0);
                                DestroyImmediate(strap.GetComponent<Collider>());
                                links.Add(new H51GearContinuousDoorPreview.VisualLink{
                                    door=door,edgeLocal=door.InverseTransformPoint(edge),
                                    fixedAnchor=edge,visual=strap.transform});
                            }
                        }
                    }
                    a.links=links.ToArray();
                    assemblies.Add(a);
                }
                var shell=new[]{"SR71_Fuselage","SR71_Wing_L","SR71_Wing_R","SR71_Nacelle_L","SR71_Nacelle_R"}
                    .Select(n=>FindPart(model,n).GetComponent<MeshCollider>()).ToArray();
                if(shell.Any(c=>c==null))throw new InvalidOperationException("Fit lab requires all five exterior skin colliders.");
                preview.Configure(assemblies.ToArray(),shell);
                // Explicitly initialize in deployed display pose; no disappearing wheels.
                preview.ApplyDeployedForSetup();
                camera.gameObject.AddComponent<Hanger51.Player.FirstPersonCameraSmoother>();
                var sun=new GameObject("Inspection Sun").AddComponent<Light>();
                sun.type=LightType.Directional;sun.intensity=1.8f;sun.transform.rotation=Quaternion.Euler(42,-35,0);
                var fill=new GameObject("Inspection Fill").AddComponent<Light>();
                fill.type=LightType.Directional;fill.intensity=.55f;fill.transform.rotation=Quaternion.Euler(35,145,0);
                sun.intensity=1.35f;
                // Keep distant geometry visible without washing the black paint out.
                camera.farClipPlane=300f;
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
