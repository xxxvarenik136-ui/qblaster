using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.Effects
{
    public enum EffectKind
    {
        Tracer = 0,
        MuzzleFlash = 1,
        ImpactSparks = 2,
        BulletHole = 3,
        ImpactFlash = 4,
        DamageNumber = 5,
        RobotBlow = 6,
    }

    /// <summary>
    /// Persistent owner of the shared combat-effect pools (Godot autoload EffectPool, Migration.md 6.1-6.9).
    /// Preallocates 160 objects (16 tracer, 16 muzzle, 16 sparks, 48 holes, 24 impact flashes, 32 damage
    /// numbers, 8 robot blows), reuses them without per-shot allocation, and returns active effects to the
    /// pool on scene changes. Visuals are driven by EffectTuning / the Resources EffectCatalog.
    /// </summary>
    [DefaultExecutionOrder(-850)]
    public sealed class EffectService : MonoBehaviour
    {
        public static EffectService Instance { get; private set; }

        /// <summary>Raised on scene unload so pooled effects can return to their idle state.</summary>
        public event Action SceneChanged;

        private readonly Dictionary<EffectKind, Stack<PooledEffect>> _pools = new Dictionary<EffectKind, Stack<PooledEffect>>();
        private readonly List<PooledEffect> _active = new List<PooledEffect>();
        private readonly Dictionary<EffectKind, int> _createdCounts = new Dictionary<EffectKind, int>();
        private readonly Dictionary<EffectKind, int> _reusedCounts = new Dictionary<EffectKind, int>();
        private readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>();
        private Transform _root;

        private EffectCatalog _catalog;
        private Shader _unlitShader;
        private Material _transparentUnlitMaterial;
        private Material _additiveUnlitMaterial;
        private Material _sheetMaterial;
        private Material _holeMaterial;
        private Texture2D _holeTexture;
        private TMP_FontAsset _damageFont;
        private Material _damageNumberMaterialTemplate;
        private MaterialPropertyBlock _mpb;
        private bool _prewarmed;

        // ---- observability for tests/debug
        public int TotalSpawned { get; private set; }
        public Vector3 LastTracerFrom { get; private set; }
        public Vector3 LastTracerTo { get; private set; }
        public float LastTracerSpeed { get; private set; }
        public Color LastTracerColor { get; private set; }
        public int LastDamageNumberAmount { get; private set; }
        public Vector3 LastMuzzleFlashPosition { get; private set; }
        public Vector3 LastImpactPosition { get; private set; }
        public Vector3 LastImpactSparksPosition { get; private set; }
        public Vector3 LastRobotBlowPosition { get; private set; }

        public EffectCatalog Catalog => _catalog;
        internal Texture2D MuzzleFlashSheet => _catalog != null && _catalog.muzzleFlashSheet != null ? _catalog.muzzleFlashSheet : Texture2D.whiteTexture;
        internal Texture2D ImpactSparksSheet => _catalog != null && _catalog.impactSparksSheet != null ? _catalog.impactSparksSheet : Texture2D.whiteTexture;
        internal Texture2D RobotBlowSheet => _catalog != null && _catalog.robotBlowSheet != null ? _catalog.robotBlowSheet : Texture2D.whiteTexture;

        internal Material TransparentUnlitMaterial => _transparentUnlitMaterial;
        internal Material AdditiveUnlitMaterial => _additiveUnlitMaterial;
        internal Material SheetMaterial => _sheetMaterial;
        internal Material HoleMaterial => _holeMaterial;
        internal MaterialPropertyBlock PropertyBlock => _mpb;
        internal TMP_FontAsset DamageNumberFont => _damageFont;
        internal Texture2D HoleTexture => _holeTexture;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            var rootObject = new GameObject("EffectPool");
            rootObject.transform.SetParent(transform, false);
            _root = rootObject.transform;
            EnsureResources();
        }

        private void Start()
        {
            EnsurePrewarm();
        }

        private void EnsurePrewarm()
        {
            if (_prewarmed)
            {
                return;
            }

            _prewarmed = true;
            Prewarm();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Creates the full 160-object preallocation (idempotent for inactive pools).</summary>
        public void Prewarm()
        {
            EnsureResources();
            foreach (EffectKind kind in EffectTuning.AllKinds)
            {
                if (!_pools.TryGetValue(kind, out Stack<PooledEffect> pool))
                {
                    pool = new Stack<PooledEffect>();
                    _pools[kind] = pool;
                }

                int target = EffectTuning.Preallocate(kind);
                while (pool.Count < target)
                {
                    PooledEffect effect = CreateEffect(kind);
                    effect.gameObject.SetActive(false);
                    pool.Push(effect);
                    _createdCounts[kind] = GetCreatedCount(kind) + 1;
                }
            }
        }

        /// <summary>Called by <see cref="Core.SceneLoader"/> when the active scene changes.</summary>
        public void ReleaseAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Finish(_active[i]);
            }

            _active.Clear();
            SceneChanged?.Invoke();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                PooledEffect effect = _active[i];
                if (effect == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                if (effect.TickEffect(dt))
                {
                    Finish(effect);
                }
            }
        }

        public int GetCreatedCount(EffectKind kind) => _createdCounts.TryGetValue(kind, out int value) ? value : 0;
        public int GetReusedCount(EffectKind kind) => _reusedCounts.TryGetValue(kind, out int value) ? value : 0;
        public int GetInactiveCount(EffectKind kind) => _pools.TryGetValue(kind, out Stack<PooledEffect> pool) ? pool.Count : 0;

        public int GetActiveCount(EffectKind kind)
        {
            int count = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i] != null && _active[i].Kind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetPoolTotalCount(EffectKind kind)
        {
            return GetInactiveCount(kind) + GetActiveCount(kind);
        }

        public PooledEffect GetActiveEffect(EffectKind kind, int index = 0)
        {
            int seen = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i] != null && _active[i].Kind == kind)
                {
                    if (seen == index)
                    {
                        return _active[i];
                    }

                    seen++;
                }
            }

            return null;
        }

        public void ResetStats()
        {
            _createdCounts.Clear();
            _reusedCounts.Clear();
            TotalSpawned = 0;
        }

        /// <summary>Test helper: releases active effects, destroys every pooled object and resets stats.</summary>
        public void ClearPoolsForTests()
        {
            ReleaseAllActive();
            foreach (Stack<PooledEffect> pool in _pools.Values)
            {
                while (pool.Count > 0)
                {
                    PooledEffect effect = pool.Pop();
                    if (effect != null)
                    {
                        Destroy(effect.gameObject);
                    }
                }
            }

            _pools.Clear();
            _prewarmed = true;
            ResetStats();
        }

        // ------------------------------------------------------------ public spawn API

        public void SpawnTracer(Vector3 from, Vector3 to, float speed, Color color)
        {
            LastTracerFrom = from;
            LastTracerTo = to;
            LastTracerSpeed = speed;
            LastTracerColor = color;
            TotalSpawned++;
            if ((to - from).sqrMagnitude < EffectTuning.TracerMinDistance * EffectTuning.TracerMinDistance)
            {
                return;
            }

            var effect = (TracerEffect)Acquire(EffectKind.Tracer);
            effect.Setup(from, to, speed, color);
        }

        /// <summary>Pooled muzzle flash sprite used by the wall gun (the player's own flash lives in PlayerMuzzleFlash).</summary>
        public void SpawnMuzzleFlash(Vector3 position, Vector3 direction)
        {
            LastMuzzleFlashPosition = position;
            TotalSpawned++;
            var effect = (MuzzleFlashEffect)Acquire(EffectKind.MuzzleFlash);
            effect.Setup(position);
        }

        public void SpawnImpactFlash(Vector3 position)
        {
            LastImpactPosition = position;
            TotalSpawned++;
            var effect = (ImpactFlashEffect)Acquire(EffectKind.ImpactFlash);
            effect.Setup(position);
        }

        public void SpawnImpactSparks(Vector3 position, Vector3 normal)
        {
            Vector3 offset = normal.sqrMagnitude > 1e-6f ? normal.normalized * EffectTuning.ImpactSparksNormalOffset : Vector3.zero;
            LastImpactSparksPosition = position + offset;
            TotalSpawned++;
            var effect = (ImpactSparksEffect)Acquire(EffectKind.ImpactSparks);
            effect.Setup(position + offset);
        }

        public void SpawnBulletHole(Vector3 position, Vector3 normal)
        {
            TotalSpawned++;
            var effect = (BulletHoleEffect)Acquire(EffectKind.BulletHole);
            effect.Setup(position, normal);
        }

        public void SpawnDamageNumber(int amount, Vector3 hitPosition)
        {
            LastDamageNumberAmount = amount;
            TotalSpawned++;
            var effect = (DamageNumberEffect)Acquire(EffectKind.DamageNumber);
            effect.Setup(amount, hitPosition);
        }

        public void SpawnRobotBlow(Vector3 position)
        {
            LastRobotBlowPosition = position;
            TotalSpawned++;
            var effect = (RobotBlowEffect)Acquire(EffectKind.RobotBlow);
            effect.Setup(position);
        }

        // ------------------------------------------------------------ pool internals

        private PooledEffect Acquire(EffectKind kind)
        {
            EnsureResources();
            EnsurePrewarm();
            if (!_pools.TryGetValue(kind, out Stack<PooledEffect> pool))
            {
                pool = new Stack<PooledEffect>();
                _pools[kind] = pool;
            }

            PooledEffect effect;
            if (pool.Count > 0)
            {
                effect = pool.Pop();
                _reusedCounts[kind] = GetReusedCount(kind) + 1;
            }
            else
            {
                effect = CreateEffect(kind);
                _createdCounts[kind] = GetCreatedCount(kind) + 1;
            }

            effect.Kind = kind;
            effect.Bind(this);
            effect.gameObject.SetActive(true);
            effect.ResetEffect();
            _active.Add(effect);
            return effect;
        }

        private void Finish(PooledEffect effect)
        {
            if (effect == null)
            {
                return;
            }

            _active.Remove(effect);
            effect.ResetEffect();
            effect.gameObject.SetActive(false);
            if (!_pools.TryGetValue(effect.Kind, out Stack<PooledEffect> pool))
            {
                pool = new Stack<PooledEffect>();
                _pools[effect.Kind] = pool;
            }

            pool.Push(effect);
        }

        private PooledEffect CreateEffect(EffectKind kind)
        {
            var go = new GameObject("Effect_" + kind);
            go.transform.SetParent(_root, false);
            PooledEffect effect;
            switch (kind)
            {
                case EffectKind.Tracer:
                    effect = go.AddComponent<TracerEffect>();
                    break;
                case EffectKind.MuzzleFlash:
                    effect = go.AddComponent<MuzzleFlashEffect>();
                    break;
                case EffectKind.ImpactSparks:
                    effect = go.AddComponent<ImpactSparksEffect>();
                    break;
                case EffectKind.BulletHole:
                    effect = go.AddComponent<BulletHoleEffect>();
                    break;
                case EffectKind.ImpactFlash:
                    effect = go.AddComponent<ImpactFlashEffect>();
                    break;
                case EffectKind.DamageNumber:
                    effect = go.AddComponent<DamageNumberEffect>();
                    break;
                case EffectKind.RobotBlow:
                    effect = go.AddComponent<RobotBlowEffect>();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }

            effect.Kind = kind;
            effect.Bind(this);
            effect.EnsureBuilt();
            return effect;
        }

        // ------------------------------------------------------------ shared resources

        internal TMP_FontAsset GetDamageNumberFont()
        {
            return _damageFont;
        }

        internal void ApplyDamageNumberMaterial(TMP_Text text, out Material instance)
        {
            instance = null;
            if (text == null)
            {
                return;
            }

            Material template = _damageNumberMaterialTemplate;
            if (template == null && _damageFont != null)
            {
                template = _damageFont.material;
            }

            if (template == null)
            {
                return;
            }

            instance = new Material(template) { name = template.name + "_Runtime" };
            text.fontSharedMaterial = instance;
        }

        internal Material GetTracerCoreMaterial(Color color)
        {
            Color core = Color.Lerp(new Color(color.r, color.g, color.b, 1f), EffectTuning.TracerHeadWhite, EffectTuning.TracerTintWhiteLerp);
            core.a = 1f;
            return GetOpaqueUnlitMaterial(core);
        }

        internal Material GetTracerGlowMaterial(Color color)
        {
            return GetAdditiveUnlitMaterial(new Color(color.r, color.g, color.b, EffectTuning.TracerGlowAlpha));
        }

        internal Material GetOpaqueUnlitMaterial(Color color)
        {
            EnsureResources();
            string key = "opaque|" + ColorUtility.ToHtmlStringRGBA(color);
            if (_materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material material = CreateUnlitMaterial("EffectOpaque_" + key, color, transparent: false, additive: false);
            _materialCache[key] = material;
            return material;
        }

        internal Material GetAdditiveUnlitMaterial(Color color)
        {
            EnsureResources();
            string key = "add|" + ColorUtility.ToHtmlStringRGBA(color);
            if (_materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material material = CreateUnlitMaterial("EffectAdditive_" + key, color, transparent: true, additive: true);
            _materialCache[key] = material;
            return material;
        }

        internal void ApplyColor(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            MaterialPropertyBlock block = _mpb;
            block.Clear();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        internal void ApplySheetFrame(Renderer renderer, Texture2D sheet, int columns, int rows, int frameIndex)
        {
            if (renderer == null)
            {
                return;
            }

            if (sheet == null)
            {
                sheet = Texture2D.whiteTexture;
            }

            columns = Mathf.Max(1, columns);
            rows = Mathf.Max(1, rows);
            int col = Mathf.Clamp(frameIndex % columns, 0, columns - 1);
            int rowFromTop = Mathf.Clamp(frameIndex / columns, 0, rows - 1);
            float scaleX = 1f / columns;
            float scaleY = 1f / rows;
            float offsetX = col * scaleX;
            float offsetY = (rows - 1 - rowFromTop) * scaleY;
            var st = new Vector4(scaleX, scaleY, offsetX, offsetY);
            MaterialPropertyBlock block = _mpb;
            block.Clear();
            block.SetTexture("_BaseMap", sheet);
            block.SetTexture("_MainTex", sheet);
            block.SetVector("_BaseMap_ST", st);
            block.SetVector("_MainTex_ST", st);
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            renderer.SetPropertyBlock(block);
        }

        private void EnsureResources()
        {
            if (_transparentUnlitMaterial != null)
            {
                return;
            }

            _mpb = new MaterialPropertyBlock();
            _catalog = EffectCatalog.Load();
            if (_catalog == null)
            {
                Debug.LogWarning("[EffectService] Resources/EffectCatalog.asset is missing; effects fall back to flat white sheets.");
            }

            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_unlitShader == null)
            {
                _unlitShader = Shader.Find("Sprites/Default");
            }

            _transparentUnlitMaterial = CreateUnlitMaterial("EffectTransparentUnlit", Color.white, transparent: true, additive: false);
            _additiveUnlitMaterial = CreateUnlitMaterial("EffectAdditiveUnlit", Color.white, transparent: true, additive: true);
            _sheetMaterial = CreateUnlitMaterial("EffectSpriteSheet", Color.white, transparent: true, additive: false);
            _holeTexture = BulletHoleTextureFactory.BuildTexture();
            _holeMaterial = CreateUnlitMaterial("EffectBulletHole", Color.white, transparent: true, additive: false);
            _holeMaterial.mainTexture = _holeTexture;
            _holeMaterial.SetTexture("_BaseMap", _holeTexture);
            _holeMaterial.SetTexture("_MainTex", _holeTexture);
            _holeMaterial.renderQueue = (int)RenderQueue.Transparent + 1;

            _damageFont = _catalog != null ? _catalog.damageNumberFont : null;
            if (_damageFont == null)
            {
                _damageFont = TMP_Settings.defaultFontAsset;
            }

            _damageNumberMaterialTemplate = _catalog != null ? _catalog.damageNumberMaterial : null;
            if (_damageNumberMaterialTemplate == null && _damageFont != null)
            {
                _damageNumberMaterialTemplate = _damageFont.material;
            }
        }

        private Material CreateUnlitMaterial(string name, Color color, bool transparent, bool additive)
        {
            var material = new Material(_unlitShader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Cull", 0f);
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_ZWrite", 1f);
            }

            return material;
        }
    }
}
