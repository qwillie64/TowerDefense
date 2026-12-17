using System;
using System.Collections;
using System.Collections.Generic;
using CyberWizard.Data;
using CyberWizard.Gameplay.Enemies;
using UnityEngine;

namespace CyberWizard.Gameplay.Waves
{
    /// <summary>
    /// 依波次資料的開始時間（絕對時間）啟動波次並生成敵人；上一波未清除不會阻擋下一波。
    /// 所有波次都已生成且場上沒有敵人時觸發 AllWavesCompleted。
    /// 排程時鐘可由關卡流程（例如教學）暫停：<see cref="HoldClock"/> 期間時間不前進、不會開始新波次，
    /// 已開始的波次照常生成敵人。
    /// </summary>
    public sealed class WaveDirector : MonoBehaviour
    {
        private sealed class WaveRuntime
        {
            public readonly WaveDto Data;
            public bool Started;

            public WaveRuntime(WaveDto data)
            {
                Data = data;
            }
        }

        [SerializeField] private EnemySpawner enemySpawner;

        private readonly HashSet<EnemyAgent> _aliveEnemies = new HashSet<EnemyAgent>();
        private WaveRuntime[] _waves = Array.Empty<WaveRuntime>();
        private bool _running;
        private bool _stopped;
        private bool _completionReported;
        private bool _clockHeld;
        private int _startedWaveCount;
        private int _pendingSpawnCount;
        private int _spawnedCount;
        private float _elapsedTime;

        public event Action AllWavesCompleted;
        public event Action<EnemyAgent> EnemyDefeated;

        /// <summary>波次開始時觸發（各梯隊的第一隻敵人已在同一幀生成）。</summary>
        public event Action<WaveDto> WaveStarted;

        public float ElapsedTime => _elapsedTime;
        public int TotalWaveCount => _waves.Length;
        public int StartedWaveCount => _startedWaveCount;
        public int PendingSpawnCount => _pendingSpawnCount;
        public int SpawnedCount => _spawnedCount;
        public int AliveCount => _aliveEnemies.Count;
        public IEnumerable<EnemyAgent> AliveEnemies => _aliveEnemies;

        /// <summary>排程時鐘是否被暫停（<see cref="HoldClock"/>）。</summary>
        public bool IsClockHeld => _clockHeld;

        public float TimeUntilNextWave => TryGetUpcomingWave(out var wave)
            ? Mathf.Max(0f, wave.startTime - _elapsedTime)
            : 0f;

        /// <summary>
        /// 取得下一個尚未開始的波次（依開始時間排序）。排程被 StopSchedule 中止、
        /// 尚未初始化或所有波次都已開始時回傳 false。
        /// </summary>
        public bool TryGetUpcomingWave(out WaveDto wave)
        {
            wave = null;
            if (_stopped)
            {
                return false;
            }

            for (var index = 0; index < _waves.Length; index++)
            {
                if (!_waves[index].Started)
                {
                    wave = _waves[index].Data;
                    return true;
                }
            }

            return false;
        }

