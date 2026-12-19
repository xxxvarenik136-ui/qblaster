using QBLASTER.Core;
using QBLASTER.Level;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the arsenal pedestal prefabs (B, A, C with weapon display/trigger/ArsenalPickup; Empty for D-H).
    /// Layout mirrors Godot arsenal.tscn Pedestal (Base/Ring/Column/Top/SlotNumber/Body/WeaponLetter/Weapon/WeaponLight/PickupTrigger).
    /// </summary>
    public static class Module45PrefabBuilder
    {
        public const string PedestalBPrefabPath = "Assets/_Project/Prefabs/Props/ArsenalPedestal_B.prefab";
        public const string PedestalAPrefabPath = "Assets/_Project/Prefabs/Props/ArsenalPedestal_A.prefab";
        public const string PedestalCPrefabPath = "Assets/_Project/Prefabs/Props/ArsenalPedestal_C.prefab";
        public const string PedestalEmptyPrefabPath = "Assets/_Project/Prefabs/Props/ArsenalPedestal_Empty.prefab";

        public static void BuildArsenalPedestalPrefabs()
        {
            Mesh baseMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_PedestalBase", 0.68f, 0.78f, 0.16f, 32);
            Mesh ringMesh = MeshFactory.CreateOrUpdateTorus("Torus_PedestalRing", 0.6f, 0.7f, 32, 8);
            Mesh columnMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_PedestalColumn", 0.16f, 0.26f, 0.92f, 24);
            Mesh topMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_PedestalTop", 0.38f, 0.40f, 0.07f, 32);
            Material dark = Module2PrefabBuilder.Mat("Props/Mat_Pedestal");
            Material ringGlow = Module2PrefabBuilder.Mat("Props/Mat_PedestalRing");
            Material ringEmpty = MaterialFactory.CreateOrUpdateLit(
                Module4Configurator.MaterialsRoot + "/Props/Mat_PedestalRingEmpty.mat",
                new Color(0.2f, 0.36f, 0.46f),
                0f,
                0.6f);

            BuildWeaponPedestal(
                "b",
                "ArsenalPedestal_B",
                "B",
                "01",
                new Color(0.16f, 0.78f, 1f),
                new Color(0.16f, 0.78f, 1f),
                baseMesh,
                ringMesh,
                columnMesh,
                topMesh,
                dark,
                ringGlow);

            BuildWeaponPedestal(
                "a",
                "ArsenalPedestal_A",
                "A",
                "02",
                new Color(1f, 0.72f, 0.2f),
                new Color(1f, 0.82f, 0.3f),
                baseMesh,
                ringMesh,
                columnMesh,
                topMesh,
                dark,
                ringGlow);

            BuildWeaponPedestal(
                "c",
                "ArsenalPedestal_C",
                "C",
                "03",
                new Color(0.3f, 1f, 0.5f),
                new Color(0.45f, 1f, 0.58f),
                baseMesh,
                ringMesh,
                columnMesh,
                topMesh,
                dark,
                ringGlow);

            BuildEmptyPedestal(baseMesh, ringMesh, columnMesh, topMesh, dark, ringEmpty, "04");
        }

        private static void BuildWeaponPedestal(
            string weaponId,
            string prefabName,
            string letter,
            string slotText,
            Color glowColor,
            Color letterColor,
            Mesh baseMesh,
            Mesh ringMesh,
            Mesh columnMesh,
            Mesh topMesh,
            Material dark,
            Material ringGlow)
        {
            var root = Module2PrefabBuilder.NewObject(prefabName, null, Vector3.zero, GameLayers.Pickup);

            // Pickup trigger: cylinder r=1.25 h=2.4 center y=1.2 (closest Unity shape: capsule trigger).
            var trigger = root.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.2f, 0f);
            trigger.radius = 1.25f;
            trigger.height = 2.4f;
            trigger.direction = 1;

            BuildPedestalVisuals(root.transform, slotText, baseMesh, ringMesh, columnMesh, topMesh, dark, ringGlow);

            // Solid body collider on World (blocks walking; bullets hit it, no BulletDecalSurface).
            var body = Module2PrefabBuilder.NewObject("Body", root.transform, Vector3.zero, GameLayers.World);
            var bodyCollider = body.AddComponent<CapsuleCollider>();
            bodyCollider.center = new Vector3(0f, 0.7f, 0f);
            bodyCollider.radius = 0.82f;
            bodyCollider.height = 1.4f;
            bodyCollider.direction = 1;

            TextMeshPro letterLabel = Module2PrefabBuilder.AddWorldLabel(
                "WeaponLetter",
                root.transform,
                letter,
                8f,
                0.72f,
                letterColor,
                new Color(0.01f, 0.03f, 0.05f, 0.95f),
                new Vector3(0f, 0.72f, -0.82f),
                Module2PrefabBuilder.LoadFont("RussoOne"));

            string weaponPrefabPath = Module2PrefabBuilder.WeaponPrefabRoot + "/Weapon_" + letter + ".prefab";
            GameObject weapon = Module2PrefabBuilder.InstantiatePrefab(weaponPrefabPath, root.transform, new Vector3(0f, 1.34f, 0f), new Vector3(0f, -90f, 0f));
            if (weapon != null)
            {
                weapon.name = "Weapon";
                weapon.transform.localScale = Vector3.one * 2.2f;
            }

            GameObject weaponLight = Module2PrefabBuilder.AddPointLight("WeaponLight", root.transform, new Vector3(0f, 1.9f, -0.35f), glowColor, 0.7f, 3f);

            var pickup = root.AddComponent<ArsenalPickup>();
            pickup.Configure(weaponId, ArsenalPickup.DefaultAmmo, ArsenalPickup.DefaultRespawnTime, weapon, letterLabel.gameObject, weaponLight);

            string path = Module4Configurator.PrefabsRoot + "/Props/" + prefabName + ".prefab";
            Module2PrefabBuilder.SavePrefab(root, path);
        }

        private static void BuildEmptyPedestal(
            Mesh baseMesh,
            Mesh ringMesh,
            Mesh columnMesh,
            Mesh topMesh,
            Material dark,
            Material ringEmpty,
            string slotText)
        {
            var root = Module2PrefabBuilder.NewObject("ArsenalPedestal_Empty", null, Vector3.zero, GameLayers.World);
            BuildPedestalVisuals(root.transform, slotText, baseMesh, ringMesh, columnMesh, topMesh, dark, ringEmpty);

            var body = Module2PrefabBuilder.NewObject("Body", root.transform, Vector3.zero, GameLayers.World);
            var bodyCollider = body.AddComponent<CapsuleCollider>();
            bodyCollider.center = new Vector3(0f, 0.7f, 0f);
            bodyCollider.radius = 0.82f;
            bodyCollider.height = 1.4f;
            bodyCollider.direction = 1;

            Module2PrefabBuilder.SavePrefab(root, PedestalEmptyPrefabPath);
        }

        private static void BuildPedestalVisuals(
            Transform parent,
            string slotText,
            Mesh baseMesh,
            Mesh ringMesh,
            Mesh columnMesh,
            Mesh topMesh,
            Material dark,
            Material ringMaterial)
        {
            Module2PrefabBuilder.AddMesh("Base", parent, baseMesh, new Vector3(0f, 0.08f, 0f), Vector3.zero, Vector3.one, dark);
            Module2PrefabBuilder.AddMesh("Ring", parent, ringMesh, new Vector3(0f, 0.17f, 0f), Vector3.zero, Vector3.one, ringMaterial);
            Module2PrefabBuilder.AddMesh("Column", parent, columnMesh, new Vector3(0f, 0.62f, 0f), Vector3.zero, Vector3.one, dark);
            Module2PrefabBuilder.AddMesh("Top", parent, topMesh, new Vector3(0f, 1.11f, 0f), Vector3.zero, Vector3.one, dark);

            Module2PrefabBuilder.AddWorldLabel(
                "SlotNumber",
                parent,
                slotText,
                7f,
                0.62f,
                new Color(0.62f, 0.8f, 0.88f),
                new Color(0.01f, 0.03f, 0.05f, 0.95f),
                new Vector3(0f, 0.24f, -0.74f),
                Module2PrefabBuilder.LoadFont("RussoOne"));
        }
    }
}
