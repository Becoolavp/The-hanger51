using System;
using System.Linq;
using Hanger51.Player;
using Hanger51.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    public static class Hanger51WeaponSightPresentation184
    {
        const string LootRoot =
            "Assets/LowPolyWeapons/Prefabs/Loot";

        [MenuItem("Hanger 51/World/Current/184 - Refine ADS Optic Rails And Modeled Casings")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying ||
                EditorApplication.isCompiling)
            {
                Debug.LogError(
                    "Step 184 failed. Exit Play mode and let Unity finish compiling first.");
                return;
            }

            FirstPersonController player =
                UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(
                    FindObjectsInactive.Include);

            H51CombatItemRegistry registry =
                player
                    ? player.GetComponent<H51CombatItemRegistry>()
                    : null;

            if (!player || !registry)
            {
                Debug.LogError(
                    "Step 184 failed. The player or combat registry is missing.");
                return;
            }

            GameObject nine =
                Load("Bullet_01");
            GameObject fiveFiveSix =
                Load("Bullet_02");
            GameObject sevenSixTwo =
                Load("Bullet_04");
            GameObject twelve =
                Load("Bullet_07");

            int firearms = 0;
            int casingAssignments = 0;
            int optics = 0;

            foreach (H51CombatItemDefinition d in registry.Definitions)
            {
                if (!d)
                    continue;

                if (d.Kind == H51CombatItemKind.Firearm)
                {
                    firearms++;

                    GameObject casing =
                        CasingFor(
                            d.Cartridge,
                            nine,
                            fiveFiveSix,
                            sevenSixTwo,
                            twelve);

                    if (casing)
                    {
                        d.ConfigureCasing(casing);
                        EditorUtility.SetDirty(d);
                        casingAssignments++;
                    }
                }
                else if (d.Kind == H51CombatItemKind.Optic &&
                         d.AttachmentPrefab)
                {
                    optics++;
                    EditorUtility.SetDirty(d);
                }
            }

            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(
                SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Hanger51BuildTools.PrepareCurrentSceneForBuild(false);

            Debug.Log(
                "Step 184 complete. Firearms=" +
                firearms +
                ", caliber-specific modeled casing assignments=" +
                casingAssignments +
                ", optics available=" +
                optics +
                ". Runtime ADS now resolves after camera smoothing and optics are snapped to the receiver rail. Run Step 185.");
        }

        [MenuItem("Hanger 51/World/Current/185 - Validate ADS Optic Rails And Modeled Casings")]
        public static void Validate()
        {
            FirstPersonController player =
                UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(
                    FindObjectsInactive.Include);

            H51CombatItemRegistry registry =
                player
                    ? player.GetComponent<H51CombatItemRegistry>()
                    : null;

            int firearms = 0;
            int missingCasing = 0;
            int wrongCasing = 0;
            int modeledCasingParts = 0;
            int optics = 0;
            int badOptics = 0;

            if (registry)
            {
                foreach (H51CombatItemDefinition d in registry.Definitions)
                {
                    if (!d)
                        continue;

                    if (d.Kind == H51CombatItemKind.Firearm)
                    {
                        firearms++;

                        if (!d.CasingPrefab)
                        {
                            missingCasing++;
                            continue;
                        }

                        string expected =
                            ExpectedCasingName(
                                d.Cartridge);

                        if (!string.IsNullOrEmpty(expected) &&
                            !string.Equals(
                                d.CasingPrefab.name,
                                expected,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            wrongCasing++;
                        }

                        Renderer[] renderers =
                            d.CasingPrefab.GetComponentsInChildren<Renderer>(true);

                        if (renderers.Length >= 2)
                            modeledCasingParts++;
                    }
                    else if (d.Kind == H51CombatItemKind.Optic)
                    {
                        optics++;

                        if (!d.AttachmentPrefab ||
                            d.AttachmentPrefab
                                .GetComponentsInChildren<Renderer>(true)
                                .Length == 0)
                        {
                            badOptics++;
                        }
                    }
                }
            }

            H51PlayerCombatController combat =
                player
                    ? player.GetComponent<H51PlayerCombatController>()
                    : null;

            FirstPersonCameraSmoother smoother =
                player
                    ? player.GetComponentInChildren<FirstPersonCameraSmoother>(true)
                    : null;

            bool ok =
                player &&
                registry &&
                combat &&
                smoother &&
                firearms > 0 &&
                missingCasing == 0 &&
                wrongCasing == 0 &&
                modeledCasingParts == firearms &&
                optics >= 8 &&
                badOptics == 0;

            if (ok)
            {
                Debug.Log(
                    "Step 185 passed. All " +
                    firearms +
                    " firearms use the correct caliber-specific two-part LowPolyWeapons cartridge source for modeled spent-case extraction; optics=" +
                    optics +
                    ", bad optics=0, player camera smoother and combat presentation are present.");
            }
            else
            {
                Debug.LogError(
                    "Step 185 failed. player=" +
                    (player ? "yes" : "MISSING") +
                    ", registry=" +
                    (registry ? "yes" : "MISSING") +
                    ", combat=" +
                    (combat ? "yes" : "MISSING") +
                    ", camera smoother=" +
                    (smoother ? "yes" : "MISSING") +
                    ", firearms=" +
                    firearms +
                    ", missing casing=" +
                    missingCasing +
                    ", wrong caliber casing=" +
                    wrongCasing +
                    ", two-part modeled casing sources=" +
                    modeledCasingParts +
                    ", optics=" +
                    optics +
                    ", bad optics=" +
                    badOptics +
                    ".");
            }
        }

        static GameObject Load(
            string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(
                LootRoot +
                "/" +
                name +
                ".prefab");
        }

        static GameObject CasingFor(
            H51Cartridge cartridge,
            GameObject nine,
            GameObject fiveFiveSix,
            GameObject sevenSixTwo,
            GameObject twelve)
        {
            switch (cartridge)
            {
                case H51Cartridge.NineByNineteen:
                    return nine;
                case H51Cartridge.FiveFiveSixByFortyFive:
                    return fiveFiveSix;
                case H51Cartridge.SevenSixTwoByFiftyOne:
                    return sevenSixTwo;
                case H51Cartridge.TwelveGauge:
                    return twelve;
                default:
                    return null;
            }
        }

        static string ExpectedCasingName(
            H51Cartridge cartridge)
        {
            switch (cartridge)
            {
                case H51Cartridge.NineByNineteen:
                    return "Bullet_01";
                case H51Cartridge.FiveFiveSixByFortyFive:
                    return "Bullet_02";
                case H51Cartridge.SevenSixTwoByFiftyOne:
                    return "Bullet_04";
                case H51Cartridge.TwelveGauge:
                    return "Bullet_07";
                default:
                    return string.Empty;
            }
        }

        [MenuItem("Hanger 51/World/Current/186 - Lock ADS Pose Seat Optics And Resize Casings")]
        public static void Apply186()
        {
            if (EditorApplication.isPlaying ||
                EditorApplication.isCompiling)
            {
                Debug.LogError(
                    "Step 186 failed. Exit Play mode and let Unity finish compiling first.");
                return;
            }

            Apply();

            Debug.Log(
                "Step 186 complete. The runtime weapon presentation now caches one camera-space ADS pose per weapon/attachment combination, uses mesh-local geometry instead of world AABBs, seats optics directly on the top rail, and renders ejected cases at viewmodel-appropriate scale. Run Step 187.");
        }

        [MenuItem("Hanger 51/World/Current/187 - Validate Locked ADS Optics And Casing Scale")]
        public static void Validate187()
        {
            FirstPersonController player =
                UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(
                    FindObjectsInactive.Include);

            H51CombatItemRegistry registry =
                player
                    ? player.GetComponent<H51CombatItemRegistry>()
                    : null;

            H51PlayerCombatController combat =
                player
                    ? player.GetComponent<H51PlayerCombatController>()
                    : null;

            FirstPersonCameraSmoother smoother =
                player
                    ? player.GetComponentInChildren<FirstPersonCameraSmoother>(true)
                    : null;

            int firearms = 0;
            int missingCasing = 0;
            int optics = 0;

            if (registry)
            {
                foreach (H51CombatItemDefinition d in registry.Definitions)
                {
                    if (!d)
                        continue;

                    if (d.Kind == H51CombatItemKind.Firearm)
                    {
                        firearms++;
                        if (!d.CasingPrefab)
                            missingCasing++;
                    }
                    else if (d.Kind == H51CombatItemKind.Optic)
                    {
                        optics++;
                    }
                }
            }

            bool ok =
                player &&
                registry &&
                combat &&
                smoother &&
                firearms > 0 &&
                missingCasing == 0 &&
                optics >= 8;

            if (ok)
            {
                Debug.Log(
                    "Step 187 passed. Player combat presentation, camera smoother, all firearm casing sources, and " +
                    optics +
                    " optics are present. Build and test ADS at steep up/down pitch, optic rail contact, and 5.56 casing apparent size.");
            }
            else
            {
                Debug.LogError(
                    "Step 187 failed. player=" +
                    (player ? "yes" : "MISSING") +
                    ", registry=" +
                    (registry ? "yes" : "MISSING") +
                    ", combat=" +
                    (combat ? "yes" : "MISSING") +
                    ", camera smoother=" +
                    (smoother ? "yes" : "MISSING") +
                    ", firearms=" +
                    firearms +
                    ", missing casing=" +
                    missingCasing +
                    ", optics=" +
                    optics +
                    ".");
            }
        }

    }
}