        public bool Initialize(LevelWaveScheduleDto schedule, out string error)
        {
            if (enemySpawner == null)
            {
                error = "WaveDirector 缺少 EnemySpawner。";
                return false;
            }

            if (schedule == null || schedule.waves == null || schedule.waves.Length == 0)
            {
                error = "WaveDirector 收到空的波次資料。";
                return false;
            }

            for (var waveIndex = 0; waveIndex < schedule.waves.Length; waveIndex++)
            {
                var entries = schedule.waves[waveIndex].enemies;
                for (var entryIndex = 0; entryIndex < entries.Length; entryIndex++)
                {
                    var entry = entries[entryIndex];
                    if (!enemySpawner.HasDefinition(entry.enemyTypeId))
                    {
                        error = $"波次 {schedule.waves[waveIndex].waveId} 使用未知敵人：{entry.enemyTypeId}。";
                        return false;
                    }

                    if (!enemySpawner.HasSpawnPoint(entry.spawnPointId))
                    {
                        error = $"波次 {schedule.waves[waveIndex].waveId} 使用未知出生點：{entry.spawnPointId}。";
                        return false;
                    }

                    if (!enemySpawner.HasPath(entry.pathId))
                    {
                        error = $"波次 {schedule.waves[waveIndex].waveId} 使用未知道路：{entry.pathId}。";
                        return false;
                    }
                }
            }

            _waves = new WaveRuntime[schedule.waves.Length];
            for (var index = 0; index < schedule.waves.Length; index++)
            {
                _waves[index] = new WaveRuntime(schedule.waves[index]);
            }

            Array.Sort(_waves, (left, right) => left.Data.startTime.CompareTo(right.Data.startTime));
            _running = false;
            _stopped = false;
            _completionReported = false;
            _startedWaveCount = 0;
            _pendingSpawnCount = 0;
            _spawnedCount = 0;
            _elapsedTime = 0f;
            error = string.Empty;
            return true;
        }

        public void StartSchedule()
        {
            _elapsedTime = 0f;
            _startedWaveCount = 0;
            _pendingSpawnCount = 0;
            _spawnedCount = 0;
            _completionReported = false;
            _clockHeld = false;
            _running = true;
            _stopped = false;
        }

        /// <summary>暫停排程時鐘：時間不前進、不開始新波次；已開始的波次照常生成，勝利判定不受影響。</summary>
        public void HoldClock()
        {
            _clockHeld = true;
        }

        /// <summary>恢復排程時鐘。</summary>
        public void ReleaseClock()
        {
            _clockHeld = false;
        }

        /// <summary>
        /// 把時鐘往前調，讓下一個尚未開始的波次在 secondsUntilStart 秒後開始。
        /// 只會往前調、不會倒退：距離下一波已經少於 secondsUntilStart 時不變。
        /// </summary>
        public void AdvanceClockToNextWave(float secondsUntilStart)
        {
            if (TryGetUpcomingWave(out var wave))
            {
                _elapsedTime = Mathf.Max(_elapsedTime, wave.startTime - Mathf.Max(0f, secondsUntilStart));
            }
        }

        /// <summary>
        /// 立即停止排程：不再開始新波次，也中止尚未生成完的梯隊。已生成的敵人不受影響。
        /// </summary>
        public void StopSchedule()
        {
            _running = false;
            _stopped = true;
            StopAllCoroutines();
            Debug.Log($"[WaveDirector] ScheduleStopped time={_elapsedTime:0.00}", this);
        }

        /// <summary>指定波次是否已開始（含 Debug 略過的波次）。</summary>
        /// <summary>所有波次都已生成且清除（已觸發 AllWavesCompleted）。</summary>
        public bool IsScheduleComplete => _completionReported;

        /// <summary>擊倒指定波次所有敵人可獲得的能量總和；找不到波次時為 0。</summary>
        public int GetWaveRewardTotal(string waveId)
        {
            var total = 0;
            foreach (var wave in _waves)
            {
                if (wave.Data.waveId != waveId)
                {
                    continue;
                }

                foreach (var entry in wave.Data.enemies)
                {
                    total += enemySpawner.GetReward(entry.enemyTypeId) * Mathf.Max(0, entry.count);
                }
            }

            return total;
        }

        public bool IsWaveStarted(string waveId)
        {
            foreach (var wave in _waves)
            {
                if (wave.Data.waveId == waveId)
                {
                    return wave.Started;
                }
            }

            return false;
        }

        /// <summary>
        /// Debug 跳躍用：把指定波次標記為已開始但不生成敵人（不觸發 WaveStarted）。已開始的波次不變。
        /// </summary>
        public void DebugSkipWave(string waveId)
        {
            foreach (var wave in _waves)
            {
                if (!wave.Started && wave.Data.waveId == waveId)
                {
                    wave.Started = true;
                    _startedWaveCount++;
                    Debug.Log($"[WaveDirector] Debug 略過波次 {waveId}", this);
                    return;
                }
            }
        }

