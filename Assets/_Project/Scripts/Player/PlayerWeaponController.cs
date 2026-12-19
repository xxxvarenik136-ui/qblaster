using System;
using System.Collections.Generic;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Player weapon logic (Migration.md 4.3-4.6, Godot player.gd firing/fire pose/weapon aim).
    /// Firing timers run in FixedUpdate after PlayerController.Simulate; fire-pose blending and the
    /// WeaponAimPivot correction run in LateUpdate on top of the Animator; delayed hits are kept in a
    /// small list ticked in Update (no coroutines).
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class PlayerWeaponController : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private WeaponMount mount;
        [SerializeField] private PlayerCamera cameraRig;
        [SerializeField] private WeaponAudioProfile blasterBProfile;
        [SerializeField] private PlayerMuzzleFlash playerMuzzleFlash;
        [SerializeField] private Transform modelRoot;
        [SerializeField] private Transform chestBone;
        [SerializeField] private Transform upperArmBone;
        [SerializeField] private Transform lowerArmBone;
        [SerializeField] private Transform wristBone;
        [SerializeField] private Transform handBone;

        private struct PendingHit
        {
            public float Remaining;
            public Vector3 Position;
            public Vector3 Normal;
            public bool WithDecal;
            public ITarget Target;
            public bool IsEnemy;
            public bool Headshot;
            public int Damage;
            public string AttackerTeam;
        }

        // ---- firing state (Godot player.gd fields)
        private bool _firing;
        private float _fireHold;
        private float _fireCooldown;
        private bool _fireQueued;
        private float _fireDelay;
        private int _burstRemaining;
        private float _burstTimer;
        private float _fireWeight;
        private float _firePoseWeight;

        private readonly List<PendingHit> _pendingHits = new List<PendingHit>();
        private bool _calibratedOnce;
        private bool _initialEquipDone;

        // Fire pose targets (local rotations overlaid on the right-arm bones).
        private Quaternion _fireUpperLocal = Quaternion.identity;
        private Quaternion _fireLowerLocal = Quaternion.identity;
        private Quaternion _fireWristLocal = Quaternion.identity;
        private Quaternion _fireHandLocal = Quaternion.identity;

        public event Action<WeaponDefinition> ShotFired;
        public event Action<bool> TargetHit;

        public WeaponInventory Inventory => inventory;
        public WeaponMount Mount => mount;
        public WeaponAudioProfile BlasterBProfile => blasterBProfile;
        public WeaponDefinition CurrentDefinition => inventory != null && inventory.ActiveSlot != null ? inventory.ActiveSlot.Definition : null;

        public bool IsFiring => _firing;
        public bool FireQueued => _fireQueued;
        public float FireCooldown => _fireCooldown;
        public float FireDelay => _fireDelay;
        public int BurstRemaining => _burstRemaining;
        public float BurstTimer => _burstTimer;
        public float FireHold => _fireHold;
        public float FireWeight => _fireWeight;
        public float FirePoseWeight => _firePoseWeight;
        public int PendingHitCount => _pendingHits.Count;
        public int TotalShotsFired { get; private set; }
        public int ShotSoundCount { get; private set; }
        public bool IsCalibratedOnce => _calibratedOnce;

        public void Configure(
            PlayerController player,
            WeaponInventory inventory,
            WeaponMount mount,
            PlayerCamera cameraRig,
            WeaponAudioProfile blasterBProfile,
            Transform modelRoot,
            Transform chestBone,
            Transform upperArmBone,
            Transform lowerArmBone,
            Transform wristBone,
            Transform handBone,
            PlayerMuzzleFlash playerMuzzleFlash = null)
        {
            this.player = player;
            this.inventory = inventory;
            this.mount = mount;
            this.cameraRig = cameraRig;
            this.blasterBProfile = blasterBProfile;
            this.modelRoot = modelRoot;
            this.chestBone = chestBone;
            this.upperArmBone = upperArmBone;
            this.lowerArmBone = lowerArmBone;
            this.wristBone = wristBone;
            this.handBone = handBone;
            this.playerMuzzleFlash = playerMuzzleFlash;
        }

        private void Awake()
        {
            ResolveReferences();
            CaptureFirePoseTargets();
            if (inventory != null)
            {
                inventory.ActiveChanged += HandleActiveChanged;
            }

            if (player != null)
            {
                player.Died += HandleDied;
                player.RespawnTeleported += ResetFiringState;
            }
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.ActiveChanged -= HandleActiveChanged;
            }

            if (player != null)
            {
                player.Died -= HandleDied;
                player.RespawnTeleported -= ResetFiringState;
            }
        }

        private void ResolveReferences()
        {
            player ??= GetComponent<PlayerController>();
            inventory ??= GetComponent<WeaponInventory>();
            mount ??= GetComponent<WeaponMount>();
            playerMuzzleFlash ??= GetComponent<PlayerMuzzleFlash>();
            if (cameraRig == null && player != null)
            {
                cameraRig = player.CameraRig;
            }

            cameraRig ??= GetComponentInChildren<PlayerCamera>(true);
            if (modelRoot == null && player != null)
            {
                modelRoot = player.ModelRoot;
            }

            if (modelRoot == null)
            {
                return;
            }

            chestBone ??= FindDeep(modelRoot, "chest");
            upperArmBone ??= FindDeep(modelRoot, "upperarm.r");
            lowerArmBone ??= FindDeep(modelRoot, "lowerarm.r");
            wristBone ??= FindDeep(modelRoot, "wrist.r");
            handBone ??= FindDeep(modelRoot, "hand.r");
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// Captures T-pose rest local rotations for the fire pose: the straight right arm (T-pose,
        /// pointing +X) is rotated -90 deg around the model-up axis so it points along character forward (+Z);
        /// lowerarm/wrist/hand use their rest local rotations (Godot _setup_fire_animation).
        /// </summary>
        private void CaptureFirePoseTargets()
        {
            if (lowerArmBone == null || wristBone == null || handBone == null || chestBone == null || upperArmBone == null)
            {
                return;
            }

            _fireLowerLocal = lowerArmBone.localRotation;
            _fireWristLocal = wristBone.localRotation;
            _fireHandLocal = handBone.localRotation;

            Quaternion playerRotation = player != null ? player.transform.rotation : transform.rotation;
            Quaternion chestRel = Quaternion.Inverse(playerRotation) * chestBone.rotation;
            Quaternion upperRel = Quaternion.Inverse(playerRotation) * upperArmBone.rotation;
            Quaternion desiredUpperRel = Quaternion.Euler(0f, -90f, 0f) * upperRel;
            _fireUpperLocal = Quaternion.Normalize(Quaternion.Inverse(chestRel) * desiredUpperRel);
        }

        // ---- inventory / lifecycle hooks

        private void HandleActiveChanged(int index)
        {
            // Godot equip_weapon_scene: stop firing, drop queued shot, cancel burst, reattach weapon.
            StopFiring();
            _fireQueued = false;
            CancelBurst();
            playerMuzzleFlash?.Hide();
            WeaponDefinition definition = inventory != null && inventory.ActiveSlot != null ? inventory.ActiveSlot.Definition : null;
            EquipDefinition(definition);
        }

        private void HandleDied()
        {
            ResetFiringState();
        }

        public void ResetFiringState()
        {
            _firing = false;
            _fireHold = 0f;
            _fireQueued = false;
            _fireCooldown = 0f;
            _fireDelay = 0f;
            _burstRemaining = 0;
            _burstTimer = 0f;
            _fireWeight = 0f;
            _firePoseWeight = 0f;
            playerMuzzleFlash?.Hide();
            if (mount != null)
            {
                mount.UpdateAimPose(0f);
            }
        }

        private void CancelBurst()
        {
            _burstRemaining = 0;
            _burstTimer = 0f;
        }

        // ---- public firing API (Godot start_firing / stop_firing / equip_weapon_scene)

        public void StartFiring()
        {
            if (player == null || !player.LocalController || !player.IsAlive())
            {
                return;
            }

            _firing = true;
            if (_fireCooldown <= 0f && _burstRemaining <= 0 && !_fireQueued)
            {
                _fireQueued = true;
                _fireDelay = WeaponTuning.FireInputDelay;
            }

            _fireHold = WeaponTuning.FireHold;
        }

        public void StopFiring()
        {
            _firing = false;
        }

        /// <summary>
        /// Menu showcase pose (Godot player.set_display_pose): raises the weapon and holds the
        /// procedural fire arm pose while the hero is a non-local display copy.
        /// </summary>
        public void SetDisplayPose()
        {
            _fireWeight = 1f;
            _firePoseWeight = 1f;
            ApplyFirePose(1f);
            mount?.UpdateAimPose(1f);
        }

        public void EquipWeaponScene(WeaponView view)
        {
            StopFiring();
            _fireQueued = false;
            CancelBurst();
            playerMuzzleFlash?.Hide();
            if (mount != null)
            {
                mount.Equip(view);
            }
        }

        private void EquipDefinition(WeaponDefinition definition)
        {
            if (definition == null || definition.prefab == null || mount == null)
            {
                return;
            }

            mount.Equip(definition.prefab);
        }

        // ---- Unity loop

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdatePendingHits(dt);

            if (player == null || !player.LocalController || !player.IsAlive())
            {
                return;
            }

            float targetWeight = (_firing || _fireHold > 0f) ? 1f : 0f;
            _fireWeight = Mathf.MoveTowards(_fireWeight, targetWeight, dt * WeaponTuning.FireWeightSpeed);
            _fireHold = Mathf.Max(_fireHold - dt, 0f);

            bool poseActive = _firing || _fireHold > 0f;
            if (poseActive)
            {
                _firePoseWeight = Mathf.MoveTowards(_firePoseWeight, 1f, dt / WeaponTuning.FireRaiseTime);
            }
            else if (_firePoseWeight > 0f)
            {
                _firePoseWeight = Mathf.MoveTowards(_firePoseWeight, 0f, dt / WeaponTuning.FireLowerTime);
            }
        }

        private void FixedUpdate()
        {
            if (player == null || !player.LocalController || !player.IsAlive())
            {
                return;
            }

            UpdateFiring(Time.fixedDeltaTime);
        }

        private void UpdateFiring(float dt)
        {
            if (_burstRemaining > 0)
            {
                _burstTimer = Mathf.Max(_burstTimer - dt, 0f);
                if (_burstTimer > 0f)
                {
                    return;
                }
            }
            else
            {
                _fireCooldown = Mathf.Max(_fireCooldown - dt, 0f);
                if (_fireCooldown > 0f)
                {
                    _fireQueued = false;
                    return;
                }

                if (_fireDelay > 0f)
                {
                    _fireDelay = Mathf.Max(_fireDelay - dt, 0f);
                    if (_fireDelay > 0f)
                    {
                        return;
                    }
                }

                if (!(_firing || _fireQueued))
                {
                    return;
                }
            }

            _fireQueued = false;
            _fireDelay = 0f;
            int nextBurst = _burstRemaining > 0 ? _burstRemaining - 1 : CurrentBurstCount() - 1;
            if (TryFire())
            {
                _fireHold = Mathf.Max(_fireHold, WeaponTuning.FireHold);
                if (nextBurst > 0)
                {
                    _burstRemaining = nextBurst;
                    _burstTimer = CurrentBurstShotInterval();
                }
                else
                {
                    _burstRemaining = 0;
                    _burstTimer = 0f;
                    _fireCooldown = CurrentFireInterval();
                }
            }
            else
            {
                _fireDelay = 0f;
                CancelBurst();
                _firing = false;
            }
        }

        private void LateUpdate()
        {
            if (!_calibratedOnce && mount != null && mount.TryCalibrateAtIdle())
            {
                _calibratedOnce = true;
            }

            if (!_initialEquipDone)
            {
                _initialEquipDone = true;
                WeaponDefinition definition = CurrentDefinition;
                if (definition != null)
                {
                    EquipDefinition(definition);
                }
            }

            ApplyFirePose(_firePoseWeight);
            if (mount != null)
            {
                mount.UpdateAimPose(_fireWeight);
            }
        }

        private void ApplyFirePose(float weight)
        {
            if (weight <= 0f)
            {
                return;
            }

            // Animator has just written the base locomotion pose in Update; blend the right-arm fire pose
            // on top. `weight` rises in 0.08 s, holds while firing, and falls in 0.14 s without snapping.
            float w = Mathf.Clamp01(weight);
            if (upperArmBone != null)
            {
                upperArmBone.localRotation = Quaternion.Slerp(upperArmBone.localRotation, _fireUpperLocal, w);
            }

            if (lowerArmBone != null)
            {
                lowerArmBone.localRotation = Quaternion.Slerp(lowerArmBone.localRotation, _fireLowerLocal, w);
            }

            if (wristBone != null)
            {
                wristBone.localRotation = Quaternion.Slerp(wristBone.localRotation, _fireWristLocal, w);
            }

            if (handBone != null)
            {
                handBone.localRotation = Quaternion.Slerp(handBone.localRotation, _fireHandLocal, w);
            }
        }

        // ---- current weapon stats

        private float CurrentFireInterval()
        {
            WeaponDefinition def = CurrentDefinition;
            return def != null ? def.fireInterval : WeaponTuning.DefaultFireInterval;
        }

        private int CurrentBurstCount()
        {
            WeaponDefinition def = CurrentDefinition;
            return def != null ? Mathf.Max(1, def.burstCount) : WeaponTuning.DefaultBurstCount;
        }

        private float CurrentBurstShotInterval()
        {
            WeaponDefinition def = CurrentDefinition;
            return def != null ? def.burstShotInterval : WeaponTuning.DefaultBurstShotInterval;
        }

        private bool TryFire()
        {
            if (inventory == null)
            {
                return false;
            }

            WeaponDefinition definition = CurrentDefinition;
            if (definition == null)
            {
                return false;
            }

            if (!inventory.ConsumeAmmo(1))
            {
                return false;
            }

            FireShot(definition);
            return true;
        }

        private void FireShot(WeaponDefinition definition)
        {
            Camera cam = cameraRig != null ? cameraRig.GameplayCamera : null;
            if (cam == null)
            {
                return;
            }

            Transform camTransform = cam.transform;
            Vector3 cameraForward = WeaponFiringMath.ApplySpread(camTransform.forward, definition.spreadDegrees);
            Vector3 from = camTransform.position;
            Vector3 to = from + cameraForward * WeaponTuning.HitRange;

            Transform flashMarker = mount != null ? mount.Flash : null;
            Transform gripMarker = mount != null ? mount.Grip : null;
            Vector3 shotOrigin = from + cameraForward * 0.6f;
            if (gripMarker != null)
            {
                shotOrigin = gripMarker.position;
            }
            else if (flashMarker != null)
            {
                shotOrigin = flashMarker.position;
            }

            Vector3 endPosition = to;
            bool didHit = Physics.Raycast(
                from,
                cameraForward,
                out RaycastHit hit,
                WeaponTuning.HitRange,
                GameLayers.BulletHitMask,
                QueryTriggerInteraction.Ignore);
            if (didHit)
            {
                endPosition = hit.point;
            }

            EffectService effects = EffectService.Instance;
            if (effects != null && (shotOrigin - endPosition).sqrMagnitude >= 0.01f)
            {
                effects.SpawnTracer(shotOrigin, endPosition, WeaponTuning.TracerSpeed, definition.tracerColor);
            }

            if (flashMarker != null)
            {
                if (playerMuzzleFlash != null)
                {
                    Transform weaponRoot = mount != null && mount.CurrentView != null ? mount.CurrentView.transform : flashMarker;
                    playerMuzzleFlash.Play(flashMarker, weaponRoot);
                }
                else
                {
                    effects?.SpawnMuzzleFlash(flashMarker.position, cameraForward);
                }

                if (definition.id == "b")
                {
                    PlayBlasterBShot(definition, flashMarker.position);
                }
            }

            if (didHit)
            {
                bool withDecal = hit.collider.GetComponentInParent<BulletDecalSurface>() != null;
                Hitbox hitbox = hit.collider.GetComponent<Hitbox>() ?? hit.collider.GetComponentInParent<Hitbox>();
                ITarget target = hit.collider.GetComponentInParent<ITarget>();
                bool isEnemy = target != null && target.IsEnemyOf(player.GetTeam());
                bool headshot = isEnemy && (hitbox != null ? hitbox.IsHead : target.IsHeadshot(hit.point));
                int damage = hitbox != null
                    ? hitbox.ApplyMultiplier(definition.damage)
                    : (headshot ? Hitbox.ScaleDamage(definition.damage, Hitbox.HeadDamageMultiplier) : definition.damage);
                float delay = WeaponFiringMath.HitDelay((shotOrigin - endPosition).magnitude);
                _pendingHits.Add(new PendingHit
                {
                    Remaining = delay,
                    Position = hit.point,
                    Normal = hit.normal,
                    WithDecal = withDecal,
                    Target = target,
                    IsEnemy = isEnemy,
                    Headshot = headshot,
                    Damage = damage,
                    AttackerTeam = player.GetTeam(),
                });
            }

            TotalShotsFired++;
            ShotFired?.Invoke(definition);
        }

        private void PlayBlasterBShot(WeaponDefinition definition, Vector3 position)
        {
            AudioClip clip = null;
            float volumeLinear = Mathf.Pow(10f, WeaponTuning.BlasterBVolumeDb / 20f);
            float minDistance = WeaponTuning.BlasterBMinDistance;
            float maxDistance = WeaponTuning.BlasterBMaxDistance;
            AudioRolloffMode rolloff = AudioRolloffMode.Logarithmic;
            float spatialBlend = 1f;

            if (blasterBProfile != null && blasterBProfile.HasClips)
            {
                clip = blasterBProfile.PickRandomClip();
                volumeLinear = blasterBProfile.VolumeLinear;
                minDistance = blasterBProfile.minDistance;
                maxDistance = blasterBProfile.maxDistance;
                rolloff = blasterBProfile.rolloffMode;
                spatialBlend = blasterBProfile.spatialBlend;
            }
            else if (definition.shotSounds != null && definition.shotSounds.Length > 0)
            {
                clip = definition.shotSounds[UnityEngine.Random.Range(0, definition.shotSounds.Length)];
            }

            AudioService audio = GameServices.IsReady ? GameServices.Audio : AudioService.Instance;
            if (clip == null || audio == null)
            {
                return;
            }

            audio.PlayOneShot(clip, position, AudioBus.Gameplay, null, volumeLinear, 1f, minDistance, maxDistance, rolloff, spatialBlend);
            ShotSoundCount++;
        }

        // ---- delayed hit resolution

        private void UpdatePendingHits(float dt)
        {
            for (int i = _pendingHits.Count - 1; i >= 0; i--)
            {
                PendingHit pending = _pendingHits[i];
                pending.Remaining -= dt;
                if (pending.Remaining > 0f)
                {
                    _pendingHits[i] = pending;
                    continue;
                }

                _pendingHits.RemoveAt(i);
                ApplyHitEffects(pending);
            }
        }

        private void ApplyHitEffects(PendingHit pending)
        {
            EffectService effects = EffectService.Instance;
            effects?.SpawnImpactFlash(pending.Position);
            if (pending.WithDecal)
            {
                effects?.SpawnBulletHole(pending.Position, pending.Normal);
            }

            if (pending.IsEnemy)
            {
                if (pending.Target is Component targetComponent && targetComponent != null)
                {
                    pending.Target.FlashHit();
                    pending.Target.TakeDamage(pending.Damage, pending.Position, pending.AttackerTeam);
                }

                effects?.SpawnImpactSparks(pending.Position, pending.Normal);
                TargetHit?.Invoke(pending.Headshot);
            }
        }
    }
}
