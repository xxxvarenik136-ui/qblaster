using UnityEngine;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Single source of truth for Module 6 numbers (Migration.md 6.1-6.9, Godot effect scenes/scripts).
    /// </summary>
    public static class EffectTuning
    {
        // ---- pool preallocation (6.1): 16+16+16+48+24+32+8 = 160
        public const int TracerPoolSize = 16;
        public const int ImpactSparksPoolSize = 16;
        public const int MuzzleFlashPoolSize = 16;
        public const int BulletHolePoolSize = 48;
        public const int ImpactFlashPoolSize = 24;
        public const int DamageNumberPoolSize = 32;
        public const int RobotBlowPoolSize = 8;
        public const int TotalPreallocated = 160;

        public static readonly EffectKind[] AllKinds =
        {
            EffectKind.Tracer,
            EffectKind.MuzzleFlash,
            EffectKind.ImpactSparks,
            EffectKind.BulletHole,
            EffectKind.ImpactFlash,
            EffectKind.DamageNumber,
            EffectKind.RobotBlow,
        };

        public static int Preallocate(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.Tracer: return TracerPoolSize;
                case EffectKind.MuzzleFlash: return MuzzleFlashPoolSize;
                case EffectKind.ImpactSparks: return ImpactSparksPoolSize;
                case EffectKind.BulletHole: return BulletHolePoolSize;
                case EffectKind.ImpactFlash: return ImpactFlashPoolSize;
                case EffectKind.DamageNumber: return DamageNumberPoolSize;
                case EffectKind.RobotBlow: return RobotBlowPoolSize;
                default: return 0;
            }
        }

        // ---- tracer (6.2, bullet_tracer.gd / bullet_tracer.tscn)
        public const float TracerTrailLength = 2.55f;
        public const float TracerCoreBottomRadius = 0.045f;
        public const float TracerCoreHeight = 2.4f;
        public const float TracerGlowBottomRadius = 0.105f;
        public const float TracerGlowHeight = 2.55f;
        public const float TracerTipRadius = 0.09f;
        public const float TracerGlowTipScale = 1.8f;
        public const float TracerGlowAlpha = 0.32f;
        public const float TracerTintWhiteLerp = 0.72f;
        public const int TracerRadialSegments = 10;
        public const float TracerLightEnergy = 1.1f;
        public const float TracerLightRange = 2.4f;
        public const float TracerMinDistance = 0.05f;
        public static readonly Color TracerHeadWhite = new Color(0.95f, 0.99f, 1f, 1f);

        // ---- sliced sprite sheets (6.3, 6.4, 6.8, 2.4)
        public const int SpriteFps = 60;
        public const int MuzzleFlashColumns = 4;
        public const int MuzzleFlashRows = 2;
        public const int MuzzleFlashFrames = 8;
        public const int MuzzleFlashFramePixels = 192;
        public const float MuzzleFlashPixelSize = 0.01f;
        public const float MuzzleFlashDuration = MuzzleFlashFrames / (float)SpriteFps;

        public const int ImpactSparksColumns = 6;
        public const int ImpactSparksRows = 5;
        public const int ImpactSparksFrames = 30;
        public const int ImpactSparksFramePixels = 192;
        public const float ImpactSparksPixelSize = 0.026f;
        public const float ImpactSparksDuration = ImpactSparksFrames / (float)SpriteFps;
        public const float ImpactSparksNormalOffset = 0.08f;

        public const int RobotBlowColumns = 9;
        public const int RobotBlowRows = 6;
        public const int RobotBlowFrames = 54;
        public const int RobotBlowFramePixels = 256;
        public const float RobotBlowPixelSize = 0.02f;
        public const float RobotBlowDuration = RobotBlowFrames / (float)SpriteFps;
        public const float RobotBlowLightEnergy = 4f;
        public const float RobotBlowLightRange = 4f;
        public const float RobotBlowLightFadeTime = 0.45f;
        public static readonly Color RobotBlowLightColor = new Color(1f, 0.58f, 0.22f, 1f);

        // ---- player-held muzzle flash (6.3, player.gd _setup_muzzle_flash)
        public const float PlayerMuzzleGlowRadius = 0.05f;
        public const float PlayerMuzzleGlowVisibleTime = 0.05f;
        public const float PlayerMuzzlePivotOffset = 0.05f;
        public const float PlayerMuzzleLightEnergy = 1.8f;
        public const float PlayerMuzzleLightRange = 3f;
        public static readonly Color PlayerMuzzleGlowColor = new Color(1f, 0.8f, 0.4f, 1f);
        public static readonly Color PlayerMuzzleLightColor = new Color(1f, 0.6f, 0.2f, 1f);
        public static readonly Color PlayerMuzzleEmission = new Color(1f, 0.55f, 0.15f, 1f);

        // ---- impact flash (6.5, impact_flash.gd / tscn)
        public const float ImpactFlashCoreRadius = 0.045f;
        public const float ImpactFlashGlowRadius = 0.13f;
        public const float ImpactFlashDuration = 0.19f;
        public const float ImpactFlashGlowScaleMin = 0.85f;
        public const float ImpactFlashGlowScaleMax = 1.15f;
        public const float ImpactFlashGlowShrink = 0.45f;
        public const float ImpactFlashGlowAlpha = 0.55f;
        public const float ImpactFlashLightEnergy = 2.4f;
        public const float ImpactFlashLightRange = 1.6f;
        public static readonly Color ImpactFlashCoreColor = new Color(1f, 0.55f, 0.2f, 1f);
        public static readonly Color ImpactFlashCoreEmission = new Color(1f, 0.4f, 0.1f, 1f);
        public static readonly Color ImpactFlashGlowColor = new Color(1f, 0.55f, 0.2f, 0.55f);
        public static readonly Color ImpactFlashGlowEmission = new Color(1f, 0.5f, 0.15f, 1f);
        public static readonly Color ImpactFlashLightColor = new Color(1f, 0.62f, 0.28f, 1f);

        // ---- bullet hole (6.6, bullet_hole.gd)
        public const float BulletHoleLifetime = 4f;
        public const float BulletHoleFadeTime = 0.5f;
        public const float BulletHoleQuadSize = 0.16f;
        public const float BulletHoleNormalOffset = 0.012f;
        public const float BulletHoleScaleMin = 0.85f;
        public const float BulletHoleScaleMax = 1.15f;
        public const int BulletHoleTextureSize = 64;

        // ---- damage number (6.7, damage_number.gd)
        public const float DamageNumberLifetime = 0.9f;
        public const float DamageNumberScaleInTime = 0.12f;
        public const float DamageNumberScaleStart = 0.6f;
        public const float DamageNumberPixelSize = 0.006f;
        public const int DamageNumberFontSize = 96;
        public const int DamageNumberOutlineSize = 20;
        public const float DamageNumberOutlineWidth = DamageNumberOutlineSize / (float)DamageNumberFontSize;
        public const float DamageNumberHeightOffset = 0.25f;
        public const float DamageNumberSpawnSpread = 0.2f;
        public const float DamageNumberDriftXZ = 0.25f;
        public const float DamageNumberDriftYMin = 0.7f;
        public const float DamageNumberDriftYMax = 1.0f;
        /// <summary>
        /// TMP local scale that renders fontSize 96 at the Godot Label3D's 0.006 world units per pixel.
        /// Measured: LilitaOne SDF at fontSize 96 has textBounds height 10.97 local units; 0.576 / 10.97 = 0.0525.
        /// </summary>
        public const float DamageNumberBaseScale = 0.0525f;
        public static readonly Color DamageNumberFaceColor = new Color(1f, 0.92f, 0.5f, 1f);
        public static readonly Color DamageNumberOutlineColor = new Color(0.015f, 0.01f, 0.005f, 0.95f);
    }
}
