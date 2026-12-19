using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Modules 4-5: weapon calibration/equip, B/A/C firing timings, burst, empty-mag
    /// fallback, hitscan delay + damage + decals + friendly fire, effects pool reuse, mannequins + manager
    /// respawn, wall gun, arsenal target, arena pickups and arsenal pedestals.
    /// </summary>
    public sealed class Module45PlayModeTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string PropsPath = "Assets/_Project/Prefabs/Props/";
        private const string TestSceneName = "Module45PlayModeTestScene";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private Scene _testScene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Scene existing = SceneManager.GetSceneByName(TestSceneName);
            _testScene = existing.IsValid() && existing.isLoaded
                ? existing
                : SceneManager.CreateScene(TestSceneName);
            SceneManager.SetActiveScene(_testScene);

            var leftovers = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene == _testScene || scene.name == "DontDestroyOnLoad" || scene.name.StartsWith("InitTestScene"))
                {
                    continue;
                }

                leftovers.Add(scene);
            }

            foreach (Scene scene in leftovers)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
                if (unload != null)
                {
                    while (!unload.isDone)
                    {
                        yield return null;
                    }
                }
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    UnityEngine.Object.Destroy(_cleanup[i]);
                }
            }

            _cleanup.Clear();
            yield return null;
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------ helpers

        private GameObject CreateBox(string name, Vector3 center, Vector3 size, int layer = GameLayers.World, bool decalSurface = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = center;
            go.transform.localScale = size;
            go.layer = layer;
            if (decalSurface)
            {
                go.AddComponent<BulletDecalSurface>();
            }

            _cleanup.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        private void CreateFloor(float topY = 0f, float sizeXZ = 70f)
        {
            CreateBox("TestFloor", new Vector3(0f, topY - 0.5f, 0f), new Vector3(sizeXZ, 1f, sizeXZ));
        }

        private PlayerController SpawnPlayer(Vector3 position, float yawDegrees = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "Player.prefab missing");
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, yawDegrees, 0f));
            instance.name = "TestPlayer";
            _cleanup.Add(instance);
            var playerInput = instance.GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = false;
            }

            return instance.GetComponent<PlayerController>();
        }

        private GameObject SpawnPrefab(string relativePath, Vector3 position, float yawDegrees = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsPath + relativePath + ".prefab");
            Assert.IsNotNull(prefab, "Missing prefab " + relativePath);
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, yawDegrees, 0f));
            _cleanup.Add(instance);
            return instance;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds, string description)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble > deadline)
                {
                    Assert.Fail("Timed out waiting for: " + description);
                }

                yield return null;
            }
        }

        private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance, string message)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, message + ".x");
            Assert.AreEqual(expected.y, actual.y, tolerance, message + ".y");
            Assert.AreEqual(expected.z, actual.z, tolerance, message + ".z");
        }

        private static void AssertColor(Color expected, Color actual, float tolerance = 2e-2f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "color.r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "color.g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "color.b");
        }

        // ------------------------------------------------------------ weapons / firing

        [UnityTest]
        public IEnumerator BlasterB_CalibratesMount_FirstDelayIntervalInfiniteAmmoAndSound()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "initial weapon equipped");
            PlayerWeaponController weapons = player.Weapons;
            WeaponMount mount = weapons.Mount;
            Assert.IsTrue(mount.IsCalibrated, "WeaponMount calibrated from Idle_A on the first LateUpdate");
            mount.SetHandOffset(Vector3.zero, Vector3.zero);
            yield return new WaitForEndOfFrame();
            Assert.AreEqual("Weapon_B", mount.CurrentView.name, "starter pistol B is equipped by default");
            Assert.AreEqual(WeaponTuning.WeaponScale, mount.CurrentView.transform.localScale.x, 1e-4f, "weapon scale 1.35");
            Assert.Less(Vector3.Distance(mount.Grip.position, mount.HandBone.position), 0.04f, "Grip sits in hand.r");
            Assert.AreEqual("hand.r", mount.HandBone.name);
            Assert.AreEqual("WeaponAimPivot", mount.AimPivot.name);
            Assert.AreEqual("WeaponSocket", mount.AimPivot.parent.name);
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.forward, player.transform.forward), 2f, "At idle (not firing, zero offset) the barrel (+Z) aims along player forward");
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.up, Vector3.up), 2f, "At idle (zero offset) the weapon top (+Y) points up");

            var shotTimes = new List<float>();
            var shotIds = new List<string>();
            int targetHits = 0;
            weapons.ShotFired += def => { shotTimes.Add(Time.time); shotIds.Add(def.id); };
            player.TargetHit += _ => targetHits++;

            // Aim horizontally so shots do not hit the floor.
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            float startTime = Time.time;
            player.StartFiring();
            yield return new WaitForSeconds(0.05f);
            Assert.AreEqual(0, weapons.TotalShotsFired, "first shot must wait for the 0.1 s FIRE_INPUT_DELAY");

            yield return WaitUntil(() => weapons.TotalShotsFired >= 1, 0.5f, "first B shot");
            Assert.AreEqual("b", shotIds[0]);
            Assert.Greater(shotTimes[0] - startTime, 0.08f, "first shot delay ~0.1 s");
            Assert.Less(shotTimes[0] - startTime, 0.18f, "first shot delay ~0.1 s");
            yield return WaitUntil(() => weapons.FireWeight > 0.999f && weapons.FirePoseWeight > 0.999f, 0.4f, "fire weight and fire pose raised");
            // Let LateUpdate pose the arm and aim pivot at weight 1 before measuring.
            yield return new WaitForEndOfFrame();
            float aimAngle = Vector3.Angle(mount.CurrentView.transform.forward, player.transform.forward);
            float upAngle = Vector3.Angle(mount.CurrentView.transform.up, Vector3.up);
            Assert.Less(aimAngle, 2f, "During firing the barrel (+Z) aims along player forward");
            Assert.Less(upAngle, 2f, "During firing the weapon top (+Y) points up");

            yield return new WaitForSeconds(0.5f);
            Assert.GreaterOrEqual(weapons.TotalShotsFired, 3, "B keeps auto-firing at 0.24 s while held");
            for (int i = 1; i < shotTimes.Count; i++)
            {
                float gap = shotTimes[i] - shotTimes[i - 1];
                Assert.AreEqual(0.24f, gap, 0.04f, "B fire interval 0.24 s");
            }

            player.StopFiring();
            int shotsAfterStop = weapons.TotalShotsFired;
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(shotsAfterStop, weapons.TotalShotsFired, "releasing fire stops shooting");
            Assert.IsTrue(shotIds.All(id => id == "b"));
            Assert.IsTrue(player.Inventory.ActiveSlot.Infinite, "B is infinite");
            Assert.AreEqual(30, player.Inventory.Slots[0].Ammo, "infinite B never loses slot ammo");
            Assert.AreEqual(shotsAfterStop, weapons.ShotSoundCount, "every B shot plays one random sound clip");
            Assert.IsTrue(weapons.BlasterBProfile != null && weapons.BlasterBProfile.HasClips);
            Assert.AreEqual(0, targetHits);

            yield return WaitUntil(() => weapons.FireWeight <= 0.001f && weapons.FirePoseWeight <= 0.001f, 1.0f, "fire pose and aim weight lower back to 0");
            Assert.Less(weapons.FirePoseWeight, 0.01f);
            Assert.Less(weapons.FireWeight, 0.01f);
            yield return new WaitForEndOfFrame();
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.forward, player.transform.forward), 2f, "After releasing fire the idle weapon barrel (+Z) stays along player forward");
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.up, Vector3.up), 2f, "After releasing fire the idle weapon top (+Y) stays up");

            // Hand pose offsets move/rotate the weapon in player-local axes and can be reset to zero.
            Vector3 offsetPosition = new Vector3(0.05f, 0.1f, 0.2f);
            Vector3 offsetEuler = new Vector3(10f, 20f, -5f);
            mount.SetHandOffset(offsetPosition, offsetEuler);
            yield return new WaitForEndOfFrame();
            Vector3 expectedGrip = mount.HandBone.position + player.transform.rotation * offsetPosition;
            Assert.Less(Vector3.Distance(mount.Grip.position, expectedGrip), 0.02f, "HandPositionOffset shifts the grip in player-local axes");
            Quaternion expectedRotation = player.transform.rotation * Quaternion.Euler(offsetEuler);
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.forward, expectedRotation * Vector3.forward), 2f, "HandRotationOffsetEuler rotates the barrel");
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.up, expectedRotation * Vector3.up), 2f, "HandRotationOffsetEuler rotates the weapon up");
            mount.SetHandOffset(Vector3.zero, Vector3.zero);
            yield return new WaitForEndOfFrame();
            Assert.Less(Vector3.Distance(mount.Grip.position, mount.HandBone.position), 0.04f, "Zero offset restores the grip in hand.r");
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.forward, player.transform.forward), 2f, "Zero offset restores forward aim");
        }

        [UnityTest]
        public IEnumerator WeaponMount_FollowsHandRotation_WhileWalking_AndAimsForwardWhileFiring()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            PlayerWeaponController weapons = player.Weapons;
            yield return WaitUntil(() => weapons != null && weapons.Mount.CurrentView != null && weapons.Mount.IsCalibrated, 1f, "B equipped and calibrated");
            WeaponMount mount = weapons.Mount;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            // Idle-tuned offsets matching the pose the player can set in the Inspector.
            mount.SetHandOffset(new Vector3(0f, -0.06f, 0f), new Vector3(80f, 4.93f, 0f));
            yield return new WaitForEndOfFrame();
            Quaternion idleHand = mount.HandBone.rotation;
            Quaternion idleRelative = Quaternion.Inverse(idleHand) * mount.CurrentView.transform.rotation;

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(
                () => player.AnimationController.CurrentClip == "Walking_A" || player.AnimationController.CurrentClip == "Running_A",
                1.5f,
                "locomotion animation while moving");
            float maxHandChange = 0f;
            double walkEnd = Time.timeAsDouble + 0.6;
            while (Time.timeAsDouble < walkEnd)
            {
                yield return null;
                Quaternion relativeNow = Quaternion.Inverse(mount.HandBone.rotation) * mount.CurrentView.transform.rotation;
                Assert.Less(Quaternion.Angle(idleRelative, relativeNow), 2f, "While walking the weapon keeps its hand-relative orientation");
                maxHandChange = Mathf.Max(maxHandChange, Quaternion.Angle(idleHand, mount.HandBone.rotation));
            }

            Assert.Greater(maxHandChange, 5f, "Walking animation rotates the hand, so the weapon swings with it instead of staying locked");

            // Firing returns to the aim pose (barrel forward, top up) even with the idle offset set.
            player.SetMoveInput(Vector2.zero);
            yield return new WaitForSeconds(0.4f);
            player.StartFiring();
            yield return WaitUntil(() => weapons.FireWeight > 0.999f && weapons.FirePoseWeight > 0.999f, 1f, "fire pose raised");
            yield return new WaitForEndOfFrame();
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.forward, player.transform.forward), 2f, "Firing aims along player forward");
            Assert.Less(Vector3.Angle(mount.CurrentView.transform.up, Vector3.up), 2f, "Firing keeps the weapon top up");
            player.StopFiring();
            yield return WaitUntil(() => weapons.FireWeight <= 0.001f && weapons.FirePoseWeight <= 0.001f, 1f, "fire pose lowered");
            mount.SetHandOffset(Vector3.zero, Vector3.zero);
            yield return new WaitForEndOfFrame();
        }

        [UnityTest]
        public IEnumerator SmgA_FastIntervalAndTripleBlasterC_BurstPattern_WithoutSounds()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");
            PlayerWeaponController weapons = player.Weapons;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            var shotTimes = new List<float>();
            var shotIds = new List<string>();
            weapons.ShotFired += def => { shotTimes.Add(Time.time); shotIds.Add(def.id); };

            // A: 30 rounds, 0.08 s interval, no sound.
            player.CollectWeapon("a", 30);
            Assert.AreEqual(1, player.Inventory.ActiveIndex, "collecting A auto-equips it");
            Assert.AreEqual("Weapon_A", weapons.Mount.CurrentView.name, "weapon view swapped to A");
            Assert.AreEqual(30, player.Inventory.Slots[1].Ammo);

            float startA = Time.time;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= 5, 1.0f, "A fires 5 shots");
            float firstDelayA = shotTimes[0] - startA;
            Assert.Greater(firstDelayA, 0.08f, "A first shot delay ~0.1 s");
            Assert.Less(firstDelayA, 0.18f, "A first shot delay ~0.1 s");
            for (int i = 1; i < 5; i++)
            {
                Assert.AreEqual(0.08f, shotTimes[i] - shotTimes[i - 1], 0.035f, "A interval 0.08 s");
            }

            player.StopFiring();
            yield return new WaitForSeconds(0.2f);
            int shotsOnA = shotIds.Count(id => id == "a");
            Assert.GreaterOrEqual(shotsOnA, 5);
            Assert.AreEqual(30 - shotsOnA, player.Inventory.Slots[1].Ammo, "each A shot consumes one round");
            Assert.AreEqual(0, weapons.ShotSoundCount, "A has no sound in the original");

            // C: 3-round burst every 0.08 s, then 0.5 s pause between bursts, no spread, no sound.
            player.CollectWeapon("c", 30);
            Assert.AreEqual(2, player.Inventory.ActiveIndex, "collecting C auto-equips it");
            Assert.AreEqual("Weapon_C", weapons.Mount.CurrentView.name);
            shotTimes.Clear();
            shotIds.Clear();
            int shotsBeforeC = weapons.TotalShotsFired;
            float startC = Time.time;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= shotsBeforeC + 6, 1.6f, "C fires two bursts");
            float firstDelayC = shotTimes[0] - startC;
            Assert.Greater(firstDelayC, 0.08f, "C first shot delay ~0.1 s");
            Assert.Less(firstDelayC, 0.18f, "C first shot delay ~0.1 s");
            Assert.AreEqual(0.08f, shotTimes[1] - shotTimes[0], 0.035f, "C burst shot 1->2");
            Assert.AreEqual(0.08f, shotTimes[2] - shotTimes[1], 0.035f, "C burst shot 2->3");
            Assert.AreEqual(0.5f, shotTimes[3] - shotTimes[2], 0.06f, "C burst pause 0.5 s");
            Assert.AreEqual(0.08f, shotTimes[4] - shotTimes[3], 0.035f, "C second burst 1->2");
            Assert.AreEqual(0.08f, shotTimes[5] - shotTimes[4], 0.035f, "C second burst 2->3");
            Assert.IsTrue(shotIds.All(id => id == "c"));
            player.StopFiring();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(24, player.Inventory.Slots[2].Ammo, "two C bursts consumed 6 rounds");
            Assert.AreEqual(0, weapons.ShotSoundCount, "C has no sound in the original");
        }

        [UnityTest]
        public IEnumerator EmptyMagazine_LastShotUsesCurrentWeapon_ThenSwitchesToPistolB()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");
            PlayerWeaponController weapons = player.Weapons;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            var shotIds = new List<string>();
            weapons.ShotFired += def => shotIds.Add(def.id);

            player.CollectWeapon("a", 2);
            Assert.AreEqual(1, player.Inventory.ActiveIndex);
            Assert.AreEqual(2, player.Inventory.Slots[1].Ammo);

            player.StartFiring();
            yield return WaitUntil(() => shotIds.Count >= 2, 0.8f, "two A shots");
            Assert.AreEqual("a", shotIds[0]);
            Assert.AreEqual("a", shotIds[1], "the last round fires with the current weapon");
            Assert.AreEqual(0, player.Inventory.Slots[1].Ammo);

            yield return WaitUntil(() => player.Inventory.ActiveIndex == 0, 0.5f, "deferred fallback to pistol B");
            Assert.AreEqual(0, player.Inventory.ActiveIndex);
            Assert.IsTrue(player.Inventory.Slots[1].Owned, "A stays owned after running out");
            Assert.AreEqual("Weapon_B", weapons.Mount.CurrentView.name, "weapon view switched back to B");
            Assert.IsFalse(weapons.IsFiring, "fallback equip stops firing");

            // B works again and is heard.
            int soundsBefore = weapons.ShotSoundCount;
            player.StartFiring();
            yield return WaitUntil(() => shotIds.Count >= 3, 0.8f, "B shot after fallback");
            Assert.AreEqual("b", shotIds[2]);
            Assert.Greater(weapons.ShotSoundCount, soundsBefore, "B shot plays sound");
            player.StopFiring();

            // Collecting ammo for the owned A does not steal the active slot, but A can be selected manually.
            yield return new WaitForSeconds(0.3f);
            player.CollectWeapon("a", 5);
            Assert.AreEqual(5, player.Inventory.Slots[1].Ammo);
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "owned pickup does not auto-equip");
            Assert.AreEqual("Weapon_B", weapons.Mount.CurrentView.name);
            player.Inventory.EquipSlot(1);
            yield return null;
            Assert.AreEqual(1, player.Inventory.ActiveIndex);
            Assert.AreEqual("Weapon_A", weapons.Mount.CurrentView.name);
        }

        [UnityTest]
        public IEnumerator Hitscan_EnemyDelayDamageHeadshotDecal_AndFriendlyFire()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");
            PlayerWeaponController weapons = player.Weapons;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            // Use weapon C: its spread is 0 deg, so at 30 m the hit is deterministic (B has a 3.6 deg cone
            // and would miss a mannequin-sized target at that range). C fires a 3-round burst of 10 dmg.
            player.CollectWeapon("c", 30);
            yield return WaitUntil(() => weapons.Mount.CurrentView != null && weapons.Mount.CurrentView.name == "Weapon_C", 0.5f, "C equipped");

            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects, "EffectService must exist");
            effects.ReleaseAllActive();
            effects.ResetStats();

            // Camera sits at local (1.25, 0.35, -3.3); at pitch 0 the horizontal crosshair ray is x=+1.25, y~2.05.
            // Place the targets at z = 30 so the tracer travel delay (~0.47 s) is visible and timing-safe.
            const float targetZ = 30f;
            GameObject enemyObject = SpawnPrefab("Mannequin_Red", new Vector3(1.25f, 0f, targetZ));
            var enemy = enemyObject.GetComponent<Mannequin>();
            enemy.SetTeam("red");
            yield return null;

            int hitEvents = 0;
            var hitHeadshots = new List<bool>();
            player.TargetHit += headshot => { hitEvents++; hitHeadshots.Add(headshot); };

            Camera gameplayCamera = player.CameraRig.GameplayCamera;
            Physics.Raycast(gameplayCamera.transform.position, gameplayCamera.transform.forward, out RaycastHit probe, 100f, GameLayers.BulletHitMask, QueryTriggerInteraction.Ignore);
            Hitbox probeHitbox = probe.collider != null ? probe.collider.GetComponent<Hitbox>() : null;
            Assert.IsNotNull(probeHitbox, $"Probe ray must hit a per-limb Hitbox: camPos={gameplayCamera.transform.position:F2} fwd={gameplayCamera.transform.forward:F2} hit={(probe.collider ? probe.collider.name + "@" + probe.point.ToString("F2") : "none")} enemy={enemyObject.transform.position:F2}");
            Assert.IsTrue(probeHitbox.IsHead, "Probe ray must hit the mannequin head hitbox");

            // Record the Grip marker at fire time: the hand moves into the fire pose during the 0.1 s delay.
            Vector3 gripAtShot = Vector3.zero;
            weapons.ShotFired += _ => gripAtShot = weapons.Mount.Grip.position;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= 1, 0.5f, "C shot fired");
            player.StopFiring();
            string diag = $"tracerTo={effects.LastTracerTo:F2} camPos={gameplayCamera.transform.position:F2} camFwd={gameplayCamera.transform.forward:F2} enemy={enemyObject.transform.position:F2}";
            Assert.AreEqual(100, enemy.Health, "damage is delayed until the tracer arrives. " + diag);
            Assert.GreaterOrEqual(weapons.PendingHitCount, 1, "delayed hit is pending. " + diag);
            Assert.AreEqual(0, hitEvents, "no hit event before the tracer arrives");
            Assert.AreEqual(WeaponTuning.TracerSpeed, effects.LastTracerSpeed, 1e-3f, "player tracer speed 70");
            AssertColor(WeaponTuning.TracerColorC, effects.LastTracerColor);
            Assert.Less(Vector3.Distance(gripAtShot, effects.LastTracerFrom), 0.4f, "tracer starts at Grip (hand), not at the head");
            Assert.Greater(effects.LastTracerTo.z, 25f, "tracer ends at the mannequin");

            // All 3 burst rounds (shot at 0.08 s intervals) hit the head hitbox: 10 * 1.25 = 13 damage each.
            yield return WaitUntil(() => hitEvents >= 3, 1.2f, "three delayed hits applied");
            Assert.AreEqual(61, enemy.Health, "C deals 13 headshot damage per shot (10 * 1.25 rounded), three hits = 39");
            Assert.AreEqual(3, hitEvents, "TargetHit fires once per enemy hit");
            Assert.IsTrue(hitHeadshots.All(h => h), "ray hits the head hitbox");
            Assert.AreEqual(13, effects.LastDamageNumberAmount, "damage number shows the 1.25x headshot damage");
            Assert.GreaterOrEqual(effects.GetActiveCount(EffectKind.Tracer) + effects.GetReusedCount(EffectKind.Tracer), 1);
            Assert.GreaterOrEqual(effects.GetActiveCount(EffectKind.ImpactFlash) + effects.GetReusedCount(EffectKind.ImpactFlash), 1);
            Assert.GreaterOrEqual(effects.GetActiveCount(EffectKind.ImpactSparks) + effects.GetReusedCount(EffectKind.ImpactSparks), 1);
            Assert.GreaterOrEqual(effects.GetActiveCount(EffectKind.DamageNumber) + effects.GetReusedCount(EffectKind.DamageNumber), 1);
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.BulletHole) + effects.GetReusedCount(EffectKind.BulletHole), "mannequins do not take decals");
            Assert.IsTrue(enemy.HitFlash.IsFlashing, "enemy target flashes red on hit");
            yield return new WaitForSeconds(0.35f);

            // Friendly fire: switching the same mannequin to blue makes it a teammate -> no damage, no hit marker.
            enemy.SetTeam("blue");
            hitEvents = 0;
            hitHeadshots.Clear();
            int shotsBefore = weapons.TotalShotsFired;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= shotsBefore + 1, 0.6f, "friendly shot fired");
            player.StopFiring();
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual(61, enemy.Health, "friendly fire deals no damage");
            Assert.AreEqual(0, hitEvents, "friendly fire does not trigger TargetHit");

            // Wall behind the target position: decal + impact, no damage number.
            enemyObject.SetActive(false);
            CreateBox("DecalWall", new Vector3(1.25f, 2f, targetZ), new Vector3(4f, 4f, 0.2f), GameLayers.World, decalSurface: true);
            yield return new WaitForFixedUpdate();
            yield return null;
            int damageNumbersBefore = effects.LastDamageNumberAmount;
            hitEvents = 0;
            shotsBefore = weapons.TotalShotsFired;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= shotsBefore + 1, 0.6f, "wall shot fired");
            player.StopFiring();
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.BulletHole) > 0, 0.9f, "bullet hole spawned after tracer delay");
            Assert.AreEqual(targetZ - 0.1f, effects.LastTracerTo.z, 0.15f, "ray stops on the decal wall front face");
            Assert.AreEqual(61, enemy.Health);
            Assert.AreEqual(damageNumbersBefore, effects.LastDamageNumberAmount, "wall hits spawn no damage number");
            Assert.AreEqual(0, hitEvents, "wall hits are not enemy hits");

            // Bullet holes live 4 s; at 4x time scale that is about 1 s real time.
            Time.timeScale = 4f;
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.BulletHole) == 0, 2.0f, "bullet hole expires after 4 s");
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------ effects pool

        [UnityTest]
        public IEnumerator EffectService_PoolsReuseObjects_AndReleasesOnSceneChange()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            yield return null;
            effects.ClearPoolsForTests();
            Time.timeScale = 4f;

            effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 2f), 70f, Color.cyan);
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.Tracer));
            int createdAfterFirst = effects.GetCreatedCount(EffectKind.Tracer);
            int reusedAfterFirst = effects.GetReusedCount(EffectKind.Tracer);
            Assert.LessOrEqual(createdAfterFirst, 1, "at most one pooled tracer object is created");
            Assert.AreEqual(1 - createdAfterFirst, reusedAfterFirst, "first tracer is either created or reused from an earlier test");
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.Tracer) == 0, 1f, "first tracer finished");
            effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 2f), 70f, Color.cyan);
            Assert.AreEqual(createdAfterFirst, effects.GetCreatedCount(EffectKind.Tracer), "second tracer reuses the pooled object (no new allocation)");
            Assert.AreEqual(reusedAfterFirst + 1, effects.GetReusedCount(EffectKind.Tracer));

            effects.SpawnMuzzleFlash(Vector3.zero, Vector3.forward);
            effects.SpawnImpactFlash(Vector3.zero);
            effects.SpawnImpactSparks(Vector3.zero, Vector3.up);
            effects.SpawnBulletHole(Vector3.zero, Vector3.up);
            effects.SpawnDamageNumber(7, Vector3.zero);
            effects.SpawnRobotBlow(Vector3.zero);
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.MuzzleFlash));
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.ImpactFlash));
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.ImpactSparks));
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.BulletHole));
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.DamageNumber));
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.RobotBlow));
            Assert.AreEqual(7, effects.LastDamageNumberAmount);

            effects.ReleaseAllActive();
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.MuzzleFlash));
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.ImpactFlash));
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.ImpactSparks));
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.BulletHole));
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.DamageNumber));
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.RobotBlow));
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------ module 5 entities

        [UnityTest]
        public IEnumerator Hitboxes_CoverEachLimbAndHead_AndScaleHeadDamage()
        {
            CreateFloor();
            GameObject dummy = SpawnPrefab("Mannequin_Red", Vector3.zero);
            yield return null;
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForEndOfFrame();

            Hitbox[] boxes = dummy.GetComponentsInChildren<Hitbox>(true);
            Assert.AreEqual(12, boxes.Length, "torso + head + 4 arm + 6 leg hitboxes");
            Assert.IsNull(dummy.GetComponent<CapsuleCollider>(), "old generic root capsule is gone");

            Hitbox head = boxes.Single(b => b.IsHead);
            Hitbox torso = boxes.Single(b => b.Zone == HitboxZone.Torso);
            Hitbox arm = boxes.Single(b => b.name == "Hitbox_ArmR_Lower");
            Hitbox leg = boxes.Single(b => b.name == "Hitbox_LegL_Lower");
            Assert.AreEqual(1.25f, head.DamageMultiplier, 1e-4f);
            Assert.AreEqual(13, head.ApplyMultiplier(10), "10 * 1.25 rounds to 13");
            Assert.AreEqual(25, Hitbox.ScaleDamage(20, Hitbox.HeadDamageMultiplier));
            Assert.AreEqual(10, torso.ApplyMultiplier(10), "torso keeps base damage");
            Assert.AreEqual(10, arm.ApplyMultiplier(10), "arms keep base damage");
            Assert.AreEqual(10, leg.ApplyMultiplier(10), "legs keep base damage");
            Assert.IsTrue(boxes.Where(b => !b.IsHead).All(b => Mathf.Approximately(b.DamageMultiplier, 1f)), "only head has a multiplier");

            foreach (Hitbox box in new[] { head, torso, arm, leg })
            {
                Bounds bounds = box.OwnCollider.bounds;
                Vector3 origin = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z - 2.5f);
                bool didHit = Physics.Raycast(origin, Vector3.forward, out RaycastHit hit, 8f, GameLayers.BulletHitMask, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(didHit, box.name + " must be hittable from the front");
                Hitbox hitZone = hit.collider.GetComponent<Hitbox>();
                Assert.IsNotNull(hitZone, box.name + " ray must hit a Hitbox");
                Assert.AreEqual(box.Zone, hitZone.Zone, box.name + " ray hits the matching zone");
            }
        }

        [UnityTest]
        public IEnumerator WallGun_PlayerHeadHitbox_MultipliesDamageBy125()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.IsGrounded, 1f, "player grounded");
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForEndOfFrame();

            Hitbox head = player.GetComponentsInChildren<Hitbox>(true).Single(h => h.IsHead);
            Assert.AreEqual(1.25f, head.DamageMultiplier, 1e-4f);
            Bounds bounds = head.OwnCollider.bounds;

            GameObject wallGunObject = SpawnPrefab("WallGun", new Vector3(bounds.center.x, bounds.center.y - 0.02f, -3f));
            var wallGun = wallGunObject.GetComponent<WallGun>();
            Assert.IsNotNull(wallGun);
            wallGun.Setup(player);
            int startingHealth = player.GetHealth();

            Time.timeScale = 4f;
            yield return WaitUntil(() => wallGun.FireCount >= 1, 2.0f, "wall gun fires at the player's head");
            yield return WaitUntil(() => player.GetHealth() < startingHealth, 0.8f, "headshot damage after tracer delay");
            int expected = startingHealth - Hitbox.ScaleDamage(WallGun.Damage, Hitbox.HeadDamageMultiplier);
            Assert.AreEqual(expected, player.GetHealth(), "wall gun head hit uses the collider's 1.25x multiplier");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Mannequin_DamageFriendlyFireHeadshotFlashDeath()
        {
            CreateFloor();
            GameObject go = SpawnPrefab("Mannequin_Red", Vector3.zero);
            var mannequin = go.GetComponent<Mannequin>();
            Assert.IsNotNull(mannequin);
            yield return null;
            Assert.AreEqual(100, mannequin.MaxHealth);
            Assert.AreEqual(100, mannequin.Health);
            Assert.IsTrue(mannequin.IsAlive);
            mannequin.SetTeam("red");
            Assert.AreEqual("red", mannequin.Team);
            Assert.IsTrue(mannequin.IsEnemyOf("blue"));
            Assert.IsFalse(mannequin.IsEnemyOf("red"), "same team is not an enemy");
            Assert.IsFalse(mannequin.IsEnemyOf(""), "empty team is not an enemy");
            mannequin.SetTeam("");
            Assert.IsFalse(mannequin.IsEnemyOf("blue"), "teamless mannequin is neutral");
            mannequin.SetTeam("red");

            Assert.IsTrue(mannequin.IsHeadshot(new Vector3(0f, 1.72f, 0f)), "local y >= 1.72 is a headshot");
            Assert.IsFalse(mannequin.IsHeadshot(new Vector3(0f, 1.71f, 0f)));
            go.transform.position = new Vector3(0f, 2f, 0f);
            Assert.IsFalse(mannequin.IsHeadshot(new Vector3(0f, 3f, 0f)), "world y 3.0 is local y 1.0 when the mannequin stands at y=2");
            Assert.IsTrue(mannequin.IsHeadshot(new Vector3(0f, 3.72f, 0f)));
            go.transform.position = Vector3.zero;

            var healthEvents = new List<Vector2Int>();
            int died = 0;
            mannequin.HealthChanged += (c, m) => healthEvents.Add(new Vector2Int(c, m));
            mannequin.Died += () => died++;

            EffectService effects = EffectService.Instance;
            mannequin.FlashHit();
            Assert.IsTrue(mannequin.HitFlash.IsFlashing, "FlashHit enables the red overlay");
            Assert.AreEqual(6, mannequin.HitFlash.OverlayCount, "6 duplicated skinned meshes for the overlay");
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(mannequin.HitFlash.IsFlashing, "flash lasts 0.1 s");

            mannequin.TakeDamage(30, new Vector3(0f, 1f, 0f), "blue");
            Assert.AreEqual(70, mannequin.Health);
            Assert.AreEqual(1, healthEvents.Count);
            Assert.AreEqual(new Vector2Int(70, 100), healthEvents[0]);
            Assert.AreEqual(30, effects.LastDamageNumberAmount, "damage number spawned");
            Assert.IsTrue(mannequin.IsAlive);
            Assert.AreEqual(0, died);

            mannequin.TakeDamage(20, new Vector3(0f, 1f, 0f), "red");
            Assert.AreEqual(70, mannequin.Health, "friendly fire is ignored");
            mannequin.TakeDamage(0, new Vector3(0f, 1f, 0f), "blue");
            mannequin.TakeDamage(-10, new Vector3(0f, 1f, 0f), "blue");
            Assert.AreEqual(70, mannequin.Health, "non-positive damage is ignored");
            mannequin.TakeDamage(10, new Vector3(0f, 1f, 0f), "");
            Assert.AreEqual(60, mannequin.Health, "empty attacker team is allowed");

            mannequin.TakeDamage(60, new Vector3(0f, 1f, 0f), "blue");
            Assert.AreEqual(0, mannequin.Health);
            Assert.IsFalse(mannequin.IsAlive);
            Assert.AreEqual(1, died, "Died fires once");
            Assert.IsNull(go.GetComponent<CapsuleCollider>(), "generic root capsule is replaced by limb hitboxes");
            Hitbox[] deathHitboxes = go.GetComponentsInChildren<Hitbox>(true);
            Assert.AreEqual(12, deathHitboxes.Length);
            Assert.IsTrue(deathHitboxes.All(h => h.OwnCollider != null && !h.OwnCollider.enabled), "all hitbox colliders disabled on death");
            Assert.IsFalse(go.transform.Find("Model").gameObject.activeSelf, "Model hidden on death");
            Assert.IsTrue(go.transform.Find("Base").gameObject.activeSelf, "Base stays visible");
            Assert.IsTrue(go.transform.Find("Ring").gameObject.activeSelf, "Ring stays visible");
            AssertVector(new Vector3(0f, 1.1f, 0f), effects.LastRobotBlowPosition, 1e-3f, "robot blow at center + 1.1 m");
            Assert.AreEqual(60, effects.LastDamageNumberAmount);

            mannequin.TakeDamage(10, new Vector3(0f, 1f, 0f), "blue");
            mannequin.FlashHit();
            Assert.AreEqual(0, mannequin.Health);
            Assert.AreEqual(1, died);
            Assert.IsFalse(mannequin.HitFlash.IsFlashing);
        }

        [UnityTest]
        public IEnumerator MannequinManager_ThreeTeamMannequins_And10sRespawn()
        {
            CreateFloor();
            var managerObject = new GameObject("TestMannequinManager");
            _cleanup.Add(managerObject);
            var manager = managerObject.AddComponent<MannequinManager>();
            manager.Configure(
                AssetDatabase.LoadAssetAtPath<GameObject>(PropsPath + "Mannequin_Blue.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(PropsPath + "Mannequin_Red.prefab"));

            yield return null;
            Assert.AreEqual(0, manager.Count, "manager waits for team selection");
            manager.StartWithTeam("green");
            Assert.AreEqual(0, manager.Count, "invalid team ignored");

            manager.StartWithTeam("blue");
            yield return null;
            Assert.AreEqual(3, manager.Count);
            Assert.AreEqual("blue", manager.PlayerTeam);
            Mannequin left = manager.GetMannequin(0);
            Mannequin center = manager.GetMannequin(1);
            Mannequin right = manager.GetMannequin(2);
            Assert.AreEqual("red", left.Team);
            Assert.AreEqual("blue", center.Team, "center mannequin is on the player's team");
            Assert.AreEqual("red", right.Team);
            Assert.AreEqual(new Vector3(-3f, 0f, 1.5f), left.transform.position);
            Assert.AreEqual(new Vector3(0f, 0f, 2.5f), center.transform.position);
            Assert.AreEqual(new Vector3(3f, 0f, 1.5f), right.transform.position);
            Assert.IsFalse(center.IsEnemyOf("blue"));
            Assert.IsTrue(left.IsEnemyOf("blue"));

            // Center ally ignores friendly damage; side enemy takes damage.
            center.TakeDamage(50, center.transform.position + Vector3.up, "blue");
            Assert.AreEqual(100, center.Health, "ally ignores friendly fire");
            left.TakeDamage(50, left.transform.position + Vector3.up, "blue");
            Assert.AreEqual(50, left.Health);

            // Switching the player's team rebuilds the trio with the team assignment swapped.
            manager.StartWithTeam("red");
            yield return null;
            Assert.AreEqual(3, manager.Count);
            Assert.IsNotNull(manager.GetMannequin(1));
            Assert.AreEqual("red", manager.GetMannequin(1).Team, "center ally follows the player's new team");
            Assert.AreEqual("blue", manager.GetMannequin(0).Team);
            Assert.AreEqual("blue", manager.GetMannequin(2).Team);
            Assert.IsTrue(left == null, "old mannequins were destroyed");

            // Kill a side enemy (blue vs red player) and verify 10 s respawn at the same point with the same team.
            Mannequin victim = manager.GetMannequin(2);
            Mannequin oldVictim = victim;
            victim.TakeDamage(100, victim.transform.position + Vector3.up, "red");
            Assert.IsFalse(victim.IsAlive);
            Assert.IsTrue(manager.IsRespawnQueued(2));
            Assert.AreEqual(10f, manager.GetRespawnRemaining(2), 0.1f);
            Assert.AreEqual(3, manager.Count, "dead mannequin stays until respawn");

            Time.timeScale = 4f;
            yield return WaitUntil(() => !manager.IsRespawnQueued(2) && manager.GetMannequin(2) != oldVictim, 4.0f, "mannequin respawn after 10 s");
            Time.timeScale = 1f;
            Mannequin respawned = manager.GetMannequin(2);
            Assert.IsTrue(respawned.IsAlive);
            Assert.AreEqual("blue", respawned.Team, "team preserved on respawn");
            Assert.AreEqual(new Vector3(3f, 0f, 1.5f), respawned.transform.position);
            Assert.AreEqual(100, respawned.Health);
        }

        [UnityTest]
        public IEnumerator WallGun_FiresEvery3sDeals21Damage_SilentWhenInactiveOrDead_BlockedByWalls()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.IsGrounded, 1f, "grounded");
            Assert.IsTrue(player.GameplayActive);

            // The character has a large head volume above the torso: aim the base-damage test at the torso.
            GameObject wallGunObject = SpawnPrefab("WallGun", new Vector3(0f, 0.95f, -3f));
            var wallGun = wallGunObject.GetComponent<WallGun>();
            Assert.IsNotNull(wallGun);
            wallGun.Setup(player);
            Light muzzleLight = wallGunObject.transform.Find("Aim/MuzzleLight").GetComponent<Light>();
            EffectService effects = EffectService.Instance;
            int startingHealth = player.GetHealth();

            Time.timeScale = 4f; // 3 s game time = 0.75 s real
            yield return WaitUntil(() => wallGun.FireCount >= 1, 2.0f, "wall gun first shot");
            Assert.AreEqual(1, wallGun.FireCount);
            Assert.AreEqual(55f, effects.LastTracerSpeed, 1e-3f, "turret tracer speed 55");
            AssertColor(WallGun.TracerColor, effects.LastTracerColor);
            AssertVector(wallGunObject.transform.Find("Aim/Muzzle").position, effects.LastTracerFrom, 0.05f, "turret tracer starts at Muzzle");
            yield return WaitUntil(() => player.GetHealth() < startingHealth, 0.8f, "turret damage after tracer delay");
            Assert.AreEqual(startingHealth - 21, player.GetHealth(), "wall gun deals 21 damage");
            Assert.Greater(muzzleLight.intensity, 0f, "muzzle light flashed");

            // While the player is not active (team not selected), the turret is silent and its cooldown resets.
            player.GameplayActive = false;
            yield return new WaitForSeconds(1.2f); // 4.8 game seconds > 3 s
            Assert.AreEqual(1, wallGun.FireCount, "no shots while GameplayActive is false");

            // Re-activating waits a fresh 3 s cooldown, then fires again.
            player.GameplayActive = true;
            yield return new WaitForSeconds(0.4f); // 1.6 game s < 3 s
            Assert.AreEqual(1, wallGun.FireCount, "cooldown was reset while inactive");
            yield return WaitUntil(() => wallGun.FireCount >= 2, 1.5f, "second shot after 3 s");
            yield return WaitUntil(() => player.GetHealth() == startingHealth - 42, 0.8f, "second turret hit");
            Assert.AreEqual(startingHealth - 42, player.GetHealth());

            // World wall between the turret muzzle (z = -1.24) and the player (front z = -0.42) blocks the beam.
            CreateBox("BlockingWall", new Vector3(0f, 1.35f, -0.8f), new Vector3(2f, 1.2f, 0.12f));
            yield return new WaitForFixedUpdate();
            yield return null;
            int healthBeforeBlocked = player.GetHealth();
            yield return WaitUntil(() => wallGun.FireCount >= 3, 1.5f, "third shot blocked by wall");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(healthBeforeBlocked, player.GetHealth(), "wall blocks turret damage");
            Assert.Less(effects.LastTracerTo.z, -0.7f, "turret tracer ends at the wall, not at the player");

            // Dead player: turret stays silent.
            player.GameplayActive = true;
            player.TakeDamage(100, "");
            Assert.IsFalse(player.IsAlive());
            int shotsAtDeath = wallGun.FireCount;
            yield return new WaitForSeconds(1.5f); // 6 game seconds
            Assert.AreEqual(shotsAtDeath, wallGun.FireCount, "turret does not fire while the player is dead");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator ArsenalTarget_LabelColorsFlashDownAnd5sRestore()
        {
            CreateFloor();
            GameObject go = SpawnPrefab("ArsenalTarget", Vector3.zero, 180f);
            var target = go.GetComponent<ArsenalTarget>();
            Assert.IsNotNull(target);
            yield return null;
            target.SetSlotNumber(3);
            Assert.AreEqual("03  //  100 HP", target.LabelText);
            AssertColor(new Color(0.55f, 1f, 0.62f), target.LabelColor);

            int destroyed = 0;
            int restored = 0;
            target.Destroyed += () => destroyed++;
            target.Restored += () => restored++;
            EffectService effects = EffectService.Instance;

            target.FlashHit();
            Assert.IsTrue(target.HitFlash.IsFlashing);
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(target.HitFlash.IsFlashing);

            target.TakeDamage(45, new Vector3(0f, 0f, -0.16f), "blue");
            Assert.AreEqual(55, target.Health);
            Assert.AreEqual("03  //  55 HP", target.LabelText);
            AssertColor(new Color(1f, 0.8f, 0.25f), target.LabelColor, 0.03f);
            Assert.AreEqual(45, effects.LastDamageNumberAmount);
            Assert.IsTrue(target.IsEnemyOf("blue") && target.IsEnemyOf("red"), "target is always an enemy");
            Assert.IsFalse(target.IsHeadshot(Vector3.up * 5f));

            target.TakeDamage(25, new Vector3(0f, 0f, -0.16f), "red");
            Assert.AreEqual(30, target.Health);
            Assert.AreEqual("03  //  30 HP", target.LabelText);
            AssertColor(new Color(1f, 0.34f, 0.24f), target.LabelColor, 0.03f);

            target.TakeDamage(30, new Vector3(0f, 0f, -0.16f), "blue");
            Assert.AreEqual(0, target.Health);
            Assert.IsFalse(target.IsAlive);
            Assert.AreEqual(1, destroyed);
            Assert.AreEqual("03  //  DOWN", target.LabelText);
            AssertColor(new Color(1f, 0.3f, 0.22f), target.LabelColor, 0.03f);
            Assert.IsFalse(go.transform.Find("Visual").gameObject.activeSelf, "Visual hidden when DOWN");
            Assert.IsFalse(go.GetComponent<BoxCollider>().enabled, "collider disabled when DOWN");
            Assert.AreEqual(5f, target.RespawnRemaining, 0.1f);

            target.TakeDamage(10, Vector3.zero, "blue");
            Assert.AreEqual(0, target.Health, "DOWN target ignores damage");

            Time.timeScale = 4f;
            yield return WaitUntil(() => target.IsAlive, 2.5f, "arsenal target restores after 5 s");
            Time.timeScale = 1f;
            Assert.AreEqual(100, target.Health);
            Assert.AreEqual(1, restored);
            Assert.AreEqual("03  //  100 HP", target.LabelText);
            AssertColor(new Color(0.55f, 1f, 0.62f), target.LabelColor);
            Assert.IsTrue(go.transform.Find("Visual").gameObject.activeSelf);
            Assert.IsTrue(go.GetComponent<BoxCollider>().enabled);
            Assert.AreEqual(0f, target.RespawnRemaining, 1e-5f);

            target.TakeDamage(5, Vector3.zero, "blue");
            Assert.AreEqual(95, target.Health, "restored target takes damage again");
        }

        // ------------------------------------------------------------ pickups

        [UnityTest]
        public IEnumerator ArenaWeaponPickup_CollectAutoEquip8sRespawn_AndOwnedPickupKeepsSelection()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(new Vector3(0f, 0f, -1f));
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");

            GameObject pickupObject = SpawnPrefab("WeaponPickup_A", new Vector3(0f, 0f, 2.5f));
            var pickup = pickupObject.GetComponent<WeaponPickup>();
            Assert.IsNotNull(pickup);

            // Idle spin + bob.
            float y0 = pickup.GunPivot.localPosition.y;
            float yaw0 = pickup.GunPivot.localEulerAngles.y;
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw0, pickup.GunPivot.localEulerAngles.y)), 2f, "pickup gun spins");
            Assert.Greater(Mathf.Abs(pickup.GunPivot.localPosition.y - y0), 0.001f, "pickup gun bobs");

            // Walk into the pickup trigger.
            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => pickup.IsCollected, 2f, "player enters pickup trigger");
            player.SetMoveInput(Vector2.zero);
            Assert.AreEqual(1, pickup.CollectedCount);
            Assert.AreEqual(1, player.Inventory.ActiveIndex, "newly acquired A auto-equips");
            Assert.AreEqual(30, player.Inventory.Slots[1].Ammo);
            Assert.AreEqual("Weapon_A", player.Weapons.Mount.CurrentView.name);
            Assert.IsFalse(pickup.GunPivot.gameObject.activeSelf, "gun hidden while collected");
            Assert.IsFalse(pickup.LabelObject.activeSelf, "label hidden while collected");
            Assert.IsFalse(pickup.LightObject.activeSelf, "light hidden while collected");
            Assert.IsTrue(pickupObject.transform.Find("Visual/Pad").gameObject.activeSelf, "pad remains visible");
            Assert.IsTrue(pickupObject.GetComponent<CapsuleCollider>().enabled, "trigger remains active");

            // Respawn after 8 s (4x scale -> 2 s real). The pop takes 0.3 game seconds.
            Time.timeScale = 4f;
            yield return WaitUntil(() => !pickup.IsCollected, 3.0f, "pickup respawns after 8 s");
            yield return WaitUntil(() => Mathf.Abs(pickup.GunPivot.localScale.x - 1f) <= 0.001f, 1.0f, "respawn pop finishes at scale 1");
            Time.timeScale = 1f;
            Assert.IsTrue(pickup.GunPivot.gameObject.activeSelf);
            Assert.IsTrue(pickup.LabelObject.activeSelf);
            Assert.IsTrue(pickup.LightObject.activeSelf);
            Assert.AreEqual(1f, pickup.GunPivot.localScale.x, 0.02f, "respawn pop returns scale to 1");

            // Back off, switch to B, collect the owned pickup again: ammo +30 (capped at 60), active stays B.
            player.SetMoveInput(Vector2.down);
            yield return WaitUntil(() => player.transform.position.z < 0.3f, 2f, "player backs out of trigger");
            player.SetMoveInput(Vector2.zero);
            player.Inventory.EquipSlot(0);
            yield return null;
            Assert.AreEqual(0, player.Inventory.ActiveIndex);
            Assert.AreEqual("Weapon_B", player.Weapons.Mount.CurrentView.name);

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => pickup.CollectedCount >= 2, 2f, "player collects the pickup a second time");
            player.SetMoveInput(Vector2.zero);
            Assert.AreEqual(60, player.Inventory.Slots[1].Ammo, "second pickup adds 30 rounds up to 60");
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "owned pickup leaves the current selection unchanged");
            Assert.AreEqual("Weapon_B", player.Weapons.Mount.CurrentView.name);
        }

        [UnityTest]
        public IEnumerator ArsenalPedestal_HidesDisplayFor8s_AndForcesWeaponEquip()
        {
            // Pedestal B forces B even though B was already owned and A was active.
            CreateFloor();
            PlayerController player = SpawnPlayer(new Vector3(0f, 0f, -3.5f));
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");
            player.CollectWeapon("a", 30);
            Assert.AreEqual(1, player.Inventory.ActiveIndex, "A active before pedestal");
            Assert.AreEqual("Weapon_A", player.Weapons.Mount.CurrentView.name);

            GameObject pedestalObject = SpawnPrefab("ArsenalPedestal_B", Vector3.zero);
            var pedestal = pedestalObject.GetComponent<ArsenalPickup>();
            SerializedObject so = new SerializedObject(pedestal);
            GameObject weaponDisplay = (GameObject)so.FindProperty("weaponObject").objectReferenceValue;
            GameObject letter = (GameObject)so.FindProperty("letterObject").objectReferenceValue;
            GameObject light = (GameObject)so.FindProperty("lightObject").objectReferenceValue;

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => pedestal.IsCollected, 2f, "player reaches pedestal B trigger");
            player.SetMoveInput(Vector2.zero);
            Assert.AreEqual(1, pedestal.CollectedCount);
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "pedestal forces the starter pistol B to be equipped");
            Assert.AreEqual("Weapon_B", player.Weapons.Mount.CurrentView.name);
            Assert.IsFalse(weaponDisplay.activeSelf, "display weapon hidden");
            Assert.IsFalse(letter.activeSelf, "WeaponLetter hidden");
            Assert.IsFalse(light.activeSelf, "WeaponLight hidden");
            Assert.AreEqual(8f, pedestal.RespawnRemaining, 0.1f);

            Time.timeScale = 4f;
            yield return WaitUntil(() => !pedestal.IsCollected, 3f, "arsenal pedestal restores after 8 s");
            Time.timeScale = 1f;
            Assert.AreEqual(1, pedestal.RestoredCount);
            Assert.IsTrue(weaponDisplay.activeSelf);
            Assert.IsTrue(letter.activeSelf);
            Assert.IsTrue(light.activeSelf);

            // Pedestal A: collecting an already owned A (ammo +30) still forces A active.
            player.CollectWeapon("a", 20); // owned: ammo 50, no auto-equip
            Assert.AreEqual(50, player.Inventory.Slots[1].Ammo);
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "B still active");
            pedestalObject.SetActive(false);
            GameObject pedestalAObject = SpawnPrefab("ArsenalPedestal_A", Vector3.zero);
            var pedestalA = pedestalAObject.GetComponent<ArsenalPickup>();
            yield return new WaitForFixedUpdate();
            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => pedestalA.IsCollected, 2f, "player reaches pedestal A trigger");
            player.SetMoveInput(Vector2.zero);
            Assert.AreEqual(1, pedestalA.CollectedCount);
            Assert.AreEqual(60, player.Inventory.Slots[1].Ammo, "pickup adds 30 rounds capped at 60");
            Assert.AreEqual(1, player.Inventory.ActiveIndex, "owned A is force-equipped by its pedestal");
            Assert.AreEqual("Weapon_A", player.Weapons.Mount.CurrentView.name);
        }

        [UnityTest]
        public IEnumerator PlayerAsDamageable_AndWeaponCollector_ApiContracts()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.IsGrounded, 1f, "grounded");

            IDamageable damageable = player;
            IWeaponCollector collector = player;
            Assert.IsTrue(damageable.IsAlive);
            damageable.TakeDamage(21, Vector3.up, ""); // turret passes no team
            Assert.AreEqual(79, player.GetHealth());
            damageable.TakeDamage(21, Vector3.up, "blue"); // same team ignored
            Assert.AreEqual(79, player.GetHealth(), "player ignores damage from its own team");
            collector.CollectWeapon("a", 30);
            Assert.IsTrue(player.Inventory.Slots[1].Owned);
            Assert.AreEqual(1, player.Inventory.ActiveIndex);

            // Weapon stays attached across a team switch and when the body is camera-hidden.
            Assert.IsNotNull(player.Weapons.Mount.CurrentView);
            player.SetTeam("red");
            yield return null;
            Assert.IsNotNull(player.Weapons.Mount.CurrentView);
            Assert.AreEqual("hand.r", player.Weapons.Mount.HandBone.name);
            Assert.AreEqual("WeaponSocket", player.Weapons.Mount.AimPivot.parent.name);
            player.SetCameraHidden(true);
            Assert.IsTrue(player.Weapons.Mount.CurrentView.gameObject.activeInHierarchy, "weapon stays active when the body is hidden by the camera");
            MeshRenderer[] weaponRenderers = player.Weapons.Mount.CurrentView.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsTrue(weaponRenderers.Length > 0 && weaponRenderers.All(r => r.enabled), "weapon renderers stay enabled when the body is hidden");
            player.SetCameraHidden(false);
        }
    }
}
