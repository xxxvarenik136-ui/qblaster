using NUnit.Framework;
using QBLASTER.Effects;
using QBLASTER.Player;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Module 6: pool preallocation counts (160), tracer/sprite/impact/decal/damage
    /// number/robot blow constants, audio profile numbers, the Resources EffectCatalog and overlay
    /// material references, procedural bullet-hole pixels and the PlayerMuzzleFlash prefab wiring.
    /// </summary>
    public sealed class Module6Tests
    {
        private const string CatalogPath = "Assets/_Project/Resources/EffectCatalog.asset";
        private const string DamageMaterialPath = "Assets/_Project/Art/Materials/Effects/Mat_DamageNumber.mat";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";

        [Test]
        public void EffectPool_PreallocationCountsSumTo160()
        {
            Assert.AreEqual(16, EffectTuning.Preallocate(EffectKind.Tracer));
            Assert.AreEqual(16, EffectTuning.Preallocate(EffectKind.MuzzleFlash));
            Assert.AreEqual(16, EffectTuning.Preallocate(EffectKind.ImpactSparks));
            Assert.AreEqual(48, EffectTuning.Preallocate(EffectKind.BulletHole));
            Assert.AreEqual(24, EffectTuning.Preallocate(EffectKind.ImpactFlash));
            Assert.AreEqual(32, EffectTuning.Preallocate(EffectKind.DamageNumber));
            Assert.AreEqual(8, EffectTuning.Preallocate(EffectKind.RobotBlow));
            Assert.AreEqual(7, EffectTuning.AllKinds.Length);
            int sum = 0;
            foreach (EffectKind kind in EffectTuning.AllKinds)
            {
                sum += EffectTuning.Preallocate(kind);
            }

            Assert.AreEqual(160, sum);
            Assert.AreEqual(160, EffectTuning.TotalPreallocated);
        }

        [Test]
        public void Tracer_MatchesGodotBulletTracerNumbers()
        {
            Assert.AreEqual(2.55f, EffectTuning.TracerTrailLength, 1e-5f);
            Assert.AreEqual(0.045f, EffectTuning.TracerCoreBottomRadius, 1e-5f);
            Assert.AreEqual(2.4f, EffectTuning.TracerCoreHeight, 1e-5f);
            Assert.AreEqual(0.105f, EffectTuning.TracerGlowBottomRadius, 1e-5f);
            Assert.AreEqual(2.55f, EffectTuning.TracerGlowHeight, 1e-5f);
            Assert.AreEqual(0.09f, EffectTuning.TracerTipRadius, 1e-5f);
            Assert.AreEqual(1.8f, EffectTuning.TracerGlowTipScale, 1e-5f);
            Assert.AreEqual(0.32f, EffectTuning.TracerGlowAlpha, 1e-5f);
            Assert.AreEqual(0.72f, EffectTuning.TracerTintWhiteLerp, 1e-5f);
            Assert.AreEqual(1.1f, EffectTuning.TracerLightEnergy, 1e-5f);
            Assert.AreEqual(2.4f, EffectTuning.TracerLightRange, 1e-5f);
            Assert.AreEqual(0.05f, EffectTuning.TracerMinDistance, 1e-5f);
            Assert.AreEqual(0.95f, EffectTuning.TracerHeadWhite.r, 1e-5f);
            Assert.AreEqual(0.99f, EffectTuning.TracerHeadWhite.g, 1e-5f);
            Assert.AreEqual(1f, EffectTuning.TracerHeadWhite.b, 1e-5f);
        }

        [Test]
        public void SpriteSheets_MatchMigrationFramesFpsDurationsAndPixelSizes()
        {
            Assert.AreEqual(60, EffectTuning.SpriteFps);

            Assert.AreEqual(4, EffectTuning.MuzzleFlashColumns);
            Assert.AreEqual(2, EffectTuning.MuzzleFlashRows);
            Assert.AreEqual(8, EffectTuning.MuzzleFlashFrames);
            Assert.AreEqual(192, EffectTuning.MuzzleFlashFramePixels);
            Assert.AreEqual(0.01f, EffectTuning.MuzzleFlashPixelSize, 1e-6f);
            Assert.AreEqual(8f / 60f, EffectTuning.MuzzleFlashDuration, 1e-5f);
            Assert.AreEqual(1.92f, EffectTuning.MuzzleFlashFramePixels * EffectTuning.MuzzleFlashPixelSize, 1e-4f);

            Assert.AreEqual(6, EffectTuning.ImpactSparksColumns);
            Assert.AreEqual(5, EffectTuning.ImpactSparksRows);
            Assert.AreEqual(30, EffectTuning.ImpactSparksFrames);
            Assert.AreEqual(192, EffectTuning.ImpactSparksFramePixels);
            Assert.AreEqual(0.026f, EffectTuning.ImpactSparksPixelSize, 1e-6f);
            Assert.AreEqual(0.5f, EffectTuning.ImpactSparksDuration, 1e-5f);
            Assert.AreEqual(0.08f, EffectTuning.ImpactSparksNormalOffset, 1e-5f);

            Assert.AreEqual(9, EffectTuning.RobotBlowColumns);
            Assert.AreEqual(6, EffectTuning.RobotBlowRows);
            Assert.AreEqual(54, EffectTuning.RobotBlowFrames);
            Assert.AreEqual(256, EffectTuning.RobotBlowFramePixels);
            Assert.AreEqual(0.02f, EffectTuning.RobotBlowPixelSize, 1e-6f);
            Assert.AreEqual(0.9f, EffectTuning.RobotBlowDuration, 1e-5f);
            Assert.AreEqual(4f, EffectTuning.RobotBlowLightEnergy, 1e-5f);
            Assert.AreEqual(4f, EffectTuning.RobotBlowLightRange, 1e-5f);
            Assert.AreEqual(0.45f, EffectTuning.RobotBlowLightFadeTime, 1e-5f);
        }

        [Test]
        public void ImpactFlash_BulletHole_DamageNumber_AndPlayerMuzzleFlash_Constants()
        {
            Assert.AreEqual(0.045f, EffectTuning.ImpactFlashCoreRadius, 1e-5f);
            Assert.AreEqual(0.13f, EffectTuning.ImpactFlashGlowRadius, 1e-5f);
            Assert.AreEqual(0.19f, EffectTuning.ImpactFlashDuration, 1e-5f);
            Assert.AreEqual(0.85f, EffectTuning.ImpactFlashGlowScaleMin, 1e-5f);
            Assert.AreEqual(1.15f, EffectTuning.ImpactFlashGlowScaleMax, 1e-5f);
            Assert.AreEqual(0.45f, EffectTuning.ImpactFlashGlowShrink, 1e-5f);
            Assert.AreEqual(0.55f, EffectTuning.ImpactFlashGlowAlpha, 1e-5f);
            Assert.AreEqual(2.4f, EffectTuning.ImpactFlashLightEnergy, 1e-5f);
            Assert.AreEqual(1.6f, EffectTuning.ImpactFlashLightRange, 1e-5f);
            AssertColor(new Color(1f, 0.62f, 0.28f), EffectTuning.ImpactFlashLightColor);

            Assert.AreEqual(4f, EffectTuning.BulletHoleLifetime, 1e-5f);
            Assert.AreEqual(0.5f, EffectTuning.BulletHoleFadeTime, 1e-5f);
            Assert.AreEqual(0.16f, EffectTuning.BulletHoleQuadSize, 1e-5f);
            Assert.AreEqual(0.012f, EffectTuning.BulletHoleNormalOffset, 1e-5f);
            Assert.AreEqual(0.85f, EffectTuning.BulletHoleScaleMin, 1e-5f);
            Assert.AreEqual(1.15f, EffectTuning.BulletHoleScaleMax, 1e-5f);
            Assert.AreEqual(64, EffectTuning.BulletHoleTextureSize);

            Assert.AreEqual(0.9f, EffectTuning.DamageNumberLifetime, 1e-5f);
            Assert.AreEqual(0.12f, EffectTuning.DamageNumberScaleInTime, 1e-5f);
            Assert.AreEqual(0.6f, EffectTuning.DamageNumberScaleStart, 1e-5f);
            Assert.AreEqual(0.006f, EffectTuning.DamageNumberPixelSize, 1e-6f);
            Assert.AreEqual(96, EffectTuning.DamageNumberFontSize);
            Assert.AreEqual(20, EffectTuning.DamageNumberOutlineSize);
            Assert.AreEqual(20f / 96f, EffectTuning.DamageNumberOutlineWidth, 1e-5f);
            Assert.Greater(EffectTuning.DamageNumberBaseScale, 0.04f);
            Assert.Less(EffectTuning.DamageNumberBaseScale, 0.07f);
            AssertColor(new Color(1f, 0.92f, 0.5f), EffectTuning.DamageNumberFaceColor);
            AssertColor(new Color(0.015f, 0.01f, 0.005f), EffectTuning.DamageNumberOutlineColor);

            Assert.AreEqual(0.05f, EffectTuning.PlayerMuzzleGlowRadius, 1e-5f);
            Assert.AreEqual(0.05f, EffectTuning.PlayerMuzzleGlowVisibleTime, 1e-5f);
            Assert.AreEqual(0.05f, EffectTuning.PlayerMuzzlePivotOffset, 1e-5f);
            Assert.AreEqual(1.8f, EffectTuning.PlayerMuzzleLightEnergy, 1e-5f);
            Assert.AreEqual(3f, EffectTuning.PlayerMuzzleLightRange, 1e-5f);
            AssertColor(new Color(1f, 0.8f, 0.4f), EffectTuning.PlayerMuzzleGlowColor);
            AssertColor(new Color(1f, 0.6f, 0.2f), EffectTuning.PlayerMuzzleLightColor);

            Assert.AreEqual(-3f, WeaponTuning.BlasterBVolumeDb, 1e-5f);
            Assert.AreEqual(2f, WeaponTuning.BlasterBMinDistance, 1e-5f);
            Assert.AreEqual(35f, WeaponTuning.BlasterBMaxDistance, 1e-5f);
        }

        [Test]
        public void EffectCatalog_ReferencesSlicedSheetsFontAndOverlayMaterial()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EffectCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, "Resources/EffectCatalog.asset missing");
            Assert.IsNotNull(catalog.muzzleFlashSheet);
            Assert.IsNotNull(catalog.impactSparksSheet);
            Assert.IsNotNull(catalog.robotBlowSheet);
            Assert.AreEqual(768, catalog.muzzleFlashSheet.width);
            Assert.AreEqual(384, catalog.muzzleFlashSheet.height);
            Assert.AreEqual(1152, catalog.impactSparksSheet.width);
            Assert.AreEqual(960, catalog.impactSparksSheet.height);
            Assert.AreEqual(2304, catalog.robotBlowSheet.width);
            Assert.AreEqual(1536, catalog.robotBlowSheet.height);
            Assert.IsNotNull(catalog.damageNumberFont);
            Assert.AreEqual("LilitaOne SDF", catalog.damageNumberFont.name);
            Assert.IsNotNull(catalog.damageNumberMaterial);
            Assert.AreEqual("TextMeshPro/Distance Field Overlay", catalog.damageNumberMaterial.shader.name);
            Assert.IsNotNull(catalog.damageNumberMaterial.GetTexture("_MainTex"), "overlay material keeps the TMP font atlas");

            Material materialAsset = AssetDatabase.LoadAssetAtPath<Material>(DamageMaterialPath);
            Assert.IsNotNull(materialAsset);
            Assert.AreSame(materialAsset, catalog.damageNumberMaterial);
        }

        [Test]
        public void BulletHoleTexture_ProceduralPixelsMatchGodotSource()
        {
            Color[] pixels = BulletHoleTextureFactory.BuildPixels(64);
            Assert.AreEqual(64 * 64, pixels.Length);
            Color corner = pixels[0];
            Assert.AreEqual(0f, corner.a, 1e-6f, "outside radius >= 1 is transparent");
            Color center = pixels[32 * 64 + 32];
            Assert.Greater(center.a, 0.9f, "dark through-hole in the centre");
            Assert.Less(center.r, 0.1f, "centre color is near black");
            int opaqueCount = 0;
            foreach (Color pixel in pixels)
            {
                if (pixel.a > 0.05f)
                {
                    opaqueCount++;
                }
            }

            Assert.Greater(opaqueCount, 200, "hole, soot, rim and cracks produce a visible decal");
            Assert.AreEqual(0f, BulletHoleTextureFactory.SmoothStep(0.14f, 0.32f, 0.14f), 1e-6f);
            Assert.AreEqual(0.5f, BulletHoleTextureFactory.SmoothStep(0.14f, 0.32f, 0.23f), 1e-5f);
            Assert.AreEqual(1f, BulletHoleTextureFactory.SmoothStep(0.14f, 0.32f, 0.32f), 1e-6f);

            Texture2D texture = BulletHoleTextureFactory.BuildTexture();
            try
            {
                Assert.AreEqual(64, texture.width);
                Assert.AreEqual(64, texture.height);
                Assert.AreEqual("T_BulletHole_Procedural", texture.name);
                Assert.Greater(texture.GetPixel(32, 32).a, 0.9f);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void PlayerPrefab_HasPlayerMuzzleFlashWiredToWeaponController()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab);
            var flash = prefab.GetComponent<PlayerMuzzleFlash>();
            var weapons = prefab.GetComponent<PlayerWeaponController>();
            Assert.IsNotNull(flash, "Player prefab needs PlayerMuzzleFlash");
            Assert.IsNotNull(weapons);
            var serializedWeapons = new SerializedObject(weapons);
            Assert.AreSame(flash, serializedWeapons.FindProperty("playerMuzzleFlash").objectReferenceValue);
            var serializedFlash = new SerializedObject(flash);
            Assert.AreSame(prefab.GetComponent<PlayerController>(), serializedFlash.FindProperty("player").objectReferenceValue);
            Assert.AreSame(weapons, serializedFlash.FindProperty("weapons").objectReferenceValue);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-4f, "r");
            Assert.AreEqual(expected.g, actual.g, 1e-4f, "g");
            Assert.AreEqual(expected.b, actual.b, 1e-4f, "b");
        }
    }
}
