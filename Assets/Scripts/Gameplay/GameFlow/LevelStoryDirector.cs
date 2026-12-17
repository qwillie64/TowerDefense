using System;
using System.Collections;
using CyberWizard.Core;
using CyberWizard.Data;
using CyberWizard.Gameplay.Items;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Gameplay.Towers;
using CyberWizard.Gameplay.Waves;
using CyberWizard.Infrastructure;
using CyberWizard.Presentation;
using UnityEngine;

namespace CyberWizard.Gameplay.GameFlow
{
    /// <summary>
    /// 關卡劇情流程：讀取 StreamingAssets 的劇情 JSON（<see cref="LevelStoryDto"/>），在關卡正式開始（GateDefenseFlow 進入 Wave）後
    /// 依 sequence 依序執行：
    /// - dialogue：blocking 對話停用玩家操作、空白鍵換句、播完才往下（每按一下換一句，不能跳過）；
    ///   radio 通訊自動換句、不停用操作、不等待。
    /// - quest：顯示任務提示與指引（黃線、外框），直到完成條件成立。
    /// - wave：恢復波次排程並把該波調到 countdown 秒內開始；waitUntilCleared 時，該波開始後暫停排程直到清除；
    ///   holdSchedule 時，該波開始後暫停排程但不等待清除（下一波等劇情再次要求）。
    /// - unlock：開放塔的修復、蒸汽閥的開啟、建塔（TowerBuilder）或寶石鑲嵌（TowerUpgradeInteractor）。toast：短暫顯示系統提示。
    /// - reward：獲得能量與物品（物品 id 由 itemCatalog 對照）。
    /// - build_phase：任務提示條顯示建造階段與剩餘秒數，時間到才往下（排程維持暫停）。
    /// 劇情開始時先暫停波次排程，所以「完成後才往下」由 sequence 的順序決定。勝利後播放 victoryDialogueId 的對話，
    /// 播完前 <see cref="IsBlockingResult"/> 為 true（結算面板等待）。
    /// JSON 中的物件 id 由 <see cref="bindings"/> 對應到場景物件；鎖定以 FixedTowerCombat.RepairLocked、SteamVent.OpenLocked 實作。
    /// 讀取失敗時記錄錯誤並恢復排程，關卡照常進行（沒有劇情與鎖定）。
    /// <see cref="SkipStory"/> 為 true 時（自動化測試用）整個劇情不執行。
    /// Debug 模式可用 <see cref="DebugJumpTo"/> 往後跳到任一步驟（見該方法說明）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelStoryDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class TargetBinding
        {
            [Tooltip("劇情 JSON 中使用的 id，例如 tower_09。")] public string id;
            public Transform target;
        }

        /// <summary>跳過劇情（自動化測試使用）。</summary>
        public static bool SkipStory { get; set; }

        [SerializeField, Tooltip("StreamingAssets 底下的劇情 JSON 路徑。")]
        private string storyRelativePath = "Levels/level1_rust_alley_story.json";

        [SerializeField] private GateDefenseFlow flow;
        [SerializeField] private WaveDirector waveDirector;
        [SerializeField, Tooltip("blocking 對話期間停用操作。")] private PrototypePlayerController player;
        [SerializeField] private StoryDialogueBox dialogueBox;
        [SerializeField] private MissionBanner missionBanner;
        [SerializeField, Tooltip("任務目標的指引線與外框。")] private MissionTargetGuide missionGuide;
        [SerializeField] private SystemToast toast;
        [SerializeField, Tooltip("提供「裝填鉚釘」事件與玩家身上的鉚釘。")] private TowerUpgradeInteractor towerInteractor;
        [SerializeField, Tooltip("reward 步驟的能量放入這裡。")] private ResourceWallet wallet;
        [SerializeField, Tooltip("reward 步驟的物品放入這裡。")] private PlayerInventory inventory;
        [SerializeField, Tooltip("reward 步驟可使用的物品（以 ItemDefinition.ItemId 對照）。")]
        private ItemDefinition[] itemCatalog = Array.Empty<ItemDefinition>();

