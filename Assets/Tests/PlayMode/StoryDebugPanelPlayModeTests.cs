using System.Collections;
using System.Linq;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Gameplay.Towers;
using CyberWizard.Gameplay.Waves;
using CyberWizard.Infrastructure;
using CyberWizard.Presentation;
using CyberWizard.Presentation.Menus;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace CyberWizard.Tests
{
    /// <summary>Debug 模式：主選單切換，以及關卡右側任務跳躍按鈕。</summary>
    public sealed class StoryDebugPanelPlayModeTests
    {
        private const string LevelPath = "Assets/Scenes/Level_1.unity";
        private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
        private bool _previousDebug;

        [SetUp]
        public void SetUp()
        {
            _previousDebug = DebugSettings.Enabled;
            LevelIntroSequence.SkipIntro = true;
            LevelStoryDirector.SkipStory = false;
        }

        [TearDown]
        public void TearDown()
        {
            DebugSettings.Enabled = _previousDebug;
            LevelStoryDirector.SkipStory = true;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator MainMenu_DebugToggleFlipsSetting()
        {
            DebugSettings.Enabled = false;
            yield return Load(MainMenuPath);
            var menu = Object.FindObjectOfType<MainMenuController>();
            var button = menu.DebugToggleButton;
            Assert.That(button, Is.Not.Null);
            var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.That(label.text, Does.Contain("關"));
            var rect = (RectTransform)button.transform;
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero), "放在左下角。");

            button.onClick.Invoke();
            Assert.That(DebugSettings.Enabled, Is.True);
            Assert.That(label.text, Does.Contain("開"));
            button.onClick.Invoke();
            Assert.That(DebugSettings.Enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Panel_HiddenWhenDebugModeIsOff()
        {
            DebugSettings.Enabled = false;
            yield return Load(LevelPath);
            yield return null;
            var panel = Object.FindObjectOfType<StoryDebugPanel>();
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.IsShowing, Is.False);
            Assert.That(panel.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Panel_JumpsForwardToEachQuestKeepingEarlierResults()
        {
            DebugSettings.Enabled = true;
            yield return Load(LevelPath);
            var panel = Object.FindObjectOfType<StoryDebugPanel>();
            var director = Object.FindObjectOfType<LevelStoryDirector>();
            var waves = Object.FindObjectOfType<WaveDirector>();
            var wallet = Object.FindObjectOfType<ResourceWallet>();
            var builder = Object.FindObjectOfType<TowerBuilder>();
            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            Object.FindObjectOfType<BaseCore>().GetComponent<CyberWizard.Core.Vitality>().Initialize(1000000f);
            yield return WaitUntil(() => panel.IsShowing, 2f);

            // 六個任務各一顆按鈕（1、2、3a、3b、3c、4），由上往下排在畫面右側。
            Assert.That(panel.ButtonCount, Is.EqualTo(6));
            var firstRect = (RectTransform)panel.GetButton(0).transform;
            var secondRect = (RectTransform)panel.GetButton(1).transform;
            Assert.That(firstRect.anchorMin.x, Is.EqualTo(1f), "靠畫面右側。");
            Assert.That(secondRect.anchoredPosition.y, Is.LessThan(firstRect.anchoredPosition.y), "由上往下排列。");
            Assert.That(panel.GetButton(0).GetComponentInChildren<UnityEngine.UI.Text>().text, Does.StartWith("任務 1"));
            Assert.That(panel.GetButton(2).GetComponentInChildren<UnityEngine.UI.Text>().text, Does.StartWith("任務 3a"));
            Assert.That(panel.GetButton(5).GetComponentInChildren<UnityEngine.UI.Text>().text, Is.EqualTo("任務 4：抵禦剩餘敵軍"));
            Assert.That(dialogue.IsShowing, Is.True, "開場對話中也可以跳躍。");
            yield return null;
            Assert.That(panel.GetButton(0).interactable, Is.True);

            // 跳到任務 2：開場對話關閉，任務 1 的塔已修好，第一波視為結束（不生成）。
            Assert.That(panel.Jump(1), Is.True);
            yield return null;
            Assert.That(dialogue.IsShowing, Is.False);
            Assert.That(director.ActiveQuest?.id, Is.EqualTo("quest_02_refill_ammo"));
            var tower9 = Object.FindObjectsOfType<FixedTowerCombat>().Single(t => t.TowerNumber == 9);
            Assert.That(tower9.IsRepaired, Is.True);
            Assert.That(waves.IsWaveStarted("wave_01"), Is.True);
            Assert.That(waves.AliveCount + waves.PendingSpawnCount, Is.EqualTo(0));
            Assert.That(wallet.Balance, Is.EqualTo(waves.GetWaveRewardTotal("wave_01")), "能量設為第一波的擊殺能量。");
            Assert.That(panel.GetButton(0).interactable, Is.False, "不能往回跳。");
            Assert.That(panel.GetButton(1).interactable, Is.False, "目前的任務不能再跳。");
            Assert.That(panel.Jump(0), Is.False);

            // 跳到任務 3a：其餘塔開放，第二波略過，巨獸波立即開始。
            Assert.That(panel.Jump(2), Is.True);
            yield return WaitUntil(() => waves.AliveEnemies.Any(enemy => enemy != null && enemy.IsBoss), 3f);
            Assert.That(director.ActiveQuest?.id, Is.EqualTo("quest_03a_lure_boss"));
            Assert.That(waves.IsWaveStarted("wave_02"), Is.True);
            Assert.That(waves.StartedWaveCount, Is.EqualTo(3));
            Assert.That(Object.FindObjectsOfType<FixedTowerCombat>().Single(t => t.TowerNumber == 5).RepairLocked, Is.False);
            Assert.That(waves.IsClockHeld, Is.True, "第二大波不會提前開始。");
            Assert.That(wallet.Balance, Is.EqualTo(waves.GetWaveRewardTotal("wave_01") + waves.GetWaveRewardTotal("wave_02")),
                "能量設為第一、二波的擊殺能量（巨獸波仍在進行，不計入）。");

            // 跳到任務 3c：巨獸保留在場上，蒸汽閥已開放。
            var boss = waves.AliveEnemies.First(enemy => enemy != null && enemy.IsBoss);
            Assert.That(panel.Jump(4), Is.True);
            yield return null;
            Assert.That(director.ActiveQuest?.id, Is.EqualTo("quest_03c_defeat_boss"));
            Assert.That(boss != null && boss.IsAlive, Is.True, "跳到巨獸相關任務時保留巨獸。");
            var front = Object.FindObjectsOfType<SteamVent>().Where(v => v.PlayerCanOpen).OrderBy(v => v.transform.position.x).First();
            Assert.That(front.OpenLocked, Is.False);

            // 之後照常執行：擊倒巨獸 → 第 6 段 → 獎勵、開放建塔 → 建造階段。
            var energyBefore = wallet.Balance;
            boss.TakeDamage(1000000f);
            yield return FinishDialogue();
            yield return WaitUntil(() => director.BuildPhaseRemaining > 0f, 2f);
            Assert.That(wallet.Balance - energyBefore, Is.EqualTo(500 + boss.Reward));
            Assert.That(builder.BuildLocked, Is.False);
            yield return null;
            Assert.That(Enumerable.Range(0, panel.ButtonCount).All(i => !panel.GetButton(i).interactable), Is.True, "已經過所有任務。");
        }

        [UnityTest]
        public IEnumerator Panel_JumpToQuest4StartsAfterBossWithEnemyEnergy()
        {
            DebugSettings.Enabled = true;
            yield return Load(LevelPath);
            var panel = Object.FindObjectOfType<StoryDebugPanel>();
            var director = Object.FindObjectOfType<LevelStoryDirector>();
            var waves = Object.FindObjectOfType<WaveDirector>();
            var wallet = Object.FindObjectOfType<ResourceWallet>();
            var builder = Object.FindObjectOfType<TowerBuilder>();
            Object.FindObjectOfType<BaseCore>().GetComponent<CyberWizard.Core.Vitality>().Initialize(1000000f);
            yield return WaitUntil(() => panel.IsShowing, 2f);

            // 先到任務 3a（巨獸在場），再跳任務 4：巨獸波視為結束，從擊倒巨獸後的第 6 段開始，播完接獎勵。
            Assert.That(panel.Jump(2), Is.True);
            yield return WaitUntil(() => waves.AliveEnemies.Any(enemy => enemy != null && enemy.IsBoss), 3f);
            Assert.That(panel.Jump(5), Is.True);
            yield return null;
            Assert.That(waves.AliveEnemies.Any(enemy => enemy != null && enemy.IsBoss), Is.False, "巨獸已清除。");
            Assert.That(Object.FindObjectOfType<StoryDialogueBox>().CurrentLine, Does.StartWith("主閥一開"), "跳到任務 4 先播第 6 段。");
            yield return FinishDialogue();
            yield return WaitUntil(() => director.BuildPhaseRemaining > 0f, 2f);
            Assert.That(director.BuildPhaseRemaining, Is.GreaterThan(0f), "從獎勵、開放建塔後的建造階段開始。");
            Assert.That(builder.BuildLocked, Is.False);

            // 能量 = 前三波所有敵人的擊殺能量 + 擊倒巨獸的獎勵 500。
            var waveTotal = waves.GetWaveRewardTotal("wave_01") + waves.GetWaveRewardTotal("wave_02") + waves.GetWaveRewardTotal("wave_03");
            Assert.That(waves.GetWaveRewardTotal("wave_03"), Is.GreaterThan(waves.GetWaveRewardTotal("wave_01")), "第三波含巨獸。");
            Assert.That(wallet.Balance, Is.EqualTo(waveTotal + 500));
            Assert.That(panel.GetButton(5).interactable, Is.False, "目前已在任務 4。");

            // 建造階段結束後第二大波來襲，顯示任務 4。
            Time.timeScale = 20f;
            yield return WaitUntil(() => director.ActiveQuest != null, 8f);
            Time.timeScale = 1f;
            Assert.That(director.ActiveQuest.id, Is.EqualTo("quest_04_defend_remaining"));
            Assert.That(waves.IsWaveStarted("wave_bonus_01"), Is.True);
            Assert.That(waves.IsScheduleComplete, Is.False);
        }

        /// <summary>播完目前顯示的對話（第 6 段），讓劇情接著執行下一步。</summary>
        private static IEnumerator FinishDialogue()
        {
            var dialogue = Object.FindObjectOfType<StoryDialogueBox>();
            yield return WaitUntil(() => dialogue.IsShowing, 2f);
            var remaining = dialogue.LineCount - dialogue.LineIndex;
            for (var line = 0; line < remaining; line++)
            {
                dialogue.Advance();
            }

            yield return null;
            yield return null;
        }

        private static IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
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
    }
}
