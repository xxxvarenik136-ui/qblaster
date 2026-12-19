using System;
using System.Collections.Generic;
using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>One of the 8 weapon slots (B, A, C, D, E, F, G, H) — Godot weapon_inventory.gd.</summary>
    public sealed class WeaponSlot
    {
        public WeaponDefinition Definition { get; }
        public string Id => Definition.id;
        public bool Owned { get; internal set; }
        public int Ammo { get; internal set; }
        public bool Infinite => Definition.infiniteAmmo;
        public int MaxAmmo => Definition.maxAmmo;
        public bool CanEquip => Owned && (Infinite || Ammo > 0);

        public WeaponSlot(WeaponDefinition definition)
        {
            Definition = definition;
        }
    }

    /// <summary>
    /// Player-owned weapon inventory (Migration.md 4.2). Strict slot order B,A,C,D,E,F,G,H.
    /// The starter pistol B is owned/infinite/active; A and C start unowned with 0 ammo.
    /// Respawn and team changes never touch the inventory.
    /// </summary>
    public sealed class WeaponInventory : MonoBehaviour
    {
        [SerializeField] private WeaponDefinition[] definitions = Array.Empty<WeaponDefinition>();

        private readonly List<WeaponSlot> _slots = new List<WeaponSlot>();
        private bool _initialized;
        private bool _fallbackPending;
        private int _activeIndex;

        /// <summary>Godot signal "changed".</summary>
        public event Action Changed;
        /// <summary>Godot signal "active_changed(index)".</summary>
        public event Action<int> ActiveChanged;

        public IReadOnlyList<WeaponSlot> Slots => _slots;
        public int ActiveIndex => _activeIndex;
        public WeaponSlot ActiveSlot => _activeIndex >= 0 && _activeIndex < _slots.Count ? _slots[_activeIndex] : null;
        public bool HasPendingFallback => _fallbackPending;
        public int SlotCount => _slots.Count;

        public void Configure(WeaponDefinition[] weaponDefinitions)
        {
            definitions = weaponDefinitions ?? Array.Empty<WeaponDefinition>();
            _initialized = false;
        }

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Builds the 8 slots from the configured definitions (idempotent).</summary>
        public void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _slots.Clear();
            _activeIndex = 0;
            _fallbackPending = false;
            if (definitions != null)
            {
                for (int i = 0; i < definitions.Length; i++)
                {
                    WeaponDefinition definition = definitions[i];
                    if (definition == null)
                    {
                        continue;
                    }

                    var slot = new WeaponSlot(definition)
                    {
                        Owned = definition.ownedByDefault,
                        Ammo = definition.ownedByDefault
                            ? Mathf.Clamp(definition.startAmmo, 0, definition.maxAmmo)
                            : 0,
                    };
                    // Godot: starter pistol keeps 30 rounds in the slot but displays infinity.
                    if (slot.Infinite && slot.Owned && slot.Ammo <= 0)
                    {
                        slot.Ammo = definition.startAmmo;
                    }

                    _slots.Add(slot);
                }
            }
        }

        public int FindSlot(string weaponId)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Id == weaponId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Collects a weapon or ammo. A newly owned weapon auto-equips if it can; ammo for an
        /// already owned weapon never changes the active selection. Unknown ids are ignored.
        /// </summary>
        public void Collect(string weaponId, int amount = WeaponTuning.DefaultStartAmmo)
        {
            int index = FindSlot(weaponId);
            if (index < 0)
            {
                return;
            }

            WeaponSlot slot = _slots[index];
            bool wasOwned = slot.Owned;
            if (!wasOwned)
            {
                slot.Owned = true;
                slot.Ammo = slot.Infinite ? 0 : Mathf.Clamp(amount, 0, slot.MaxAmmo);
            }
            else if (!slot.Infinite)
            {
                slot.Ammo = Mathf.Min(slot.Ammo + Mathf.Max(amount, 0), slot.MaxAmmo);
            }

            if (!wasOwned && slot.CanEquip)
            {
                EquipSlot(index);
            }
            else
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Equips an owned slot with ammo (or the infinite starter pistol). Invalid/unusable slots are ignored.</summary>
        public void EquipSlot(int index)
        {
            if (index < 0 || index >= _slots.Count)
            {
                return;
            }

            WeaponSlot slot = _slots[index];
            if (!slot.CanEquip)
            {
                return;
            }

            if (index == _activeIndex)
            {
                Changed?.Invoke();
                return;
            }

            _activeIndex = index;
            ActiveChanged?.Invoke(_activeIndex);
            Changed?.Invoke();
        }

        /// <summary>
        /// Consumes ammo from the active weapon. Infinite weapons never lose ammo. Running out on the
        /// last shot schedules a deferred switch to the fallback pistol B (resolved in LateUpdate, or by
        /// ResolveDeferredFallback) so the final shot still uses the current weapon's stats and muzzle.
        /// </summary>
        public bool ConsumeAmmo(int amount = 1)
        {
            WeaponSlot slot = ActiveSlot;
            if (slot == null)
            {
                return false;
            }

            if (slot.Infinite)
            {
                return true;
            }

            if (slot.Ammo < amount)
            {
                if (slot.Ammo <= 0)
                {
                    EquipFallbackWeapon();
                }

                return false;
            }

            slot.Ammo -= amount;
            Changed?.Invoke();
            if (slot.Ammo <= 0)
            {
                _fallbackPending = true;
            }

            return true;
        }

        public void AddAmmo(string weaponId, int amount)
        {
            int index = FindSlot(weaponId);
            if (index < 0)
            {
                return;
            }

            WeaponSlot slot = _slots[index];
            if (slot.Infinite)
            {
                return;
            }

            slot.Ammo = Mathf.Clamp(slot.Ammo + amount, 0, slot.MaxAmmo);
            Changed?.Invoke();
        }

        public void ResolveDeferredFallback()
        {
            if (!_fallbackPending)
            {
                return;
            }

            _fallbackPending = false;
            EquipFallbackWeapon();
        }

        private void LateUpdate()
        {
            ResolveDeferredFallback();
        }

        private void EquipFallbackWeapon()
        {
            WeaponSlot current = ActiveSlot;
            if (current != null && current.CanEquip)
            {
                return;
            }

            int fallbackIndex = FindSlot(WeaponTuning.FallbackWeaponId);
            if (fallbackIndex >= 0 && fallbackIndex != _activeIndex)
            {
                EquipSlot(fallbackIndex);
            }
        }

        public static bool CanEquipSlot(WeaponSlot slot)
        {
            return slot != null && slot.CanEquip;
        }
    }
}
