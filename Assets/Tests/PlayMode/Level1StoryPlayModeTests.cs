using System.Collections;
using System.Linq;
using CyberWizard.Core;
using CyberWizard.Data;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Items;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Gameplay.Towers;
using CyberWizard.Gameplay.Waves;
using CyberWizard.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace CyberWizard.Tests
{
    /// <summary>
    /// 第一關的劇情流程（StreamingAssets/Levels/level1_rust_alley_story.json）：
    /// 開場對話 → 任務一（重啟 9 號塔）→ 第一波 → 彈藥耗盡對話 → 任務二（補充彈藥）→ 第二波 → 解鎖對話、開放其餘塔、系統提示
    /// → 第三波（巨獸）通訊 → 任務 3a（等巨獸靠近塔前管線）→ 開放主閥門、通訊 → 任務 3b（開啟蒸汽管線）→ 任務 3c（擊倒巨獸）
    /// → 獎勵 500 能量與火、風寶石 → 開放建塔與寶石鑲嵌 → 60 秒建造階段 → 第二大波 → 勝利後結尾對話。
    /// 按鍵以元件的公開方法模擬（StoryDialogueBox.Advance、ContinueRepair、TryLoadAmmo、TryOpenCurrentVent）。
    /// </summary>
    public sealed class Level1StoryPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Level_1.unity";

        private float _previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            LevelIntroSequence.SkipIntro = true;
            LevelStoryDirector.SkipStory = false;
            _previousTimeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousTimeScale;
            LevelStoryDirector.SkipStory = true;
        }

        [UnityTest]
        public IEnumerator Story_RunsSequenceFromStreamingAssetsInOrder()
        {
            yield return LoadLevel();

            var director = Object.FindObjectOfType<LevelStoryDirector>();
            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            var banner = Object.FindObjectOfType<MissionBanner>();
            var guide = Object.FindObjectOfType<MissionTargetGuide>();
            var toast = Object.FindObjectOfType<SystemToast>();
            var waves = Object.FindObjectOfType<WaveDirector>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var ventInteractor = Object.FindObjectOfType<SteamVentInteractor>();
            var cameraFollow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var pile = Object.FindObjectOfType<RivetPile>(true);
            var towers = Object.FindObjectsOfType<FixedTowerCombat>();
            var tower9 = towers.Single(each => each.TowerNumber == 9);
            var others = towers.Where(each => each.TowerNumber != 9).ToArray();

            // 劇情資料從 StreamingAssets 讀入，所有引用的物件 id 都有對應的場景物件。
            var story = director.Story;
            Assert.That(story, Is.Not.Null, "應從 StreamingAssets 讀入劇情。");
            Assert.That(story.storyId, Is.EqualTo("level_01"));
            Assert.That(story.levelName, Is.EqualTo("鏽巷燈芯"));
            foreach (var id in ReferencedIds(story))
            {
                Assert.That(director.ResolveTarget(id), Is.Not.Null, $"劇情 id {id} 應對應到場景物件。");
            }

            var front = director.ResolveTarget("steam_pipe_valve_front").GetComponent<SteamVent>();
            var roadB = director.ResolveTarget("steam_pipe_valve_road_b").GetComponent<SteamVent>();
            Assert.That(director.ResolveTarget("tower_09"), Is.SameAs(tower9.transform));
            Assert.That(director.ResolveTarget("rivet_pile_zone09"), Is.SameAs(pile.transform));

            // 1. 開場旁白卡：說話者與台詞來自 JSON；期間不能操作、排程暫停、塔與閥都鎖定。
            Assert.That(director.CurrentStepIndex, Is.EqualTo(0));
            Assert.That(dialogue.IsShowing, Is.True);
            Assert.That(dialogue.IsAutoAdvancing, Is.False);
            Assert.That(dialogue.LineCount, Is.EqualTo(9));
            Assert.That(dialogue.CurrentSpeaker, Is.EqualTo("旁白"));
            Assert.That(dialogue.CurrentLine, Does.StartWith("艾爾德瑪是一片由五個地區組成的大陸。"));
            Assert.That(player.InputEnabled, Is.False);
            Assert.That(waves.IsClockHeld, Is.True);
            Assert.That(towers.All(each => each.RepairLocked), Is.True);
            Assert.That(front.CanBeOpenedByPlayer || roadB.CanBeOpenedByPlayer, Is.False);
            Assert.That(pile.gameObject.activeInHierarchy, Is.False, "鉚釘箱在任務二之前隱藏。");
            var box = dialogue.ScreenRect;
            Assert.That(box.xMin, Is.GreaterThan(Screen.width * 0.05f));
            Assert.That(box.xMax, Is.LessThan(Screen.width * 0.95f));

            Time.timeScale = 10f;
            yield return new WaitForSeconds(5f);
            Time.timeScale = 1f;
            Assert.That(waves.ElapsedTime, Is.EqualTo(0f));
            Assert.That(dialogue.LineIndex, Is.EqualTo(0), "沒有按空白鍵就停在同一句。");

            dialogue.Advance();
            Assert.That(dialogue.LineIndex, Is.EqualTo(1));
            yield return AdvanceToEnd(dialogue);

            // 第 1 段：廢鍋爐管路、警報。
            Assert.That(dialogue.IsShowing, Is.True, "旁白卡之後接著播第 1 段。");
            Assert.That(director.CurrentStepIndex, Is.EqualTo(1));
            Assert.That(dialogue.LineCount, Is.EqualTo(8));
            dialogue.Advance();
            Assert.That(dialogue.CurrentSpeaker, Is.EqualTo("維克"));
            Assert.That(dialogue.CurrentLine, Does.StartWith("你小聲一點"));
            yield return AdvanceToEnd(dialogue);

            // 第 2 段：灰兵進攻，看見 9 號廢塔。
            Assert.That(dialogue.IsShowing, Is.True);
            Assert.That(director.CurrentStepIndex, Is.EqualTo(2));
            Assert.That(dialogue.LineCount, Is.EqualTo(9));
            Assert.That(player.InputEnabled, Is.False);
            yield return AdvanceToEnd(dialogue);

            // 2～3. 開放 9 號塔，任務一。
            Assert.That(director.ActiveQuest?.id, Is.EqualTo("quest_01_unlock_tower"));
            Assert.That(banner.Title, Is.EqualTo("重啟9號廢棄防禦塔"));
            Assert.That(banner.Description, Does.Contain("9號防禦塔"));
            Assert.That(tower9.RepairLocked, Is.False);
            Assert.That(others.All(each => each.RepairLocked), Is.True);
            yield return null;
            yield return null;
            Assert.That(player.InputEnabled, Is.True, "對話結束後恢復操作。");
            Assert.That(guide.Target, Is.SameAs(tower9.transform), "任務一指引 9 號塔。");

            AimAtTower(7);
            Assert.That(interactor.ContinueRepair(3.5f, true), Is.False, "其餘塔尚未開放修復。");
            interactor.ContinueRepair(0f, false);
            Time.timeScale = 10f;
            yield return new WaitForSeconds(10f);
            Time.timeScale = 1f;
            Assert.That(waves.StartedWaveCount, Is.EqualTo(0), "任務一完成前不出兵。");

            AimAtTower(9);
            Assert.That(interactor.ContinueRepair(3.1f, true), Is.True);
            interactor.ContinueRepair(0f, false);

            // 修好 9 號塔後播第 3 段前半，播完才倒數第一波。
            yield return WaitUntil(() => dialogue.IsShowing, 2f);
            Assert.That(dialogue.CurrentLine, Does.Contain("九號塔的封條"));
            Assert.That(dialogue.IsAutoAdvancing, Is.False);
            Assert.That(waves.IsClockHeld, Is.True, "對話播完才倒數。");
            yield return AdvanceToEnd(dialogue);
            yield return WaitUntil(() => director.CurrentStep.type == StoryStepDto.Wave, 2f);
            Assert.That(banner.IsShowing, Is.False);
            Assert.That(guide.Target, Is.Null);
            Assert.That(waves.IsClockHeld, Is.False);
            Assert.That(waves.TimeUntilNextWave, Is.LessThanOrEqualTo(5.01f));

            // 4. 第一波：開始後暫停排程，清除後直接進入任務二（新劇本沒有彈藥耗盡對話）。
            Time.timeScale = 10f;
            yield return WaitUntil(() => waves.StartedWaveCount == 1, 10f);
            Assert.That(waves.IsClockHeld, Is.True);
            yield return KillWave(waves);
            yield return WaitUntil(() => director.ActiveQuest?.id == "quest_02_refill_ammo", 5f);
            Time.timeScale = 1f;
            Assert.That(dialogue.IsShowing, Is.False);

            // 5～6. 任務二：鉚釘箱出現；先指引鉚釘箱，撿到後指引 9 號塔；完成前不出第二波。
            Assert.That(banner.Title, Is.EqualTo("補充砲塔彈藥"));
            Assert.That(pile.gameObject.activeInHierarchy, Is.True, "任務二開始時鉚釘箱出現。");
            yield return null;
            Assert.That(guide.Target, Is.SameAs(pile.transform));
            Time.timeScale = 10f;
            yield return new WaitForSeconds(30f);
            Time.timeScale = 1f;
            Assert.That(waves.StartedWaveCount, Is.EqualTo(1));

            Teleport(player, pile.transform.position + new Vector3(1.5f, 1.5f, 0f));
            yield return null;
            yield return null;
            yield return null;
            Assert.That(guide.Target, Is.SameAs(tower9.transform));
            AimAtTower(9);
            Assert.That(interactor.TryLoadAmmo(), Is.GreaterThan(0));
            yield return WaitUntil(() => director.ActiveQuest == null, 2f);
            Assert.That(waves.TimeUntilNextWave, Is.LessThanOrEqualTo(10.01f));

            // 7～10. 第二波清除後：解鎖對話 → 開放 5、7 號塔 → 系統提示 → 第三波在 30 秒內開始。
            Time.timeScale = 10f;
            yield return WaitUntil(() => waves.StartedWaveCount == 2, 10f);
            Assert.That(waves.IsClockHeld, Is.True);
            Assert.That(others.All(each => each.RepairLocked), Is.True);
            yield return KillWave(waves);
            yield return WaitUntil(() => dialogue.IsShowing, 5f);
            Time.timeScale = 1f;
            Assert.That(dialogue.CurrentLine, Does.Contain("兩人分頭打開五號和七號塔"));
            Assert.That(others.All(each => each.RepairLocked), Is.True, "對話播完才開放。");
            yield return AdvanceToEnd(dialogue);
            Assert.That(others.All(each => !each.RepairLocked), Is.True, "第二波後開放其餘塔。");
            Assert.That(toast.IsShowing, Is.True);
            Assert.That(toast.Message, Is.EqualTo("其餘防禦塔已開放解鎖，可自由前往啟用並加強火力網"));
            Assert.That(waves.IsClockHeld, Is.False);
            Assert.That(waves.TimeUntilNextWave, Is.LessThanOrEqualTo(30.01f));
            Assert.That(front.CanBeOpenedByPlayer, Is.False);

            AimAtTower(7);
            Assert.That(interactor.ContinueRepair(3.1f, true), Is.True);
            interactor.ContinueRepair(0f, false);

            // 11～12. 第三波：巨獸出現時播放通訊（自動換句、不停用操作），任務 3a 等巨獸靠近塔前管線。
            Teleport(player, pile.transform.position + new Vector3(1.5f, 1.5f, 0f));
            Time.timeScale = 20f;
            yield return WaitUntil(() => waves.StartedWaveCount == 3, 10f);
            yield return null;
            var boss = waves.AliveEnemies.Single(each => each.IsBoss);
            Assert.That(director.ActiveQuest?.id, Is.EqualTo("quest_03a_lure_boss"));
            Assert.That(dialogue.IsShowing, Is.True);
            Assert.That(dialogue.IsAutoAdvancing, Is.True, "戰鬥中的通訊自動換句。");
            Assert.That(dialogue.CurrentLine, Does.Contain("三座塔守住街口"));
            Assert.That(player.InputEnabled, Is.True, "通訊不停用操作。");
            Assert.That(guide.Target, Is.Null, "任務 3a 不需互動，沒有指引。");
            Assert.That(front.CanBeOpenedByPlayer, Is.False);

            // 13～16. 巨獸靠近：開放主閥門、播放通訊、任務 3b 指引主閥門。
            yield return WaitUntil(() => director.ActiveQuest?.id == "quest_03b_activate_steam", 30f);
            Time.timeScale = 1f;
            boss.Halt();
            Assert.That(PlayerAim.IsWithinHorizontalRadius(boss.transform.position, front.transform.position, 25.5f), Is.True);
            Assert.That(front.CanBeOpenedByPlayer, Is.True);
            Assert.That(roadB.CanBeOpenedByPlayer, Is.True, "東側（B 路）的手動閥與主閥門同時開放。");
            Assert.That(dialogue.CurrentLine, Does.Contain("踩斷路邊的鍋爐管"));
            Assert.That(banner.Title, Is.EqualTo("開啟高壓蒸汽管線！"));
            yield return null;
            Assert.That(guide.Target, Is.SameAs(front.Valve), "任務 3b 指引道路外側的開關。");

            Teleport(player, front.transform.position + new Vector3(4f, 1.5f, 0f));
            cameraFollow.LookAt(front.transform.position);
            ventInteractor.RefreshCurrentVent();
            Assert.That(ventInteractor.TryOpenCurrentVent(), Is.True);

            // 17. 任務 3c：擊倒巨獸。第三波開始後排程維持暫停，第二大波不會提前開始。
            yield return WaitUntil(() => director.ActiveQuest?.id == "quest_03c_defeat_boss", 2f);
            Assert.That(waves.IsClockHeld, Is.True);
            Assert.That(waves.StartedWaveCount, Is.EqualTo(3));
            var wallet = Object.FindObjectOfType<ResourceWallet>();
            var inventory = Object.FindObjectOfType<PlayerInventory>();
            var builder = Object.FindObjectOfType<TowerBuilder>();
            Assert.That(builder.BuildLocked, Is.True, "擊倒巨獸前不能建塔。");
            Assert.That(interactor.GemSocketLocked, Is.True, "擊倒巨獸前不能鑲嵌寶石。");
            var energyBefore = wallet.Balance;
            boss.TakeDamage(1000000f);

            // 擊倒巨獸後先播第 6 段，播完才發獎勵與開放建塔。
            yield return WaitUntil(() => dialogue.IsShowing, 2f);
            Assert.That(dialogue.IsAutoAdvancing, Is.False);
            Assert.That(dialogue.LineCount, Is.EqualTo(4));
            Assert.That(dialogue.CurrentLine, Does.StartWith("主閥一開"));
            Assert.That(player.InputEnabled, Is.False);
            Assert.That(builder.BuildLocked, Is.True, "第 6 段播完才開放建塔。");
            Assert.That(director.BuildPhaseRemaining, Is.EqualTo(0f));
            yield return AdvanceToEnd(dialogue);

            // 18～20. 獎勵 500 能量與兩顆寶石、開放建塔與鑲嵌、60 秒建造階段（任務提示條倒數）。
            yield return WaitUntil(() => director.BuildPhaseRemaining > 0f, 2f);
            Assert.That(wallet.Balance - energyBefore, Is.EqualTo(500 + boss.Reward), "獎勵 500 能量（另含巨獸本身的擊殺能量）。");
            Assert.That(inventory.CountOf(FindItem(inventory, "gem_fire")), Is.EqualTo(1));
            Assert.That(FindItem(inventory, "gem_wind"), Is.Not.Null);
            Assert.That(builder.BuildLocked, Is.False);
            Assert.That(interactor.GemSocketLocked, Is.False);
            Assert.That(toast.Message, Does.Contain("500 能量"));
            Assert.That(banner.IsShowing, Is.True);
            Assert.That(banner.Title, Does.StartWith("整備時間"));
            Assert.That(banner.Description, Does.Contain("60 秒"));
            Assert.That(director.BuildPhaseRemaining, Is.GreaterThan(59f));
            Assert.That(waves.IsClockHeld, Is.True, "建造階段不開始新波次。");

            // 21～22. 建造階段結束時提示「請繼續消滅殘餘敵黨！」，第二大波立即開始，之後的波次依排程時間接著開始；任務 4：抵禦剩餘敵軍。
            Time.timeScale = 20f;
            yield return WaitUntil(() => director.ActiveQuest?.id == "quest_04_defend_remaining", 10f);
            Time.timeScale = 1f;
            Assert.That(toast.IsShowing, Is.True);
            Assert.That(toast.Message, Is.EqualTo("請繼續消滅殘餘敵黨！"));
            Assert.That(director.IsSequenceFinished, Is.False, "任務 4 要等所有波次清除。");
            Assert.That(waves.StartedWaveCount, Is.EqualTo(4));
            Assert.That(waves.IsClockHeld, Is.False);
            Assert.That(waves.TryGetUpcomingWave(out var next), Is.True);
            Assert.That(next.waveId, Is.EqualTo("wave_bonus_02"));
            Assert.That(waves.TimeUntilNextWave, Is.EqualTo(20f).Within(1f), "第二大波後續波次維持原本的間隔（165 − 145）。");
            Assert.That(banner.IsShowing, Is.True);
            Assert.That(banner.Title, Is.EqualTo("抵禦剩餘敵軍"));
            Assert.That(guide.Target, Is.Null);
        }

        private static ItemDefinition FindItem(PlayerInventory inventory, string itemId)
        {
            for (var index = 0; index < inventory.SlotCount; index++)
            {
                var slot = inventory.GetSlot(index);
                if (!slot.IsEmpty && slot.Item.ItemId == itemId)
                {
                    return slot.Item;
                }
            }

            return null;
        }

        [UnityTest]
        public IEnumerator Story_OpeningDialogueAdvancesOneLinePerPressAndCannotBeSkipped()
        {
            yield return LoadLevel();

            var director = Object.FindObjectOfType<LevelStoryDirector>();
            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            Assert.That(dialogue.IsShowing, Is.True);
            Assert.That(dialogue.LineCount, Is.EqualTo(9));

            // 沒有按下（只是按住）不換句；長時間按住也不會跳過整段。
            for (var frame = 0; frame < 120; frame++)
            {
                dialogue.HandleAdvanceKey(false);
                yield return null;
            }

            Assert.That(dialogue.IsShowing, Is.True, "劇情文字不能長按跳過。");
            Assert.That(dialogue.LineIndex, Is.EqualTo(0));

            // 開場依序是旁白卡（9 句）、第 1 段（8 句）、第 2 段（9 句）；每按一下換一句，全部播完才進入任務一。
            var expectedCounts = new[] { 9, 8, 9 };
            for (var part = 0; part < expectedCounts.Length; part++)
            {
                yield return WaitUntil(() => dialogue.IsShowing, 2f);
                Assert.That(director.CurrentStepIndex, Is.EqualTo(part));
                Assert.That(dialogue.LineCount, Is.EqualTo(expectedCounts[part]));
                for (var line = 1; line < expectedCounts[part]; line++)
                {
                    dialogue.HandleAdvanceKey(true);
                    Assert.That(dialogue.LineIndex, Is.EqualTo(line));
                }

                Assert.That(dialogue.IsShowing, Is.True);
                Assert.That(player.InputEnabled, Is.False, "對話中不能操作。");
                dialogue.HandleAdvanceKey(true);
                Assert.That(dialogue.IsShowing, Is.False);
                Assert.That(director.ActiveQuest, Is.Null, "開場對話播完前不進入任務一。");
            }

            yield return WaitUntil(() => director.ActiveQuest?.id == "quest_01_unlock_tower", 2f);
            yield return null;
            Assert.That(player.InputEnabled, Is.True, "對話結束後恢復操作。");
        }

        [UnityTest]
        public IEnumerator Story_VictoryPlaysOutroBeforeResultPanel()
        {
            yield return LoadLevel();

            var director = Object.FindObjectOfType<LevelStoryDirector>();
            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            var waves = Object.FindObjectOfType<WaveDirector>();
            var flow = Object.FindObjectOfType<GateDefenseFlow>();
            var result = Object.FindObjectOfType<LevelResultPanel>();
            Object.FindObjectOfType<BaseCore>().GetComponent<Vitality>().Initialize(1000000f);

            // 快速走完整段劇情：對話直接換句、任務直接達成、敵人直接消滅。
            Time.timeScale = 20f;
            var deadline = Time.realtimeSinceStartup + 60f;
            while (flow.CurrentPhase != GamePhase.Ended && Time.realtimeSinceStartup < deadline)
            {
                if (dialogue.IsShowing && !dialogue.IsAutoAdvancing)
                {
                    dialogue.Advance();
                }

                CompleteActiveQuest(director, waves);
                foreach (var enemy in waves.AliveEnemies.ToArray())
                {
                    // 巨獸要等劇情進行到「擊倒巨獸」才消滅，否則任務 3a 等不到巨獸靠近。
                    if (enemy != null && enemy.IsAlive &&
                        (!enemy.IsBoss || director.ActiveQuest?.completion == StoryQuestDto.ClearAllWaves || director.ActiveQuest?.completion == StoryQuestDto.DefeatBoss))
                    {
                        enemy.TakeDamage(1000000f);
                    }
                }

                yield return null;
            }

            Assert.That(flow.CurrentPhase, Is.EqualTo(GamePhase.Ended), "應走完劇情並勝利。");
            Assert.That(director.IsSequenceFinished, Is.True);
            Assert.That(director.IsBlockingResult, Is.True, "勝利後等待結尾對話。");

            // 結尾對話（第 7 段）：勝利 2 秒（真實時間）後出現，播完才顯示結算面板；不可長按跳過。
            yield return WaitUntil(() => dialogue.IsShowing, 5f);
            Assert.That(dialogue.LineCount, Is.EqualTo(5));
            Assert.That(dialogue.CurrentSpeaker, Is.EqualTo("旁白"));
            Assert.That(dialogue.CurrentLine, Does.StartWith("閘門升起"), "勝利後播放第 7 段。");
            dialogue.HandleAdvanceKey(true);
            Assert.That(dialogue.LineIndex, Is.EqualTo(1), "按下即換句。");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(result.IsShowing, Is.False, "結尾對話播放中不顯示結算面板。");
            yield return AdvanceToEnd(dialogue);
            Assert.That(director.IsBlockingResult, Is.False);
            yield return WaitUntil(() => result.IsShowing, 5f);
        }

        [UnityTest]
        public IEnumerator Story_DefeatDuringIntroClosesDialogue()
        {
            yield return LoadLevel();

            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            var flow = Object.FindObjectOfType<GateDefenseFlow>();
            Assert.That(dialogue.IsShowing, Is.True);

            Object.FindObjectOfType<BaseCore>().TakeDamage(1000000f);
            yield return null;
            Assert.That(flow.CurrentPhase, Is.EqualTo(GamePhase.Defeat));
            Assert.That(dialogue.IsShowing, Is.False);
            Assert.That(Object.FindObjectOfType<LevelStoryDirector>().IsBlockingResult, Is.False, "失敗沒有結尾對話。");
        }

        [UnityTest]
        public IEnumerator Story_SkippedLeavesTowersAndVentsUnlocked()
        {
            LevelStoryDirector.SkipStory = true;
            yield return LoadLevel();

            var waves = Object.FindObjectOfType<WaveDirector>();
            Assert.That(Object.FindObjectOfType<StoryDialogueBox>().IsShowing, Is.False);
            Assert.That(waves.IsClockHeld, Is.False);
            Assert.That(Object.FindObjectsOfType<FixedTowerCombat>().All(each => !each.RepairLocked), Is.True);
            Assert.That(Object.FindObjectsOfType<SteamVent>().Where(each => each.PlayerCanOpen).All(each => each.CanBeOpenedByPlayer), Is.True);
        }

        private static System.Collections.Generic.IEnumerable<string> ReferencedIds(LevelStoryDto story)
        {
            foreach (var id in story.initiallyLocked)
            {
                yield return id;
            }

            foreach (var quest in story.quests)
            {
                foreach (var id in new[] { quest.target, quest.guideTarget, quest.guideTargetWhenCarrying })
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        yield return id;
                    }
                }
            }

            foreach (var step in story.sequence.Where(each => each.type == StoryStepDto.Unlock))
            {
                foreach (var id in step.targets)
                {
                    yield return id;
                }
            }
        }

        /// <summary>直接達成目前的任務（快速走完劇情用）。</summary>
        private static void CompleteActiveQuest(LevelStoryDirector director, WaveDirector waves)
        {
            var quest = director.ActiveQuest;
            if (quest == null)
            {
                return;
            }

            switch (quest.completion)
            {
                case StoryQuestDto.RepairTower:
                    director.ResolveTarget(quest.target).GetComponent<FixedTowerCombat>().Repair();
                    break;
                case StoryQuestDto.LoadAmmo:
                    var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
                    Object.FindObjectOfType<PlayerRivetCarrier>().Add(10);
                    AimAtTower(9);
                    interactor.TryLoadAmmo();
                    break;
                case StoryQuestDto.BossNear:
                    var boss = waves.AliveEnemies.FirstOrDefault(each => each.IsBoss);
                    var target = director.ResolveTarget(quest.target).position + new Vector3(0f, 0f, -8f);
                    if (boss != null && NavMesh.SamplePosition(target, out var hit, 6f, NavMesh.AllAreas))
                    {
                        boss.GetComponent<NavMeshAgent>().Warp(hit.position);
                    }

                    break;
                case StoryQuestDto.OpenValve:
                    director.ResolveTarget(quest.target).GetComponent<SteamVent>().TryOpen();
                    break;
            }
        }

        /// <summary>播完目前這段對話（只到這段的最後一句，不會繼續換到緊接著開始的下一段）。</summary>
        private static IEnumerator AdvanceToEnd(StoryDialogueBox dialogue)
        {
            var remaining = dialogue.IsShowing ? dialogue.LineCount - dialogue.LineIndex : 0;
            for (var line = 0; line < remaining; line++)
            {
                dialogue.Advance();
                if (line < remaining - 1)
                {
                    yield return null;
                }
            }

            // 讓劇情流程的協程接著執行下一步。
            yield return null;
            yield return null;
        }

        private static IEnumerator KillWave(WaveDirector director)
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while ((director.PendingSpawnCount > 0 || director.AliveCount > 0) && Time.realtimeSinceStartup < deadline)
            {
                foreach (var enemy in director.AliveEnemies.ToArray())
                {
                    if (enemy != null && enemy.IsAlive)
                    {
                        enemy.TakeDamage(1000000f);
                    }
                }

                yield return null;
            }

            Assert.That(director.PendingSpawnCount + director.AliveCount, Is.EqualTo(0), "清除波次逾時。");
        }

        private static FixedTowerCombat AimAtTower(int number)
        {
            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var cameraFollow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var tower = Object.FindObjectsOfType<FixedTowerCombat>().Single(each => each.TowerNumber == number);
            Teleport(player, tower.transform.position + new Vector3(8f, 1.5f, 0f));
            cameraFollow.LookAt(tower.transform.position + Vector3.up * 4f);
            interactor.RefreshCurrentTower();
            return tower;
        }

        private static IEnumerator LoadLevel()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("此測試只能在編輯器中執行。");
            yield break;
#endif
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float realSeconds)
        {
            var deadline = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, "等待逾時。");
        }

        private static void Teleport(PrototypePlayerController player, Vector3 position)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            controller.enabled = true;
        }
    }
}
