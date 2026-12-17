using System.Linq;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.Level;
using CyberWizard.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace CyberWizard.Tests
{
    public sealed class GateDefenseEditModeTests
    {
        [Test]
        public void Level1Schedule_HasTwoMinionWavesThenBossWave()
        {
            Assert.That(
                LevelScheduleLoader.TryLoadFromStreamingAssets("Levels/level1_rust_alley.json", out var schedule, out var error),
                Is.True,
                error);

            // 敵人數量與路線由使用者在 JSON 中調整（2026-11-29 起第一波只走路徑一），這裡只檢查不變的規則。
            // 2026-12-06 起：前三波（第一大波）之後接著第二大波（wave_bonus_01～03，巨獸被擊倒、建造階段結束後開始）。
            Assert.That(schedule.waves.Length, Is.EqualTo(6));
            Assert.That(schedule.waves.Select(wave => wave.waveId), Is.EqualTo(new[]
            {
                "wave_01", "wave_02", "wave_03", "wave_bonus_01", "wave_bonus_02", "wave_bonus_03"
            }));
            for (var index = 1; index < schedule.waves.Length; index++)
            {
                Assert.That(schedule.waves[index].startTime, Is.GreaterThan(schedule.waves[index - 1].startTime));
            }

            // 前兩波只有小兵；第三波有一隻巨獸，走路徑一。
            Assert.That(schedule.waves.Take(2).SelectMany(wave => wave.enemies).All(entry => entry.enemyTypeId == "enemy_level0"), Is.True);
            var bosses = schedule.waves[2].enemies.Where(entry => entry.enemyTypeId == "enemy_boss").ToArray();
            Assert.That(bosses.Length, Is.EqualTo(1));
            Assert.That(bosses[0].count, Is.EqualTo(1));
            Assert.That(bosses[0].pathId, Is.EqualTo("path_upper"));

            foreach (var entry in schedule.waves.SelectMany(wave => wave.enemies))
            {
                Assert.That(entry.spawnPointId, Is.EqualTo("spawn_southwest"));
                Assert.That(entry.count, Is.GreaterThan(0));
                Assert.That(entry.pathId, Is.EqualTo("path_upper").Or.EqualTo("path_right"));
                Assert.That(entry.objective, Is.EqualTo(EnemyAgent.SiegeObjective));
                Assert.That(entry.enemyTypeId, Is.EqualTo("enemy_level0").Or.EqualTo("enemy_level1").Or.EqualTo("enemy_boss"));
            }
        }

        [Test]
        public void LevelNavMesh_BuildsWalkableSlopeAndRoutesAroundObstacles()
        {
            var root = new GameObject("NavMesh Test Level");
            var navMesh = root.AddComponent<LevelNavMesh>();
            try
            {
                // 斜坡地面（繞 X 軸傾斜 5 度，北高南低）與一道擋在中間的牆。
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.SetParent(root.transform);
                ground.transform.localScale = new Vector3(40f, 1f, 40f);
                ground.transform.rotation = Quaternion.Euler(-5f, 0f, 0f);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(root.transform);
                wall.transform.position = new Vector3(0f, 2f, 0f);
                wall.transform.localScale = new Vector3(20f, 4f, 1f);
                wall.transform.rotation = ground.transform.rotation;

                Assert.That(navMesh.Build(), Is.True);
                Assert.That(navMesh.IsBuilt, Is.True);

                var south = new Vector3(0f, 0f, -12f);
                var north = new Vector3(0f, 0f, 12f);
                Assert.That(NavMesh.SamplePosition(south, out var start, 3f, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(north, out var end, 3f, NavMesh.AllAreas), Is.True);
                Assert.That(end.position.y, Is.GreaterThan(start.position.y + 1f), "北側應位於斜坡較高處。");

                var path = new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
                Assert.That(path.corners.Length, Is.GreaterThan(2), "路線應繞過牆，而不是直線穿過。");
                Assert.That(path.corners.Max(corner => Mathf.Abs(corner.x)), Is.GreaterThan(10f));
            }
            finally
            {
                navMesh.Clear();
                Object.DestroyImmediate(root);
            }
        }
    }
}
