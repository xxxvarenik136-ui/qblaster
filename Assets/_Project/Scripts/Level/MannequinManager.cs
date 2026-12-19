using System.Collections.Generic;
using QBLASTER.Combat;
using UnityEngine;

namespace QBLASTER.Level
{
    /// <summary>
    /// Spawns three team mannequins and respawns each one 10 seconds after death
    /// (Migration.md 5.3, Godot mannequin_manager.gd). Index 1 (center) is on the player's team,
    /// indices 0 and 2 are the opposite team. Spawn points are converted to Unity coordinates:
    /// Unity = (g.x, g.y, -g.z) of the Godot (-3,0,-1.5), (0,0,-2.5), (3,0,-1.5).
    /// </summary>
    public sealed class MannequinManager : MonoBehaviour
    {
        public const float RespawnTime = 10f;
        public const string TeamBlue = "blue";
        public const string TeamRed = "red";

        public static readonly Vector3[] DefaultSpawnPoints =
        {
            new Vector3(-3f, 0f, 1.5f),
            new Vector3(0f, 0f, 2.5f),
            new Vector3(3f, 0f, 1.5f),
        };

        [SerializeField] private GameObject teamBluePrefab;
        [SerializeField] private GameObject teamRedPrefab;
        [SerializeField] private Vector3[] spawnPoints = DefaultSpawnPoints;

        private readonly List<Mannequin> _mannequins = new List<Mannequin>();
        private readonly List<float> _respawnRemaining = new List<float>();
        private readonly List<bool> _respawnQueued = new List<bool>();

        public string PlayerTeam { get; private set; } = string.Empty;
        public IReadOnlyList<Mannequin> ActiveMannequins => _mannequins;
        public int Count => _mannequins.Count;
        public GameObject TeamBluePrefab => teamBluePrefab;
        public GameObject TeamRedPrefab => teamRedPrefab;

        public void Configure(GameObject bluePrefab, GameObject redPrefab, Vector3[] points = null)
        {
            teamBluePrefab = bluePrefab;
            teamRedPrefab = redPrefab;
            if (points != null && points.Length > 0)
            {
                spawnPoints = points;
            }
        }

        private Vector3 SpawnPointAt(int index)
        {
            if (spawnPoints != null && index >= 0 && index < spawnPoints.Length)
            {
                return spawnPoints[index];
            }

            return DefaultSpawnPoints[Mathf.Clamp(index, 0, DefaultSpawnPoints.Length - 1)];
        }

        private int SlotCount => spawnPoints != null && spawnPoints.Length > 0 ? spawnPoints.Length : DefaultSpawnPoints.Length;

        public void StartWithTeam(string team)
        {
            if (team != TeamBlue && team != TeamRed)
            {
                return;
            }

            PlayerTeam = team;
            ClearMannequins();
            int count = SlotCount;
            for (int i = 0; i < count; i++)
            {
                _mannequins.Add(null);
                _respawnRemaining.Add(0f);
                _respawnQueued.Add(false);
            }

            for (int i = 0; i < count; i++)
            {
                Spawn(i);
            }
        }

        private string TeamForSlot(int index)
        {
            if (index == 1)
            {
                return PlayerTeam;
            }

            return PlayerTeam == TeamBlue ? TeamRed : TeamBlue;
        }

        private void Spawn(int index)
        {
            string slotTeam = TeamForSlot(index);
            GameObject prefab = slotTeam == TeamBlue ? teamBluePrefab : teamRedPrefab;
            if (prefab == null)
            {
                Debug.LogError($"[MannequinManager] Missing prefab for team '{slotTeam}'.");
                return;
            }

            GameObject instance = Instantiate(prefab, transform.position + SpawnPointAt(index), Quaternion.identity, transform);
            instance.name = $"Mannequin_{slotTeam}_{index}";
            Mannequin mannequin = instance.GetComponent<Mannequin>();
            if (mannequin == null)
            {
                Debug.LogError("[MannequinManager] Mannequin prefab has no Mannequin component.");
                return;
            }

            mannequin.SetTeam(slotTeam);
            int captured = index;
            mannequin.Died += () => OnMannequinDied(captured);
            _mannequins[index] = mannequin;
            _respawnQueued[index] = false;
            _respawnRemaining[index] = 0f;
        }

        private void OnMannequinDied(int index)
        {
            if (index < 0 || index >= _respawnQueued.Count || _respawnQueued[index])
            {
                return;
            }

            _respawnQueued[index] = true;
            _respawnRemaining[index] = RespawnTime;
        }

        private void Update()
        {
            if (PlayerTeam == string.Empty)
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < _respawnQueued.Count; i++)
            {
                if (!_respawnQueued[i])
                {
                    continue;
                }

                _respawnRemaining[i] = Mathf.Max(_respawnRemaining[i] - dt, 0f);
                if (_respawnRemaining[i] <= 0f)
                {
                    Respawn(i);
                }
            }
        }

        private void Respawn(int index)
        {
            _respawnQueued[index] = false;
            _respawnRemaining[index] = 0f;
            Mannequin old = _mannequins[index];
            if (old != null)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }

            Spawn(index);
        }

        private void ClearMannequins()
        {
            for (int i = 0; i < _mannequins.Count; i++)
            {
                if (_mannequins[i] != null)
                {
                    _mannequins[i].gameObject.SetActive(false);
                    Destroy(_mannequins[i].gameObject);
                }
            }

            _mannequins.Clear();
            _respawnRemaining.Clear();
            _respawnQueued.Clear();
        }

        public Mannequin GetMannequin(int index)
        {
            return index >= 0 && index < _mannequins.Count ? _mannequins[index] : null;
        }

        public bool IsRespawnQueued(int index)
        {
            return index >= 0 && index < _respawnQueued.Count && _respawnQueued[index];
        }

        public float GetRespawnRemaining(int index)
        {
            return index >= 0 && index < _respawnRemaining.Count ? _respawnRemaining[index] : 0f;
        }
    }
}
