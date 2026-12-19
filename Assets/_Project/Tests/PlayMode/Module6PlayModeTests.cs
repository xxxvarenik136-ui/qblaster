using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 6: 160-object preallocation and pool growth, tracer travel/tint/trail,
    /// sliced sprite effects (muzzle flash, impact sparks, robot blow) with exact frame timing and light,
    /// impact flash fade, bullet-hole offset/scale/fade, TMP damage numbers, the player's own muzzle
    /// flash rig and Blaster B's 3D Gameplay-bus audio settings.
    /// </summary>
    public sealed class Module6PlayModeTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string TestSceneName = "Module6PlayModeTestScene";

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

        private GameObject CreateFloor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestFloor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.layer = GameLayers.World;
            _cleanup.Add(floor);
            Physics.SyncTransforms();
            return floor;
        }

        private PlayerController SpawnPlayer(Vector3 position, float yawDegrees = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "Player.prefab missing");
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, yawDegrees, 0f));
            instance.name = "TestPlayer";
            _cleanup.Add(instance);
            var input = instance.GetComponent<PlayerInput>();
            if (input != null)
            {
                input.enabled = false;
            }

            return instance.GetComponent<PlayerController>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string description)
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

        private static void AssertColor(Color expected, Color actual, float tolerance = 2e-2f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "color.r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "color.g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "color.b");
        }

        // ------------------------------------------------------------ pool

        [UnityTest]
        public IEnumerator EffectService_Prewarms160AndGrowsOnlyWhenExhausted()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects, "EffectService must exist");

            effects.ClearPoolsForTests();
            effects.Prewarm();
            int totalInactive = 0;
            foreach (EffectKind kind in EffectTuning.AllKinds)
            {
                Assert.AreEqual(EffectTuning.Preallocate(kind), effects.GetInactiveCount(kind), kind + " preallocation");
                Assert.AreEqual(0, effects.GetActiveCount(kind));
                Assert.AreEqual(EffectTuning.Preallocate(kind), effects.GetCreatedCount(kind), kind + " created count");
                totalInactive += effects.GetInactiveCount(kind);
            }

            Assert.AreEqual(160, totalInactive);
            Assert.AreEqual(0, effects.TotalSpawned);

            // Exhaust all 16 preallocated tracers with long flights so they stay active.
            for (int i = 0; i < EffectTuning.TracerPoolSize; i++)
            {
                effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 1000f), 70f, Color.cyan);
                Assert.AreEqual(i + 1, effects.GetActiveCount(EffectKind.Tracer));
            }

            Assert.AreEqual(0, effects.GetInactiveCount(EffectKind.Tracer));
            Assert.AreEqual(EffectTuning.TracerPoolSize, effects.GetCreatedCount(EffectKind.Tracer));
            Assert.AreEqual(EffectTuning.TracerPoolSize, effects.GetReusedCount(EffectKind.Tracer));

            // The 17th tracer grows the pool by one instead of reusing.
            effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 1000f), 70f, Color.cyan);
            Assert.AreEqual(17, effects.GetActiveCount(EffectKind.Tracer));
            Assert.AreEqual(EffectTuning.TracerPoolSize + 1, effects.GetCreatedCount(EffectKind.Tracer), "pool only grows when every preallocated effect is busy");

            effects.ReleaseAllActive();
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.Tracer));
            Assert.AreEqual(EffectTuning.TracerPoolSize + 1, effects.GetInactiveCount(EffectKind.Tracer));
            int reusedBefore = effects.GetReusedCount(EffectKind.Tracer);
            effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 1000f), 70f, Color.cyan);
            Assert.AreEqual(EffectTuning.TracerPoolSize + 1, effects.GetCreatedCount(EffectKind.Tracer), "reused from the released pool");
            Assert.AreEqual(reusedBefore + 1, effects.GetReusedCount(EffectKind.Tracer));
            effects.ReleaseAllActive();
            yield return null;
        }

        // ------------------------------------------------------------ tracer

        [UnityTest]
        public IEnumerator Tracer_TravelsAtSpeedGrowsTrailAndAppliesTint()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ClearPoolsForTests();
            Time.timeScale = 0.25f;

            Color tint = new Color(1f, 0.82f, 0.18f, 1f);
            effects.SpawnTracer(new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 7f), 70f, tint);
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.Tracer));
            var tracer = (TracerEffect)effects.GetActiveEffect(EffectKind.Tracer);
            Assert.IsNotNull(tracer);
            Assert.AreEqual(7f, tracer.TotalDistance, 1e-4f);
            Assert.AreEqual(0f, tracer.Traveled, 1e-4f);
            Assert.AreEqual(0.001f, tracer.TrailScale, 1e-4f, "trail starts collapsed at the grip");
            AssertColor(Color.Lerp(tint, EffectTuning.TracerHeadWhite, 0.72f), tracer.CoreColor);
            Assert.AreEqual(EffectTuning.TracerGlowAlpha, tracer.GlowColor.a, 1e-4f);
            AssertColor(tint, tracer.GlowColor);
            Assert.IsNotNull(tracer.TracerLight);
            Assert.IsTrue(tracer.TracerLight.enabled);
            Assert.AreEqual(EffectTuning.TracerLightEnergy, tracer.TracerLight.intensity, 1e-4f);
            Assert.AreEqual(EffectTuning.TracerLightRange, tracer.TracerLight.range, 1e-4f);
            AssertColor(tint, tracer.TracerLight.color);

            Vector3 start = tracer.HeadPosition;
            Assert.AreEqual(0f, start.z, 1e-4f);
            yield return new WaitForSeconds(0.03f);
            Assert.Greater(tracer.Traveled, 0.5f, "tracer moved during the first frames");
            Assert.Less(tracer.Traveled, 7f);
            Assert.Greater(tracer.HeadPosition.z, start.z + 0.5f, "tracer head moves along the shot");
            Assert.AreEqual(Mathf.Clamp(tracer.Traveled / EffectTuning.TracerTrailLength, 0.001f, 1f), tracer.TrailScale, 0.08f, "trail grows with travelled distance up to 2.55 m");

            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.Tracer) == 0, 1.5f, "tracer arrives at the hit point");
            Time.timeScale = 1f;

            // Shots shorter than 0.05 m are ignored by the tracer setup.
            effects.SpawnTracer(Vector3.zero, new Vector3(0f, 0f, 0.04f), 70f, tint);
            Assert.AreEqual(0.04f, effects.LastTracerTo.z, 1e-4f);
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.Tracer));
        }

        // ------------------------------------------------------------ sprite sheets

        [UnityTest]
        public IEnumerator MuzzleSparksAndRobotBlow_UseSlicedSheetsWithExactSizesAndTimings()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ClearPoolsForTests();

            // Pooled muzzle flash (turret): 8 frames 4x2, 60 fps, pixel size 0.01 => 1.92 m quad.
            Vector3 muzzlePosition = new Vector3(2f, 3f, 4f);
            effects.SpawnMuzzleFlash(muzzlePosition, Vector3.forward);
            Assert.AreEqual(muzzlePosition, effects.LastMuzzleFlashPosition);
            Assert.AreEqual(1, effects.GetActiveCount(EffectKind.MuzzleFlash));
            var muzzle = (MuzzleFlashEffect)effects.GetActiveEffect(EffectKind.MuzzleFlash);
            Assert.IsNotNull(muzzle);
            Assert.AreEqual(4, muzzle.Columns);
            Assert.AreEqual(2, muzzle.Rows);
            Assert.AreEqual(8, muzzle.FrameTotal);
            Assert.AreEqual(0.01f, muzzle.PixelSize, 1e-6f);
            Assert.AreEqual(1.92f, muzzle.WorldQuadSize, 1e-4f);
            Assert.AreEqual(1.92f, muzzle.transform.localScale.x, 1e-4f);
            Assert.AreEqual(muzzlePosition, muzzle.transform.position);
            Assert.AreEqual(0, muzzle.CurrentFrame);
            yield return WaitUntil(() => muzzle.CurrentFrame >= 2, 0.2f, "muzzle sheet advances at 60 fps");
            Assert.IsNotNull(muzzle.Sheet);
            Assert.AreEqual(768, muzzle.Sheet.width);

            // Impact sparks: 30 frames 6x5, 0.5 s, normal * 0.08 offset, pixel 0.026 => 4.992 m.
            Vector3 sparksOrigin = new Vector3(1f, 1f, 1f);
            effects.SpawnImpactSparks(sparksOrigin, Vector3.up);
            Assert.AreEqual(sparksOrigin + Vector3.up * 0.08f, effects.LastImpactSparksPosition);
            var sparks = (ImpactSparksEffect)effects.GetActiveEffect(EffectKind.ImpactSparks);
            Assert.IsNotNull(sparks);
            Assert.AreEqual(30, sparks.FrameTotal);
            Assert.AreEqual(0.5f, sparks.FrameTotal / (float)sparks.Fps, 1e-5f);
            Assert.AreEqual(192f * 0.026f, sparks.WorldQuadSize, 1e-4f);
            Assert.AreEqual(new Vector3(1f, 1.08f, 1f), sparks.transform.position);

            // Robot blow: 54 frames 9x6, 0.9 s, pixel 0.02 => 5.12 m, light 4.0/range 4 fading over 0.45 s.
            Vector3 blastPosition = new Vector3(3f, 1.1f, 2f);
            effects.SpawnRobotBlow(blastPosition);
            Assert.AreEqual(blastPosition, effects.LastRobotBlowPosition);
            var blow = (RobotBlowEffect)effects.GetActiveEffect(EffectKind.RobotBlow);
            Assert.IsNotNull(blow);
            Assert.AreEqual(54, blow.FrameTotal);
            Assert.AreEqual(0.9f, blow.FrameTotal / (float)blow.Fps, 1e-5f);
            Assert.AreEqual(256f * 0.02f, blow.WorldQuadSize, 1e-4f);
            Assert.IsNotNull(blow.BlowLight);
            Assert.IsTrue(blow.BlowLight.enabled);
            Assert.AreEqual(4f, blow.LightEnergy, 1e-4f);
            Assert.AreEqual(4f, blow.BlowLight.range, 1e-4f);
            AssertColor(new Color(1f, 0.58f, 0.22f), blow.BlowLight.color);

            Time.timeScale = 0.5f;
            yield return new WaitForSeconds(0.05f);
            Assert.Less(blow.LightEnergy, 4f, "robot blow light fades after the initial pulse");
            Assert.Greater(blow.LightEnergy, 0f);

            Time.timeScale = 4f;
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.MuzzleFlash) == 0
                                        && effects.GetActiveCount(EffectKind.ImpactSparks) == 0
                                        && effects.GetActiveCount(EffectKind.RobotBlow) == 0,
                2f, "all sheet effects finish");
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------ impact flash

        [UnityTest]
        public IEnumerator ImpactFlash_FadesLinearlyOver019sAndReturnsToPool()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ClearPoolsForTests();
            Time.timeScale = 0.5f;

            Vector3 position = new Vector3(2f, 3f, 4f);
            effects.SpawnImpactFlash(position);
            Assert.AreEqual(position, effects.LastImpactPosition);
            var flash = (ImpactFlashEffect)effects.GetActiveEffect(EffectKind.ImpactFlash);
            Assert.IsNotNull(flash);
            Assert.AreEqual(position, flash.transform.position);
            Assert.AreEqual(0.09f, flash.CoreScale, 1e-4f, "core sphere diameter 0.09 (radius 0.045)");
            Assert.GreaterOrEqual(flash.GlowScale, 0.26f * 0.85f - 1e-4f);
            Assert.LessOrEqual(flash.GlowScale, 0.26f * 1.15f + 1e-4f);
            Assert.AreEqual(1f, flash.CoreColor.a, 1e-4f);
            Assert.AreEqual(0.55f, flash.GlowColor.a, 1e-4f);
            Assert.IsTrue(flash.FlashLight.enabled);
            Assert.AreEqual(2.4f, flash.LightEnergy, 1e-4f);
            Assert.AreEqual(1.6f, flash.FlashLight.range, 1e-4f);
            AssertColor(new Color(1f, 0.62f, 0.28f), flash.FlashLight.color);

            yield return new WaitForSeconds(0.05f);
            Assert.Greater(flash.Elapsed, 0.02f);
            Assert.Less(flash.CoreColor.a, 1f, "core fades linearly");
            Assert.Less(flash.LightEnergy, 2.4f);
            Assert.Greater(flash.LightEnergy, 0f);

            Time.timeScale = 1f;
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.ImpactFlash) == 0, 0.5f, "impact flash lifetime 0.19 s");
            yield return null;
        }

        // ------------------------------------------------------------ bullet hole

        [UnityTest]
        public IEnumerator BulletHole_AlignsToNormalWithRandomScaleAndFadesOver4s()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ClearPoolsForTests();

            Vector3 hit = new Vector3(5f, 2f, 1f);
            Vector3 normal = new Vector3(0f, 0f, -1f);
            effects.SpawnBulletHole(hit, normal);
            var hole = (BulletHoleEffect)effects.GetActiveEffect(EffectKind.BulletHole);
            Assert.IsNotNull(hole);
            Assert.AreEqual(hit + normal * 0.012f, hole.transform.position);
            Assert.GreaterOrEqual(hole.BaseScale, 0.85f);
            Assert.LessOrEqual(hole.BaseScale, 1.15f);
            Assert.AreEqual(0.16f * hole.BaseScale, hole.transform.localScale.x, 1e-4f);
            Assert.Greater(Vector3.Dot(hole.transform.forward, normal), 0.999f, "quad faces along the hit normal");
            Assert.AreEqual(1f, hole.Alpha, 1e-5f);

            Time.timeScale = 4f;
            yield return WaitUntil(() => hole.Alpha < 0.99f, 1.8f, "hole start fading at 3.5 s");
            Assert.Greater(hole.Elapsed, 3.4f);
            Assert.Less(hole.Elapsed, 4f);
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.BulletHole) == 0, 1.5f, "hole expires at 4 s");
            Time.timeScale = 1f;
            yield return null;
        }

        // ------------------------------------------------------------ damage number

        [UnityTest]
        public IEnumerator DamageNumber_UsesProjectTmpFontOverlayAndAnimates090s()
        {
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ClearPoolsForTests();

            Vector3 hit = new Vector3(1f, 1f, 2f);
            effects.SpawnDamageNumber(42, hit);
            Assert.AreEqual(42, effects.LastDamageNumberAmount);
            var number = (DamageNumberEffect)effects.GetActiveEffect(EffectKind.DamageNumber);
            Assert.IsNotNull(number);
            Assert.AreEqual("42", number.Text);
            Assert.IsNotNull(number.TextComponent);
            Assert.AreEqual("LilitaOne SDF", number.TextComponent.font.name);
            Assert.AreEqual(96, number.TextComponent.fontSize);
            Assert.AreEqual(20f / 96f, number.TextComponent.outlineWidth, 1e-4f);
            AssertColor(EffectTuning.DamageNumberFaceColor, number.TextComponent.color, 1e-3f);
            Assert.AreEqual(EffectTuning.DamageNumberOutlineColor.a, number.TextComponent.outlineColor.a / 255f, 0.01f);
            Assert.IsNotNull(number.TextRenderer);
            Assert.IsTrue(number.TextRenderer.enabled);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, number.TextRenderer.shadowCastingMode);
            Assert.AreEqual("TextMeshPro/Distance Field Overlay", number.TextRenderer.sharedMaterial.shader.name);

            Vector3 spawnOffset = number.StartPosition - hit;
            Assert.AreEqual(0.25f, spawnOffset.y, 0.11f, "starts at hit + (0,0.25,0) + random XZ ±0.2");
            Assert.LessOrEqual(Mathf.Abs(spawnOffset.x), 0.2001f);
            Assert.LessOrEqual(Mathf.Abs(spawnOffset.z), 0.2001f);
            Assert.AreEqual(EffectTuning.DamageNumberBaseScale * 0.6f, number.CurrentScale, 1e-4f);
            Assert.GreaterOrEqual(number.Drift.y, 0.7f - 1e-4f);
            Assert.LessOrEqual(number.Drift.y, 1.0f + 1e-4f);
            Assert.LessOrEqual(Mathf.Abs(number.Drift.x), 0.2501f);
            Assert.LessOrEqual(Mathf.Abs(number.Drift.z), 0.2501f);

            Time.timeScale = 0.5f;
            yield return new WaitForSeconds(0.06f);
            Assert.Greater(number.CurrentScale, EffectTuning.DamageNumberBaseScale * 0.6f, "scale-in over 0.12 s");
            Assert.Greater(number.transform.position.y, number.StartPosition.y, "floats upward");
            Assert.Less(number.TextComponent.color.a, 1f, "alpha fades over 0.9 s");

            Time.timeScale = 4f;
            yield return WaitUntil(() => effects.GetActiveCount(EffectKind.DamageNumber) == 0, 1f, "damage number finishes at 0.9 s");
            Time.timeScale = 1f;
            yield return null;
        }

        // ------------------------------------------------------------ player muzzle flash

        [UnityTest]
        public IEnumerator PlayerMuzzleFlash_IsOwnInstanceWith005sGlowAnd0133sFlameAtWorldScale()
        {
            CreateFloor();
            EffectService effects = EffectService.Instance;
            Assert.IsNotNull(effects);
            effects.ReleaseAllActive();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null && player.Weapons.Mount.IsCalibrated, 1f, "B equipped and calibrated");
            PlayerWeaponController weapons = player.Weapons;
            var muzzleFlash = player.GetComponent<PlayerMuzzleFlash>();
            Assert.IsNotNull(muzzleFlash, "Player prefab needs PlayerMuzzleFlash");
            yield return WaitUntil(() => muzzleFlash.IsBuilt, 0.5f, "muzzle flash rig built");
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            Time.timeScale = 0.25f;
            int shotsBefore = weapons.TotalShotsFired;
            player.StartFiring();
            yield return WaitUntil(() => weapons.TotalShotsFired >= shotsBefore + 1, 1.5f, "first B shot");
            player.StopFiring();
            yield return null;
            Assert.AreEqual(1, muzzleFlash.PlayCount);
            Assert.AreSame(weapons.Mount.Flash, muzzleFlash.CurrentMarker, "flash follows the weapon's Flash marker");
            Assert.AreEqual(WeaponTuning.WeaponScale, muzzleFlash.MarkerScale, 0.05f, "marker inherits weapon scale 1.35");
            Assert.IsTrue(muzzleFlash.GlowVisible, "glow sphere visible for 0.05 s");
            Assert.IsTrue(muzzleFlash.FlameVisible, "flame sprite plays its full 0.133 s");
            Assert.AreEqual(1.8f, muzzleFlash.GlowLight.intensity, 1e-4f);
            Assert.AreEqual(3f, muzzleFlash.GlowLight.range, 1e-4f);
            Assert.IsTrue(muzzleFlash.GlowLight.enabled);
            Assert.IsTrue(muzzleFlash.FlameWorldSize > 0f);
            Assert.AreEqual(EffectTuning.MuzzleFlashFramePixels * EffectTuning.MuzzleFlashPixelSize, muzzleFlash.FlameWorldSize, 0.02f, "world size independent of weapon scale 1.35");
            Assert.AreEqual(0.1f, muzzleFlash.GlowTransform.lossyScale.x, 0.015f, "glow diameter 0.1 m in world space");
            Assert.Less(Vector3.Distance(muzzleFlash.GlowTransform.position, muzzleFlash.CurrentMarker.position), 0.03f, "glow sphere sits on the flash marker");
            Assert.AreEqual(0, effects.GetActiveCount(EffectKind.MuzzleFlash), "player uses its own instance, not the pooled turret flash");

            yield return WaitUntil(() => !muzzleFlash.GlowVisible, 1.2f, "glow ends after 0.05 s");
            Assert.IsTrue(muzzleFlash.FlameVisible, "flame still playing when glow is off");
            yield return WaitUntil(() => !muzzleFlash.FlameVisible, 1.5f, "flame ends after 0.133 s");
            Assert.AreEqual(-1, muzzleFlash.FlameFrame);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.35f);
        }

        // ------------------------------------------------------------ audio

        [UnityTest]
        public IEnumerator BlasterB_AudioUsesGameplayBus3DAttopLevelMuzzleWithMinus3Db()
        {
            CreateFloor();
            AudioService audio = GameServices.IsReady ? GameServices.Audio : AudioService.Instance;
            Assert.IsNotNull(audio, "AudioService must exist");
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.Weapons != null && player.Weapons.Mount.CurrentView != null, 1f, "B equipped");
            PlayerWeaponController weapons = player.Weapons;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();

            Vector3 markerAtShot = Vector3.zero;
            weapons.ShotFired += _ => markerAtShot = weapons.Mount.Flash.position;
            int soundsBefore = weapons.ShotSoundCount;
            player.StartFiring();
            yield return WaitUntil(() => weapons.ShotSoundCount >= soundsBefore + 1, 1.2f, "B shot sound");
            player.StopFiring();

            AudioSource source = audio.LastPlayedSource;
            AudioClip clip = audio.LastPlayedClip;
            Assert.IsNotNull(source, "B shot must play through AudioService");
            Assert.IsNotNull(clip);
            CollectionAssert.Contains(new[] { "shotB1", "shot2B", "shot3B" }, clip.name);
            Assert.AreEqual(AudioBus.Gameplay, audio.LastPlayedBus);
            Assert.AreSame(audio.GameplayGroup, source.outputAudioMixerGroup, "routed to the Gameplay mixer group");
            Assert.AreEqual(1f, source.spatialBlend, 1e-4f, "3D source");
            Assert.AreEqual(AudioRolloffMode.Logarithmic, source.rolloffMode);
            Assert.AreEqual(2f, source.minDistance, 1e-4f);
            Assert.AreEqual(35f, source.maxDistance, 1e-4f);
            Assert.AreEqual(Mathf.Pow(10f, -3f / 20f), source.volume, 0.01f, "volume -3 dB");
            Assert.Less(Vector3.Distance(source.transform.position, markerAtShot), 0.75f, "source positioned at the muzzle (top-level, not parented to the hand)");
            Assert.IsFalse(source.transform.IsChildOf(player.transform), "top-level 3D source");
            yield return new WaitForSeconds(0.35f);
        }
    }
}