        /// <summary>
        /// Debug 跳躍用：中止尚未生成完的梯隊，並移除場上所有敵人（不給擊殺獎勵）。
        /// </summary>
        public void DebugClearField()
        {
            StopAllCoroutines();
            _pendingSpawnCount = 0;
            var enemies = new List<EnemyAgent>(_aliveEnemies);
            _aliveEnemies.Clear();
            foreach (var enemy in enemies)
            {
                if (enemy != null)
                {
                    enemy.Exited -= HandleEnemyExited;
                    enemy.Killed -= HandleEnemyKilled;
                    Destroy(enemy.gameObject);
                }
            }
        }

        private void Update()
        {
            if (!_running)
            {
                return;
            }

            if (!_clockHeld)
            {
                _elapsedTime += Time.deltaTime;
            }

            for (var index = 0; index < _waves.Length; index++)
            {
                var wave = _waves[index];
                // 每次都檢查暫停：WaveStarted 的處理者可能在同一幀暫停時鐘，避免同時間的下一波也跟著開始。
                if (!wave.Started && !_clockHeld && _elapsedTime >= wave.Data.startTime)
                {
                    BeginWave(wave);
                }
            }

            TryCompleteSchedule();
        }

        private void BeginWave(WaveRuntime wave)
        {
            wave.Started = true;
            _startedWaveCount++;
            Debug.Log($"[WaveDirector] WaveStarted id={wave.Data.waveId} time={_elapsedTime:0.00}", this);

            var entries = wave.Data.enemies;
            for (var index = 0; index < entries.Length; index++)
            {
                _pendingSpawnCount += entries[index].count;
                StartCoroutine(SpawnEntry(wave.Data.waveId, entries[index]));
            }

            WaveStarted?.Invoke(wave.Data);
        }

        private IEnumerator SpawnEntry(string waveId, EnemySpawnDto entry)
        {
            for (var index = 0; index < entry.count; index++)
            {
                var enemy = enemySpawner.Spawn(
                    entry.enemyTypeId,
                    waveId,
                    entry.spawnPointId,
                    entry.pathId,
                    entry.objective);
                _pendingSpawnCount--;
                if (enemy != null)
                {
                    _spawnedCount++;
                    _aliveEnemies.Add(enemy);
                    enemy.Exited += HandleEnemyExited;
                    enemy.Killed += HandleEnemyKilled;
                }

                if (index < entry.count - 1 && entry.spawnInterval > 0f)
                {
                    yield return new WaitForSeconds(entry.spawnInterval);
                }
            }

            TryCompleteSchedule();
        }

        private void HandleEnemyExited(EnemyAgent enemy)
        {
            if (enemy != null)
            {
                enemy.Exited -= HandleEnemyExited;
                enemy.Killed -= HandleEnemyKilled;
                _aliveEnemies.Remove(enemy);
            }

            TryCompleteSchedule();
        }

        private void HandleEnemyKilled(EnemyAgent enemy)
        {
            if (enemy != null)
            {
                EnemyDefeated?.Invoke(enemy);
            }
        }

        private void TryCompleteSchedule()
        {
            if (!_running || _completionReported)
            {
                return;
            }

            if (_startedWaveCount < _waves.Length || _pendingSpawnCount > 0 || _aliveEnemies.Count > 0)
            {
                return;
            }

            _completionReported = true;
            _running = false;
            Debug.Log($"[WaveDirector] AllWavesCompleted spawned={_spawnedCount} time={_elapsedTime:0.00}", this);
            AllWavesCompleted?.Invoke();
        }

        private void OnDestroy()
        {
            foreach (var enemy in _aliveEnemies)
            {
                if (enemy != null)
                {
                    enemy.Exited -= HandleEnemyExited;
                    enemy.Killed -= HandleEnemyKilled;
                }
            }
        }
    }
}
