using System.Linq;
using QBLASTER.Core;
using QBLASTER.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Module 4-5 asset setup: hit-flash materials, 8 WeaponDefinition assets (B/A/C real stats, D-H defaults),
    /// rebuilt Module 2 weapon/target prefabs with Module 4-5 components, the Player prefab with weapons,
    /// arsenal pedestal prefabs and the Modules 4-5 debug scene.
    /// </summary>
    public static class Module4Configurator
    {
        public const string DefinitionsFolder = "Assets/_Project/Settings/Weapons";
        public const string BlasterBProfilePath = "Assets/_Project/Settings/WeaponAudioProfile_B.asset";
        public const string PrefabsRoot = "Assets/_Project/Prefabs";
        public const string MaterialsRoot = "Assets/_Project/Art/Materials";

        [MenuItem("QBLASTER/Setup/6. Build Modules 4-5 (Weapons, Targets, Pickups, Debug Scene)")]
        public static void BuildModules45()
        {
            ProjectConfigurator.EnsureFolder(DefinitionsFolder);
            ProjectConfigurator.EnsureFolder(MaterialsRoot + "/Props");
            ProjectConfigurator.EnsureFolder(PrefabsRoot + "/Props");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateHitFlashMaterials();

            // Rebuild the Module 2 prefabs so they carry the Module 4-5 runtime components.
            Module2PrefabBuilder.BuildWeaponPrefabs();
            CreateWeaponDefinitions();
            Module2PrefabBuilder.BuildMannequinPrefabs();
            Module2PrefabBuilder.BuildWallGunPrefab();
            Module2PrefabBuilder.BuildPickupPrefabs();
            Module2PrefabBuilder.BuildArsenalTargetPrefab();

            Module45PrefabBuilder.BuildArsenalPedestalPrefabs();

            // Rebuild the player prefab with WeaponInventory + WeaponMount + PlayerWeaponController.
            Module3PrefabBuilder.BuildPlayerPrefab();

            Module45SceneBuilder.BuildDebugScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Modules 4-5 assets built: weapon definitions, targets, pickups, pedestals, Player prefab, Module45Debug scene.");
        }

        public static void CreateHitFlashMaterials()
        {
            MaterialFactory.CreateOrUpdateUnlitTransparent(
                MaterialsRoot + "/Props/Mat_HitFlashMannequin.mat",
                new Color(0.9f, 0.06f, 0.04f, 0.15f));
            MaterialFactory.CreateOrUpdateUnlitTransparent(
                MaterialsRoot + "/Props/Mat_HitFlashTarget.mat",
                new Color(1.0f, 0.16f, 0.08f, 0.42f));
        }

        public static void CreateWeaponDefinitions()
        {
            ProjectConfigurator.EnsureFolder(DefinitionsFolder);

            AudioClip[] bSounds =
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Weapons/BlasterB/shotB1.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Weapons/BlasterB/shot2B.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Weapons/BlasterB/shot3B.wav"),
            };

            // B: Pistol — 5 dmg, 0.24 s, infinite, 3.6 deg spread, 3 sounds, blue tracer.
            SaveDefinition(new WeaponDefinition
            {
                id = "b",
                displayName = "ПИСТОЛЕТ",
                shortName = "ПИСТ",
                ownedByDefault = true,
                infiniteAmmo = true,
                startAmmo = 30,
                maxAmmo = 60,
                pickupAmmo = 30,
                fireInterval = 0.24f,
                burstCount = 1,
                burstShotInterval = 0.08f,
                damage = 5,
                spreadDegrees = 3.6f,
                tracerColor = WeaponTuning.TracerColorDefault,
                shotSounds = bSounds,
            }, "b", "Weapon_B");

            // A: SMG — 6 dmg, 0.08 s, 30/60, 3.6 deg spread, yellow tracer, no sound.
            SaveDefinition(new WeaponDefinition
            {
                id = "a",
                displayName = "ПП",
                shortName = "ПП",
                ownedByDefault = false,
                infiniteAmmo = false,
                startAmmo = 30,
                maxAmmo = 60,
                pickupAmmo = 30,
                fireInterval = 0.08f,
                burstCount = 1,
                burstShotInterval = 0.08f,
                damage = 6,
                spreadDegrees = 3.6f,
                tracerColor = WeaponTuning.TracerColorA,
            }, "a", "Weapon_A");

            // C: triple-shot blaster — 10 dmg, 3 x 0.08 s burst, 0.5 s between bursts, 30/60, no spread.
            SaveDefinition(new WeaponDefinition
            {
                id = "c",
                displayName = "3ПП",
                shortName = "3ПП",
                ownedByDefault = false,
                infiniteAmmo = false,
                startAmmo = 30,
                maxAmmo = 60,
                pickupAmmo = 30,
                fireInterval = 0.5f,
                burstCount = 3,
                burstShotInterval = 0.08f,
                damage = 10,
                spreadDegrees = 0f,
                tracerColor = WeaponTuning.TracerColorC,
            }, "c", "Weapon_C");

            // D-H: placeholders with defaults (10 dmg, 0.12 s, single shot, no spread, 0 start ammo).
            string[] letters = { "D", "E", "F", "G", "H" };
            foreach (string letter in letters)
            {
                string id = letter.ToLowerInvariant();
                SaveDefinition(new WeaponDefinition
                {
                    id = id,
                    displayName = letter,
                    shortName = letter,
                    ownedByDefault = false,
                    infiniteAmmo = false,
                    startAmmo = 0,
                    maxAmmo = 60,
                    pickupAmmo = 30,
                    fireInterval = WeaponTuning.DefaultFireInterval,
                    burstCount = WeaponTuning.DefaultBurstCount,
                    burstShotInterval = WeaponTuning.DefaultBurstShotInterval,
                    damage = WeaponTuning.DefaultDamage,
                    spreadDegrees = WeaponTuning.DefaultSpreadDegrees,
                    tracerColor = WeaponTuning.TracerColorDefault,
                }, id, "Weapon_" + letter);
            }

            AssetDatabase.SaveAssets();
        }

        private static void SaveDefinition(WeaponDefinition definition, string id, string prefabName)
        {
            string letter = id.ToUpperInvariant();
            string assetPath = $"{DefinitionsFolder}/Weapon_{letter}.asset";
            string prefabPath = $"{PrefabsRoot}/Weapons/{prefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Module4Configurator] Weapon prefab missing: " + prefabPath);
            }
            else
            {
                definition.prefab = prefab.GetComponent<WeaponView>();
                if (definition.prefab == null)
                {
                    Debug.LogError("[Module4Configurator] Weapon prefab has no WeaponView: " + prefabPath);
                }
            }

            WeaponDefinition existing = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(definition, assetPath);
            }
            else
            {
                EditorUtility.CopySerialized(definition, existing);
                EditorUtility.SetDirty(existing);
            }
        }

        /// <summary>Loads Weapon_B..H definitions in strict slot order B,A,C,D,E,F,G,H.</summary>
        public static WeaponDefinition[] LoadWeaponDefinitions()
        {
            string[] order = { "B", "A", "C", "D", "E", "F", "G", "H" };
            var result = new WeaponDefinition[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                string path = $"{DefinitionsFolder}/Weapon_{order[i]}.asset";
                result[i] = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (result[i] == null)
                {
                    Debug.LogWarning("[Module4Configurator] Missing weapon definition: " + path);
                }
            }

            return result;
        }
    }
}