        [SerializeField, Tooltip("劇情 JSON 中的物件 id 與場景物件的對照。")]
        private TargetBinding[] bindings = Array.Empty<TargetBinding>();

        [Header("預設值（JSON 未指定時使用，暫定值）")]
        [SerializeField, Min(0.5f), Tooltip("radio 通訊每句顯示秒數。")] private float defaultRadioLineSeconds = 4f;
        [SerializeField, Min(0.5f), Tooltip("系統提示顯示秒數。")] private float defaultToastSeconds = 4f;
        [SerializeField, Min(0f), Tooltip("勝利後等待幾秒（真實時間）才播放結尾對話，讓天亮效果先出現。")]
        private float victoryDialogueDelay = 2f;

        private bool _subscribed;
        private bool _loadFinished;
        private bool _started;
        private bool _blockingDialogue;
        private bool _dialogueFinished;
        private bool _outroPending;
        private string _waitingWaveId;
        private bool _holdWaitingWave;
        private bool _waitingWaveStarted;
        private int _ammoLoadsDuringQuest;
        private Coroutine _sequence;

        /// <summary>讀取完成的劇情；尚未讀取或讀取失敗時為 null。</summary>
        public LevelStoryDto Story { get; private set; }

        /// <summary>目前執行到 sequence 的第幾步（0 起算）；尚未開始為 -1。</summary>
        public int CurrentStepIndex { get; private set; } = -1;

        public StoryStepDto CurrentStep =>
            Story != null && CurrentStepIndex >= 0 && CurrentStepIndex < Story.sequence.Length ? Story.sequence[CurrentStepIndex] : null;

        /// <summary>目前進行中的任務；沒有時為 null。</summary>
        public StoryQuestDto ActiveQuest { get; private set; }

        /// <summary>建造階段剩餘秒數；不在建造階段時為 0。</summary>
        public float BuildPhaseRemaining { get; private set; }

        /// <summary>sequence 全部執行完畢。</summary>
        public bool IsSequenceFinished { get; private set; }

        /// <summary>勝利後的結尾對話尚未播完（結算面板等待）。</summary>
        public bool IsBlockingResult => _outroPending;

        /// <summary>步驟改變時觸發（參數為步驟索引）。</summary>
        public event Action<int> StepChanged;

        private void Awake()
        {
            if (SkipStory)
            {
                enabled = false;
                return;
            }

            if (flow == null || waveDirector == null || player == null || dialogueBox == null || missionBanner == null ||
                missionGuide == null || toast == null || towerInteractor == null)
            {
                Debug.LogError($"{name} 的劇情流程缺少參考，劇情不會執行。", this);
                enabled = false;
                return;
            }

            flow.PhaseChanged += HandlePhaseChanged;
            waveDirector.WaveStarted += HandleWaveStarted;
            towerInteractor.AmmoLoadAttempted += HandleAmmoLoaded;
            dialogueBox.Finished += HandleDialogueFinished;
            _subscribed = true;
        }

        private IEnumerator Start()
        {
            if (!_subscribed)
            {
                yield break;
            }

            string json = null;
            var error = string.Empty;
            // 本地讀檔在第一次 MoveNext() 就完成；WebGL 才會等待網路請求。
            var loading = StreamingAssetsText.Load(storyRelativePath, (text, loadError) =>
            {
                json = text;
                error = loadError;
            });
            while (loading.MoveNext())
            {
                yield return loading.Current;
            }

            if (json != null && LevelStoryParser.TryParse(json, out var story, out error))
            {
                Story = story;
                SetLocked(story.initiallyLocked, true);
            }
            else
            {
                Debug.LogError($"[LevelStoryDirector] 無法讀取劇情 {storyRelativePath}：{error}。關卡將不含劇情。", this);
            }

            _loadFinished = true;
            if (flow.CurrentPhase == GamePhase.Wave)
            {
                BeginStory();
            }
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            if (flow != null)
            {
                flow.PhaseChanged -= HandlePhaseChanged;
            }

            if (waveDirector != null)
            {
                waveDirector.WaveStarted -= HandleWaveStarted;
            }

            if (towerInteractor != null)
            {
                towerInteractor.AmmoLoadAttempted -= HandleAmmoLoaded;
            }

            if (dialogueBox != null)
            {
                dialogueBox.Finished -= HandleDialogueFinished;
            }
        }

