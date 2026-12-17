using System.Collections;
using System.Linq;
using System.Reflection;
using CyberWizard.Core;
using CyberWizard.Gameplay.Combat;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Towers;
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
    /// <summary>主角站姿、丟扳手攻擊、天空迷霧與勝利淡出、街區假房子。</summary>
    public sealed class Level1PlayerAndSkyPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Level_1.unity";

        private float _previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            LevelIntroSequence.SkipIntro = true;
            LevelStoryDirector.SkipStory = true;
            _previousTimeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousTimeScale;
            LevelIntroSequence.SkipIntro = false;
            LevelStoryDirector.SkipStory = false;
        }

        [UnityTest]
        public IEnumerator Player_StartsInIdlePoseAndThrownWrenchFliesStraightAndHitsEnemy()
        {
            yield return LoadLevel();

            var model = Object.FindObjectOfType<PlayerModelVisual>();
            Assert.That(model, Is.Not.Null);
            Assert.That(model.IsIdle, Is.True, "開場是靜止站姿。");

            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var attack = Object.FindObjectOfType<PrototypePlayerAttack>();
            var spawner = Object.FindObjectOfType<EnemySpawner>();
            var enemy = spawner.Spawn("enemy_level0", "test", "spawn_southwest", "path_upper", EnemyAgent.SiegeObjective);
            Assert.That(enemy, Is.Not.Null);
            yield return null;

            // 把敵人放在準心（畫面中央）方向、距玩家 6 單位的地面上。
            var aim = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).direction;
            aim.y = 0f;
            aim.Normalize();
            Assert.That(NavMesh.SamplePosition(player.transform.position + aim * 6f, out var hit, 3f, NavMesh.AllAreas), Is.True);
            enemy.GetComponent<NavMeshAgent>().Warp(hit.position);
            enemy.GetComponent<NavMeshAgent>().isStopped = true;
            yield return null;

            var healthBefore = enemy.CurrentHealth;
            var target = enemy.transform.position + Vector3.up * 1f;
            var wrench = attack.Throw(target - (player.transform.position + Vector3.up * 1.3f));
            Assert.That(wrench, Is.Not.Null);
            Assert.That(wrench.transform.Find("Wrench"), Is.Not.Null, "扳手有模型。");
            var start = wrench.transform.position;
            var deadline = Time.realtimeSinceStartup + 3f;
            while (wrench != null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(wrench == null, Is.True, "扳手打中後消失。");
            Assert.That(enemy.CurrentHealth, Is.LessThan(healthBefore), "扳手打中敵人造成傷害。");

            // 沒有目標時也能丟出，直線飛到射程後消失。
            Object.Destroy(enemy.gameObject);
            yield return null;
            var free = attack.Throw(Vector3.up + player.transform.forward);
            var origin = free.transform.position;
            var direction = free.transform.forward;
            yield return null;
            yield return null;
            if (free != null)
            {
                var offset = free.transform.position - origin;
                Assert.That(Vector3.Cross(direction, offset.normalized).magnitude, Is.LessThan(0.01f), "扳手沿直線飛行，不追蹤。");
            }

            Assert.That(start, Is.Not.EqualTo(Vector3.zero));
        }

        [UnityTest]
        public IEnumerator SkyFog_FollowsCameraAndFadesOutOnVictory()
        {
            yield return LoadLevel();

            var dome = Object.FindObjectOfType<SkyFogDome>();
            Assert.That(dome, Is.Not.Null, "場景有天空迷霧。");
            var renderer = dome.GetComponent<MeshRenderer>();
            Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("CyberWizard/SkyFog"));
            Assert.That(dome.Alpha, Is.EqualTo(1f));
            dome.FlowSpeed = 0.2f;
            Assert.That(renderer.sharedMaterial.GetFloat("_Speed"), Is.EqualTo(0.2f).Within(0.0001f), "流動速度可調整。");
            yield return null;
            Assert.That(Vector3.Distance(dome.transform.position, Camera.main.transform.position), Is.LessThan(0.01f), "天空球跟著主攝影機。");

            // 模擬勝利：GateDefenseFlow 進入 Ended。
            var flow = Object.FindObjectOfType<GateDefenseFlow>();
            typeof(GateDefenseFlow).GetMethod("ChangePhase", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(flow, new object[] { GamePhase.Ended });
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(dome.Alpha, Is.LessThan(1f).And.GreaterThan(0f), "勝利後開始淡出。");
            var deadline = Time.realtimeSinceStartup + 6f;
            while (!dome.IsFadedOut && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(dome.IsFadedOut, Is.True);
            Assert.That(dome.gameObject.activeSelf, Is.False, "淡出後關閉。");
        }

        [UnityTest]
        public IEnumerator Blocks_HaveFakeHousesAndTerraceNorthEdgesAreJumpable()
        {
            yield return LoadLevel();

            var houses = GameObject.Find("FakeHouses");
            Assert.That(houses, Is.Not.Null);
            Assert.That(houses.transform.childCount, Is.GreaterThan(100), "街區放了假房子。");
            Assert.That(houses.GetComponentInParent<RangeIndicatorIgnored>(), Is.Not.Null);

            // 防區平台頂面降到「剛好不被地面穿出」的高度：北緣（地形最高處）與地面高差小於跳躍高度 2。
            foreach (var name in new[] { "Terrace_05", "Terrace_07", "Terrace_09" })
            {
                var terrace = GameObject.Find(name).GetComponent<CyberWizard.Gameplay.Level.TerracePlatform>();
                var top = terrace.transform.position.y;
                var highestGround = float.NegativeInfinity;
                foreach (var point in terrace.Boundary)
                {
                    var world = terrace.transform.TransformPoint(new Vector3(point.x, 0f, point.y));
                    var ground = GameObject.Find("Ground_Upper").GetComponent<Collider>();
                    if (ground.Raycast(new Ray(world + Vector3.up * 50f, Vector3.down), out var hit, 100f))
                    {
                        highestGround = Mathf.Max(highestGround, hit.point.y);
                    }
                }

                Assert.That(top - highestGround, Is.InRange(0f, 2f), $"{name} 最低邊緣可跳上。");
            }
        }

        [UnityTest]
        public IEnumerator Tower_UsesModelAndTurnsFromDarkGreyToWhiteWhileRepairing()
        {
            yield return LoadLevel();

            var tower = GameObject.Find("Tower_09").GetComponent<FixedTowerCombat>();
            var geometry = tower.GetComponent<FixedTower>();
            var visual = tower.GetComponent<TowerModelVisual>();
            Assert.That(visual, Is.Not.Null);
            Assert.That(tower.transform.Find("Tower Model"), Is.Not.Null, "塔身換成 SM_Tower 模型。");
            Assert.That(tower.transform.Find("Gem Socket Model"), Is.Not.Null);
            Assert.That(geometry.BodyVisual.GetComponent<Renderer>().enabled, Is.False, "灰盒圓柱只隱藏畫面。");
            Assert.That(geometry.BodyVisual.GetComponent<Collider>().enabled, Is.True, "碰撞體保留。");
            Assert.That(geometry.VisualParts, Has.Some.Matches<Transform>(part => part.IsChildOf(tower.transform.Find("Tower Model"))), "外框描模型。");
            // Transform 本身可列舉（子物件），NUnit 會當成集合比較，所以用參考相等檢查。
            Assert.That(geometry.VisualParts.Any(part => part == geometry.BarrelVisual), Is.False);
            Assert.That(geometry.BarrelVisual.gameObject.activeSelf, Is.False, "塔不需要砲管。");

            yield return null;
            Assert.That(tower.IsRepaired, Is.False);
            Assert.That(visual.UnlockAmount, Is.EqualTo(0f), "封印的塔是黑灰色。");
            var block = new MaterialPropertyBlock();
            var modelRenderer = tower.transform.Find("Tower Model").GetComponentInChildren<MeshRenderer>();
            modelRenderer.GetPropertyBlock(block);
            Assert.That(block.GetColor("_BaseColor").r, Is.LessThan(0.3f));

            tower.AdvanceRepair(tower.RepairDuration * 0.5f);
            yield return new WaitForSeconds(1f);
            Assert.That(visual.UnlockAmount, Is.EqualTo(0.5f).Within(0.05f), "修復到一半時顏色在中間。");

            tower.Repair();
            yield return new WaitForSeconds(1f);
            Assert.That(visual.UnlockAmount, Is.EqualTo(1f), "修復完成後恢復原色。");
            modelRenderer.GetPropertyBlock(block);
            Assert.That(block.GetColor("_BaseColor"), Is.EqualTo(Color.white));
        }

        [UnityTest]
        public IEnumerator Hud_StatusPanelListsFiveLinesInOrderAndHelpIsAtBottomLeft()
        {
            yield return LoadLevel();

            var hud = Object.FindObjectOfType<GateDefenseHud>();
            var lines = hud.BuildStatusText().Split('\n');
            Assert.That(lines.Length, Is.EqualTo(5));
            Assert.That(lines[0], Does.Contain("能量："));
            Assert.That(lines[1], Does.StartWith("玩家血量："));
            Assert.That(lines[2], Does.StartWith("主鍋爐血量："));
            Assert.That(lines[3], Does.StartWith("目前波次："));
            Assert.That(lines[4], Does.StartWith("場上敵人："));

            // 批次模式不會呼叫 OnGUI（WaitForEndOfFrame 也不會結束）；有繪製時才檢查版面位置。
            yield return null;
            yield return null;
            if (hud.StatusPanelRect.width > 0f)
            {
                Assert.That(hud.StatusPanelRect.position, Is.EqualTo(Vector2.zero), "數據版面貼齊左上角。");
                Assert.That(hud.HelpPanelRect.x, Is.EqualTo(0f));
                Assert.That(hud.HelpPanelRect.yMax, Is.EqualTo(Screen.height).Within(0.5f), "操作說明貼齊左下角。");
            }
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
    }
}
