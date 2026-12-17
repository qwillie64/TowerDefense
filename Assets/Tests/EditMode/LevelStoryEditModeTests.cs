using System.IO;
using System.Linq;
using CyberWizard.Data;
using CyberWizard.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace CyberWizard.Tests
{
    /// <summary>劇情 JSON（StreamingAssets/Levels/level1_rust_alley_story.json）的格式與內容檢查。</summary>
    public sealed class LevelStoryEditModeTests
    {
        private const string StoryPath = "Levels/level1_rust_alley_story.json";
        private const string SchedulePath = "Levels/level1_rust_alley.json";

        [Test]
        public void Level1Story_ParsesAndMatchesTheWaveSchedule()
        {
            var json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, StoryPath));
            Assert.That(LevelStoryParser.TryParse(json, out var story, out var error), Is.True, error);
            Assert.That(story.storyId, Is.EqualTo("level_01"));
            Assert.That(story.levelId, Is.EqualTo("level1_rust_alley"));
            Assert.That(story.playerCharacter, Is.EqualTo("維克"));
            Assert.That(story.nextLevelId, Is.EqualTo("level_02"));

            // 劇情中的波次依序對應波次 JSON（依開始時間排序）的前幾波；之後的波次（第二大波的後續波次）依排程時間接著開始。
            Assert.That(LevelScheduleLoader.TryLoadFromStreamingAssets(SchedulePath, out var schedule, out error), Is.True, error);
            var scheduleWaves = schedule.waves.OrderBy(wave => wave.startTime).Select(wave => wave.waveId).ToArray();
            var storyWaves = story.sequence.Where(step => step.type == StoryStepDto.Wave).Select(step => step.id).ToArray();
            Assert.That(storyWaves, Is.EqualTo(scheduleWaves.Take(storyWaves.Length).ToArray()));
            Assert.That(storyWaves, Is.EqualTo(new[] { "wave_01", "wave_02", "wave_03", "wave_bonus_01" }));

            // 劇情順序：旁白卡 → 第 1、2 段 → 任務一 → 第 3 段（9 號塔）→ 第一波 → 任務二 → 第二波
            // → 第 3 段（5、7 號塔）→ 解鎖 → 第三波 → 第 3 段結尾＋第 4 段（巨獸）→ 第 5 段（怕蒸汽）→ 開閥 → 擊倒巨獸
            // → 第 6 段（解決巨獸）→ 獎勵（能量與寶石）→ 開放建塔與寶石 → 60 秒建造階段 → 提示 → 第二大波；勝利後第 7 段。
            var order = story.sequence.Select(step => $"{step.type}:{step.id}").ToArray();
            Assert.That(order, Is.EqualTo(new[]
            {
                "dialogue:intro_prologue", "dialogue:intro_segment_01", "dialogue:intro_segment_02",
                "unlock:", "quest:quest_01_unlock_tower", "dialogue:segment_03_tower_09", "wave:wave_01",
                "unlock:", "quest:quest_02_refill_ammo", "wave:wave_02",
                "dialogue:segment_03_remaining_towers", "unlock:", "toast:", "wave:wave_03",
                "dialogue:boss_spawn", "quest:quest_03a_lure_boss", "unlock:", "dialogue:boss_near_pipe",
                "quest:quest_03b_activate_steam", "quest:quest_03c_defeat_boss", "dialogue:segment_06_boss_defeated",
                "reward:", "unlock:", "build_phase:", "toast:", "wave:wave_bonus_01", "quest:quest_04_defend_remaining"
            }));

            var reward = story.sequence.Single(step => step.type == StoryStepDto.Reward);
            Assert.That(reward.energy, Is.EqualTo(500));
            Assert.That(reward.items, Is.EqualTo(new[] { "gem_fire", "gem_wind" }));
            Assert.That(story.sequence.Single(step => step.type == StoryStepDto.BuildPhase).seconds, Is.EqualTo(60f));
            Assert.That(story.sequence.Single(step => step.id == "wave_03").holdSchedule, Is.True,
                "第三波開始後暫停排程，第二大波等建造階段結束才開始。");
            Assert.That(story.initiallyLocked, Does.Contain("tower_builder").And.Contain("gem_socket"));
            Assert.That(story.FindQuest("quest_03a_lure_boss").endWhenBossDefeated, Is.True);
            Assert.That(story.FindQuest("quest_03b_activate_steam").endWhenBossDefeated, Is.True);
            var quest4 = story.FindQuest("quest_04_defend_remaining");
            Assert.That(quest4.number, Is.EqualTo("4"));
            Assert.That(quest4.title, Is.EqualTo("抵禦剩餘敵軍"));
            Assert.That(quest4.completion, Is.EqualTo(StoryQuestDto.ClearAllWaves));
            Assert.That(quest4.beginsAfter, Is.EqualTo("quest_03c_defeat_boss"), "擊倒巨獸之後的內容都屬於任務 4。");
            Assert.That(story.FindQuest("quest_03a_lure_boss").number, Is.EqualTo("3a"));
            Assert.That(story.victoryDialogueId, Is.EqualTo("segment_07_outro"));
            var remainingToast = story.sequence.Single(step => step.type == StoryStepDto.Toast && step.text.StartsWith("請繼續"));
            Assert.That(story.initiallyLocked, Does.Contain("rivet_pile_zone09"), "鉚釘箱在任務二之前隱藏。");
            Assert.That(story.sequence.Count(step => step.type == StoryStepDto.Unlock && step.targets.Contains("steam_pipe_valve_road_b")), Is.EqualTo(1));
            Assert.That(story.sequence.Single(step => step.type == StoryStepDto.Unlock && step.targets.Contains("steam_pipe_valve_road_b")).targets,
                Does.Contain("steam_pipe_valve_front"), "東側手動閥與主閥門同時開放。");
            Assert.That(remainingToast.text, Is.EqualTo("請繼續消滅殘餘敵黨！"));
            Assert.That(System.Array.IndexOf(story.sequence, remainingToast), Is.EqualTo(order.Length - 3), "提示在建造階段之後、第二大波之前。");
            Assert.That(story.FindDialogue("intro_prologue").lines.Length, Is.EqualTo(9), "前情提要 5 頁、關卡標題、地區規則 3 頁（兩段過長的旁白各拆成兩頁）。");
            Assert.That(story.FindDialogue("intro_segment_01").lines.Length, Is.EqualTo(8));
            Assert.That(story.FindDialogue("intro_segment_02").lines.Length, Is.EqualTo(9));
            Assert.That(story.FindDialogue("segment_03_tower_09").lines.Length, Is.EqualTo(4));
            Assert.That(story.FindDialogue("segment_03_remaining_towers").lines.Length, Is.EqualTo(2));
            Assert.That(story.FindDialogue("boss_spawn").lines.Length, Is.EqualTo(6));
            Assert.That(story.FindDialogue("boss_near_pipe").lines.Length, Is.EqualTo(5));
            Assert.That(story.FindDialogue("segment_06_boss_defeated").lines.Length, Is.EqualTo(4));
            Assert.That(story.FindDialogue("segment_07_outro").lines.Length, Is.EqualTo(5));
            Assert.That(story.FindDialogue("boss_spawn").IsRadio, Is.True, "戰鬥中的通訊不停用操作。");
            Assert.That(story.FindDialogue("boss_near_pipe").IsRadio, Is.True);
            Assert.That(story.FindDialogue("intro_prologue").IsRadio, Is.False);
            Assert.That(story.dialogues.Select(each => each.id), Has.None.EqualTo("ammo_depleted_dialogue"), "新劇本沒有彈藥耗盡對話。");
        }

        [Test]
        public void StoryParser_RejectsInvalidData()
        {
            const string valid = "{\"version\":1,\"dialogues\":[{\"id\":\"d\",\"mode\":\"blocking\",\"lines\":[{\"speaker\":\"a\",\"text\":\"b\"}]}]," +
                                 "\"quests\":[{\"id\":\"q\",\"title\":\"t\",\"completion\":\"load_ammo\"}]," +
                                 "\"sequence\":[{\"type\":\"dialogue\",\"id\":\"d\"},{\"type\":\"quest\",\"id\":\"q\"}]}";
            Assert.That(LevelStoryParser.TryParse(valid, out _, out var error), Is.True, error);

            Assert.That(LevelStoryParser.TryParse("", out _, out _), Is.False);
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"version\":1", "\"version\":2"), out _, out _), Is.False, "版本不符。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"id\":\"d\"}", "\"id\":\"missing\"}"), out _, out _), Is.False, "引用不存在的對話。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"type\":\"quest\"", "\"type\":\"teleport\""), out _, out _), Is.False, "不支援的步驟。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"mode\":\"blocking\"", "\"mode\":\"popup\""), out _, out _), Is.False, "不支援的對話模式。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("load_ammo", "boss_near\",\"target\":\"x"), out _, out _), Is.False, "boss_near 需要 radius。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("load_ammo", "repair_tower"), out _, out _), Is.False, "repair_tower 需要 target。");
        }
    }
}
