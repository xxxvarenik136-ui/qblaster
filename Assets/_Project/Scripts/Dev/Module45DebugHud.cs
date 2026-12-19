using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace QBLASTER.Dev
{
    /// <summary>
    /// Temporary Module 4-5 debug HUD (Migration.md 4.7): active weapon, ammo, owned slots, cooldown/burst,
    /// 1-8 equip buttons for owned slots, firing toggle, team switch and respawn. Deleted with the real HUD in Module 7.
    /// </summary>
    public sealed class Module45DebugHud : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private MannequinManager mannequinManager;
        [SerializeField] private bool autoStartMannequins = true;
        [SerializeField] private float startPitchDegrees = 0f;

        private GUIStyle _labelStyle;
        private GUIStyle _titleStyle;
        private bool _manualFiring;
        private int _lastHitCount;
        private string _lastHitText = "-";

        private static readonly Key[] SlotKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8,
        };

        public void Configure(PlayerController targetPlayer, MannequinManager manager, bool autoStart = true, float startPitchDegrees = 0f)
        {
            player = targetPlayer;
            mannequinManager = manager;
            autoStartMannequins = autoStart;
            this.startPitchDegrees = startPitchDegrees;
        }

        private void Awake()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (mannequinManager == null)
            {
                mannequinManager = FindAnyObjectByType<MannequinManager>();
            }
        }

        private void Start()
        {
            if (player != null)
            {
                player.TargetHit += OnTargetHit;
                player.SetAimPitchDegrees(startPitchDegrees);
                if (autoStartMannequins && mannequinManager != null)
                {
                    mannequinManager.StartWithTeam(player.GetTeam());
                }
            }
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.TargetHit -= OnTargetHit;
            }
        }

        private void OnTargetHit(bool headshot)
        {
            _lastHitCount++;
            _lastHitText = headshot ? $"hit #{_lastHitCount} (HEADSHOT)" : $"hit #{_lastHitCount}";
        }

        private void Update()
        {
            if (player == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                WeaponInventory inventory = player.Inventory;
                if (inventory != null)
                {
                    for (int i = 0; i < SlotKeys.Length && i < inventory.SlotCount; i++)
                    {
                        if (keyboard[SlotKeys[i]].wasPressedThisFrame)
                        {
                            inventory.EquipSlot(i);
                        }
                    }
                }

                if (keyboard.tKey.wasPressedThisFrame)
                {
                    ToggleTeam();
                }

                if (keyboard.rKey.wasPressedThisFrame)
                {
                    player.Respawn();
                }
            }

            if (_manualFiring && (!player.IsAlive() || !player.Weapons.IsFiring))
            {
                _manualFiring = false;
            }
        }

        private void OnGUI()
        {
            if (player == null)
            {
                return;
            }

            if (_labelStyle == null)
            {
                // Explicit colours: the copied GUI.skin label can be dark depending on the skin active on the first OnGUI frame.
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
                _labelStyle.normal.textColor = new Color(0.93f, 0.96f, 1f, 1f);
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, richText = true };
                _titleStyle.normal.textColor = new Color(1f, 0.93f, 0.72f, 1f);
            }

            WeaponInventory inventory = player.Inventory;
            PlayerWeaponController weapons = player.Weapons;
            WeaponSlot active = inventory != null ? inventory.ActiveSlot : null;

            GUILayout.BeginArea(new Rect(14f, 14f, 560f, 430f), GUI.skin.box);
            GUILayout.Label("QBLASTER — Module 4-5 Debug (Weapons · Targets · Pickups)", _titleStyle);
            GUILayout.Label("Move WASD · Jump Space · Look LMB drag · Fire F (editor) or button · 1-8 equip · T team · R respawn", _labelStyle);
            GUILayout.Space(6f);

            GUILayout.Label($"HP: {player.GetHealth()}/{Mathf.RoundToInt(player.MaxHealth)}   alive: {player.IsAlive()}   team: <b>{player.GetTeam()}</b>   respawn: {player.RespawnRemaining:0.0} s", _labelStyle);
            if (active != null)
            {
                string ammoText = active.Infinite ? "∞" : active.Ammo.ToString();
                GUILayout.Label($"weapon: <b>{active.Id.ToUpperInvariant()}</b> {active.Definition.displayName}   ammo: <b>{ammoText}</b>/{active.MaxAmmo}   owned: {active.Owned}", _labelStyle);
            }

            if (weapons != null)
            {
                GUILayout.Label($"cooldown: {weapons.FireCooldown:0.00}   delay: {weapons.FireDelay:0.00}   burst: {weapons.BurstRemaining} ({weapons.BurstTimer:0.00})   firing: {weapons.IsFiring}   queue: {weapons.FireQueued}", _labelStyle);
                GUILayout.Label($"fireWeight: {weapons.FireWeight:0.00}   poseWeight: {weapons.FirePoseWeight:0.00}   pending hits: {weapons.PendingHitCount}   shots: {weapons.TotalShotsFired}   sounds: {weapons.ShotSoundCount}", _labelStyle);
            }

            GUILayout.Label($"last target hit: {_lastHitText}", _labelStyle);
            if (mannequinManager != null)
            {
                string mannequinText = $"mannequins ({mannequinManager.PlayerTeam}): ";
                for (int i = 0; i < mannequinManager.Count; i++)
                {
                    var mannequin = mannequinManager.GetMannequin(i);
                    if (mannequin == null)
                    {
                        mannequinText += $"[{i}] -  ";
                    }
                    else if (mannequin.IsAlive)
                    {
                        mannequinText += $"[{i}] {mannequin.Team} {mannequin.Health}hp  ";
                    }
                    else
                    {
                        mannequinText += $"[{i}] dead {mannequinManager.GetRespawnRemaining(i):0.0}s  ";
                    }
                }

                GUILayout.Label(mannequinText, _labelStyle);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Slots (B A C D E F G H):", _labelStyle);
            GUILayout.BeginHorizontal();
            if (inventory != null)
            {
                for (int i = 0; i < inventory.SlotCount; i++)
                {
                    WeaponSlot slot = inventory.Slots[i];
                    bool previous = GUI.enabled;
                    GUI.enabled = slot.CanEquip;
                    string ammo = slot.Infinite ? "∞" : slot.Ammo.ToString();
                    string label = slot.Owned
                        ? $"{i + 1}:{slot.Id.ToUpperInvariant()} ({ammo})"
                        : $"{i + 1}:{slot.Id.ToUpperInvariant()} (-)";
                    if (GUILayout.Button(label))
                    {
                        inventory.EquipSlot(i);
                    }

                    GUI.enabled = previous;
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_manualFiring ? "Stop firing" : "Start firing"))
            {
                _manualFiring = !_manualFiring;
                if (_manualFiring)
                {
                    player.StartFiring();
                }
                else
                {
                    player.StopFiring();
                }
            }

            if (GUILayout.Button("Respawn (R)"))
            {
                player.Respawn();
            }

            if (GUILayout.Button("Team: " + player.GetTeam() + " (T)"))
            {
                ToggleTeam();
            }

            if (GUILayout.Button("Damage 25"))
            {
                player.TakeDamage(25, "debug");
            }

            if (GUILayout.Button("Die"))
            {
                player.TakeDamage(PlayerLifecycle.MaxHealth, "debug");
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void ToggleTeam()
        {
            string next = player.GetTeam() == PlayerTuning.TeamBlue ? PlayerTuning.TeamRed : PlayerTuning.TeamBlue;
            player.SetTeam(next);
            player.StopFiring();
            _manualFiring = false;
            if (mannequinManager != null)
            {
                mannequinManager.StartWithTeam(next);
            }
        }
    }
}
