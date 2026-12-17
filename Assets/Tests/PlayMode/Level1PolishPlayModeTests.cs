using System.Collections;
using System.Linq;
using CyberWizard.Data;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Towers;
using CyberWizard.Gameplay.Waves;
using CyberWizard.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace CyberWizard.Tests
{
    /// <summary>可提升項目：寶石特效、道路判定與格線對齊、外圍城市遠景。</summary>
    public sealed class Level1PolishPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Level_1.unity";

        [SetUp]
        public void SetUp()
        {
            LevelIntroSequence.SkipIntro = true;
            LevelStoryDirector.SkipStory = true;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator GemEffects_ShowHitBurstBurnAndSlowParticlesWhileActive()
        {
            yield return LoadLevel();
            var waves = Object.FindObjectOfType<WaveDirector>();
            Time.timeScale = 4f;
            yield return WaitUntil(() => waves.AliveCount > 0, 10f);
            Time.timeScale = 1f;
            var enemy = waves.AliveEnemies.First(each => each != null);
            var visual = enemy.GetComponent<EnemyStatusEffectVisual>();
            Assert.That(visual, Is.Not.Null, "生成的敵人帶有狀態特效。");
            Assert.That(visual.IsBurnPlaying || visual.IsSlowPlaying, Is.False);

#if UNITY_EDITOR
            var fire = AssetDatabase.LoadAssetAtPath<GemDefinition>("Assets/Data/Items/Item_GemFire.asset");
            var wind = AssetDatabase.LoadAssetAtPath<GemDefinition>("Assets/Data/Items/Item_GemWind.asset");
            enemy.ApplyGemEffect(fire);
            enemy.ApplyGemEffect(wind);
            Assert.That(visual.HitBurstTotal, Is.GreaterThan(0), "命中時噴出火花。");
            yield return null;
            Assert.That(visual.IsBurnPlaying, Is.True);
            Assert.That(visual.IsSlowPlaying, Is.True);

            var longest = Mathf.Max(fire.BurnDuration, wind.SlowDuration);
            yield return new WaitForSeconds(longest + 0.3f);
            if (enemy != null && enemy.IsAlive)
            {
                Assert.That(visual.IsBurnPlaying || visual.IsSlowPlaying, Is.False, "效果結束後停止特效。");
            }
#endif
        }

        [UnityTest]
        public IEnumerator Roads_UseRoundedSurfaceAndBuilderSnapsToGrid()
        {
            yield return LoadLevel();
            var roads = Object.FindObjectOfType<RoadNetwork>();
            var vent = Object.FindObjectsOfType<SteamVent>().First(v => v.PlayerCanOpen);
            Assert.That(roads.IsOnRoad(vent.transform.position), Is.True);
            Assert.That(roads.IsOnRoad(vent.Valve.position), Is.False);

            // 路面網格內的每個三角形中心都判定在路上；網格外框四角之外不在路上。
            var mesh = roads.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            for (var index = 0; index < triangles.Length; index += 3 * 17)
            {
                var centroid = (vertices[triangles[index]] + vertices[triangles[index + 1]] + vertices[triangles[index + 2]]) / 3f;
                Assert.That(roads.IsOnRoad(roads.transform.TransformPoint(centroid)), Is.True, $"三角形 {index / 3} 的中心應在路上。");
            }

            var bounds = mesh.bounds;
            var outside = roads.transform.TransformPoint(bounds.max + new Vector3(5f, 0f, 5f));
            Assert.That(roads.IsOnRoad(outside), Is.False);
            Assert.That(roads.IsOnRoad(outside, 3f), Is.False);

            Assert.That(TowerBuilder.SnapToGrid(new Vector3(1.4f, 3.3f, -2.6f), 1f), Is.EqualTo(new Vector3(1f, 3.3f, -3f)));
            Assert.That(TowerBuilder.SnapToGrid(new Vector3(1.4f, 3.3f, -2.6f), 0f), Is.EqualTo(new Vector3(1.4f, 3.3f, -2.6f)));
        }

        [UnityTest]
        public IEnumerator CityBackdrop_SurroundsMapOutsidePlayAreaAndCastle()
        {
            yield return LoadLevel();
            var backdrop = Object.FindObjectOfType<CityBackdrop>();
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.PlacedBuildingCount, Is.GreaterThan(100));
            var renderer = backdrop.GetComponent<MeshRenderer>();
            Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(2));
            Assert.That(renderer.sharedMaterials.All(material => material != null), Is.True);
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.That(backdrop.GetComponent<Collider>(), Is.Null, "遠景沒有碰撞。");

            // 建築頂點都在地圖範圍（±140）與城堡區域之外。
            var mesh = backdrop.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            foreach (var vertexIndex in mesh.GetTriangles(0).Distinct())
            {
                var point = backdrop.transform.TransformPoint(vertices[vertexIndex]);
                Assert.That(Mathf.Abs(point.x) >= 140f || Mathf.Abs(point.z) >= 140f, Is.True, $"建築頂點 {point} 在地圖範圍內。");
                var inCastle = point.x > -90f && point.x < 100f && point.z > 120f && point.z < 280f;
                Assert.That(inCastle, Is.False, $"建築頂點 {point} 擋住城堡。");
            }

            // 地圖最低處之下有暗色地面。
            var groundTop = mesh.GetTriangles(1).Select(i => backdrop.transform.TransformPoint(vertices[i]).y).Max();
            Assert.That(groundTop, Is.LessThan(-21f));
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
    }
}
