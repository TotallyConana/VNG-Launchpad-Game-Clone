using System;
using AudioSystem;
using UnityEngine;
using UnityEngine.Events;

namespace ArrowEscape
{
    /// <summary>
    /// Adds a new random arrow to the board every <see cref="interval"/> seconds while the level is being played.
    /// Put it in the scenes that should have it (e.g. Level 5) and leave it out everywhere else.
    ///
    /// Each new arrow goes through the same placer and solvability scan as the level tools: it fits in empty
    /// cells, follows every placement rule, is between <see cref="minLength"/> and <see cref="maxLength"/> cells
    /// long, and is only placed if the board can still be cleared afterwards.
    ///
    /// When no such arrow fits (not enough empty space, or every spot would make the board unsolvable), the spawn
    /// is put on hold and retried until one fits; the next countdown starts only after it spawns. Nothing spawns
    /// while an arrow is flying out, or once the board has been cleared, so clearing every arrow (spawned ones
    /// included) still wins the level.
    /// </summary>
    public class ArrowSpawner : MonoBehaviour
    {
        public ArrowGameController controller;

        [Header("Timing")]
        [Tooltip("Seconds between spawns (counted while playing; the countdown restarts after each spawn).")]
        [Min(0.5f)] public float interval = 8f;
        [Tooltip("While a spawn is on hold, how often to check for space again (seconds).")]
        [Min(0.05f)] public float retryInterval = 0.25f;

        [Header("Arrow")]
        [Tooltip("Shortest arrow that may spawn (at least 2).")]
        [Min(2)] public int minLength = 2;
        [Tooltip("Longest arrow that may spawn. Each spawn aims for a random length up to this, shorter when space is tight.")]
        [Min(2)] public int maxLength = 8;
        [Tooltip("Seconds a new arrow takes to fade in. 0 = appears at once.")]
        [Min(0f)] public float fadeInDuration = 0.3f;

        [Header("Sound")]
        [Tooltip("Played at the new arrow's tip each time one spawns. Leave the clip empty for silence.")]
        public SoundData spawnSound = new SoundData();

        [Header("Randomness")]
        [Tooltip("0 = different every play.")]
        public int seed = 0;
        [Tooltip("Spot/length combinations to try per check before deciding nothing fits right now.")]
        [Min(1)] public int attemptsPerCheck = 64;

        [Header("Events")]
        public UnityEvent onSpawnHeld;      // the countdown finished but no arrow fits yet
        public UnityEvent onSpawned;

        /// <summary>Seconds until the next spawn is due (0 while on hold).</summary>
        public float TimeUntilSpawn => Mathf.Max(0f, interval - _elapsed);
        /// <summary>True while a due spawn is waiting for room on the board.</summary>
        public bool OnHold { get; private set; }
        public int SpawnedThisLevel { get; private set; }

        public event Action<int> Spawned;   // arrow id

        float _elapsed, _retry;
        bool _warnedNoSoundManager;
        System.Random _rng;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
            _rng = seed != 0 ? new System.Random(seed) : new System.Random(Environment.TickCount);
        }

        void OnEnable() { if (controller != null) controller.LevelStarted += OnLevelStarted; }
        void OnDisable() { if (controller != null) controller.LevelStarted -= OnLevelStarted; }

        void OnLevelStarted(int _) => ResetCountdown();

        /// <summary>Restarts the countdown and clears any held spawn.</summary>
        public void ResetCountdown()
        {
            _elapsed = 0f;
            _retry = 0f;
            OnHold = false;
            SpawnedThisLevel = 0;
        }

        void OnValidate()
        {
            if (maxLength < minLength) maxLength = minLength;
        }

        void Update()
        {
            if (controller == null || controller.board == null || controller.board.Grid == null) return;
            if (controller.State != ArrowGameController.GameState.Playing) return;

            if (!OnHold)
            {
                _elapsed += Time.deltaTime;
                if (_elapsed < interval) return;
                if (TrySpawn()) return;
                OnHold = true;
                _retry = retryInterval;
                onSpawnHeld?.Invoke();
                return;
            }

            _retry -= Time.deltaTime;
            if (_retry > 0f) return;
            _retry = retryInterval;
            TrySpawn();
        }

        /// <summary>Tries to place an arrow right now. On success the countdown restarts.</summary>
        public bool TrySpawn()
        {
            if (controller.AnyArrowMoving) return false;
            if (!controller.TrySpawnArrow(minLength, maxLength, _rng, attemptsPerCheck, fadeInDuration, out int id)) return false;
            _elapsed = 0f;
            OnHold = false;
            SpawnedThisLevel++;
            var board = controller.board;
            PlaySound(board.CellToWorld(board.Grid.GetHead(id)));
            Spawned?.Invoke(id);
            onSpawned?.Invoke();
            return true;
        }

        void PlaySound(Vector3 position)
        {
            if (spawnSound == null || spawnSound.clip == null) return;
            var manager = SoundManager.Instance;
            if (manager == null)
            {
                if (!_warnedNoSoundManager) Debug.LogWarning("[ArrowSpawner] No SoundManager in the scene; the spawn sound is skipped.", this);
                _warnedNoSoundManager = true;
                return;
            }
            manager.CreateSound().WithSoundData(spawnSound).WithPosition(position).Play();
        }
    }
}
