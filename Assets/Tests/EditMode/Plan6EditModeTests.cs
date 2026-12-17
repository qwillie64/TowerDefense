using CyberWizard.Data;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.Items;
using CyberWizard.Gameplay.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CyberWizard.Tests
{
    /// <summary>開發規劃 6：物品欄、寶石狀態效果、劇情新步驟的解析（起步加速已於 2026-12-17 移除）。</summary>
    public sealed class Plan6EditModeTests
    {
        [Test]
        public void Inventory_StacksFillsLeftmostEmptySlotAndScrollSelectionWraps()
        {
            var rivet = LoadItem("Item_Rivet");
            var fire = LoadItem("Item_GemFire");
            var wind = LoadItem("Item_GemWind");
            var owner = new GameObject("Inventory Test");
            try
            {
                var inventory = owner.AddComponent<PlayerInventory>();
                Assert.That(inventory.SlotCount, Is.EqualTo(5));
                Assert.That(inventory.SelectedIndex, Is.EqualTo(0), "預設選取最左邊。");

                Assert.That(inventory.Add(rivet, 30), Is.EqualTo(30));
                Assert.That(inventory.Add(rivet, 20), Is.EqualTo(20));
                Assert.That(inventory.GetSlot(0).Count, Is.EqualTo(50), "同種物品疊加在同一格。");
                Assert.That(inventory.Add(fire, 1), Is.EqualTo(1));
                Assert.That(inventory.Add(wind, 1), Is.EqualTo(1));
                Assert.That(inventory.GetSlot(1).Item, Is.SameAs(fire));
                Assert.That(inventory.GetSlot(2).Item, Is.SameAs(wind));
                Assert.That(inventory.SelectedItem, Is.SameAs(rivet));

                // 鉚釘用完後該格變回空格，其他格子不移動；之後撿到的物品放進最左邊的空格。
                Assert.That(inventory.Remove(rivet, 50), Is.EqualTo(50));
                Assert.That(inventory.GetSlot(0).IsEmpty, Is.True);
                Assert.That(inventory.GetSlot(1).Item, Is.SameAs(fire));
                Assert.That(inventory.SelectedItem, Is.Null);
                inventory.Add(rivet, 5);
                Assert.That(inventory.GetSlot(0).Item, Is.SameAs(rivet));

                // 不疊加的物品（寶石）各佔一格。
                inventory.Add(fire, 1);
                Assert.That(inventory.GetSlot(3).Item, Is.SameAs(fire));
                Assert.That(inventory.CountOf(fire), Is.EqualTo(2));

                inventory.Select(-1);
                Assert.That(inventory.SelectedIndex, Is.EqualTo(4), "往左超出時循環到最右邊。");
                inventory.Select(5);
                Assert.That(inventory.SelectedIndex, Is.EqualTo(0), "往右超出時循環到最左邊。");
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void RivetCarrier_StoresRivetsInInventoryAndKeepsCapacity()
        {
            var owner = new GameObject("Carrier Test");
            try
            {
                var inventory = owner.AddComponent<PlayerInventory>();
                var carrier = owner.AddComponent<PlayerRivetCarrier>();
                var so = new SerializedObject(carrier);
                so.FindProperty("inventory").objectReferenceValue = inventory;
                so.FindProperty("rivetItem").objectReferenceValue = LoadItem("Item_Rivet");
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(carrier.Add(80), Is.EqualTo(50), "上限 50。");
                Assert.That(inventory.CountOf(carrier.RivetItem), Is.EqualTo(50));
                Assert.That(carrier.Remove(20), Is.EqualTo(20));
                Assert.That(inventory.GetSlot(0).Count, Is.EqualTo(30));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void GemAssets_FireBurnsAndWindSlows()
        {
            var fire = (GemDefinition)LoadItem("Item_GemFire");
            var wind = (GemDefinition)LoadItem("Item_GemWind");
            Assert.That(fire.ItemId, Is.EqualTo("gem_fire"));
            Assert.That(wind.ItemId, Is.EqualTo("gem_wind"));
            Assert.That(fire.HasBurn && !fire.HasSlow, Is.True);
            Assert.That(wind.HasSlow && !wind.HasBurn, Is.True);
            Assert.That(fire.GemMaterial, Is.Not.Null);
            Assert.That(wind.GemMaterial, Is.Not.Null);
            Assert.That(fire.IsStackable || wind.IsStackable, Is.False);
            Assert.That(LoadItem("Item_Rivet").IsStackable, Is.True);
        }

        [Test]
        public void StatusEffects_BurnDealsDamageOverTimeAndSlowExpires()
        {
            var fire = (GemDefinition)LoadItem("Item_GemFire");
            var wind = (GemDefinition)LoadItem("Item_GemWind");
            var status = new EnemyStatusEffects();
            Assert.That(status.SpeedMultiplier, Is.EqualTo(1f));

            status.Apply(fire);
            status.Apply(wind);
            Assert.That(status.IsBurning && status.IsSlowed, Is.True);
            Assert.That(status.SpeedMultiplier, Is.EqualTo(wind.SlowMultiplier));

            var total = 0f;
            for (var step = 0; step < 100; step++)
            {
                total += status.Tick(0.1f);
            }

            Assert.That(total, Is.EqualTo(fire.BurnDamagePerSecond * fire.BurnDuration).Within(0.01f), "灼燒總傷害 = 每秒傷害 × 持續秒數。");
            Assert.That(status.IsBurning, Is.False);
            Assert.That(status.IsSlowed, Is.False);
            Assert.That(status.SpeedMultiplier, Is.EqualTo(1f), "緩速結束後恢復。");

            // 再次命中時重新計時（不疊加）。
            status.Apply(fire);
            status.Tick(fire.BurnDuration * 0.5f);
            status.Apply(fire);
            var afterRefresh = 0f;
            for (var step = 0; step < 100; step++)
            {
                afterRefresh += status.Tick(0.1f);
            }

            Assert.That(afterRefresh, Is.EqualTo(fire.BurnDamagePerSecond * fire.BurnDuration).Within(0.01f));
        }

        [Test]
        public void StoryParser_AcceptsRewardBuildPhaseAndDefeatBoss()
        {
            const string valid = "{\"version\":1,\"quests\":[{\"id\":\"q\",\"title\":\"t\",\"completion\":\"defeat_boss\"}]," +
                                 "\"sequence\":[{\"type\":\"quest\",\"id\":\"q\"}," +
                                 "{\"type\":\"reward\",\"energy\":500,\"items\":[\"gem_fire\"]}," +
                                 "{\"type\":\"build_phase\",\"title\":\"b\",\"text\":\"{seconds}\",\"seconds\":60}]}";
            Assert.That(LevelStoryParser.TryParse(valid, out var story, out var error), Is.True, error);
            Assert.That(story.sequence[1].energy, Is.EqualTo(500));
            Assert.That(story.sequence[1].items, Is.EqualTo(new[] { "gem_fire" }));
            Assert.That(story.sequence[2].seconds, Is.EqualTo(60f));
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"seconds\":60", "\"seconds\":0"), out _, out _), Is.False,
                "build_phase 需要秒數。");
            Assert.That(LevelStoryParser.TryParse(valid.Replace("\"energy\":500,\"items\":[\"gem_fire\"]", "\"energy\":0"), out _, out _),
                Is.False, "reward 至少要有能量或物品。");
        }

        private static ItemDefinition LoadItem(string name)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Data/Items/{name}.asset");
            Assert.That(item, Is.Not.Null, name);
            return item;
        }
    }
}
