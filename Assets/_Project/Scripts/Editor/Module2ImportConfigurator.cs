using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Module 2 content pipeline (Migration.md 2.1–2.8): import settings for FBX/textures/sprites/audio,
    /// TMP font assets with fallback, shared URP materials, extracted & cleaned animation clips,
    /// Animator Controller with 9 states, Blaster B audio profile and the vignette material.
    /// </summary>
    public static class Module2ImportConfigurator
    {
        private const string ThirdPartyBlasters = "Assets/ThirdParty/Kenney_Blasters/Models";
        private const string ThirdPartyAnimations = "Assets/ThirdParty/KayKit_Animations";
        private const string ThirdPartyBits = "Assets/ThirdParty/KayKit_PrototypeBits/Models";
        private const string MaterialsRoot = "Assets/_Project/Art/Materials";
        private const string FontsRoot = "Assets/_Project/Art/Fonts";
        private const string AnimationsOut = "Assets/_Project/Art/Characters/Animations";
        private const string ControllerPath = "Assets/_Project/Art/Characters/CharacterAnimator.controller";
        private const string SpritesRoot = "Assets/_Project/Art/Effects/Sprites";
        private const string AudioRoot = "Assets/_Project/Audio/Weapons/BlasterB";
        private const string SettingsRoot = "Assets/_Project/Settings";

        public static readonly string[] WeaponLetters = { "A", "B", "C", "D", "E", "F", "G", "H" };

        public static readonly (string file, int columns, int rows, int frameWidth, int frameHeight, int fps, float duration, bool loop, float pixelSize, string id)[] SpriteSheets =
        {
            ("fx_muzzle-flash_1.png", 4, 2, 192, 192, 60, 0.133f, false, 0.01f, "muzzle_flash"),
            ("fx_impact-sparks_1.png", 6, 5, 192, 192, 60, 0.5f, false, 0.026f, "impact_sparks"),
            ("fx_robot-blow_2.png", 9, 6, 256, 256, 60, 0.9f, false, 0.02f, "robot_blow"),
        };

        public static readonly (string clip, string source, string take, bool loop)[] Clips =
        {
            ("Idle_A", "General", "Idle_A", true),
            ("Walking_A", "MovementBasic", "Walking_A", true),
            ("Running_A", "MovementBasic", "Running_A", true),
            ("Jump_Start", "MovementBasic", "Jump_Start", false),
            ("Jump_Idle", "MovementBasic", "Jump_Idle", true),
            ("Jump_Land", "MovementBasic", "Jump_Land", false),
            ("Walking_Backwards", "MovementAdvanced", "Walking_Backwards", true),
            ("Running_Strafe_Left", "MovementAdvanced", "Running_Strafe_Left", true),
            ("Running_Strafe_Right", "MovementAdvanced", "Running_Strafe_Right", true),
        };

        private const string Ascii = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
        private const string Cyrillic = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
        private const string Symbols = "▶◀←→↑↓∞·•×÷±°№«»–—…©®™✓⚙";

        [MenuItem("QBLASTER/Setup/3. Configure Content Import (Module 2)")]
        public static void ConfigureModule2()
        {
            ImportTmpEssentials();
            ConfigureTexturesAndSprites();
            ConfigureAudio();
            ConfigureModels();
            CreateMaterials();
            ExtractAnimationsAndBuildController();
            CreateBlasterBAudioProfile();
            CreateVignetteMaterial();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Module 2 import configuration complete.");
        }

        [MenuItem("QBLASTER/Setup/3b. Create TMP Font Assets")]
        public static void CreateFontAssetsMenu()
        {
            CreateFontAssets();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------ TMP essentials & fonts

        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null)
            {
                return;
            }

            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] TMP Essential Resources imported.");
        }

        public static void CreateFontAssets()
        {
            ProjectConfigurator.EnsureFolder(FontsRoot);
            var russoFont = AssetDatabase.LoadAssetAtPath<Font>(FontsRoot + "/RussoOne-Regular.ttf");
            var lilitaFont = AssetDatabase.LoadAssetAtPath<Font>(FontsRoot + "/LilitaOne-Regular.ttf");
            var symbolsFont = AssetDatabase.LoadAssetAtPath<Font>(FontsRoot + "/NotoSansSymbols-Variable.ttf");
            var mathFont = AssetDatabase.LoadAssetAtPath<Font>(FontsRoot + "/NotoSansMath-Regular.ttf");
            if (russoFont == null || lilitaFont == null)
            {
                Debug.LogError("[QBLASTER] Font TTFs are missing in " + FontsRoot);
                return;
            }

            string charset = Ascii + Cyrillic + Symbols;
            TMP_FontAsset liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            TMP_FontAsset russo = CreateDynamicFontAsset(russoFont, FontsRoot + "/RussoOne SDF.asset", 90, 9, 2048, charset, out string russoMissing);
            TMP_FontAsset lilita = CreateDynamicFontAsset(lilitaFont, FontsRoot + "/LilitaOne SDF.asset", 80, 8, 2048, charset, out string lilitaMissing);

            // Russo One and Lilita One have no arrow / geometric / technical symbol glyphs.
            // OFL fallbacks: Noto Sans Symbols (← → ↑ ↓ ⚙) and Noto Sans Math (▶ ◀ ∞ ✓).
            TMP_FontAsset symbols = null;
            TMP_FontAsset math = null;
            string symbolsMissing = string.Empty;
            string mathMissing = string.Empty;
            if (symbolsFont != null)
            {
                symbols = CreateDynamicFontAsset(symbolsFont, FontsRoot + "/NotoSansSymbols SDF.asset", 80, 8, 1024, Symbols, out symbolsMissing);
            }

            if (mathFont != null)
            {
                math = CreateDynamicFontAsset(mathFont, FontsRoot + "/NotoSansMath SDF.asset", 80, 8, 1024, Symbols, out mathMissing);
            }

            Debug.Log($"[QBLASTER] RussoOne SDF missing glyphs ({russoMissing.Length}): {FormatMissing(russoMissing)}");
            Debug.Log($"[QBLASTER] LilitaOne SDF missing glyphs ({lilitaMissing.Length}): {FormatMissing(lilitaMissing)}");
            Debug.Log($"[QBLASTER] NotoSansSymbols SDF missing glyphs ({symbolsMissing.Length}): {FormatMissing(symbolsMissing)}");
            Debug.Log($"[QBLASTER] NotoSansMath SDF missing glyphs ({mathMissing.Length}): {FormatMissing(mathMissing)}");

            // Fallback chain: Lilita -> Russo -> NotoSansSymbols -> NotoSansMath -> LiberationSans (TMP Essentials default).
            var chain = new List<TMP_FontAsset>();
            if (russo != null) chain.Add(russo);
            if (symbols != null) chain.Add(symbols);
            if (math != null) chain.Add(math);
            if (liberation != null) chain.Add(liberation);

            ConfigureFallback(lilita, chain, null);
            ConfigureFallback(russo, chain, russo);
            ConfigureFallback(symbols, chain, symbols);
            ConfigureFallback(math, chain, math);
            ConfigureFallback(liberation, null, null);

            // Save updated fallback tables into sub-assets/main assets.
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureFallback(TMP_FontAsset asset, List<TMP_FontAsset> chain, TMP_FontAsset self)
        {
            if (asset == null)
            {
                return;
            }

            asset.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (chain != null)
            {
                foreach (TMP_FontAsset candidate in chain)
                {
                    if (candidate != null && candidate != self)
                    {
                        asset.fallbackFontAssetTable.Add(candidate);
                    }
                }
            }

            EditorUtility.SetDirty(asset);
        }

        private static string FormatMissing(string missing)
        {
            if (string.IsNullOrEmpty(missing))
            {
                return "-";
            }

            var builder = new StringBuilder();
            foreach (char c in missing)
            {
                builder.Append($"U+{(int)c:X4} '{c}' ");
            }

            return builder.ToString().Trim();
        }

        private static TMP_FontAsset CreateDynamicFontAsset(Font font, string assetPath, int samplingSize, int padding, int atlasSize, string charset, out string missing)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                font,
                samplingSize,
                padding,
                GlyphRenderMode.SDFAA,
                atlasSize,
                atlasSize,
                AtlasPopulationMode.Dynamic,
                true);

            if (asset == null)
            {
                missing = charset;
                Debug.LogError("[QBLASTER] TMP_FontAsset.CreateFontAsset failed for " + font.name);
                return null;
            }

            asset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);

            // Populate the SDF atlas once in the editor.
            asset.TryAddCharacters(charset, out missing);

            // Bake to Static: the glyph/character tables and atlas are then persistent data and survive
            // platform switches / asset reimports. (Dynamic font assets are regenerated per platform and
            // lose their editor-populated glyphs when the active build target changes.)
            asset.atlasPopulationMode = AtlasPopulationMode.Static;

            // Persist every atlas texture and material as sub-assets of the font asset.
            if (asset.atlasTextures != null)
            {
                for (int i = 0; i < asset.atlasTextures.Length; i++)
                {
                    Texture2D texture = asset.atlasTextures[i];
                    if (texture != null && !AssetDatabase.Contains(texture))
                    {
                        texture.name = asset.name + (i == 0 ? " Atlas" : " Atlas " + i);
                        AssetDatabase.AddObjectToAsset(texture, asset);
                        EditorUtility.SetDirty(texture);
                    }
                }
            }

            if (asset.material != null && !AssetDatabase.Contains(asset.material))
            {
                asset.material.name = asset.name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                EditorUtility.SetDirty(asset.material);
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        // ------------------------------------------------------------ textures & sprites

        public static void ConfigureTexturesAndSprites()
        {
            ConfigurePaletteTexture(ThirdPartyBits.Replace("/Models", "") + "/Textures/prototypebits_texture.png");
            ConfigurePaletteTexture(ThirdPartyAnimations + "/Textures/mannequin_texture.png");
            ConfigurePaletteTexture(ThirdPartyAnimations + "/Textures/bluedygreen_manny_mannequin_texture.png");
            ConfigurePaletteTexture(ThirdPartyAnimations + "/Textures/redyelow_manny_mannequin_texture.png");

            foreach (var sheet in SpriteSheets)
            {
                ConfigureSpriteSheet(SpritesRoot + "/" + sheet.file, Path.GetFileNameWithoutExtension(sheet.file), sheet.columns, sheet.rows, sheet.frameWidth, sheet.frameHeight);
            }
        }

        private static void ConfigurePaletteTexture(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[QBLASTER] Texture not found: " + assetPath);
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 1;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        public static void ConfigureSpriteSheet(string assetPath, string baseName, int columns, int rows, int frameWidth, int frameHeight)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[QBLASTER] Sprite sheet not found: " + assetPath);
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();

            // Unity 6.6 removed TextureImporter.spritesheet; use the sprite editor data provider instead.
            var factory = new UnityEditor.U2D.Sprites.SpriteDataProviderFactories();
            factory.Init();
            UnityEditor.U2D.Sprites.ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            var rects = new List<SpriteRect>();
            int frame = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    // Texture space has its origin at the bottom-left; sheet rows are stored top-to-bottom.
                    float x = column * frameWidth;
                    float y = (rows - 1 - row) * frameHeight;
                    rects.Add(new SpriteRect
                    {
                        name = $"{baseName}_{frame:00}",
                        rect = new Rect(x, y, frameWidth, frameHeight),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        border = Vector4.zero,
                        spriteID = GUID.Generate(),
                    });
                    frame++;
                }
            }

            provider.SetSpriteRects(rects.ToArray());
            provider.Apply();
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------ audio

        public static void ConfigureAudio()
        {
            foreach (string file in new[] { "shotB1.wav", "shot2B.wav", "shot3B.wav" })
            {
                string assetPath = AudioRoot + "/" + file;
                var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[QBLASTER] Audio clip not found: " + assetPath);
                    continue;
                }

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = false;
                importer.loadInBackground = false;
                importer.ambisonic = false;
                importer.SaveAndReimport();
            }
        }

        public static void CreateBlasterBAudioProfile()
        {
            ProjectConfigurator.EnsureFolder(SettingsRoot);
            string assetPath = SettingsRoot + "/WeaponAudioProfile_B.asset";
            var profile = AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(assetPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<WeaponAudioProfile>();
                AssetDatabase.CreateAsset(profile, assetPath);
            }

            profile.shotClips = new[]
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/shotB1.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/shot2B.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/shot3B.wav"),
            };
            profile.volumeDb = -3f;
            profile.minDistance = 2f;
            profile.maxDistance = 35f;
            profile.rolloffMode = AudioRolloffMode.Logarithmic;
            profile.spatialBlend = 1f;
            profile.pitchMin = 1f;
            profile.pitchMax = 1f;
            EditorUtility.SetDirty(profile);
        }

        // ------------------------------------------------------------ models (FBX import settings)

        public static void ConfigureModels()
        {
            foreach (string letter in WeaponLetters)
            {
                ConfigureModel(ThirdPartyBlasters + "/blaster" + letter + ".fbx", importAnimation: false, importMaterials: false, null);
            }

            // Neutral model + the two team variants converted from GLB by Tools/blender/convert_manny_glb_to_fbx.py
            // (team colours are stored in the GLB UVs, the palette texture is identical for all variants).
            foreach (string mannequin in new[] { "Mannequin_Medium", "Mannequin_Medium_Blue", "Mannequin_Medium_Red" })
            {
                ConfigureModel(ThirdPartyAnimations + "/Models/" + mannequin + ".fbx", importAnimation: false, importMaterials: false, importer =>
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                });
            }

            foreach (string file in new[] { "Floor", "Wall", "Wall_Decorated", "Pillar_B", "Primitive_Cube_Small", "Pallet_Small_Decorated_A", "target_wall_large_A" })
            {
                ConfigureModel(ThirdPartyBits + "/" + file + ".fbx", importAnimation: false, importMaterials: false, null);
            }

            // Animation sources: import only the 9 takes used by the game.
            ConfigureAnimationSource("General");
            ConfigureAnimationSource("MovementBasic");
            ConfigureAnimationSource("MovementAdvanced");
        }

        private static void ConfigureAnimationSource(string sourceName)
        {
            string path = ThirdPartyAnimations + "/Animations/Rig_Medium_" + sourceName + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[QBLASTER] Animation model not found: " + path);
                return;
            }

            // Start from the importer's own take descriptions so takeName and first/last frames stay valid.
            // Building ModelImporterClipAnimation from scratch leaves firstFrame = lastFrame = 0 (empty clips).
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var entry in Clips)
            {
                if (entry.source != sourceName)
                {
                    continue;
                }

                ModelImporterClipAnimation clip = defaults.FirstOrDefault(c => c.takeName == entry.take);
                if (clip == null)
                {
                    Debug.LogWarning($"[QBLASTER] Take '{entry.take}' not found in {path}");
                    continue;
                }

                clip.name = entry.clip;
                clip.loopTime = entry.loop;
                clip.loopPose = entry.loop;
                clip.wrapMode = entry.loop ? WrapMode.Loop : WrapMode.ClampForever;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.lockRootRotation = false;
                clip.lockRootHeightY = false;
                clip.lockRootPositionXZ = false;
                clip.maskType = ClipAnimationMaskType.None;
                clips.Add(clip);
            }

            ConfigureModel(path, importAnimation: true, importMaterials: false, modelImporter =>
            {
                modelImporter.animationType = ModelImporterAnimationType.Generic;
                modelImporter.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                modelImporter.importBlendShapes = false;
                modelImporter.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                modelImporter.clipAnimations = clips.ToArray();
            });
        }

        private static void ConfigureModel(string path, bool importAnimation, bool importMaterials, Action<ModelImporter> configure)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[QBLASTER] Model not found: " + path);
                return;
            }

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.isReadable = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importAnimation = importAnimation;
            importer.materialImportMode = importMaterials ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
            configure?.Invoke(importer);
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------ materials

        public static void CreateMaterials()
        {
            Color DefaultColor = new Color(0.85f, 0.85f, 0.85f, 1f);

            // Weapons (Kenney palette, sRGB values converted from the GLB baseColorFactors).
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Metal.mat", new Color(0.904f, 0.914f, 0.945f), 0.65f, 0.50f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_DarkMetal.mat", new Color(0.793f, 0.818f, 0.890f), 0.60f, 0.45f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Dark.mat", new Color(0.433f, 0.480f, 0.526f), 0.25f, 0.35f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Pink.mat", new Color(0.998f, 0.506f, 0.674f), 0.05f, 0.45f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Purple.mat", new Color(0.805f, 0.694f, 0.983f), 0.05f, 0.45f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Yellow.mat", new Color(0.998f, 0.894f, 0.506f), 0.05f, 0.45f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Weapons/Kenney_Default.mat", new Color(0.82f, 0.84f, 0.88f), 0.30f, 0.40f);

            // Characters: one skeleton, three textures.
            Texture2D neutralTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdPartyAnimations + "/Textures/mannequin_texture.png");
            Texture2D blueTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdPartyAnimations + "/Textures/bluedygreen_manny_mannequin_texture.png");
            Texture2D redTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdPartyAnimations + "/Textures/redyelow_manny_mannequin_texture.png");
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Characters/Mat_Mannequin_Neutral.mat", Color.white, 0f, 0.25f, neutralTex);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Characters/Mat_Mannequin_Blue.mat", Color.white, 0f, 0.25f, blueTex);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Characters/Mat_Mannequin_Red.mat", Color.white, 0f, 0.25f, redTex);

            // Environment.
            Texture2D bitsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdPartyBits.Replace("/Models", "") + "/Textures/prototypebits_texture.png");
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Environment/Mat_PrototypeBits.mat", Color.white, 0f, 0.20f, bitsTex);

            // Props (colors/roughness/emission copied from the Godot scenes; smoothness = 1 - roughness).
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_MannequinBase.mat", new Color(0.06f, 0.075f, 0.095f), 0.75f, 1f - 0.30f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_MannequinRing.mat", new Color(0.25f, 0.09f, 0.02f), 0f, 1f - 0.35f, null, new Color(1f, 0.45f, 0.12f), 2.2f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_TurretMetal.mat", new Color(0.12f, 0.15f, 0.2f), 0.8f, 1f - 0.32f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_TurretDark.mat", new Color(0.04f, 0.05f, 0.07f), 0.5f, 1f - 0.50f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_TurretGlow.mat", new Color(0.35f, 0.03f, 0.02f), 0f, 1f - 0.35f, null, new Color(1f, 0.16f, 0.06f), 3.5f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_PickupPad.mat", new Color(0.06f, 0.08f, 0.11f), 0.6f, 1f - 0.35f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_PickupGlowA.mat", new Color(0.02f, 0.12f, 0.16f), 0f, 1f - 0.40f, null, new Color(0.1f, 0.75f, 1.0f), 2.5f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_PickupGlowC.mat", new Color(0.02f, 0.16f, 0.05f), 0f, 1f - 0.40f, null, new Color(0.15f, 1.0f, 0.35f), 2.5f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_Pedestal.mat", new Color(0.07f, 0.09f, 0.12f), 0.5f, 1f - 0.32f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_PedestalRing.mat", new Color(0.04f, 0.42f, 0.52f), 0f, 1f - 0.24f, null, new Color(0.12f, 0.85f, 1f), 3.4f);
            MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Props/Mat_MenuCeiling.mat", new Color(0.16f, 0.17f, 0.19f), 0f, 1f - 0.9f);
        }

        public static void CreateVignetteMaterial()
        {
            Shader shader = Shader.Find("QBLASTER/UI/LowHealthVignette");
            if (shader == null)
            {
                Debug.LogWarning("[QBLASTER] LowHealthVignette shader not imported yet.");
                return;
            }

            Material material = MaterialFactory.CreateOrUpdateFromShader(MaterialsRoot + "/UI/LowHealthVignette.mat", shader);
            material.SetColor("_TintColor", new Color(0.72f, 0.015f, 0.01f, 1f));
            material.SetFloat("_Intensity", 0f);
            EditorUtility.SetDirty(material);
        }

        // ------------------------------------------------------------ animations

        public static void ExtractAnimationsAndBuildController()
        {
            ProjectConfigurator.EnsureFolder(AnimationsOut);
            ProjectConfigurator.EnsureFolder("Assets/_Project/Art/Characters");

            var extracted = new Dictionary<string, AnimationClip>();
            foreach (var entry in Clips)
            {
                string fbxPath = ThirdPartyAnimations + "/Animations/Rig_Medium_" + entry.source + ".fbx";
                AnimationClip sourceClip = null;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                {
                    var clip = asset as AnimationClip;
                    if (clip != null && clip.name == entry.clip)
                    {
                        sourceClip = clip;
                        break;
                    }
                }

                if (sourceClip == null)
                {
                    Debug.LogError($"[QBLASTER] Clip '{entry.clip}' not found in {fbxPath}");
                    continue;
                }

                AnimationClip clean = BuildCleanClip(sourceClip, entry.clip, entry.loop);
                string clipPath = AnimationsOut + "/" + entry.clip + ".anim";
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null)
                {
                    AssetDatabase.DeleteAsset(clipPath);
                }

                AssetDatabase.CreateAsset(clean, clipPath);
                extracted[entry.clip] = clean;
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idle = null;
            foreach (var entry in Clips)
            {
                if (!extracted.TryGetValue(entry.clip, out AnimationClip clip))
                {
                    continue;
                }

                AnimatorState state = machine.AddState(entry.clip);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (entry.clip == "Idle_A")
                {
                    idle = state;
                }
            }

            if (idle != null)
            {
                machine.defaultState = idle;
            }

            EditorUtility.SetDirty(controller);
            Debug.Log($"[QBLASTER] Extracted {extracted.Count} animation clips and built {ControllerPath} (default state Idle_A, no transitions yet).");
        }

        private static AnimationClip BuildCleanClip(AnimationClip source, string clipName, bool loop)
        {
            var copy = UnityEngine.Object.Instantiate(source);
            copy.name = clipName;

            int removed = 0;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(copy))
            {
                if (IsMaskedPath(binding.path))
                {
                    AnimationUtility.SetEditorCurve(copy, binding, null);
                    removed++;
                }
            }

            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(copy))
            {
                if (IsMaskedPath(binding.path))
                {
                    AnimationUtility.SetObjectReferenceCurve(copy, binding, null);
                    removed++;
                }
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = loop;
            settings.loopBlend = false;
            settings.loopBlendOrientation = false;
            settings.loopBlendPositionY = false;
            settings.loopBlendPositionXZ = false;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.startTime = 0f;
            settings.stopTime = source.length;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            copy.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            copy.frameRate = 30f;
            Debug.Log($"[QBLASTER] Clip {clipName}: length {copy.length:0.000}s, loop={loop}, removed {removed} root/handslot curves.");
            return copy;
        }

        /// <summary>
        /// Godot build_animations.gd dropped tracks containing "handslot." and tracks ending with ":root".
        /// In Unity the same bones are paths containing "/handslot" and the "Rig_Medium/root" bone path.
        /// </summary>
        public static bool IsMaskedPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (path.Contains("handslot"))
            {
                return true;
            }

            return path == "root" || path.EndsWith("/root", StringComparison.Ordinal);
        }
    }
}