        private void Update()
        {
            // 暫停面板恢復時會重新啟用玩家操作；blocking 對話還在播放就保持停用。
            if (_blockingDialogue)
            {
                player.InputEnabled = false;
            }
        }

        /// <summary>劇情 id 對應的場景物件；沒有對照時回傳 null。</summary>
        public Transform ResolveTarget(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (var binding in bindings)
            {
                if (binding != null && binding.id == id)
                {
                    return binding.target;
                }
            }

            return null;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.Wave:
                    // 先暫停排程：劇情決定第一波何時開始（劇情 JSON 還在讀取時也一樣）。
                    if (!_started)
                    {
                        waveDirector.HoldClock();
                        if (_loadFinished)
                        {
                            BeginStory();
                        }
                    }

                    break;
                case GamePhase.Ended:
                    // 勝利與最後一個任務（例如任務 4「抵禦剩餘敵軍」）的完成發生在同一幀：視為劇情已走完。
                    if (Story != null && ActiveQuest != null && CurrentStepIndex == Story.sequence.Length - 1 && IsQuestComplete(ActiveQuest))
                    {
                        IsSequenceFinished = true;
                    }

                    StopSequence();
                    if (Story != null && !string.IsNullOrEmpty(Story.victoryDialogueId))
                    {
                        _outroPending = true;
                        StartCoroutine(PlayVictoryDialogue(Story.FindDialogue(Story.victoryDialogueId)));
                    }

                    break;
                case GamePhase.Defeat:
                case GamePhase.Failed:
                    StopSequence();
                    break;
            }
        }

        private void BeginStory()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            if (Story == null)
            {
                waveDirector.ReleaseClock();
                return;
            }

            _sequence = StartCoroutine(RunSequence());
        }

        /// <summary>劇情 sequence 中所有 quest 步驟的索引（Debug 跳躍按鈕使用）；尚未讀取劇情時為空。</summary>
        public int[] QuestStepIndices
        {
            get
            {
                if (Story == null)
                {
                    return Array.Empty<int>();
                }

                var indices = new System.Collections.Generic.List<int>();
                for (var index = 0; index < Story.sequence.Length; index++)
                {
                    if (Story.sequence[index].type == StoryStepDto.Quest)
                    {
                        indices.Add(index);
                    }
                }

                return indices.ToArray();
            }
        }

        /// <summary>
        /// Debug 跳到 questStepIndex 所指任務時實際落腳的步驟：任務設定 beginsAfter 時為該任務步驟的下一步，否則為任務步驟本身。
        /// </summary>
        public int GetDebugJumpIndex(int questStepIndex)
        {
            var quest = Story?.FindQuest(Story.sequence[questStepIndex].id);
            if (quest == null || string.IsNullOrEmpty(quest.beginsAfter))
            {
                return questStepIndex;
            }

            for (var index = 0; index < Story.sequence.Length; index++)
            {
                var step = Story.sequence[index];
                if (step.type == StoryStepDto.Quest && step.id == quest.beginsAfter)
                {
                    return index + 1;
                }
            }

            Debug.LogError($"[LevelStoryDirector] 任務 {quest.id} 的 beginsAfter {quest.beginsAfter} 不在 sequence 中，改從任務步驟開始。", this);
            return questStepIndex;
        }

        /// <summary>目前能否 Debug 跳到指定步驟：劇情進行中、關卡仍在波次階段，且只能往後跳。</summary>
        public bool CanDebugJumpTo(int stepIndex) =>
            _started && Story != null && !IsSequenceFinished && flow.CurrentPhase == GamePhase.Wave &&
            stepIndex > CurrentStepIndex && stepIndex < Story.sequence.Length;

        /// <summary>
        /// Debug 用：從目前步驟直接跳到 stepIndex（只能往後跳），然後從該步驟繼續執行劇情。
        /// 中間的步驟不播放，但保留其結果：
        /// - unlock、reward 直接套用；quest 的結果直接成立（repair_tower 修好目標塔）；dialogue、toast、build_phase 略過。
        /// - 目標之前最近的 wave 步驟若不等待清除（例如巨獸波），該波是目標任務的戰場：尚未開始就立即開始（倒數 0），
        ///   已經開始就保留場上敵人。其餘中間的波次標記為已開始但不生成敵人，並清除場上敵人。
        ///   但跳過了「擊倒巨獸」任務時，巨獸波視為已結束，一併清除。
        /// - 能量設為「目標之前能從敵軍獲得的能量總和」：目標之前所有波次（不含仍在進行的戰場波次）的擊殺能量，
        ///   加上目標之前 reward 步驟的能量（擊倒巨獸的獎勵）。不含初始能量，也不扣除已花費的能量。
        /// 回傳是否已跳躍。
        /// </summary>
        public bool DebugJumpTo(int stepIndex)
        {
            if (!CanDebugJumpTo(stepIndex))
            {
                return false;
            }

            if (_sequence != null)
            {
                StopCoroutine(_sequence);
                _sequence = null;
            }

            var from = Mathf.Max(0, CurrentStepIndex);
            var liveWaveIndex = -1;
            for (var index = stepIndex - 1; index >= 0; index--)
            {
                var step = Story.sequence[index];
                if (step.type == StoryStepDto.Wave)
                {
                    liveWaveIndex = step.waitUntilCleared ? -1 : index;
                    break;
                }
            }

            for (var index = Mathf.Max(0, liveWaveIndex); liveWaveIndex >= 0 && index < stepIndex; index++)
            {
                var step = Story.sequence[index];
                if (step.type == StoryStepDto.Quest && Story.FindQuest(step.id)?.completion == StoryQuestDto.DefeatBoss)
                {
                    liveWaveIndex = -1;
                }
            }

            var liveWaveRunning = liveWaveIndex >= 0 && waveDirector.IsWaveStarted(Story.sequence[liveWaveIndex].id);
            if (!liveWaveRunning)
            {
                waveDirector.DebugClearField();
            }

            _blockingDialogue = false;
            _waitingWaveId = null;
            ActiveQuest = null;
            BuildPhaseRemaining = 0f;
            dialogueBox.Close();
            missionBanner.Hide();
            missionGuide.Clear();
            waveDirector.HoldClock();

            for (var index = from; index < stepIndex; index++)
            {
                var step = Story.sequence[index];
                switch (step.type)
                {
                    case StoryStepDto.Unlock:
                        SetLocked(step.targets, false);
                        break;
                    case StoryStepDto.Reward:
                        GrantReward(step, false);
                        break;
                    case StoryStepDto.Quest:
                        ApplyQuestResult(Story.FindQuest(step.id));
                        break;
                    case StoryStepDto.Wave:
                        if (index != liveWaveIndex)
                        {
                            waveDirector.DebugSkipWave(step.id);
                        }

                        break;
                }
            }

            if (wallet != null)
            {
                wallet.DebugSetBalance(GetDebugEnergyBefore(stepIndex, liveWaveIndex));
            }

            player.InputEnabled = true;
            Debug.Log($"[LevelStoryDirector] Debug 跳到步驟 {stepIndex}（{Story.sequence[stepIndex].type} {Story.sequence[stepIndex].id}）", this);
            _sequence = StartCoroutine(RunDebugJump(liveWaveRunning ? -1 : liveWaveIndex, stepIndex));
            return true;
        }

        /// <summary>步驟 stepIndex 之前能從敵軍獲得的能量：波次擊殺能量（不含 excludedWaveIndex）加上 reward 步驟的能量。</summary>
        public int GetDebugEnergyBefore(int stepIndex, int excludedWaveIndex = -1)
        {
            var total = 0;
            for (var index = 0; index < stepIndex && index < Story.sequence.Length; index++)
            {
                var step = Story.sequence[index];
                if (step.type == StoryStepDto.Wave && index != excludedWaveIndex)
                {
                    total += waveDirector.GetWaveRewardTotal(step.id);
                }
                else if (step.type == StoryStepDto.Reward)
                {
                    total += Mathf.Max(0, step.energy);
                }
            }

            return total;
        }

        private IEnumerator RunDebugJump(int liveWaveIndex, int stepIndex)
        {
            if (liveWaveIndex >= 0)
            {
                CurrentStepIndex = liveWaveIndex;
                StepChanged?.Invoke(liveWaveIndex);
                yield return RunWave(Story.sequence[liveWaveIndex], 0f);
            }

            yield return RunSequence(stepIndex);
        }

        /// <summary>Debug 跳過任務時直接讓任務結果成立。</summary>
        private void ApplyQuestResult(StoryQuestDto quest)
        {
            if (quest == null || quest.completion != StoryQuestDto.RepairTower)
            {
                return;
            }

            var target = ResolveTarget(quest.target);
            if (target != null && target.TryGetComponent<FixedTowerCombat>(out var tower))
            {
                tower.Repair();
            }
        }

        private IEnumerator RunSequence(int startIndex = 0)
        {
            for (var index = startIndex; index < Story.sequence.Length; index++)
            {
                CurrentStepIndex = index;
                StepChanged?.Invoke(index);
                var step = Story.sequence[index];
                switch (step.type)
                {
                    case StoryStepDto.Dialogue:
                        var dialogue = Story.FindDialogue(step.id);
                        if (dialogue.IsRadio)
                        {
                            PlayRadio(dialogue);
                        }
                        else
                        {
                            yield return PlayBlocking(dialogue);
                        }

                        break;
                    case StoryStepDto.Quest:
                        yield return RunQuest(Story.FindQuest(step.id));
                        break;
                    case StoryStepDto.Wave:
                        yield return RunWave(step);
                        break;
                    case StoryStepDto.Unlock:
                        SetLocked(step.targets, false);
                        break;
                    case StoryStepDto.Toast:
                        toast.Show(step.text, step.seconds > 0f ? step.seconds : defaultToastSeconds);
                        break;
                    case StoryStepDto.Reward:
                        GrantReward(step);
                        break;
                    case StoryStepDto.BuildPhase:
                        yield return RunBuildPhase(step);
                        break;
                }
            }

            IsSequenceFinished = true;
            _sequence = null;
        }

        private IEnumerator PlayBlocking(StoryDialogueDto dialogue)
        {
            _blockingDialogue = true;
            _dialogueFinished = false;
            player.InputEnabled = false;
            dialogueBox.Play(dialogue.lines);
            while (!_dialogueFinished)
            {
                yield return null;
            }

            _blockingDialogue = false;

            // 放開空白鍵後才恢復操作：最後一次換句的空白鍵（按住即連續跳躍）不應觸發跳躍。
            while (GameInput.JumpHeld)
            {
                yield return null;
            }

            if (flow.CurrentPhase == GamePhase.Wave)
            {
                player.InputEnabled = true;
            }
        }

        private void PlayRadio(StoryDialogueDto dialogue)
        {
            dialogueBox.Play(dialogue.lines, dialogue.lineSeconds > 0f ? dialogue.lineSeconds : defaultRadioLineSeconds);
        }

        private void HandleDialogueFinished()
        {
            _dialogueFinished = true;
        }

        private IEnumerator RunQuest(StoryQuestDto quest)
        {
            ActiveQuest = quest;
            _ammoLoadsDuringQuest = 0;
            missionBanner.Show(quest.title, quest.description);
            while (!IsQuestComplete(quest) && !(quest.endWhenBossDefeated && !IsBossAlive()))
            {
                missionGuide.SetTarget(ResolveGuideTarget(quest));
                yield return null;
            }

            missionBanner.Hide();
            missionGuide.Clear();
            ActiveQuest = null;
        }

        private Transform ResolveGuideTarget(StoryQuestDto quest)
        {
            var carrier = towerInteractor.RivetCarrier;
            var carrying = carrier != null && carrier.Carried > 0;
            var id = carrying && !string.IsNullOrEmpty(quest.guideTargetWhenCarrying) ? quest.guideTargetWhenCarrying : quest.guideTarget;
            return ResolveTarget(id);
        }

        private bool IsQuestComplete(StoryQuestDto quest)
        {
            if (quest.completion == StoryQuestDto.LoadAmmo)
            {
                return _ammoLoadsDuringQuest > 0;
            }

            if (quest.completion == StoryQuestDto.DefeatBoss)
            {
                return !IsBossAlive();
            }

            if (quest.completion == StoryQuestDto.ClearAllWaves)
            {
                return waveDirector.IsScheduleComplete;
            }

            var target = ResolveTarget(quest.target);
            if (target == null)
            {
                // 對照缺漏時不要卡住劇情：記錄錯誤後視為完成。
                Debug.LogError($"[LevelStoryDirector] 任務 {quest.id} 的 target {quest.target} 沒有對應的場景物件，視為完成。", this);
                return true;
            }

            switch (quest.completion)
            {
                case StoryQuestDto.RepairTower:
                    var tower = target.GetComponent<FixedTowerCombat>();
                    return tower == null || tower.IsRepaired;
                case StoryQuestDto.OpenValve:
                    var vent = target.GetComponent<SteamVent>();
                    return vent == null || vent.IsActive;
                case StoryQuestDto.DefeatBoss:
                    return !IsBossAlive();
                case StoryQuestDto.BossNear:
                    foreach (var enemy in waveDirector.AliveEnemies)
                    {
                        if (enemy != null && enemy.IsBoss && enemy.IsAlive &&
                            PlayerAim.IsWithinHorizontalRadius(enemy.transform.position, target.position, quest.radius))
                        {
                            return true;
                        }
                    }

                    return false;
                default:
                    return true;
            }
        }

        private bool IsBossAlive()
        {
            foreach (var enemy in waveDirector.AliveEnemies)
            {
                if (enemy != null && enemy.IsBoss && enemy.IsAlive)
                {
                    return true;
                }
            }

            return false;
        }

        private void GrantReward(StoryStepDto step, bool grantEnergy = true)
        {
            if (grantEnergy && step.energy > 0)
            {
                if (wallet != null)
                {
                    wallet.Add(step.energy);
                }
                else
                {
                    Debug.LogError($"[LevelStoryDirector] reward 步驟需要 ResourceWallet，{step.energy} 能量沒有發放。", this);
                }
            }

            foreach (var itemId in step.items ?? Array.Empty<string>())
            {
                var item = FindItem(itemId);
                if (item == null || inventory == null)
                {
                    Debug.LogError($"[LevelStoryDirector] reward 步驟的物品 {itemId} 沒有對照的 ItemDefinition 或缺少物品欄，沒有發放。", this);
                    continue;
                }

                if (inventory.Add(item, 1) == 0)
                {
                    Debug.LogWarning($"[LevelStoryDirector] 物品欄已滿，物品 {itemId} 沒有放入。", this);
                }
            }

            if (!string.IsNullOrEmpty(step.text))
            {
                toast.Show(step.text, step.seconds > 0f ? step.seconds : defaultToastSeconds);
            }
        }

        private ItemDefinition FindItem(string itemId)
        {
            foreach (var item in itemCatalog)
            {
                if (item != null && item.ItemId == itemId)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>建造階段：排程維持暫停，任務提示條顯示剩餘秒數，時間到才往下。</summary>
        private IEnumerator RunBuildPhase(StoryStepDto step)
        {
            waveDirector.HoldClock();
            BuildPhaseRemaining = step.seconds;
            var shownSeconds = -1;
            while (BuildPhaseRemaining > 0f)
            {
                var seconds = Mathf.CeilToInt(BuildPhaseRemaining);
                if (seconds != shownSeconds)
                {
                    shownSeconds = seconds;
                    var description = (step.text ?? string.Empty).Replace("{seconds}", seconds.ToString());
                    missionBanner.Show(step.title, description);
                }

                yield return null;
                BuildPhaseRemaining -= Time.deltaTime;
            }

            BuildPhaseRemaining = 0f;
            missionBanner.Hide();
        }

        private IEnumerator RunWave(StoryStepDto step, float? countdownOverride = null)
        {
            if (!waveDirector.TryGetUpcomingWave(out var upcoming))
            {
                Debug.LogError($"[LevelStoryDirector] 劇情要求波次 {step.id}，但已沒有尚未開始的波次。", this);
                yield break;
            }

            if (upcoming.waveId != step.id)
            {
                Debug.LogError($"[LevelStoryDirector] 劇情要求波次 {step.id}，但下一波是 {upcoming.waveId}；改用下一波。", this);
            }

            _waitingWaveId = upcoming.waveId;
            _holdWaitingWave = step.waitUntilCleared || step.holdSchedule;
            _waitingWaveStarted = false;
            waveDirector.AdvanceClockToNextWave(countdownOverride ?? step.countdown);
            waveDirector.ReleaseClock();
            while (!_waitingWaveStarted)
            {
                yield return null;
            }

            if (!step.waitUntilCleared)
            {
                yield break;
            }

            // 時鐘已在該波開始時暫停，不會有下一波混入。
            while (waveDirector.PendingSpawnCount > 0 || waveDirector.AliveCount > 0)
            {
                yield return null;
            }
        }

        private void HandleWaveStarted(WaveDto wave)
        {
            if (_waitingWaveId == null || wave.waveId != _waitingWaveId)
            {
                return;
            }

            _waitingWaveId = null;
            _waitingWaveStarted = true;
            if (_holdWaitingWave)
            {
                waveDirector.HoldClock();
            }
        }

        private void HandleAmmoLoaded(FixedTowerCombat tower, int loaded)
        {
            if (loaded > 0)
            {
                _ammoLoadsDuringQuest++;
            }
        }

        private IEnumerator PlayVictoryDialogue(StoryDialogueDto dialogue)
        {
            if (victoryDialogueDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(victoryDialogueDelay);
            }

            if (dialogue != null)
            {
                yield return PlayBlocking(dialogue);
            }

            _outroPending = false;
        }

        /// <summary>關卡結束：停止 sequence，收起對話、任務提示、指引與系統提示。</summary>
        private void StopSequence()
        {
            if (_sequence != null)
            {
                StopCoroutine(_sequence);
                _sequence = null;
            }

            _blockingDialogue = false;
            ActiveQuest = null;
            BuildPhaseRemaining = 0f;
            dialogueBox.Close();
            missionBanner.Hide();
            missionGuide.Clear();
            toast.Hide();
        }

        private void SetLocked(string[] ids, bool locked)
        {
            if (ids == null)
            {
                return;
            }

            foreach (var id in ids)
            {
                var target = ResolveTarget(id);
                if (target == null)
                {
                    Debug.LogWarning($"[LevelStoryDirector] 劇情 id {id} 沒有對應的場景物件，無法{(locked ? "鎖定" : "開放")}。", this);
                    continue;
                }

                if (target.TryGetComponent<FixedTowerCombat>(out var tower))
                {
                    tower.RepairLocked = locked;
                }

                if (target.TryGetComponent<SteamVent>(out var vent))
                {
                    vent.OpenLocked = locked;
                }

                if (target.TryGetComponent<TowerBuilder>(out var builder))
                {
                    builder.BuildLocked = locked;
                }

                if (target.TryGetComponent<TowerUpgradeInteractor>(out var interactor))
                {
                    interactor.GemSocketLocked = locked;
                }

                // 鉚釘箱鎖定時整個隱藏（不顯示、不能拾取），開放時才出現。
                if (target.TryGetComponent<RivetPile>(out _))
                {
                    target.gameObject.SetActive(!locked);
                }
            }
        }
    }
}
