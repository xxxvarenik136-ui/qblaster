using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.EditorTools;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode validation of Module 2 deliverables: prefabs, markers, colliders, layers,
    /// animation clips/controller, TMP fonts, sprite sheets, audio, vignette shader and licenses.
    /// </summary>
    public sealed class Module2ContentTests
    {
        private const string Prefabs = "Assets/_Project/Prefabs";
        private const string Materials = "Assets/_Project/Art/Materials";

        private static GameObject LoadPrefab(string relativePath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/" + relativePath + ".prefab");
            Assert.IsNotNull(prefab, "Missing prefab: " + relativePath);
            return prefab;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }

        private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance, string message)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, message + ".x");
            Assert.AreEqual(expected.y, actual.y, tolerance, message + ".y");
            Assert.AreEqual(expected.z, actual.z, tolerance, message + ".z");
        }

        private static Transform FindByPath(Transform root, string path)
        {
            Transform current = root;
            foreach (string part in path.Split('/'))
            {
                current = current.Find(part);
                if (current == null)
                {
                    return null;
                }
            }

            return current;
        }

        [Test]
        public void AllRequiredPrefabsExist()
        {
            string[] expected =
            {
                "Weapons/Weapon_A", "Weapons/Weapon_B", "Weapons/Weapon_C", "Weapons/Weapon_D",
                "Weapons/Weapon_E", "Weapons/Weapon_F", "Weapons/Weapon_G", "Weapons/Weapon_H",
                "Characters/Player",
                "Props/Mannequin_Neutral", "Props/Mannequin_Blue", "Props/Mannequin_Red",
                "Props/WallGun", "Props/WeaponPickup_A", "Props/WeaponPickup_C", "Props/ArsenalTarget",
                "Environment/Env_Floor_4x4", "Environment/Env_Wall_4x4", "Environment/Env_WallDecorated_4x4",
                "Environment/Env_PillarB", "Environment/Env_Cube2", "Environment/Env_Pallet",
                "Environment/Env_ArsenalTargetWall", "Environment/Env_Arena",
            };
            foreach (string path in expected)
            {
                LoadPrefab(path);
            }
        }

        // ------------------------------------------------------------ weapons

        [Test]
        public void WeaponPrefabs_AreCenteredAndPointBarrelAlongPlusZ()
        {
            foreach (string letter in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
            {
                GameObject prefab = LoadPrefab("Weapons/Weapon_" + letter);
                Transform model = prefab.transform.Find("Model");
                Assert.IsNotNull(model, "Weapon_" + letter + " has no Model child");
                Assert.AreEqual(180f, Mathf.Abs(Mathf.DeltaAngle(0f, model.localEulerAngles.y)), 0.5f, "Model must be rotated 180 deg around Y");
                Assert.AreEqual(Vector3.zero, model.localPosition, "Model pivot must be centered");

                var renderer = model.GetComponent<Renderer>();
                Assert.IsNotNull(renderer);
                Bounds b = renderer.bounds;
                Assert.Greater(b.max.z, 0f, "Barrel tip must be on +Z");
                Assert.Less(b.min.z, 0f, "Grip/rear must be on -Z");
                Assert.AreEqual(0f, b.center.x, 0.02f, "Weapon must be centered on X");
                Assert.Less(Mathf.Abs(b.center.z), 0.03f, "Weapon must be centered on Z");

                foreach (string marker in new[] { "Grip", "Muzzle", "Up", "Flash" })
                {
                    Transform m = prefab.transform.Find(marker);
                    Assert.IsNotNull(m, $"Weapon_{letter} has no {marker} marker");
                }

                Vector3 grip = prefab.transform.Find("Grip").localPosition;
                Vector3 muzzle = prefab.transform.Find("Muzzle").localPosition;
                Vector3 up = prefab.transform.Find("Up").localPosition;
                Vector3 flash = prefab.transform.Find("Flash").localPosition;

                Assert.Greater(muzzle.z, grip.z, $"Weapon_{letter}: Muzzle must be in front of Grip");
                Assert.AreEqual(b.max.z, muzzle.z, 0.02f, $"Weapon_{letter}: Muzzle must sit on the barrel tip");
                Assert.AreEqual(b.max.y, up.y, 0.02f, $"Weapon_{letter}: Up must sit on top of the model");
                Assert.LessOrEqual(grip.y, muzzle.y + 0.01f, $"Weapon_{letter}: Grip must not float above the muzzle");
                Assert.GreaterOrEqual(grip.z, b.min.z - 0.02f, $"Weapon_{letter}: Grip must be inside the model length");
                Assert.AreEqual(muzzle.x, grip.x, 0.03f, $"Weapon_{letter}: Grip and Muzzle must be on the model center line");

                // Flash: only calibrated Blaster B uses the Godot flash marker (a few mm past the muzzle tip);
                // A, C and D-H use the calibrated muzzle because the original A/C flash markers were approximate copies of B.
                if (letter == "B")
                {
                    Assert.LessOrEqual(flash.z, muzzle.z + 0.02f, "Weapon_B: Flash must not float past the muzzle");
                    Assert.GreaterOrEqual(flash.z, muzzle.z - 0.05f, "Weapon_B: Flash must be near the muzzle");
                    Assert.AreEqual(muzzle.y, flash.y, 3e-3f, "Weapon_B: Flash must share the barrel height");
                    Assert.Greater(flash.z, muzzle.z, "Weapon_B: Flash sits just in front of the muzzle tip");
                }
                else
                {
                    Assert.AreEqual(muzzle, flash, $"Weapon_{letter}: Flash uses the calibrated muzzle");
                }

                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.IsNotNull(material, $"Weapon_{letter} has an empty material slot");
                    StringAssert.StartsWith("Kenney_", material.name);
                }
            }
        }

        [Test]
        public void BlasterB_MarkersMatchCalibratedValues()
        {
            GameObject b = LoadPrefab("Weapons/Weapon_B");
            // Clean centered frame: Model at (0,0,0) rotated 180 around Y.
            // Godot Grip (-0.15,-0.12284,-0.32948) -> (0,-0.12284,-0.17948); barrel tip z = +0.205.
            AssertVector(new Vector3(0f, -0.12284f, -0.17948f), b.transform.Find("Grip").localPosition, 2e-4f, "Grip");
            AssertVector(new Vector3(0f, 0.04574f, 0.205f), b.transform.Find("Muzzle").localPosition, 2e-3f, "Muzzle");
            AssertVector(new Vector3(0f, 0.143f, 0f), b.transform.Find("Up").localPosition, 2e-3f, "Up");
            Assert.AreEqual(0.20853f, b.transform.Find("Flash").localPosition.z, 2e-3f);
            Assert.AreEqual(0.04574f, b.transform.Find("Flash").localPosition.y, 2e-3f);

            var renderer = b.transform.Find("Model").GetComponent<Renderer>();
            CollectionAssert.AreEqual(
                new[] { "Kenney_Metal", "Kenney_Pink", "Kenney_DarkMetal", "Kenney_Dark" },
                renderer.sharedMaterials.Select(m => m.name).ToArray());
        }

        // ------------------------------------------------------------ player / mannequins

        [Test]
        public void PlayerPrefab_HasNoNegativeScale_AndSocketOnHand()
        {
            GameObject player = LoadPrefab("Characters/Player");
            Assert.AreEqual(GameLayers.Player, player.layer);
            Transform visualRoot = player.transform.Find("VisualRoot");
            Assert.IsNotNull(visualRoot);
            Assert.AreEqual(Vector3.one, visualRoot.localScale, "VisualRoot must not use Godot's (-1,1,-1) workaround");
            foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
            {
                Assert.Greater(t.localScale.x, 0f);
                Assert.Greater(t.localScale.y, 0f);
                Assert.Greater(t.localScale.z, 0f);
            }

            Transform pivot = player.transform.Find("CameraPivot");
            Assert.IsNotNull(pivot);
            Assert.AreEqual(1.7f, pivot.localPosition.y, 1e-4f);
            Assert.AreEqual(0f, pivot.localPosition.x, 1e-4f);
            Assert.AreEqual(0f, pivot.localPosition.z, 1e-4f);

            Transform socket = FindDeep(player.transform, "WeaponSocket");
            Assert.IsNotNull(socket, "WeaponSocket must exist under the hand.r bone");
            Transform hand = socket.parent;
            Assert.AreEqual("hand.r", hand.name);

            Transform model = FindByPath(visualRoot, "Model");
            Assert.IsNotNull(model);
            var animator = model.GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsFalse(animator.applyRootMotion);
            Assert.AreEqual("CharacterAnimator", animator.runtimeAnimatorController.name);
            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Assert.AreEqual("Mat_Mannequin_Blue", renderer.sharedMaterial.name, "Player is blue by default.");
            }
        }

        [Test]
        public void MannequinPrefabs_HaveColliderAnimatorAndTeamMeshes()
        {
            var expectations = new Dictionary<string, float>
            {
                // UV.x max of ArmRight distinguishes the team variant mesh (red/yellow sits at u > 0.8, blue/green at u < 0.7).
                { "Mannequin_Blue", 0.60f },
                { "Mannequin_Red", 0.84f },
            };
            foreach (string name in new[] { "Mannequin_Neutral", "Mannequin_Blue", "Mannequin_Red" })
            {
                GameObject prefab = LoadPrefab("Props/" + name);
                Assert.AreEqual(GameLayers.World, prefab.layer);
                Assert.AreEqual(name, prefab.name, "Prefab asset root is named after its file.");
                Assert.IsNull(prefab.GetComponent<CapsuleCollider>(), name + " root capsule is replaced by per-limb hitboxes");
                Hitbox[] hitboxes = prefab.GetComponentsInChildren<Hitbox>(true);
                Assert.AreEqual(12, hitboxes.Length, name + " needs torso + head + 4 arm + 6 leg hitboxes");
                Assert.AreEqual(1, hitboxes.Count(h => h.Zone == HitboxZone.Torso), "one torso hitbox");
                Hitbox headHitbox = hitboxes.Single(h => h.Zone == HitboxZone.Head);
                Assert.AreEqual("Hitbox_Head", headHitbox.name);
                Assert.AreEqual(1.25f, headHitbox.DamageMultiplier, 1e-4f, "head hitbox multiplies damage by 1.25");
                Assert.AreEqual("head", headHitbox.transform.parent.name);
                Assert.AreEqual(4, hitboxes.Count(h => h.Zone == HitboxZone.Arm), "upper + lower arm hitbox for each arm");
                Assert.AreEqual(6, hitboxes.Count(h => h.Zone == HitboxZone.Leg), "thigh + shin + foot hitbox for each leg");
                CollectionAssert.AreEquivalent(
                    new[] { "Hitbox_ArmL_Upper", "Hitbox_ArmL_Lower", "Hitbox_ArmR_Upper", "Hitbox_ArmR_Lower" },
                    hitboxes.Where(h => h.Zone == HitboxZone.Arm).Select(h => h.name).ToArray());
                CollectionAssert.AreEquivalent(
                    new[] { "Hitbox_LegL_Upper", "Hitbox_LegL_Lower", "Hitbox_FootL", "Hitbox_LegR_Upper", "Hitbox_LegR_Lower", "Hitbox_FootR" },
                    hitboxes.Where(h => h.Zone == HitboxZone.Leg).Select(h => h.name).ToArray());
                foreach (Hitbox hitbox in hitboxes)
                {
                    Assert.AreEqual(GameLayers.World, hitbox.gameObject.layer, hitbox.name + " layer");
                    Assert.IsNotNull(hitbox.OwnCollider);
                    Assert.IsInstanceOf<CapsuleCollider>(hitbox.OwnCollider);
                    Assert.IsFalse(hitbox.OwnCollider.isTrigger, hitbox.name + " must be a solid hit collider");
                    Assert.IsTrue(hitbox.OwnCollider.enabled);
                    Assert.IsNotNull(hitbox.transform.parent, hitbox.name + " must follow a bone");
                    Assert.AreEqual(1f, hitbox.Zone == HitboxZone.Head ? 1f : hitbox.DamageMultiplier, 1e-4f, hitbox.name + " non-head multiplier");
                }
                Assert.IsNull(prefab.GetComponent<Rigidbody>(), "Mannequin is a static dummy, no rigidbody.");

                Transform baseMesh = prefab.transform.Find("Base");
                Transform ring = prefab.transform.Find("Ring");
                Transform model = prefab.transform.Find("Model");
                Assert.IsNotNull(baseMesh);
                Assert.IsNotNull(ring);
                Assert.IsNotNull(model);
                Assert.AreEqual(0.08f, model.localPosition.y, 1e-4f);
                Assert.AreEqual("Mat_MannequinBase", baseMesh.GetComponent<Renderer>().sharedMaterial.name);
                Assert.AreEqual("Mat_MannequinRing", ring.GetComponent<Renderer>().sharedMaterial.name);
                Assert.IsTrue(ring.GetComponent<Renderer>().sharedMaterial.IsKeywordEnabled("_EMISSION"), "Ring must glow");
                Assert.AreEqual(0.04f, baseMesh.localPosition.y, 1e-4f);
                Assert.AreEqual(0.085f, ring.localPosition.y, 1e-4f);

                var animator = model.GetComponent<Animator>();
                Assert.IsNotNull(animator);
                Assert.IsFalse(animator.applyRootMotion);
                Assert.IsNotNull(animator.runtimeAnimatorController);

                if (expectations.TryGetValue(name, out float uvMax))
                {
                    SkinnedMeshRenderer arm = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.Contains("ArmRight"));
                    Assert.AreEqual(uvMax, arm.sharedMesh.uv.Max(uv => uv.x), 0.03f, name + " must use its own team UV variant");
                    Assert.AreEqual("Mat_" + name, arm.sharedMaterial.name);
                }
            }
        }

        [Test]
        public void PlayerPrefab_HasPerLimbHitboxesOnPlayerLayer()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/Player.prefab");
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<CharacterController>(), "movement CharacterController stays on the root");
            Hitbox[] hitboxes = prefab.GetComponentsInChildren<Hitbox>(true);
            Assert.AreEqual(12, hitboxes.Length, "torso + head + 4 arm + 6 leg hitboxes");
            Hitbox head = hitboxes.Single(h => h.Zone == HitboxZone.Head);
            Assert.AreEqual(1.25f, head.DamageMultiplier, 1e-4f, "player head collider uses the 1.25x multiplier");
            Assert.AreEqual("head", head.transform.parent.name);
            Assert.AreEqual(4, hitboxes.Count(h => h.Zone == HitboxZone.Arm));
            Assert.AreEqual(6, hitboxes.Count(h => h.Zone == HitboxZone.Leg));
            Assert.AreEqual(1, hitboxes.Count(h => h.Zone == HitboxZone.Torso));
            foreach (Hitbox hitbox in hitboxes)
            {
                Assert.AreEqual(GameLayers.Player, hitbox.gameObject.layer, hitbox.name + " must stay on the Player layer");
                Assert.IsNotNull(hitbox.OwnCollider);
                Assert.IsInstanceOf<CapsuleCollider>(hitbox.OwnCollider);
                Assert.IsFalse(hitbox.OwnCollider.isTrigger);
                Assert.IsTrue(hitbox.OwnCollider.enabled);
            }
        }

        // ------------------------------------------------------------ animations

        [Test]
        public void AnimatorController_HasNineStates_NoTransitions_DefaultIdle()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/Characters/CharacterAnimator.controller");
            Assert.IsNotNull(controller);
            Assert.AreEqual(1, controller.layers.Length);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            string[] names = machine.states.Select(s => s.state.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(
                new[] { "Idle_A", "Jump_Idle", "Jump_Land", "Jump_Start", "Running_A", "Running_Strafe_Left", "Running_Strafe_Right", "Walking_A", "Walking_Backwards" },
                names);
            Assert.IsNotNull(machine.defaultState);
            Assert.AreEqual("Idle_A", machine.defaultState.name);
            Assert.AreEqual(0, machine.anyStateTransitions.Length);
            foreach (ChildAnimatorState s in machine.states)
            {
                Assert.AreEqual(0, s.state.transitions.Length, s.state.name + " must not have transitions yet (Module 3).");
                Assert.IsNotNull(s.state.motion);
            }

            Assert.AreEqual(0, controller.parameters.Length, "No parameters until Module 3 configures transitions.");
        }

        [Test]
        public void ExtractedClips_HaveExpectedLengthsLoops_AndNoRootOrHandslotCurves()
        {
            var expected = new Dictionary<string, (float length, bool loop)>
            {
                { "Idle_A", (1.0667f, true) },
                { "Walking_A", (1.0667f, true) },
                { "Running_A", (0.8f, true) },
                { "Jump_Start", (0.6f, false) },
                { "Jump_Idle", (1.0667f, true) },
                { "Jump_Land", (0.6667f, false) },
                { "Walking_Backwards", (1.0667f, true) },
                { "Running_Strafe_Left", (0.8f, true) },
                { "Running_Strafe_Right", (0.8f, true) },
            };
            foreach (var pair in expected)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/Characters/Animations/" + pair.Key + ".anim");
                Assert.IsNotNull(clip, "Missing clip " + pair.Key);
                Assert.AreEqual(pair.Value.length, clip.length, 0.03f, pair.Key + " length");
                Assert.AreEqual(pair.Value.loop, clip.isLooping, pair.Key + " loop flag");
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                Assert.AreEqual(210, bindings.Length, pair.Key + " should have 240 original bindings minus 30 root/handslot curves");
                foreach (EditorCurveBinding binding in bindings)
                {
                    Assert.IsFalse(binding.path == "root" || binding.path.EndsWith("/root"), pair.Key + " still animates root: " + binding.path);
                    Assert.IsFalse(binding.path.Contains("handslot"), pair.Key + " still animates handslot: " + binding.path);
                }

                foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    Assert.IsFalse(binding.path == "root" || binding.path.EndsWith("/root") || binding.path.Contains("handslot"));
                }
            }
        }

        // ------------------------------------------------------------ fonts / sprites / audio / shader

        [Test]
        public void FontAssets_CoverRussianLatinAndSymbols_WithFallbackChain()
        {
            var lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/LilitaOne SDF.asset");
            var russo = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/RussoOne SDF.asset");
            var symbols = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSansSymbols SDF.asset");
            var math = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSansMath SDF.asset");
            Assert.IsNotNull(lilita);
            Assert.IsNotNull(russo);
            Assert.IsNotNull(symbols);
            Assert.IsNotNull(math);

            string testChars = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789▶←∞·⚙«»—✓";
            foreach (TMP_FontAsset font in new[] { lilita, russo, symbols, math })
            {
                foreach (char c in testChars)
                {
                    Assert.IsTrue(font.HasCharacter(c, true, false), $"{font.name} cannot render '{c}' (U+{(int)c:X4}) even with fallbacks");
                }

                Assert.IsNotNull(font.material, font.name + " material missing");
                Assert.GreaterOrEqual(font.atlasTextures.Length, 1);
                Assert.IsNotNull(font.atlasTextures[0], font.name + " atlas texture missing");
            }

            // Lilita One has no Cyrillic; Russo One covers Russian. Symbols fall back to Noto.
            Assert.IsFalse(lilita.HasCharacter('Ж', false, false), "Lilita One is expected to be Latin-only.");
            Assert.IsTrue(russo.HasCharacter('Ж', false, false));
            CollectionAssert.Contains(lilita.fallbackFontAssetTable.Select(f => f.name).ToArray(), "RussoOne SDF");
            CollectionAssert.Contains(russo.fallbackFontAssetTable.Select(f => f.name).ToArray(), "NotoSansSymbols SDF");
            CollectionAssert.Contains(russo.fallbackFontAssetTable.Select(f => f.name).ToArray(), "NotoSansMath SDF");
            Assert.IsTrue(symbols.HasCharacter('⚙', false, false), "Gear symbol must be a real glyph of NotoSansSymbols.");
            Assert.IsTrue(math.HasCharacter('▶', false, false), "Play arrow must be a real glyph of NotoSansMath.");
            Assert.IsTrue(math.HasCharacter('∞', false, false), "Infinity must be a real glyph of NotoSansMath.");
        }

        [Test]
        public void SpriteSheets_AreSlicedWithExpectedFrameCounts()
        {
            var sheets = new (string file, int frames)[]
            {
                ("fx_muzzle-flash_1.png", 8),
                ("fx_impact-sparks_1.png", 30),
                ("fx_robot-blow_2.png", 54),
            };
            foreach (var sheet in sheets)
            {
                string path = "Assets/_Project/Art/Effects/Sprites/" + sheet.file;
                Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                Sprite[] sprites = assets.OfType<Sprite>().ToArray();
                Assert.AreEqual(sheet.frames, sprites.Length, sheet.file + " frame count");
                string prefix = Path.GetFileNameWithoutExtension(sheet.file) + "_";
                foreach (Sprite sprite in sprites)
                {
                    StringAssert.StartsWith(prefix, sprite.name);
                }

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsFalse(importer.mipmapEnabled);
                Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
                Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode);
                Assert.IsTrue(importer.alphaIsTransparency);
            }
        }

        [Test]
        public void BlasterBSounds_Imported_AndProfileMatchesOriginal()
        {
            foreach (string file in new[] { "shotB1.wav", "shot2B.wav", "shot3B.wav" })
            {
                string path = "Assets/_Project/Audio/Weapons/BlasterB/" + file;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                Assert.IsNotNull(clip, "Missing " + file);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType);
                Assert.IsFalse(importer.forceToMono, "Force To Mono must stay off like in the Godot source.");
                Assert.IsFalse(importer.defaultSampleSettings.preloadAudioData == false, "Short WAVs are preloaded.");
            }

            var profile = AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>("Assets/_Project/Settings/WeaponAudioProfile_B.asset");
            Assert.IsNotNull(profile);
            Assert.AreEqual(3, profile.shotClips.Length);
            CollectionAssert.AreEquivalent(
                new[] { "shotB1", "shot2B", "shot3B" },
                profile.shotClips.Select(c => c.name).ToArray());
            Assert.AreEqual(-3f, profile.volumeDb);
            Assert.AreEqual(2f, profile.minDistance);
            Assert.AreEqual(35f, profile.maxDistance);
            Assert.AreEqual(AudioRolloffMode.Logarithmic, profile.rolloffMode);
            Assert.AreEqual(1f, profile.spatialBlend);
        }

        [Test]
        public void VignetteShader_IsPortedWithOriginalDefaults()
        {
            Shader shader = Shader.Find("QBLASTER/UI/LowHealthVignette");
            Assert.IsNotNull(shader, "LowHealthVignette shader must be imported");
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_TintColor"), 0, "Shader must expose _TintColor");
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_Intensity"), 0, "Shader must expose _Intensity");
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/UI/LowHealthVignette.mat");
            Assert.IsNotNull(material);
            Assert.AreEqual(shader, material.shader);
            Color tint = material.GetColor("_TintColor");
            Assert.AreEqual(0.72f, tint.r, 1e-3f);
            Assert.AreEqual(0.015f, tint.g, 1e-3f);
            Assert.AreEqual(0.01f, tint.b, 1e-3f);
            Assert.AreEqual(1f, tint.a, 1e-3f);
            Assert.AreEqual(0f, material.GetFloat("_Intensity"), 1e-4f);
        }

        [Test]
        public void SharedMaterials_AreUrpLit_WithExpectedEmission()
        {
            Material glowA = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Props/Mat_PickupGlowA.mat");
            Material glowC = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Props/Mat_PickupGlowC.mat");
            Material ring = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Props/Mat_MannequinRing.mat");
            Material turretGlow = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Props/Mat_TurretGlow.mat");
            foreach (Material m in new[] { glowA, glowC, ring, turretGlow })
            {
                Assert.IsNotNull(m, "Missing material");
                Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name);
                Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), m.name + " must have emission enabled");
                Assert.Greater(m.GetColor("_EmissionColor").maxColorComponent, 1f, m.name + " emission must be HDR (>1)");
            }

            Material metal = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Weapons/Kenney_Metal.mat");
            Assert.AreEqual("Universal Render Pipeline/Lit", metal.shader.name);
            Assert.IsFalse(metal.IsKeywordEnabled("_EMISSION"));
            Material bits = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Environment/Mat_PrototypeBits.mat");
            Assert.IsNotNull(bits.GetTexture("_BaseMap"));
            Assert.AreEqual("prototypebits_texture", bits.GetTexture("_BaseMap").name);
        }

        // ------------------------------------------------------------ environment / arena

        [Test]
        public void EnvironmentPrefabs_HaveExpectedCollidersLayersAndDecalSurface()
        {
            GameObject floor = LoadPrefab("Environment/Env_Floor_4x4");
            var floorBox = floor.GetComponent<BoxCollider>();
            Assert.AreEqual(new Vector3(4f, 0.5f, 4f), floorBox.size);
            Assert.AreEqual(new Vector3(0f, -0.25f, 0f), floorBox.center);
            Assert.AreEqual(GameLayers.World, floor.layer);
            Assert.AreEqual(ShadowCastingMode.Off, floor.GetComponentInChildren<Renderer>().shadowCastingMode, "Floor casts no shadows like in Godot.");

            foreach (string wallName in new[] { "Environment/Env_Wall_4x4", "Environment/Env_WallDecorated_4x4" })
            {
                GameObject wall = LoadPrefab(wallName);
                var box = wall.GetComponent<BoxCollider>();
                Assert.AreEqual(new Vector3(4f, 4f, 0.53f), box.size);
                Assert.AreEqual(new Vector3(0f, 2f, 0f), box.center);
                Assert.IsNotNull(wall.GetComponent<BulletDecalSurface>(), wallName + " needs BulletDecalSurface");
                Assert.AreEqual(GameLayers.World, wall.layer);
            }

            GameObject pillar = LoadPrefab("Environment/Env_PillarB");
            Assert.AreEqual(new Vector3(1f, 4.1f, 1f), pillar.GetComponent<BoxCollider>().size);
            Assert.AreEqual(2.05f, pillar.GetComponent<BoxCollider>().center.y, 1e-4f);

            GameObject cube = LoadPrefab("Environment/Env_Cube2");
            Assert.AreEqual(new Vector3(2f, 2f, 2f), cube.GetComponent<BoxCollider>().size);
            Assert.AreEqual(1f, cube.GetComponent<BoxCollider>().center.y, 1e-4f);

            GameObject pallet = LoadPrefab("Environment/Env_Pallet");
            Assert.AreEqual(new Vector3(2f, 1.5f, 2f), pallet.GetComponent<BoxCollider>().size);
            Assert.AreEqual(0.75f, pallet.GetComponent<BoxCollider>().center.y, 1e-4f);

            GameObject targetWall = LoadPrefab("Environment/Env_ArsenalTargetWall");
            Assert.AreEqual(new Vector3(2f, 2f, 0.3f), targetWall.GetComponent<BoxCollider>().size);

            // Scale sanity: wall is 4 m, floor tile 4x4 m, player ~2 m.
            var wallRenderer = LoadPrefab("Environment/Env_Wall_4x4").GetComponentInChildren<Renderer>();
            Assert.AreEqual(4f, wallRenderer.bounds.size.x, 0.05f);
            Assert.AreEqual(4f, wallRenderer.bounds.size.y, 0.05f);
            // Skinned bounds on a prefab asset are not evaluated; instantiate the player briefly to measure it.
            GameObject playerInstance = Object.Instantiate(LoadPrefab("Characters/Player"));
            try
            {
                Renderer[] renderers = playerInstance.GetComponentsInChildren<Renderer>();
                Bounds playerBounds = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    playerBounds.Encapsulate(r.bounds);
                }

                Assert.Greater(playerBounds.size.y, 1.9f, "Player must be about 2 m tall");
                Assert.Less(playerBounds.size.y, 2.6f, "Player must be about 2 m tall");
            }
            finally
            {
                Object.DestroyImmediate(playerInstance);
            }
        }

        [Test]
        public void Props_PickupsTurretAndArsenalTarget_HaveExpectedStructure()
        {
            GameObject pickupA = LoadPrefab("Props/WeaponPickup_A");
            Assert.AreEqual(GameLayers.Pickup, pickupA.layer);
            var trigger = pickupA.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(trigger);
            Assert.IsTrue(trigger.isTrigger);
            Assert.AreEqual(0.9f, trigger.radius, 1e-4f);
            Assert.AreEqual(2f, trigger.height, 1e-4f);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), trigger.center, "Pickup trigger center");
            Assert.AreEqual("LabelA", pickupA.transform.Find("Visual/LabelA").name);
            Assert.IsNotNull(pickupA.transform.Find("Visual/GunPivot/GunModel"));
            Assert.AreEqual("Mat_PickupGlowA", pickupA.transform.Find("Visual/Ring").GetComponent<Renderer>().sharedMaterial.name);

            GameObject pickupC = LoadPrefab("Props/WeaponPickup_C");
            Assert.AreEqual("Mat_PickupGlowC", pickupC.transform.Find("Visual/Ring").GetComponent<Renderer>().sharedMaterial.name);
            Assert.IsNotNull(pickupC.transform.Find("Visual/LabelC"));

            GameObject turret = LoadPrefab("Props/WallGun");
            Assert.IsNotNull(turret.transform.Find("Mount"));
            Assert.IsNotNull(turret.transform.Find("MountTrim"));
            Transform aim = turret.transform.Find("Aim");
            Assert.IsNotNull(aim);
            foreach (string child in new[] { "Joint", "Body", "Strip", "Barrel", "Drum", "Eye", "EyeLight", "Muzzle", "MuzzleLight" })
            {
                Assert.IsNotNull(aim.Find(child), "WallGun/Aim/" + child + " missing");
            }

            Assert.AreEqual(1.56f, aim.Find("Muzzle").localPosition.z, 1e-4f);
            Assert.AreEqual(0f, aim.Find("MuzzleLight").GetComponent<Light>().intensity, 1e-4f, "MuzzleLight starts dark.");
            Assert.AreEqual(LightType.Point, aim.Find("EyeLight").GetComponent<Light>().type);

            GameObject target = LoadPrefab("Props/ArsenalTarget");
            Assert.AreEqual(GameLayers.World, target.layer);
            Assert.AreEqual(new Vector3(2f, 2f, 0.3f), target.GetComponent<BoxCollider>().size);
            Assert.IsNotNull(target.transform.Find("Visual/Model"));
            Assert.IsNotNull(target.transform.Find("HealthLabel"));
        }

        [Test]
        public void ArenaPrefab_MatchesArenaBitsLayout()
        {
            GameObject arena = LoadPrefab("Environment/Env_Arena");
            Assert.AreEqual("Env_Arena", arena.name, "Prefab asset root is named after its file.");

            Transform floor = arena.transform.Find("Floor");
            Assert.IsNotNull(floor);
            Transform floorVisual = floor.Find("Visual");
            Assert.AreEqual(25, floorVisual.childCount, "25 floor tiles 4x4 m");
            BoxCollider floorBox = floor.Find("Collision").GetComponent<BoxCollider>();
            Assert.AreEqual(new Vector3(20f, 0.5f, 20f), floorBox.size);
            Assert.AreEqual(new Vector3(0f, -0.25f, 0f), floorBox.center);

            int wallCount = 0;
            foreach (string rowName in new[] { "WallsNorth", "WallsSouth", "WallsEast", "WallsWest" })
            {
                Transform row = arena.transform.Find(rowName);
                Assert.IsNotNull(row, rowName + " missing");
                Assert.AreEqual(5, row.childCount, rowName + " must have 5 segments");
                wallCount += row.childCount;
                foreach (Transform wall in row)
                {
                    Assert.IsNotNull(wall.GetComponent<BulletDecalSurface>(), rowName + "/" + wall.name + " needs BulletDecalSurface");
                }
            }

            Assert.AreEqual(20, wallCount);

            // Segment pattern per Migration 9.1.
            AssertDecorated(arena.transform, "WallsNorth", new[] { false, true, true, true, false });
            AssertDecorated(arena.transform, "WallsSouth", new[] { true, false, false, false, true });
            AssertDecorated(arena.transform, "WallsEast", new[] { false, false, true, false, false });
            AssertDecorated(arena.transform, "WallsWest", new[] { false, false, true, false, false });

            // North wall (Godot z=-10) is at Unity z=+10 and faces inward (-Z).
            Assert.AreEqual(10f, arena.transform.Find("WallsNorth").localPosition.z, 1e-3f);
            Assert.AreEqual(-10f, arena.transform.Find("WallsSouth").localPosition.z, 1e-3f);
            Assert.AreEqual(10f, arena.transform.Find("WallsEast").localPosition.x, 1e-3f);
            Assert.AreEqual(-10f, arena.transform.Find("WallsWest").localPosition.x, 1e-3f);

            Assert.AreEqual(new Vector3(-7f, 0f, 7f), arena.transform.Find("PillarNW").localPosition);
            Assert.AreEqual(new Vector3(7f, 0f, -7f), arena.transform.Find("PillarSE").localPosition);
            Assert.AreEqual(new Vector3(-6f, 0f, 4.5f), arena.transform.Find("CubeNW").localPosition);
            Assert.AreEqual(new Vector3(6f, 0f, -5f), arena.transform.Find("CubeSE").localPosition);
            Assert.AreEqual(new Vector3(-3.5f, 0f, 7f), arena.transform.Find("PalletNW").localPosition);
            Assert.AreEqual(new Vector3(8.2f, 0f, -2.5f), arena.transform.Find("PalletSE").localPosition);
            Assert.AreEqual(new Vector3(3.6f, 0f, -4f), arena.transform.Find("WeaponPickupA").localPosition);
            Assert.AreEqual(new Vector3(-3.6f, 0f, -4f), arena.transform.Find("WeaponPickupC").localPosition);
            Assert.AreEqual(new Vector3(0f, 0f, -6f), arena.transform.Find("Spawn").localPosition);

            Transform ceiling = arena.transform.Find("CameraCeiling");
            Assert.IsNotNull(ceiling);
            Assert.AreEqual(GameLayers.CameraBlocker, ceiling.gameObject.layer, "CameraCeiling must be on the CameraBlocker layer (decision 9.2 B).");
            BoxCollider ceilingBox = ceiling.GetComponent<BoxCollider>();
            Assert.AreEqual(new Vector3(60f, 0.2f, 60f), ceilingBox.size);
            Assert.AreEqual(3.9f, ceilingBox.center.y, 1e-4f);

            Light sun = arena.transform.Find("Sun").GetComponent<Light>();
            Assert.AreEqual(LightType.Directional, sun.type);
            Assert.AreEqual(1.35f, sun.intensity, 1e-3f);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            Assert.AreEqual(new Vector3(-6f, 3.3f, 6f), arena.transform.Find("CyanLight").localPosition);
            Assert.AreEqual(new Vector3(6f, 3.3f, -5.5f), arena.transform.Find("WarmLight").localPosition);
        }

        private static void AssertDecorated(Transform arena, string rowName, bool[] decorated)
        {
            Transform row = arena.Find(rowName);
            for (int i = 0; i < 5; i++)
            {
                GameObject wall = PrefabUtility.GetCorrespondingObjectFromSource(row.GetChild(i).gameObject) as GameObject;
                // GetCorrespondingObjectFromSource returns the nearest prefab asset root (env wall prefab).
                string expectedName = decorated[i] ? "Env_WallDecorated_4x4" : "Env_Wall_4x4";
                Assert.IsNotNull(wall, rowName + "/Wall_" + i);
                Assert.AreEqual(expectedName, wall.name, $"{rowName}/Wall_{i} segment type");
            }
        }

        [Test]
        public void Licenses_AndThirdPartyLayout_ArePresent()
        {
            string[] files =
            {
                "Assets/ThirdParty/Kenney_Blasters/License.txt",
                "Assets/ThirdParty/KayKit_Animations/License.txt",
                "Assets/ThirdParty/KayKit_PrototypeBits/License.txt",
                "Assets/_Project/Art/Fonts/OFL.txt",
                "Assets/_Project/Art/Fonts/notosanssymbols-OFL.txt",
                "Assets/_Project/Art/Fonts/notosansmath-OFL.txt",
                "Tools/blender/convert_manny_glb_to_fbx.py",
            };
            foreach (string file in files)
            {
                Assert.IsTrue(File.Exists(file), "Missing required file: " + file);
            }
        }

        [Test]
        public void MaterialFactory_MasksRootAndHandslotPaths()
        {
            Assert.IsTrue(Module2ImportConfigurator.IsMaskedPath("Rig_Medium/root"));
            Assert.IsTrue(Module2ImportConfigurator.IsMaskedPath("root"));
            Assert.IsFalse(Module2ImportConfigurator.IsMaskedPath("Rig_Medium/root/hips"), "Child bones of root must stay animated.");
            Assert.IsFalse(Module2ImportConfigurator.IsMaskedPath("Rig_Medium/root/hips/spine"));
            Assert.IsTrue(Module2ImportConfigurator.IsMaskedPath("Rig_Medium/handslot.r"));
            Assert.IsFalse(Module2ImportConfigurator.IsMaskedPath("Rig_Medium/root/hips/spine/chest/hand.r"));
        }
    }
}
