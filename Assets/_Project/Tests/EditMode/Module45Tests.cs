using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Dev;
using QBLASTER.EditorTools;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Modules 4-5: weapon definitions and constants, spread/delay formulas,
    /// inventory slot rules (collect/equip/ammo/fallback/deferred), prefab structure (weapons, player
    /// weapon components, mannequins, wall gun, pickups, arsenal target, pedestals) and the Module45Debug scene.
    /// </summary>
    public sealed class Module45Tests
    {
        private const string DefinitionsFolder = "Assets/_Project/Settings/Weapons";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string DebugScenePath = "Assets/_Project/Scenes/Dev/Module45Debug.unity";

        private static WeaponDefinition LoadDefinition(string letter)
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{DefinitionsFolder}/Weapon_{letter}.asset");
            Assert.IsNotNull(def, "Missing weapon definition " + letter);
            return def;
        }

        // ------------------------------------------------------------ definitions / math

        [Test]
        public void WeaponDefinitions_MatchMigrationTable()
        {
            WeaponDefinition b = LoadDefinition("B");
            Assert.AreEqual("b", b.id);
            Assert.AreEqual("ПИСТОЛЕТ", b.displayName);
            Assert.AreEqual("ПИСТ", b.shortName);
            Assert.IsTrue(b.ownedByDefault);
            Assert.IsTrue(b.infiniteAmmo);
            Assert.AreEqual(30, b.startAmmo);
            Assert.AreEqual(60, b.maxAmmo);
            Assert.AreEqual(30, b.pickupAmmo);
            Assert.AreEqual(0.24f, b.fireInterval, 1e-5f);
            Assert.AreEqual(1, b.burstCount);
            Assert.AreEqual(0.08f, b.burstShotInterval, 1e-5f);
            Assert.AreEqual(5, b.damage);
            Assert.AreEqual(3.6f, b.spreadDegrees, 1e-5f);
            AssertColor(new Color(0.4f, 0.86f, 1f), b.tracerColor);
            Assert.IsNotNull(b.prefab);
            Assert.AreEqual("Weapon_B", b.prefab.name);
            CollectionAssert.AreEquivalent(new[] { "shotB1", "shot2B", "shot3B" }, b.shotSounds.Select(c => c.name).ToArray());

            WeaponDefinition a = LoadDefinition("A");
            Assert.AreEqual("a", a.id);
            Assert.AreEqual("ПП", a.displayName);
            Assert.IsFalse(a.ownedByDefault);
            Assert.IsFalse(a.infiniteAmmo);
            Assert.AreEqual(30, a.startAmmo);
            Assert.AreEqual(60, a.maxAmmo);
            Assert.AreEqual(0.08f, a.fireInterval, 1e-5f);
            Assert.AreEqual(1, a.burstCount);
            Assert.AreEqual(6, a.damage);
            Assert.AreEqual(3.6f, a.spreadDegrees, 1e-5f);
            AssertColor(new Color(1f, 0.82f, 0.18f), a.tracerColor);
            Assert.AreEqual("Weapon_A", a.prefab.name);
            Assert.AreEqual(0, a.shotSounds.Length, "A has no sound in the original.");

            WeaponDefinition c = LoadDefinition("C");
            Assert.AreEqual("c", c.id);
            Assert.AreEqual("3ПП", c.displayName);
            Assert.IsFalse(c.ownedByDefault);
            Assert.AreEqual(0.5f, c.fireInterval, 1e-5f);
            Assert.AreEqual(3, c.burstCount);
            Assert.AreEqual(0.08f, c.burstShotInterval, 1e-5f);
            Assert.AreEqual(10, c.damage);
            Assert.AreEqual(0f, c.spreadDegrees, 1e-6f);
            AssertColor(new Color(0.35f, 1f, 0.5f), c.tracerColor);
            Assert.AreEqual("Weapon_C", c.prefab.name);
            Assert.AreEqual(0, c.shotSounds.Length);

            foreach (string letter in new[] { "D", "E", "F", "G", "H" })
            {
                WeaponDefinition d = LoadDefinition(letter);
                Assert.AreEqual(letter.ToLowerInvariant(), d.id);
                Assert.AreEqual(letter, d.displayName);
                Assert.AreEqual(letter, d.shortName);
                Assert.IsFalse(d.ownedByDefault);
                Assert.IsFalse(d.infiniteAmmo);
                Assert.AreEqual(0, d.startAmmo);
                Assert.AreEqual(60, d.maxAmmo);
                Assert.AreEqual(0.12f, d.fireInterval, 1e-5f, letter + " default interval");
                Assert.AreEqual(1, d.burstCount);
                Assert.AreEqual(0.08f, d.burstShotInterval, 1e-5f);
                Assert.AreEqual(10, d.damage);
                Assert.AreEqual(0f, d.spreadDegrees, 1e-6f);
                Assert.AreEqual("Weapon_" + letter, d.prefab.name);
                Assert.AreEqual(0, d.shotSounds.Length);
            }
        }

        [Test]
        public void WeaponTuning_AndEntityNumbers_MatchMigration()
        {
            Assert.AreEqual(0.1f, WeaponTuning.FireInputDelay, 1e-6f);
            Assert.AreEqual(0.18f, WeaponTuning.FireHold, 1e-6f);
            Assert.AreEqual(0.08f, WeaponTuning.FireRaiseTime, 1e-6f);
            Assert.AreEqual(0.14f, WeaponTuning.FireLowerTime, 1e-6f);
            Assert.AreEqual(8f, WeaponTuning.FireWeightSpeed, 1e-6f);
            Assert.AreEqual(70f, WeaponTuning.TracerSpeed, 1e-6f);
            Assert.AreEqual(100f, WeaponTuning.HitRange, 1e-6f);
            Assert.AreEqual(0.015f, WeaponTuning.MinHitDelay, 1e-6f);
            Assert.AreEqual(0.7f, WeaponTuning.MaxHitDelay, 1e-6f);
            Assert.AreEqual(1.35f, WeaponTuning.WeaponScale, 1e-6f);

            Assert.AreEqual(100, Mannequin.DefaultMaxHealth);
            Assert.AreEqual(0.1f, Mannequin.HitFlashTime, 1e-6f);
            Assert.AreEqual(1.72f, Mannequin.HeadMinLocalY, 1e-6f);
            Assert.AreEqual(1.25f, Hitbox.HeadDamageMultiplier, 1e-6f);
            Assert.AreEqual(13, Hitbox.ScaleDamage(10, Hitbox.HeadDamageMultiplier));
            Assert.AreEqual(26, Hitbox.ScaleDamage(WallGun.Damage, Hitbox.HeadDamageMultiplier));
            Assert.AreEqual(1.1f, Mannequin.RobotBlowCenterHeight, 1e-6f);
            Assert.AreEqual(10f, MannequinManager.RespawnTime, 1e-6f);
            Assert.AreEqual(3.0f, WallGun.FireInterval, 1e-6f);
            Assert.AreEqual(21, WallGun.Damage);
            Assert.AreEqual(60f, WallGun.MaxDistance, 1e-6f);
            Assert.AreEqual(55f, WallGun.TracerSpeed, 1e-6f);
            Assert.AreEqual(0.09f, WallGun.FlashTime, 1e-6f);
            AssertColor(new Color(1f, 0.28f, 0.16f), WallGun.TracerColor);
            Assert.AreEqual(100, ArsenalTarget.DefaultMaxHealth);
            Assert.AreEqual(5f, ArsenalTarget.RespawnTime, 1e-6f);
            Assert.AreEqual(8f, WeaponPickup.DefaultRespawnTime, 1e-6f);
            Assert.AreEqual(30, WeaponPickup.DefaultAmmo);
            Assert.AreEqual(1.4f, WeaponPickup.DefaultSpinSpeed, 1e-6f);
            Assert.AreEqual(0.08f, WeaponPickup.DefaultBobHeight, 1e-6f);
            Assert.AreEqual(8f, ArsenalPickup.DefaultRespawnTime, 1e-6f);
            Assert.AreEqual(30, ArsenalPickup.DefaultAmmo);
        }

        [Test]
        public void WeaponFiringMath_SpreadConeAndHitDelay()
        {
            Vector3 forward = Vector3.forward;
            Assert.AreEqual(forward, WeaponFiringMath.ApplySpread(forward, 0f));

            float[] samples = { 0f, 0.0f, 0.25f, 0.2f, 0.5f, 0.5f, 0.75f, 0.3f, 1f, 0.9f, 0.1f, 0.8f };
            int index = 0;
            System.Func<float> rng = () => samples[index++ % samples.Length];
            for (int i = 0; i < 6; i++)
            {
                Vector3 dir = WeaponFiringMath.ApplySpread(forward, 3.6f, rng);
                float angle = Vector3.Angle(forward, dir);
                Assert.LessOrEqual(angle, 3.6f + 1e-3f, "spread must stay inside the 3.6 deg cone");
                Assert.AreEqual(1f, dir.magnitude, 1e-4f, "spread direction is normalized");
            }

            Vector3 up = WeaponFiringMath.ApplySpread(Vector3.up, 2f, () => 0.5f);
            Assert.AreEqual(1f, up.magnitude, 1e-4f, "near-vertical aim still produces a valid unit vector");

            // clamp(distance / 70, 0.015, 0.7)
            Assert.AreEqual(0.1f, WeaponFiringMath.HitDelay(7f), 1e-5f);
            Assert.AreEqual(0.5f, WeaponFiringMath.HitDelay(35f), 1e-5f);
            Assert.AreEqual(0.015f, WeaponFiringMath.HitDelay(0.1f), 1e-6f);
            Assert.AreEqual(0.7f, WeaponFiringMath.HitDelay(100f), 1e-6f);
            Assert.AreEqual(0.7f, WeaponFiringMath.HitDelay(1000f), 1e-6f);
            Assert.AreEqual(0.05f, WeaponFiringMath.HitDelay(1f, 55f, 0.05f, 0.8f), 1e-5f);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-4f, "color.r");
            Assert.AreEqual(expected.g, actual.g, 1e-4f, "color.g");
            Assert.AreEqual(expected.b, actual.b, 1e-4f, "color.b");
        }

        // ------------------------------------------------------------ inventory

        private static WeaponInventory CreateInventory(out GameObject go)
        {
            go = new GameObject("InventoryTest");
            var inventory = go.AddComponent<WeaponInventory>();
            inventory.Configure(Module4Configurator.LoadWeaponDefinitions());
            inventory.Initialize();
            return inventory;
        }

        [Test]
        public void WeaponInventory_SlotsRulesCollectAndEquip()
        {
            WeaponInventory inventory = CreateInventory(out GameObject go);
            try
            {
                Assert.AreEqual(8, inventory.SlotCount);
                CollectionAssert.AreEqual(new[] { "b", "a", "c", "d", "e", "f", "g", "h" }, inventory.Slots.Select(s => s.Id).ToArray());
                Assert.AreEqual(0, inventory.ActiveIndex, "B is active by default");
                WeaponSlot b = inventory.Slots[0];
                Assert.IsTrue(b.Owned);
                Assert.IsTrue(b.Infinite);
                Assert.AreEqual(30, b.Ammo, "B stores 30 rounds in the slot but displays infinity");
                Assert.IsTrue(b.CanEquip);
                for (int i = 1; i < 8; i++)
                {
                    Assert.IsFalse(inventory.Slots[i].Owned, inventory.Slots[i].Id + " starts unowned");
                    Assert.AreEqual(0, inventory.Slots[i].Ammo);
                    Assert.IsFalse(inventory.Slots[i].CanEquip);
                }

                int changed = 0;
                int activeChanged = 0;
                int lastActive = -1;
                inventory.Changed += () => changed++;
                inventory.ActiveChanged += index => { activeChanged++; lastActive = index; };

                // Unusable slots cannot be equipped and emit no events.
                inventory.EquipSlot(1);
                inventory.EquipSlot(3);
                inventory.EquipSlot(-1);
                inventory.EquipSlot(99);
                Assert.AreEqual(0, changed);
                Assert.AreEqual(0, activeChanged);

                // Re-equipping the same slot only emits Changed.
                inventory.EquipSlot(0);
                Assert.AreEqual(1, changed);
                Assert.AreEqual(0, activeChanged);

                // Unknown weapon ids are ignored.
                inventory.Collect("zz", 30);
                Assert.AreEqual(1, changed);
                Assert.AreEqual(0, activeChanged);

                // First acquisition of A: owned, 30 rounds, auto-equips.
                inventory.Collect("a", 30);
                Assert.AreEqual(1, inventory.ActiveIndex);
                Assert.IsTrue(inventory.Slots[1].Owned);
                Assert.AreEqual(30, inventory.Slots[1].Ammo);
                Assert.AreEqual(1, activeChanged);
                Assert.AreEqual(1, lastActive);
                Assert.AreEqual(2, changed);

                // Additional ammo for an owned weapon clamps to 60 and never changes the selection.
                inventory.EquipSlot(0);
                Assert.AreEqual(0, inventory.ActiveIndex);
                changed = 0;
                activeChanged = 0;
                inventory.Collect("a", 100);
                Assert.AreEqual(60, inventory.Slots[1].Ammo, "A max ammo is 60");
                Assert.AreEqual(0, inventory.ActiveIndex, "collecting ammo for an owned weapon must not switch back");
                Assert.AreEqual(0, activeChanged);
                Assert.AreEqual(1, changed);

                inventory.AddAmmo("a", -1000);
                Assert.AreEqual(0, inventory.Slots[1].Ammo, "AddAmmo clamps to 0");
                inventory.AddAmmo("b", 30);
                Assert.AreEqual(30, inventory.Slots[0].Ammo, "infinite weapon ignores AddAmmo");
                Assert.AreEqual(-1, inventory.FindSlot("nope"));
                Assert.AreEqual(1, inventory.FindSlot("a"));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WeaponInventory_ConsumeAmmo_LastShotDefersFallbackToPistol()
        {
            WeaponInventory inventory = CreateInventory(out GameObject go);
            try
            {
                var activeHistory = new List<int>();
                inventory.ActiveChanged += index => activeHistory.Add(index);

                inventory.Collect("a", 2);
                Assert.AreEqual(1, inventory.ActiveIndex, "A auto-equipped");
                Assert.AreEqual(2, inventory.Slots[1].Ammo);

                Assert.IsTrue(inventory.ConsumeAmmo(1));
                Assert.AreEqual(1, inventory.Slots[1].Ammo);
                Assert.IsFalse(inventory.HasPendingFallback);

                // Last shot: consumes ammo and returns true while the weapon stays active until the deferred switch.
                Assert.IsTrue(inventory.ConsumeAmmo(1), "last shot must fire with the current weapon");
                Assert.AreEqual(0, inventory.Slots[1].Ammo);
                Assert.AreEqual(1, inventory.ActiveIndex, "fallback switch is deferred until after the shot");
                Assert.IsTrue(inventory.HasPendingFallback);
                Assert.IsTrue(inventory.Slots[1].Owned, "empty weapon remains owned");

                // EquipSlot refuses the empty slot.
                inventory.EquipSlot(1);
                Assert.AreEqual(1, inventory.ActiveIndex);

                inventory.ResolveDeferredFallback();
                Assert.AreEqual(0, inventory.ActiveIndex, "deferred switch goes to fallback pistol B");
                Assert.AreEqual(0, inventory.Slots[1].Ammo);
                CollectionAssert.AreEqual(new[] { 1, 0 }, activeHistory.ToArray());

                // B is infinite: ConsumeAmmo always succeeds without spending ammo.
                Assert.IsTrue(inventory.ConsumeAmmo(1));
                Assert.IsTrue(inventory.ConsumeAmmo(5));
                Assert.AreEqual(30, inventory.Slots[0].Ammo);

                // Collecting ammo for the owned-but-empty A restores it without auto-equipping; it can then be equipped.
                inventory.Collect("a", 5);
                Assert.AreEqual(5, inventory.Slots[1].Ammo);
                Assert.AreEqual(0, inventory.ActiveIndex, "ammo pickup for an owned weapon does not auto-equip");
                inventory.EquipSlot(1);
                Assert.AreEqual(1, inventory.ActiveIndex);

                // Asking for more ammo than available fails without spending and without immediate fallback (ammo > 0).
                Assert.IsFalse(inventory.ConsumeAmmo(10));
                Assert.AreEqual(5, inventory.Slots[1].Ammo);
                Assert.AreEqual(1, inventory.ActiveIndex);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WeaponInventory_DtoHAndClamps()
        {
            WeaponInventory inventory = CreateInventory(out GameObject go);
            try
            {
                inventory.EquipSlot(3);
                Assert.AreEqual(0, inventory.ActiveIndex, "unowned D cannot be equipped");

                // D-H are placeholders: once collected they become owned and auto-equip like any newly acquired slot.
                inventory.Collect("d", 30);
                Assert.IsTrue(inventory.Slots[3].Owned);
                Assert.AreEqual(30, inventory.Slots[3].Ammo);
                Assert.AreEqual(3, inventory.ActiveIndex);

                inventory.Collect("h", 1000);
                Assert.AreEqual(60, inventory.Slots[7].Ammo, "ammo clamps to max 60");
                Assert.AreEqual(7, inventory.ActiveIndex);

                inventory.Collect("c", 30);
                Assert.AreEqual(2, inventory.ActiveIndex);
                inventory.EquipSlot(3);
                Assert.AreEqual(3, inventory.ActiveIndex, "owned D with ammo can be selected");
                inventory.EquipSlot(2);
                Assert.AreEqual(2, inventory.ActiveIndex, "owned C with ammo can be selected");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------ prefab structure

        [Test]
        public void Module4Prefabs_HaveWeaponViewAndPlayerWeaponComponents()
        {
            foreach (string letter in Module2PrefabBuilder.Letters)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Weapons/Weapon_{letter}.prefab");
                Assert.IsNotNull(prefab);
                var view = prefab.GetComponent<WeaponView>();
                Assert.IsNotNull(view, "Weapon_" + letter + " needs WeaponView");
                Assert.IsNotNull(view.Grip);
                Assert.IsNotNull(view.Muzzle);
                Assert.IsNotNull(view.Up);
                Assert.IsNotNull(view.Flash);
                Assert.AreEqual("Grip", view.Grip.name);
                Assert.AreEqual("Muzzle", view.Muzzle.name);
                Assert.AreEqual("Flash", view.Flash.name);
            }

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(player);
            var inventory = player.GetComponent<WeaponInventory>();
            var mount = player.GetComponent<WeaponMount>();
            var weapons = player.GetComponent<PlayerWeaponController>();
            var controller = player.GetComponent<PlayerController>();
            Assert.IsNotNull(inventory);
            Assert.IsNotNull(mount);
            Assert.IsNotNull(weapons);
            Assert.AreSame(inventory, controller.Inventory);
            Assert.AreSame(weapons, controller.Weapons);

            var so = new SerializedObject(inventory);
            SerializedProperty defs = so.FindProperty("definitions");
            Assert.AreEqual(8, defs.arraySize);
            string[] ids = new string[8];
            for (int i = 0; i < 8; i++)
            {
                ids[i] = ((WeaponDefinition)defs.GetArrayElementAtIndex(i).objectReferenceValue).id;
            }

            CollectionAssert.AreEqual(new[] { "b", "a", "c", "d", "e", "f", "g", "h" }, ids);

            Assert.IsNotNull(mount.WeaponSocket);
            Assert.AreEqual("WeaponSocket", mount.WeaponSocket.name);
            Assert.IsNotNull(mount.HandBone);
            Assert.AreEqual("hand.r", mount.HandBone.name);
            Assert.IsNotNull(mount.AimPivot);
            Assert.AreEqual("WeaponAimPivot", mount.AimPivot.name);
            Assert.AreSame(mount.WeaponSocket, mount.AimPivot.parent);
            Assert.IsNull(mount.CurrentView, "weapon is attached at runtime by PlayerWeaponController");
            Assert.IsNotNull(weapons.BlasterBProfile, "B shot profile must be wired");
            Assert.AreEqual(3, weapons.BlasterBProfile.shotClips.Length);
            Assert.AreEqual(-3f, weapons.BlasterBProfile.volumeDb, 1e-4f);

            Assert.IsNotNull(Module2PrefabBuilder.FindDeepChild(player.transform, "WeaponAimPivot"));
            Assert.AreEqual(0f, mount.AimPivot.localPosition.x, 1e-5f);
            Assert.AreEqual(1f, mount.AimPivot.localScale.x, 1e-5f);
        }

        [Test]
        public void Module5Prefabs_HaveTargetsPickupsTurretAndPedestals()
        {
            // Mannequins: Mannequin + HitFlashOverlay (6 skinned sources, mannequin overlay material).
            foreach (string name in new[] { "Mannequin_Neutral", "Mannequin_Blue", "Mannequin_Red" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Props/{name}.prefab");
                Assert.IsNotNull(prefab);
                var mannequin = prefab.GetComponent<Mannequin>();
                Assert.IsNotNull(mannequin, name + " needs Mannequin");
                Assert.AreEqual(100, mannequin.MaxHealth);
                Assert.IsTrue(mannequin.IsAlive);
                var overlay = prefab.GetComponent<HitFlashOverlay>();
                Assert.IsNotNull(overlay, name + " needs HitFlashOverlay");
                Assert.AreEqual(6, overlay.SkinnedSourceCount);
                Assert.AreEqual(0, overlay.MeshSourceCount);
                Assert.IsNotNull(overlay.OverlayMaterial);
                Assert.AreEqual("Mat_HitFlashMannequin", overlay.OverlayMaterial.name);
                AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Props/Mat_HitFlashMannequin.mat");
            }

            // Wall gun: WallGun component, dark muzzle light.
            var wallGunPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Props/WallGun.prefab");
            Assert.IsNotNull(wallGunPrefab.GetComponent<WallGun>());
            Assert.AreEqual(0f, wallGunPrefab.transform.Find("Aim/MuzzleLight").GetComponent<Light>().intensity, 1e-5f);

            // Arena pickups A/C.
            foreach (var expectation in new[] { ("WeaponPickup_A", "a"), ("WeaponPickup_C", "c") })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Props/{expectation.Item1}.prefab");
                var pickup = prefab.GetComponent<WeaponPickup>();
                Assert.IsNotNull(pickup, expectation.Item1 + " needs WeaponPickup");
                Assert.AreEqual(expectation.Item2, pickup.WeaponId);
                Assert.AreEqual(30, pickup.Ammo);
                Assert.AreEqual(8f, pickup.RespawnTime, 1e-5f);
                Assert.AreEqual(1.4f, pickup.SpinSpeed, 1e-5f);
                Assert.AreEqual(0.08f, pickup.BobHeight, 1e-5f);
                Assert.IsNotNull(pickup.GunPivot);
                Assert.IsNotNull(pickup.LabelObject);
                Assert.IsNotNull(pickup.LightObject);
                Assert.AreEqual(GameLayers.Pickup, prefab.layer);
            }

            // Arsenal target prefab.
            var targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Props/ArsenalTarget.prefab");
            var target = targetPrefab.GetComponent<ArsenalTarget>();
            Assert.IsNotNull(target);
            Assert.AreEqual(1, target.SlotNumber);
            Assert.AreEqual(100, target.MaxHealth);
            Assert.IsNotNull(target.HealthLabel);
            Assert.AreEqual("01  //  100 HP", target.HealthLabel.text);
            Assert.IsNotNull(target.HitFlash);
            Assert.AreEqual("Mat_HitFlashTarget", target.HitFlash.OverlayMaterial.name);
            Assert.GreaterOrEqual(target.HitFlash.MeshSourceCount, 1);
            Assert.IsTrue(target.IsEnemyOf("blue"), "arsenal target ignores teams");
            Assert.IsTrue(target.IsEnemyOf("red"));
            Assert.IsFalse(target.IsHeadshot(Vector3.up * 10f), "arsenal target has no headshots");

            // Arsenal pedestals B/A/C.
            foreach (var expectation in new[]
                     {
                         (Module45PrefabBuilder.PedestalBPrefabPath, "b", "B"),
                         (Module45PrefabBuilder.PedestalAPrefabPath, "a", "A"),
                         (Module45PrefabBuilder.PedestalCPrefabPath, "c", "C"),
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(expectation.Item1);
                Assert.IsNotNull(prefab, "Missing pedestal prefab " + expectation.Item1);
                Assert.AreEqual(GameLayers.Pickup, prefab.layer);
                var trigger = prefab.GetComponent<CapsuleCollider>();
                Assert.IsNotNull(trigger);
                Assert.IsTrue(trigger.isTrigger);
                Assert.AreEqual(1.25f, trigger.radius, 1e-5f);
                Assert.AreEqual(2.4f, trigger.height, 1e-5f);
                Assert.AreEqual(new Vector3(0f, 1.2f, 0f), trigger.center);
                var pickup = prefab.GetComponent<ArsenalPickup>();
                Assert.IsNotNull(pickup);
                Assert.AreEqual(expectation.Item2, pickup.WeaponId);
                Assert.AreEqual(30, pickup.Ammo);
                Assert.AreEqual(8f, pickup.RespawnTime, 1e-5f);
                SerializedObject so = new SerializedObject(pickup);
                Assert.IsNotNull(so.FindProperty("weaponObject").objectReferenceValue, "Weapon display ref");
                Assert.IsNotNull(so.FindProperty("letterObject").objectReferenceValue, "WeaponLetter ref");
                Assert.IsNotNull(so.FindProperty("lightObject").objectReferenceValue, "WeaponLight ref");
                Assert.IsNotNull(prefab.transform.Find("Base"));
                Assert.IsNotNull(prefab.transform.Find("Ring"));
                Assert.IsNotNull(prefab.transform.Find("Column"));
                Assert.IsNotNull(prefab.transform.Find("Top"));
                Assert.IsNotNull(prefab.transform.Find("Body"));
                Assert.IsNotNull(prefab.transform.Find("WeaponLetter"));
                Assert.IsNotNull(prefab.transform.Find("Weapon"));
                Assert.IsNotNull(prefab.transform.Find("WeaponLight"));
                Assert.IsNotNull(prefab.transform.Find("Weapon").GetComponent<WeaponView>(), "pedestal Weapon display must be a WeaponView prefab");
            }

            var emptyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Module45PrefabBuilder.PedestalEmptyPrefabPath);
            Assert.IsNotNull(emptyPrefab);
            Assert.IsNull(emptyPrefab.GetComponent<ArsenalPickup>(), "Empty pedestal has no pickup trigger");
            Assert.IsNull(emptyPrefab.GetComponent<Collider>(), "Empty pedestal root has no trigger collider");
            Assert.IsNotNull(emptyPrefab.transform.Find("Ring"));
            Assert.AreEqual("Mat_PedestalRingEmpty", emptyPrefab.transform.Find("Ring").GetComponent<Renderer>().sharedMaterial.name);
        }

        // ------------------------------------------------------------ debug scene

        [Test]
        public void Module45DebugScene_HasPlayerManagerTargetsPedestalsWallGunAndHud()
        {
            Assert.IsTrue(System.IO.File.Exists(DebugScenePath));
            Assert.IsTrue(System.IO.File.Exists(DebugScenePath), "Module45Debug scene asset is kept for dev checks");
            Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == DebugScenePath && s.enabled), "legacy Module45Debug is excluded from the final player build");

            bool openedHere = false;
            Scene scene = SceneManager.GetSceneByPath(DebugScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(DebugScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Transform root = roots.Select(r => r.transform).FirstOrDefault(t => t.name == "Module45Debug");
                Assert.IsNotNull(root, "Module45Debug root missing");

                PlayerController player = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).FirstOrDefault();
                MannequinManager manager = roots.SelectMany(r => r.GetComponentsInChildren<MannequinManager>(true)).FirstOrDefault();
                WallGun wallGun = roots.SelectMany(r => r.GetComponentsInChildren<WallGun>(true)).FirstOrDefault();
                Module45DebugHud hud = roots.SelectMany(r => r.GetComponentsInChildren<Module45DebugHud>(true)).FirstOrDefault();
                Assert.IsNotNull(player);
                Assert.IsNotNull(manager);
                Assert.IsNotNull(wallGun);
                Assert.IsNotNull(hud);
                Assert.AreEqual(new Vector3(0f, 0f, -6f), player.transform.position, "Player spawn (0,0,-6)");
                Assert.IsNotNull(manager.TeamBluePrefab);
                Assert.IsNotNull(manager.TeamRedPrefab);
                Assert.AreSame(player, new SerializedObject(hud).FindProperty("player").objectReferenceValue);
                Assert.AreSame(manager, new SerializedObject(hud).FindProperty("mannequinManager").objectReferenceValue);

                ArsenalTarget[] targets = roots.SelectMany(r => r.GetComponentsInChildren<ArsenalTarget>(true)).OrderBy(t => t.SlotNumber).ToArray();
                Assert.AreEqual(8, targets.Length, "8 arsenal targets");
                for (int i = 0; i < 8; i++)
                {
                    Assert.AreEqual(i + 1, targets[i].SlotNumber);
                    Assert.AreEqual(Module45SceneBuilder.TargetPositions[i], targets[i].transform.position);
                    Assert.IsNotNull(targets[i].HealthLabel);
                    Assert.AreEqual("ArsenalTarget_" + (i + 1).ToString("00"), targets[i].name);
                }

                ArsenalPickup[] pedestals = roots.SelectMany(r => r.GetComponentsInChildren<ArsenalPickup>(true)).OrderBy(p => p.WeaponId).ToArray();
                Assert.AreEqual(3, pedestals.Length);
                CollectionAssert.AreEquivalent(new[] { "a", "b", "c" }, pedestals.Select(p => p.WeaponId).ToArray());
                Assert.IsNotNull(root.Find("Pedestal_Empty"));
                Assert.IsNotNull(root.Find("WeaponPickup_A"));
                Assert.IsNotNull(root.Find("WeaponPickup_C"));
                Assert.IsNotNull(root.Find("CameraCeiling"));
                Assert.AreEqual(GameLayers.CameraBlocker, root.Find("CameraCeiling").gameObject.layer);

                PlayerCamera cameraRig = player.CameraRig;
                Assert.IsNotNull(cameraRig.DeathCamera, "Death camera prototype wired in debug scene");
                Assert.IsFalse(cameraRig.DeathCamera.enabled);
                Assert.IsFalse(cameraRig.DeathListener.enabled);
                Assert.IsTrue(cameraRig.GameplayCamera.enabled);
                int listeners = roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(l => l.enabled);
                Assert.AreEqual(1, listeners, "exactly one active AudioListener in Module45Debug");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
