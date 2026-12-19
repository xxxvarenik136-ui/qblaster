using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.Effects
{
    /// <summary>Base class for pooled effects ticked by EffectService (no per-effect Update overhead).</summary>
    public abstract class PooledEffect : MonoBehaviour
    {
        public EffectKind Kind { get; internal set; }
        protected EffectService Service { get; private set; }

        internal void Bind(EffectService service)
        {
            Service = service;
        }

        /// <summary>Creates child renderers/meshes once (called by EffectService at pool preallocation).</summary>
        public virtual void EnsureBuilt()
        {
        }

        public virtual void ResetEffect()
        {
        }

        /// <summary>Returns true when the effect has finished and should return to the pool.</summary>
        public abstract bool TickEffect(float dt);

        protected static bool FaceCamera(Transform target)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            target.rotation = cam.transform.rotation * Billboard.FacingCameraCorrection;
            return true;
        }
    }

    /// <summary>
    /// Shared implementation for the three 60 fps sliced-sprite effects (muzzle flash, impact sparks,
    /// robot blow). A single billboarded quad displays the frame from the imported sheet; the frame is
    /// selected through the material property block (_BaseMap/_BaseMap_ST), so pooled objects never
    /// allocate a material per shot.
    /// </summary>
    public abstract class SpriteSheetEffect : PooledEffect
    {
        private MeshRenderer _renderer;
        private float _elapsed;
        private int _frameIndex = -1;

        public MeshRenderer Renderer => _renderer;
        public float Elapsed => _elapsed;
        public int CurrentFrame => _frameIndex;
        public int FrameTotal => Columns * Rows;
        public abstract int Columns { get; }
        public abstract int Rows { get; }
        public abstract int Fps { get; }
        public abstract float PixelSize { get; }
        public abstract int FramePixels { get; }
        public float WorldQuadSize => FramePixels * PixelSize;
        public Texture2D Sheet => Service != null ? GetSheet(Service) : null;

        protected abstract Texture2D GetSheet(EffectService service);

        public override void EnsureBuilt()
        {
            if (_renderer != null || Service == null)
            {
                return;
            }

            var filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = EffectMeshes.Quad;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Service.SheetMaterial;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        public virtual void Setup(Vector3 position)
        {
            EnsureBuilt();
            if (_renderer == null)
            {
                return;
            }

            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * WorldQuadSize;
            _elapsed = 0f;
            _frameIndex = -1;
            ApplyFrame(0);
            _renderer.enabled = true;
            FaceCamera(transform);
        }

        protected void ApplyFrame(int index)
        {
            if (_renderer == null || Service == null)
            {
                return;
            }

            _frameIndex = index;
            Service.ApplySheetFrame(_renderer, GetSheet(Service), Columns, Rows, index);
        }

        public override void ResetEffect()
        {
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            _elapsed = 0f;
            _frameIndex = -1;
        }

        public override bool TickEffect(float dt)
        {
            _elapsed += dt;
            int index = Mathf.FloorToInt(_elapsed * Fps);
            if (index >= FrameTotal)
            {
                return true;
            }

            if (index != _frameIndex)
            {
                ApplyFrame(index);
            }

            FaceCamera(transform);
            return false;
        }
    }

    public sealed class MuzzleFlashEffect : SpriteSheetEffect
    {
        public override int Columns => EffectTuning.MuzzleFlashColumns;
        public override int Rows => EffectTuning.MuzzleFlashRows;
        public override int Fps => EffectTuning.SpriteFps;
        public override float PixelSize => EffectTuning.MuzzleFlashPixelSize;
        public override int FramePixels => EffectTuning.MuzzleFlashFramePixels;

        protected override Texture2D GetSheet(EffectService service)
        {
            return service.MuzzleFlashSheet;
        }
    }

    public sealed class ImpactSparksEffect : SpriteSheetEffect
    {
        public override int Columns => EffectTuning.ImpactSparksColumns;
        public override int Rows => EffectTuning.ImpactSparksRows;
        public override int Fps => EffectTuning.SpriteFps;
        public override float PixelSize => EffectTuning.ImpactSparksPixelSize;
        public override int FramePixels => EffectTuning.ImpactSparksFramePixels;

        protected override Texture2D GetSheet(EffectService service)
        {
            return service.ImpactSparksSheet;
        }
    }

    public sealed class RobotBlowEffect : SpriteSheetEffect
    {
        private Light _light;
        private float _lightStartEnergy;

        public override int Columns => EffectTuning.RobotBlowColumns;
        public override int Rows => EffectTuning.RobotBlowRows;
        public override int Fps => EffectTuning.SpriteFps;
        public override float PixelSize => EffectTuning.RobotBlowPixelSize;
        public override int FramePixels => EffectTuning.RobotBlowFramePixels;
        public Light BlowLight => _light;
        public float LightEnergy => _light != null ? _light.intensity : 0f;

        protected override Texture2D GetSheet(EffectService service)
        {
            return service.RobotBlowSheet;
        }

        public override void EnsureBuilt()
        {
            base.EnsureBuilt();
            if (_light != null)
            {
                return;
            }

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(transform, false);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = EffectTuning.RobotBlowLightColor;
            _light.range = EffectTuning.RobotBlowLightRange;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        public override void Setup(Vector3 position)
        {
            base.Setup(position);
            _lightStartEnergy = EffectTuning.RobotBlowLightEnergy;
            if (_light != null)
            {
                _light.color = EffectTuning.RobotBlowLightColor;
                _light.range = EffectTuning.RobotBlowLightRange;
                _light.intensity = _lightStartEnergy;
                _light.enabled = true;
            }
        }

        public override void ResetEffect()
        {
            base.ResetEffect();
            if (_light != null)
            {
                _light.enabled = false;
                _light.intensity = 0f;
            }
        }

        public override bool TickEffect(float dt)
        {
            if (base.TickEffect(dt))
            {
                return true;
            }

            if (_light != null && _light.enabled)
            {
                float fade = Mathf.Clamp01(Elapsed / EffectTuning.RobotBlowLightFadeTime);
                _light.intensity = _lightStartEnergy * (1f - fade);
                if (fade >= 1f)
                {
                    _light.intensity = 0f;
                    _light.enabled = false;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Bullet tracer (6.2): core/glow cones + tip spheres + OmniLight, travelling from the grip to the
    /// hit point at 70 m/s (player) or 55 m/s (turret). Local +Z points backwards along the trail.
    /// </summary>
    public sealed class TracerEffect : PooledEffect
    {
        private Transform _trail;
        private MeshRenderer _coreTrail;
        private MeshRenderer _glowTrail;
        private MeshRenderer _tip;
        private MeshRenderer _glowTip;
        private Light _light;

        private Vector3 _from;
        private Vector3 _direction = Vector3.forward;
        private float _totalDistance;
        private float _remaining;
        private float _traveled;
        private float _speed;
        private Color _tint = Color.white;
        private Color _coreColor = Color.white;
        private Color _glowColor = Color.white;

        public Vector3 From => _from;
        public Vector3 Direction => _direction;
        public float TotalDistance => _totalDistance;
        public float RemainingDistance => _remaining;
        public float Traveled => _traveled;
        public float TrailScale => _trail != null ? _trail.localScale.z : 0f;
        public Vector3 HeadPosition => transform.position;
        public Color Tint => _tint;
        public Color CoreColor => _coreColor;
        public Color GlowColor => _glowColor;
        public Light TracerLight => _light;

        public override void EnsureBuilt()
        {
            if (_trail != null || Service == null)
            {
                return;
            }

            _trail = new GameObject("Trail").transform;
            _trail.SetParent(transform, false);

            _glowTrail = CreateMeshChild(
                "GlowTrail",
                _trail,
                EffectMeshes.Cone(EffectTuning.TracerGlowBottomRadius, EffectTuning.TracerGlowHeight, EffectTuning.TracerRadialSegments));
            _coreTrail = CreateMeshChild(
                "CoreTrail",
                _trail,
                EffectMeshes.Cone(EffectTuning.TracerCoreBottomRadius, EffectTuning.TracerCoreHeight, EffectTuning.TracerRadialSegments));
            _tip = CreateMeshChild("Tip", transform, EffectMeshes.Sphere);
            _glowTip = CreateMeshChild("GlowTip", transform, EffectMeshes.Sphere);
            _tip.transform.localScale = Vector3.one * (EffectTuning.TracerTipRadius * 2f);
            _glowTip.transform.localScale = Vector3.one * (EffectTuning.TracerTipRadius * 2f * EffectTuning.TracerGlowTipScale);

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(transform, false);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.intensity = EffectTuning.TracerLightEnergy;
            _light.range = EffectTuning.TracerLightRange;
            _light.enabled = false;
        }

        private MeshRenderer CreateMeshChild(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        public void Setup(Vector3 from, Vector3 to, float speed, Color color)
        {
            EnsureBuilt();
            if (_trail == null)
            {
                return;
            }

            _from = from;
            Vector3 delta = to - from;
            _totalDistance = delta.magnitude;
            if (_totalDistance < 0.0001f)
            {
                _direction = Vector3.forward;
                _remaining = 0f;
            }
            else
            {
                _direction = delta / _totalDistance;
                _remaining = _totalDistance;
            }

            _traveled = 0f;
            _speed = Mathf.Max(speed, 0.01f);
            _tint = color;
            _coreColor = Color.Lerp(new Color(color.r, color.g, color.b, 1f), EffectTuning.TracerHeadWhite, EffectTuning.TracerTintWhiteLerp);
            _coreColor.a = 1f;
            _glowColor = new Color(color.r, color.g, color.b, EffectTuning.TracerGlowAlpha);

            Vector3 back = -_direction;
            Vector3 upHint = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(_direction, upHint)) > 0.98f)
            {
                upHint = Vector3.right;
            }

            transform.position = from;
            transform.rotation = Quaternion.LookRotation(back, upHint);
            transform.localScale = Vector3.one;

            _coreTrail.sharedMaterial = Service.GetTracerCoreMaterial(color);
            _tip.sharedMaterial = _coreTrail.sharedMaterial;
            _glowTrail.sharedMaterial = Service.GetTracerGlowMaterial(color);
            _glowTip.sharedMaterial = _glowTrail.sharedMaterial;
            _coreTrail.enabled = true;
            _tip.enabled = true;
            _glowTrail.enabled = true;
            _glowTip.enabled = true;
            _trail.localScale = new Vector3(1f, 1f, 0.001f);
            _light.color = new Color(color.r, color.g, color.b, 1f);
            _light.intensity = EffectTuning.TracerLightEnergy;
            _light.range = EffectTuning.TracerLightRange;
            _light.enabled = true;
        }

        public override void ResetEffect()
        {
            if (_coreTrail != null)
            {
                _coreTrail.enabled = false;
                _glowTrail.enabled = false;
                _tip.enabled = false;
                _glowTip.enabled = false;
            }

            if (_trail != null)
            {
                _trail.localScale = new Vector3(1f, 1f, 0.001f);
            }

            if (_light != null)
            {
                _light.enabled = false;
                _light.intensity = 0f;
            }

            _traveled = 0f;
            _remaining = 0f;
        }

        private void UpdateTrail()
        {
            float scale = Mathf.Clamp(_traveled / EffectTuning.TracerTrailLength, 0.001f, 1f);
            _trail.localScale = new Vector3(1f, 1f, scale);
        }

        public override bool TickEffect(float dt)
        {
            if (_totalDistance < 0.05f)
            {
                return true;
            }

            float step = _speed * dt;
            if (step >= _remaining)
            {
                transform.position += _direction * _remaining;
                _traveled += _remaining;
                _remaining = 0f;
                UpdateTrail();
                return true;
            }

            transform.position += _direction * step;
            _remaining -= step;
            _traveled += step;
            UpdateTrail();
            return false;
        }
    }

    /// <summary>
    /// Reusable hit flash (6.5): core sphere + additive glow + short OmniLight pulse, linear 0.19 s fade.
    /// </summary>
    public sealed class ImpactFlashEffect : PooledEffect
    {
        private MeshRenderer _coreRenderer;
        private MeshRenderer _glowRenderer;
        private Light _light;
        private float _elapsed;
        private float _glowStartScale;
        private Color _coreColor = EffectTuning.ImpactFlashCoreColor;
        private Color _glowColor = EffectTuning.ImpactFlashGlowColor;

        public float Elapsed => _elapsed;
        public float CoreScale => _coreRenderer != null ? _coreRenderer.transform.localScale.x : 0f;
        public Color CoreColor => _coreColor;
        public Color GlowColor => _glowColor;
        public float GlowScale => _glowRenderer != null ? _glowRenderer.transform.localScale.x : 0f;
        public float LightEnergy => _light != null ? _light.intensity : 0f;
        public Light FlashLight => _light;
        public MeshRenderer CoreRenderer => _coreRenderer;
        public MeshRenderer GlowRenderer => _glowRenderer;

        public override void EnsureBuilt()
        {
            if (_coreRenderer != null || Service == null)
            {
                return;
            }

            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(transform, false);
            coreGo.AddComponent<MeshFilter>().sharedMesh = EffectMeshes.Sphere;
            _coreRenderer = coreGo.AddComponent<MeshRenderer>();
            _coreRenderer.sharedMaterial = Service.TransparentUnlitMaterial;
            _coreRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _coreRenderer.receiveShadows = false;
            _coreRenderer.enabled = false;
            coreGo.transform.localScale = Vector3.one * (EffectTuning.ImpactFlashCoreRadius * 2f);

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);
            glowGo.AddComponent<MeshFilter>().sharedMesh = EffectMeshes.Sphere;
            _glowRenderer = glowGo.AddComponent<MeshRenderer>();
            _glowRenderer.sharedMaterial = Service.AdditiveUnlitMaterial;
            _glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _glowRenderer.receiveShadows = false;
            _glowRenderer.enabled = false;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = EffectTuning.ImpactFlashLightColor;
            _light.range = EffectTuning.ImpactFlashLightRange;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        public void Setup(Vector3 position)
        {
            EnsureBuilt();
            if (_coreRenderer == null)
            {
                return;
            }

            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            _elapsed = 0f;
            _glowStartScale = EffectTuning.ImpactFlashGlowRadius * 2f * Random.Range(EffectTuning.ImpactFlashGlowScaleMin, EffectTuning.ImpactFlashGlowScaleMax);
            _coreColor = EffectTuning.ImpactFlashCoreColor;
            _glowColor = EffectTuning.ImpactFlashGlowColor;
            _coreRenderer.transform.localScale = Vector3.one * (EffectTuning.ImpactFlashCoreRadius * 2f);
            _glowRenderer.transform.localScale = Vector3.one * _glowStartScale;
            Service.ApplyColor(_coreRenderer, _coreColor);
            Service.ApplyColor(_glowRenderer, _glowColor);
            _coreRenderer.enabled = true;
            _glowRenderer.enabled = true;
            _light.enabled = true;
            _light.intensity = EffectTuning.ImpactFlashLightEnergy;
            _light.range = EffectTuning.ImpactFlashLightRange;
            _light.color = EffectTuning.ImpactFlashLightColor;
        }

        public override void ResetEffect()
        {
            if (_coreRenderer != null)
            {
                _coreRenderer.enabled = false;
                _glowRenderer.enabled = false;
            }

            if (_light != null)
            {
                _light.enabled = false;
                _light.intensity = 0f;
            }

            _elapsed = 0f;
        }

        public override bool TickEffect(float dt)
        {
            _elapsed += dt;
            if (_elapsed >= EffectTuning.ImpactFlashDuration)
            {
                return true;
            }

            float t = _elapsed / EffectTuning.ImpactFlashDuration;
            float alpha = 1f - t;
            _coreColor.a = alpha;
            _glowColor.a = EffectTuning.ImpactFlashGlowAlpha * alpha;
            Service.ApplyColor(_coreRenderer, _coreColor);
            Service.ApplyColor(_glowRenderer, _glowColor);
            _glowRenderer.transform.localScale = Vector3.one * (_glowStartScale * Mathf.Lerp(1f, EffectTuning.ImpactFlashGlowShrink, t));
            if (_light != null)
            {
                _light.intensity = EffectTuning.ImpactFlashLightEnergy * (1f - t);
            }

            return false;
        }
    }

    /// <summary>Bullet-hole decal (6.6): 0.16 m quad on the hit normal, fades over the final 0.5 s of 4 s.</summary>
    public sealed class BulletHoleEffect : PooledEffect
    {
        private MeshRenderer _renderer;
        private float _elapsed;
        private float _alpha = 1f;
        private float _baseScale = 1f;

        public float Elapsed => _elapsed;
        public float Alpha => _alpha;
        public float BaseScale => _baseScale;

        public override void EnsureBuilt()
        {
            if (_renderer != null || Service == null)
            {
                return;
            }

            gameObject.AddComponent<MeshFilter>().sharedMesh = EffectMeshes.Quad;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Service.HoleMaterial;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        public void Setup(Vector3 position, Vector3 normal)
        {
            EnsureBuilt();
            if (_renderer == null)
            {
                return;
            }

            Vector3 n = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            transform.position = position + n * EffectTuning.BulletHoleNormalOffset;
            transform.rotation = Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            _baseScale = Random.Range(EffectTuning.BulletHoleScaleMin, EffectTuning.BulletHoleScaleMax);
            transform.localScale = Vector3.one * (EffectTuning.BulletHoleQuadSize * _baseScale);
            _elapsed = 0f;
            _alpha = 1f;
            Service.ApplyColor(_renderer, new Color(1f, 1f, 1f, 1f));
            _renderer.enabled = true;
        }

        public override void ResetEffect()
        {
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            _elapsed = 0f;
            _alpha = 1f;
        }

        public override bool TickEffect(float dt)
        {
            _elapsed += dt;
            if (_elapsed >= EffectTuning.BulletHoleLifetime)
            {
                return true;
            }

            float fadeStart = EffectTuning.BulletHoleLifetime - EffectTuning.BulletHoleFadeTime;
            float alpha = _elapsed <= fadeStart
                ? 1f
                : Mathf.Clamp01(1f - (_elapsed - fadeStart) / EffectTuning.BulletHoleFadeTime);
            if (!Mathf.Approximately(alpha, _alpha))
            {
                _alpha = alpha;
                Service.ApplyColor(_renderer, new Color(1f, 1f, 1f, alpha));
            }

            return false;
        }
    }

    /// <summary>
    /// Floating world-space damage number (6.7): project TMP font (96 pt, outline 20), 0.6→1 scale-in over
    /// 0.12 s, quadratic ease-out rise 0.9 s with alpha fade, billboarded and rendered on top (overlay material).
    /// </summary>
    public sealed class DamageNumberEffect : PooledEffect
    {
        private TextMeshPro _text;
        private MeshRenderer _renderer;
        private Material _materialInstance;
        private float _elapsed;
        private int _amount;
        private Vector3 _startPosition;
        private Vector3 _drift;
        private float _baseScale = EffectTuning.DamageNumberBaseScale;
        private Color _faceColor = EffectTuning.DamageNumberFaceColor;
        private Color _outlineColor = EffectTuning.DamageNumberOutlineColor;

        public TextMeshPro TextComponent => _text;
        public string Text => _text != null ? _text.text : string.Empty;
        public int Amount => _amount;
        public float Elapsed => _elapsed;
        public float CurrentScale => transform.localScale.x;
        public float BaseScale => _baseScale;
        public Vector3 StartPosition => _startPosition;
        public Vector3 Drift => _drift;
        public Color FaceColor => _faceColor;
        public Color OutlineColor => _outlineColor;
        public MeshRenderer TextRenderer => _renderer;

        public override void EnsureBuilt()
        {
            if (_text != null)
            {
                return;
            }

            _text = gameObject.AddComponent<TextMeshPro>();
            _text.font = Service.DamageNumberFont;
            Service.ApplyDamageNumberMaterial(_text, out _materialInstance);
            _text.fontSize = EffectTuning.DamageNumberFontSize;
            _text.alignment = TextAlignmentOptions.Center;
            _text.rectTransform.sizeDelta = new Vector2(120f, 40f);
            _text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.richText = false;
            _text.enableAutoSizing = false;
            _text.outlineWidth = EffectTuning.DamageNumberOutlineWidth;
            _text.outlineColor = EffectTuning.DamageNumberOutlineColor;
            _text.color = EffectTuning.DamageNumberFaceColor;
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.enabled = false;
            }
        }

        public void Setup(int amount, Vector3 hitPosition)
        {
            EnsureBuilt();
            if (_text == null)
            {
                return;
            }

            _amount = amount;
            _text.text = amount.ToString(CultureInfo.InvariantCulture);
            _startPosition = hitPosition
                + new Vector3(0f, EffectTuning.DamageNumberHeightOffset, 0f)
                + new Vector3(
                    Random.Range(-EffectTuning.DamageNumberSpawnSpread, EffectTuning.DamageNumberSpawnSpread),
                    0f,
                    Random.Range(-EffectTuning.DamageNumberSpawnSpread, EffectTuning.DamageNumberSpawnSpread));
            _drift = new Vector3(
                Random.Range(-EffectTuning.DamageNumberDriftXZ, EffectTuning.DamageNumberDriftXZ),
                Random.Range(EffectTuning.DamageNumberDriftYMin, EffectTuning.DamageNumberDriftYMax),
                Random.Range(-EffectTuning.DamageNumberDriftXZ, EffectTuning.DamageNumberDriftXZ));
            _elapsed = 0f;
            _faceColor = EffectTuning.DamageNumberFaceColor;
            _outlineColor = EffectTuning.DamageNumberOutlineColor;
            transform.position = _startPosition;
            transform.localScale = Vector3.one * (_baseScale * EffectTuning.DamageNumberScaleStart);
            ApplyColors(1f);
            FaceCamera(transform);
            if (_renderer != null)
            {
                _renderer.enabled = true;
            }

            _text.ForceMeshUpdate();
        }

        public override void ResetEffect()
        {
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            _elapsed = 0f;
        }

        private void ApplyColors(float alpha)
        {
            _text.color = new Color(_faceColor.r, _faceColor.g, _faceColor.b, alpha);
            _text.outlineColor = new Color(_outlineColor.r, _outlineColor.g, _outlineColor.b, _outlineColor.a * alpha);
        }

        public override bool TickEffect(float dt)
        {
            _elapsed += dt;
            if (_elapsed >= EffectTuning.DamageNumberLifetime)
            {
                return true;
            }

            float t = _elapsed / EffectTuning.DamageNumberLifetime;
            float easeOut = 1f - (1f - t) * (1f - t);
            transform.position = _startPosition + _drift * easeOut;
            float appear = Mathf.Clamp01(_elapsed / EffectTuning.DamageNumberScaleInTime);
            transform.localScale = Vector3.one * (_baseScale * Mathf.Lerp(EffectTuning.DamageNumberScaleStart, 1f, appear));
            ApplyColors(1f - t);
            FaceCamera(transform);
            return false;
        }
    }
}
