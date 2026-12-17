using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Data
{
    /// <summary>
    /// 關卡劇情資料（StreamingAssets/Levels/*_story.json），由 LevelStoryDirector 依 sequence 依序執行。
    /// 對話與任務分開定義、在 sequence 中以 id 引用；場景物件以字串 id（例如 tower_09）引用，
    /// 由場景中 LevelStoryDirector 的對照表對應到實際物件。波次內容（敵人、出生點）只在波次 JSON 中定義，這裡只引用 waveId。
    /// </summary>
    [Serializable]
    public sealed class LevelStoryDto
    {
        public int version;
        public string storyId;
        public string levelId;
        public string levelName;
        public string playerCharacter;
        public string nextLevelId;

        /// <summary>關卡開始時鎖定（塔不能修復、蒸汽閥不能開啟）的物件 id；之後由 unlock 步驟開放。</summary>
        public string[] initiallyLocked;

        /// <summary>勝利後播放的對話 id（可空白）；播放完才顯示結算面板。</summary>
        public string victoryDialogueId;

        public StoryDialogueDto[] dialogues;
        public StoryQuestDto[] quests;
        public StoryStepDto[] sequence;

        public StoryDialogueDto FindDialogue(string id)
        {
            if (dialogues != null)
            {
                foreach (var dialogue in dialogues)
                {
                    if (dialogue != null && dialogue.id == id)
                    {
                        return dialogue;
                    }
                }
            }

            return null;
        }

        public StoryQuestDto FindQuest(string id)
        {
            if (quests != null)
            {
                foreach (var quest in quests)
                {
                    if (quest != null && quest.id == id)
                    {
                        return quest;
                    }
                }
            }

            return null;
        }
    }

    [Serializable]
    public sealed class StoryDialogueDto
    {
        public const string BlockingMode = "blocking";
        public const string RadioMode = "radio";

        public string id;

        /// <summary>
        /// blocking：劇情對話，停用玩家操作，空白鍵換句，播完才進行下一步。
        /// radio：戰鬥中的通訊，不停用操作，每句顯示 lineSeconds 秒後自動換句，不等待播完。
        /// </summary>
        public string mode;

        /// <summary>radio 模式每句顯示的秒數（遊戲時間）；0 表示使用預設值。</summary>
        public float lineSeconds;

        public StoryLineDto[] lines;

        public bool IsRadio => mode == RadioMode;
    }

    [Serializable]
    public sealed class StoryLineDto
    {
        public string speaker;
        public string text;
    }

    [Serializable]
    public sealed class StoryQuestDto
    {
        public const string RepairTower = "repair_tower";
        public const string LoadAmmo = "load_ammo";
        public const string BossNear = "boss_near";
        public const string OpenValve = "open_valve";
        public const string DefeatBoss = "defeat_boss";
        public const string ClearAllWaves = "clear_all_waves";

        public string id;

        /// <summary>任務編號（顯示用，例如 "3a"）；空白時 Debug 面板改用排列順序。</summary>
        public string number;

        public string title;
        public string description;

        /// <summary>
        /// 完成條件：repair_tower（target 的塔修復完成）、load_ammo（任一塔裝入至少 1 發）、
        /// boss_near（巨獸進入 target 的 radius 範圍內）、open_valve（target 的蒸汽閥已開啟）、
        /// defeat_boss（場上沒有存活的巨獸；不需要 target）、
        /// clear_all_waves（所有波次都已生成且清除；不需要 target）。
        /// </summary>
        public string completion;

        /// <summary>
        /// 任務內容的起點：填另一個任務的 id 時，該任務步驟之後的所有步驟（例如獎勵、建造階段、波次）都屬於這個任務，
        /// Debug 跳到這個任務時從那裡開始。空白表示從這個任務自己的步驟開始。
        /// </summary>
        public string beginsAfter;

        /// <summary>
        /// true：場上沒有存活的巨獸時，不論完成條件是否成立都結束這個任務
        /// （避免巨獸在任務完成前就被擊倒，劇情卡在無法完成的任務）。
        /// </summary>
        public bool endWhenBossDefeated;

        public string target;
        public float radius;

        /// <summary>任務指引（黃線與外框）的目標 id；空白表示不指引。</summary>
        public string guideTarget;

        /// <summary>玩家身上有鉚釘時改指引的目標 id（例如撿到鉚釘後指向要裝填的塔）。</summary>
        public string guideTargetWhenCarrying;

        /// <summary>劇情中提到、尚未在場景中實作的互動物件（僅供參考，執行時不使用）。</summary>
        public string[] plannedInteractables;
    }

    [Serializable]
    public sealed class StoryStepDto
    {
        public const string Dialogue = "dialogue";
        public const string Quest = "quest";
        public const string Wave = "wave";
        public const string Unlock = "unlock";
        public const string Toast = "toast";
        public const string Reward = "reward";
        public const string BuildPhase = "build_phase";

        /// <summary>dialogue／quest／wave／unlock／toast／reward／build_phase。</summary>
        public string type;

        /// <summary>dialogue、quest：對話或任務 id；wave：波次 JSON 中的 waveId。</summary>
        public string id;

        /// <summary>unlock：要開放的物件 id。</summary>
        public string[] targets;

        /// <summary>build_phase：任務提示條的標題。</summary>
        public string title;

        /// <summary>
        /// toast：提示文字。reward：獲得獎勵時顯示的提示（可省略）。
        /// build_phase：任務提示條的說明，文字中的 {seconds} 會替換成剩餘秒數。
        /// </summary>
        public string text;

        /// <summary>toast、reward：提示顯示秒數；0 表示使用預設值。build_phase：建造階段的秒數（必須大於 0）。</summary>
        public float seconds;

        /// <summary>reward：獲得的能量。</summary>
        public int energy;

        /// <summary>reward：獲得的物品 id（每個 id 一個；同一 id 重複列出即獲得多個）。</summary>
        public string[] items;

        /// <summary>wave：恢復排程後，最多幾秒開始這一波。</summary>
        public float countdown;

        /// <summary>wave：true 表示這一波開始後暫停排程，直到這一波全部清除才進行下一步。</summary>
        public bool waitUntilCleared;

        /// <summary>
        /// wave：true 表示這一波開始後暫停排程（下一波要等劇情再次以 wave 步驟要求才開始），但不等待清除、立即進行下一步。
        /// </summary>
        public bool holdSchedule;
    }

    public static class LevelStoryParser
    {
        public const int SupportedVersion = 1;

        private static readonly HashSet<string> StepTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            StoryStepDto.Dialogue, StoryStepDto.Quest, StoryStepDto.Wave, StoryStepDto.Unlock, StoryStepDto.Toast,
            StoryStepDto.Reward, StoryStepDto.BuildPhase
        };

        private static readonly HashSet<string> CompletionTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            StoryQuestDto.RepairTower, StoryQuestDto.LoadAmmo, StoryQuestDto.BossNear, StoryQuestDto.OpenValve,
            StoryQuestDto.DefeatBoss, StoryQuestDto.ClearAllWaves
        };

        public static bool TryParse(string json, out LevelStoryDto story, out string error)
        {
            story = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "劇情 JSON 是空的。";
                return false;
            }

            try
            {
                story = JsonUtility.FromJson<LevelStoryDto>(json);
            }
            catch (Exception exception)
            {
                error = $"劇情 JSON 無法解析：{exception.Message}";
                return false;
            }

            if (!Validate(story, out error))
            {
                story = null;
                return false;
            }

            return true;
        }

        private static bool Validate(LevelStoryDto story, out string error)
        {
            if (story == null)
            {
                error = "劇情 JSON 沒有產生有效資料。";
                return false;
            }

            if (story.version != SupportedVersion)
            {
                error = $"不支援劇情 JSON 版本 {story.version}，目前版本為 {SupportedVersion}。";
                return false;
            }

            if (story.sequence == null || story.sequence.Length == 0)
            {
                error = "劇情沒有設定 sequence。";
                return false;
            }

            var dialogueIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dialogue in story.dialogues ?? Array.Empty<StoryDialogueDto>())
            {
                if (dialogue == null || string.IsNullOrWhiteSpace(dialogue.id) || !dialogueIds.Add(dialogue.id))
                {
                    error = "對話的 id 為空或重複。";
                    return false;
                }

                if (dialogue.mode != StoryDialogueDto.BlockingMode && dialogue.mode != StoryDialogueDto.RadioMode)
                {
                    error = $"對話 {dialogue.id} 的 mode 必須是 blocking 或 radio。";
                    return false;
                }

                if (dialogue.lines == null || dialogue.lines.Length == 0)
                {
                    error = $"對話 {dialogue.id} 沒有任何句子。";
                    return false;
                }
            }

            var questIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var quest in story.quests ?? Array.Empty<StoryQuestDto>())
            {
                if (quest == null || string.IsNullOrWhiteSpace(quest.id) || !questIds.Add(quest.id))
                {
                    error = "任務的 id 為空或重複。";
                    return false;
                }

                if (!CompletionTypes.Contains(quest.completion ?? string.Empty))
                {
                    error = $"任務 {quest.id} 的完成條件 {quest.completion} 不支援。";
                    return false;
                }

                var needsTarget = quest.completion != StoryQuestDto.LoadAmmo && quest.completion != StoryQuestDto.DefeatBoss &&
                                  quest.completion != StoryQuestDto.ClearAllWaves;
                if (needsTarget && string.IsNullOrWhiteSpace(quest.target))
                {
                    error = $"任務 {quest.id} 缺少 target。";
                    return false;
                }

                if (quest.completion == StoryQuestDto.BossNear && quest.radius <= 0f)
                {
                    error = $"任務 {quest.id} 的 radius 必須大於零。";
                    return false;
                }
            }

            foreach (var quest in story.quests)
            {
                if (!string.IsNullOrEmpty(quest.beginsAfter) && story.FindQuest(quest.beginsAfter) == null)
                {
                    error = $"任務 {quest.id} 的 beginsAfter {quest.beginsAfter} 不是已定義的任務。";
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(story.victoryDialogueId) && !dialogueIds.Contains(story.victoryDialogueId))
            {
                error = $"找不到勝利對話 {story.victoryDialogueId}。";
                return false;
            }

            for (var index = 0; index < story.sequence.Length; index++)
            {
                var step = story.sequence[index];
                if (step == null || !StepTypes.Contains(step.type ?? string.Empty))
                {
                    error = $"sequence 第 {index + 1} 步的 type 不支援。";
                    return false;
                }

                var valid = step.type switch
                {
                    StoryStepDto.Dialogue => dialogueIds.Contains(step.id ?? string.Empty),
                    StoryStepDto.Quest => questIds.Contains(step.id ?? string.Empty),
                    StoryStepDto.Wave => !string.IsNullOrWhiteSpace(step.id) && step.countdown >= 0f,
                    StoryStepDto.Unlock => step.targets != null && step.targets.Length > 0,
                    StoryStepDto.Toast => !string.IsNullOrWhiteSpace(step.text),
                    StoryStepDto.Reward => step.energy >= 0 && (step.energy > 0 || (step.items != null && step.items.Length > 0)),
                    StoryStepDto.BuildPhase => step.seconds > 0f,
                    _ => false
                };
                if (!valid)
                {
                    error = $"sequence 第 {index + 1} 步（{step.type} {step.id}）的設定不完整或引用不存在的 id。";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }
    }
}
