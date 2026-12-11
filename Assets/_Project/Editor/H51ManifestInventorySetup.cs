using System;
using System.Linq;
using Hanger51.AircraftFramework;
using Hanger51.Player;
using Hanger51.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    public static class H51ManifestInventorySetup
    {
        private const string Menu = "Hanger 51/Aircraft Development/Step 192/";
        private const string ScenePath = "Assets/_Project/GeneratedAircraft/ManifestTest/InventoryServiceTest.unity";
        private static void Require(bool ok,string text) { if(!ok) throw new InvalidOperationException(text); }
        private static Bounds BoundsOf(GameObject obj)
        {
            var rs = obj.GetComponentsInChildren<Renderer>();
            Require(rs.Length > 0,"No renderers.");
            var b = rs[0].bounds;
            foreach(var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }
        private static void Target(Transform obj,H51ManifestFixture f,int i,string id,bool hardware)
        {
            var t = obj.gameObject.AddComponent<H51ManifestServiceTarget>();
            t.Configure(f,i,id);
            if(hardware)
            {
                // Trigger follows the actual animated hardware and does not obstruct walking.
                var b = BoundsOf(obj.gameObject);
                var sphere = obj.gameObject.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.center = obj.InverseTransformPoint(b.center);
                var s = obj.lossyScale;
                float scale = Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z),.0001f);
                sphere.radius = Mathf.Max(.045f,b.extents.magnitude) / scale;
            }
        }

        private static void ToolShape(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name=name; obj.transform.SetParent(parent,false);
            obj.transform.localPosition=position;obj.transform.localScale=size;
            if(material!=null)obj.GetComponent<Renderer>().sharedMaterial=material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        [MenuItem(Menu + "Launch Inventory Maintenance Test")]
        public static void Launch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                PrefabStageUtility.GetCurrentPrefabStage()!=null) return;
            try
            {
                var prefab = H51ManifestPipeline.BuildInternal();
                if(!H51TestWorldNavigation.PrepareToOpenTest()) return;
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null)
                    EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                else
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var root = PrefabUtility.InstantiatePrefab(prefab,scene) as GameObject;
                    Require(root!=null,"Cannot instantiate fixture.");
                    var f=root.GetComponent<H51ManifestFixture>();
                    Require(f!=null,"Missing fixture.");
                    // Workbench height makes bolts reachable without crawling on the floor.
                    var cap=f.Bindings[0].visual.position;
                    var bounds=BoundsOf(root);
                    root.transform.position += new Vector3(-cap.x,.82f-bounds.min.y,-cap.z);
                    var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);
                    floor.name="Maintenance test floor"; floor.transform.localScale=Vector3.one*2;
                    var bench=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bench.name="Service workbench";
                    bench.transform.position=new Vector3(0,.40f,0);
                    bench.transform.localScale=new Vector3(3,.8f,1.4f);
                    var steel=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/GeneratedAircraft/MaterialShowcase/DarkSteel.mat");
                    if(steel!=null) bench.GetComponent<Renderer>().sharedMaterial=steel;
                    for(int i=0;i<f.Bindings.Length;i++)
                    {
                        var binding=f.Bindings[i];
                        Target(binding.visual,f,i,null,false);
                        foreach(var point in binding.points) Target(point.hardware,f,i,point.id,true);
                    }
                    var player=new GameObject("Maintenance Test Player");
                    player.transform.position=new Vector3(0,.05f,-2.1f);
                    var cc=player.AddComponent<CharacterController>();
                    cc.height=1.8f; cc.radius=.28f; cc.center=new Vector3(0,.9f,0);
                    var camera=new GameObject("Player Camera").AddComponent<Camera>();
                    camera.transform.SetParent(player.transform,false);
                    camera.transform.localPosition=new Vector3(0,1.65f,0);
                    camera.tag="MainCamera"; camera.nearClipPlane=.035f; camera.fieldOfView=65;
                    camera.gameObject.AddComponent<AudioListener>();
                    var controller=player.AddComponent<FirstPersonController>();
                    camera.gameObject.AddComponent<FirstPersonCameraSmoother>();
                    var interactor=player.AddComponent<H51ManifestFirstPersonInteractor>();
                    interactor.Configure(controller,f);
                    // Use actual existing slots, equip/drop UI and Input System event handling.
                    var inventory=player.AddComponent<PlayerInventory>();
                    var dropper=player.AddComponent<InventoryItemDropper>();
                    InventoryEquipmentSetup.EnsureInputSystemEventSystem();
                    var ui=InventoryEquipmentSetup.CreateInventoryUi(inventory,controller,dropper);
                    var wrenchRoot=new GameObject("Equipped demo wrench").transform;
                    wrenchRoot.SetParent(camera.transform,false);
                    wrenchRoot.localPosition=new Vector3(.42f,-.30f,.72f);
                    wrenchRoot.localRotation=Quaternion.Euler(15,10,-25);
                    var toolMaterial=AssetDatabase.LoadAssetAtPath<Material>(
                        "Assets/_Project/GeneratedAircraft/MaterialShowcase/Titanium.mat");
                    ToolShape(wrenchRoot,"Handle",new Vector3(0,-.04f,0),new Vector3(.045f,.25f,.025f),toolMaterial);
                    ToolShape(wrenchRoot,"Jaw left",new Vector3(-.035f,.10f,0),new Vector3(.03f,.09f,.03f),toolMaterial);
                    ToolShape(wrenchRoot,"Jaw right",new Vector3(.035f,.10f,0),new Vector3(.03f,.09f,.03f),toolMaterial);
                    wrenchRoot.gameObject.SetActive(false);
                    var bridge=player.AddComponent<H51ManifestInventoryBridge>();
                    bridge.Configure(f,inventory,controller,dropper,wrenchRoot);
                    interactor.ConfigureInventory(bridge,ui);
                    var housing=root.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="H51_TestHousing");
                    Target(housing,f,0,H51ManifestInventoryBridge.MountTarget,false);
                    var light=new GameObject("Test Sun").AddComponent<Light>();
                    light.type=LightType.Directional; light.intensity=1.65f;
                    light.transform.rotation=Quaternion.Euler(48,-35,0);
                    var fill=new GameObject("Test Fill").AddComponent<Light>();
                    fill.type=LightType.Directional; fill.intensity=.8f;
                    fill.transform.rotation=Quaternion.Euler(38,145,0);
                    Require(EditorSceneManager.SaveScene(scene,ScenePath),"Cannot save isolated test scene.");
                }
                ValidateActive();
                EditorApplication.isPlaying=true;
            }
            catch(Exception e){Debug.LogError("H51 Step 191 launch: "+e);}
        }

        [MenuItem(Menu + "Validate Inventory Maintenance Setup")]
        public static void Validate()
        {
            try{ValidateActive();}catch(Exception e){Debug.LogError("H51 Step 191 FAIL: "+e.Message);}
        }
        private static void ValidateActive()
        {
            var scene=SceneManager.GetActiveScene();
            Require(scene.path==ScenePath,"Open the Step 191 test scene first.");
            var fixtures=UnityEngine.Object.FindObjectsByType<H51ManifestFixture>(FindObjectsSortMode.None)
                .Where(x=>x.gameObject.scene==scene).ToArray();
            var players=UnityEngine.Object.FindObjectsByType<H51ManifestFirstPersonInteractor>(FindObjectsSortMode.None)
                .Where(x=>x.gameObject.scene==scene).ToArray();
            Require(fixtures.Length==1 && players.Length==1,"Expected one fixture and one player.");
            Require(players[0].GetComponent<FirstPersonController>()!=null &&
                players[0].GetComponentInChildren<FirstPersonCameraSmoother>()!=null,"Missing existing movement/camera.");
            Require(players[0].GetComponent<PlayerInventory>()!=null &&
                players[0].GetComponent<InventoryItemDropper>()!=null &&
                players[0].GetComponent<H51ManifestInventoryBridge>()!=null &&
                UnityEngine.Object.FindObjectsByType<InventoryUI>(FindObjectsSortMode.None)
                    .Any(x=>x.gameObject.scene==scene),"Missing actual inventory or adapter.");
            foreach(var b in fixtures[0].Bindings)
            {
                Require(b.visual.GetComponent<H51ManifestServiceTarget>()!=null,"Missing cap target.");
                foreach(var p in b.points)
                    Require(p.clearancePose!=null && p.hardware.GetComponent<H51ManifestServiceTarget>()!=null &&
                        p.hardware.GetComponent<SphereCollider>()!=null,"Missing clearance/target: "+p.id);
            }
            Debug.Log("H51 Step 191 PASS: existing inventory, first-person controller, service targets and clearance poses. Live round-trip test required.");
        }
    }
}
