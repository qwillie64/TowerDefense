using System.Collections;
using System.Linq;
using CyberWizard.Data;
using CyberWizard.Gameplay.Combat;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Items;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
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
    /// <summary>
    /// 開發規劃 6（第一關場景）：建塔（街區、道路、距離、能量）、寶石鑲嵌與效果、物品欄與 T 鍵、
    /// 道路外側的蒸汽開關與連線提示。輸入以元件的公開方法模擬。
    /// </summary>
    public sealed class Level1Plan6PlayModeTests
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
        }

        [UnityTest]
        public IEnumerator Builder_OnlyBuildsOnBlocksWithinFifteenUnitsAndCostsThreeHundred()
        {
            yield return LoadLevel();

            var builder = Object.FindObjectOfType<TowerBuilder>();
            var wallet = Object.FindObjectOfType<ResourceWallet>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var roads = Object.FindObjectOfType<RoadNetwork>();
            var vent = Object.FindObjectsOfType<SteamVent>().First(each => each.PlayerCanOpen);
            Assert.That(builder.BuildCost, Is.EqualTo(300));
            Assert.That(builder.MaxBuildDistance, Is.EqualTo(15f));
            wallet.Add(500);

            // 道路上不能建：取排氣孔（路中央）沿道路方向 6 單位的路面（開關在道路外側，垂直於道路方向）。
            var across = vent.Valve.position - vent.transform.position;
            across.y = 0f;
            var roadPoint = vent.transform.position + Vector3.Cross(Vector3.up, across.normalized) * 6f;
            Teleport(player, roadPoint + Vector3.up * 1.5f);
            Assert.That(roads.IsOnRoad(roadPoint), Is.True);
            Assert.That(builder.EvaluatePlacement(roadPoint, out _), Is.EqualTo(BuildPlacementResult.OnRoad));

            // 在玩家附近的街區找一個可建造的位置。
            var spot = FindValidSpot(builder, player.transform.position, 14f);
            Assert.That(spot.HasValue, Is.True, "玩家 15 單位內應有可建造的街區地面。");
            Assert.That(roads.IsOnRoad(spot.Value), Is.False);

            // 超出 15 單位不能建：把玩家移遠。
            var away = (spot.Value - player.transform.position);
            away.y = 0f;
            Teleport(player, spot.Value - away.normalized * 16f + Vector3.up * 1.5f);
            Assert.That(builder.EvaluatePlacement(spot.Value, out _), Is.EqualTo(BuildPlacementResult.TooFar));
            Teleport(player, spot.Value - away.normalized * 9f + Vector3.up * 1.5f);
            Assert.That(builder.EvaluatePlacement(spot.Value, out _), Is.EqualTo(BuildPlacementResult.Valid));

            // 建造：扣 300 能量，新塔立即運作（已修復、有初始鉚釘）、加入互動清單。
            var before = wallet.Balance;
            var tower = builder.Build(spot.Value);
            Assert.That(tower, Is.Not.Null);
            Assert.That(wallet.Balance, Is.EqualTo(before - 300));
            Assert.That(tower.IsRepaired, Is.True);
            Assert.That(tower.Ammo, Is.EqualTo(tower.InitialAmmo).And.GreaterThan(0));
            Assert.That(tower.TowerNumber, Is.EqualTo(10));
            Assert.That(tower.gameObject.activeInHierarchy, Is.True);
            Assert.That(interactor.Towers, Does.Contain(tower));
            Assert.That(builder.IsBuildMode, Is.False);
            yield return null;

            // 同一位置已被新塔佔據（準心會落在塔上而非地面）；能量不足時不能建。
            Assert.That(builder.EvaluatePlacement(spot.Value, out _), Is.Not.EqualTo(BuildPlacementResult.Valid));
            var another = FindValidSpot(builder, player.transform.position, 14f);
            wallet.TrySpend(wallet.Balance);
            if (another.HasValue)
            {
                Assert.That(builder.EvaluatePlacement(another.Value, out _), Is.EqualTo(BuildPlacementResult.NotEnoughEnergy));
                Assert.That(builder.Build(another.Value), Is.Null);
            }

            // 鎖定時不能進入建塔模式。
            builder.BuildLocked = true;
            builder.SetBuildMode(true);
            Assert.That(builder.IsBuildMode, Is.False);
            builder.BuildLocked = false;
            builder.SetBuildMode(true);
            Assert.That(builder.IsBuildMode, Is.True);
            Assert.That(player.AttackEnabled, Is.False, "建塔模式停用左鍵攻擊。");
            builder.SetBuildMode(false);
            Assert.That(player.AttackEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator Gems_SelectedGemSocketsWithTAndRivetsBurnOrSlowEnemies()
        {
            yield return LoadLevel();

            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var inventory = Object.FindObjectOfType<PlayerInventory>();
            var carrier = Object.FindObjectOfType<PlayerRivetCarrier>();
            var catalog = LoadCatalog();
            var fire = (GemDefinition)catalog.Single(each => each.ItemId == "gem_fire");
            var wind = (GemDefinition)catalog.Single(each => each.ItemId == "gem_wind");
            var tower = AimAtTower(9);
            Assert.That(interactor.CurrentTower, Is.SameAs(tower));

            // 物品欄：鉚釘在最左格（預設選取），寶石放在右邊的空格。
            carrier.Add(10);
            inventory.Add(fire, 1);
            inventory.Add(wind, 1);
            Assert.That(inventory.GetSlot(0).Item, Is.SameAs(carrier.RivetItem));
            Assert.That(inventory.SelectedItem, Is.SameAs(carrier.RivetItem));
            var view = Object.FindObjectOfType<InventoryHotbarView>();
            view.Refresh();
            Assert.That(view.GetCountText(0), Is.EqualTo("10"), "可疊加的物品顯示數量。");
            Assert.That(view.GetCountText(1), Is.Empty, "寶石不疊加、不顯示數量。");
            Assert.That(view.IsSlotHighlighted(0), Is.True);

            // 選取寶石時 T 鑲嵌寶石（封印中的塔不行）。
            inventory.Select(1);
            interactor.UseSelectedItem();
            Assert.That(tower.SocketedGem, Is.Null, "封印中的塔不能鑲嵌。");
            tower.Repair();
            interactor.GemSocketLocked = true;
            Assert.That(interactor.TrySocketGem(fire), Is.EqualTo(GemSocketResult.Locked));
            interactor.GemSocketLocked = false;
            var ammoBefore = tower.Ammo;
            interactor.UseSelectedItem();
            Assert.That(tower.SocketedGem, Is.SameAs(fire));
            Assert.That(tower.Ammo, Is.EqualTo(ammoBefore), "選取寶石時 T 不裝填鉚釘。");
            Assert.That(inventory.CountOf(fire), Is.EqualTo(0));
            Assert.That(inventory.GetSlot(1).IsEmpty, Is.True);
            Assert.That(tower.GetComponentInChildren<TowerGemVisual>(), Is.Not.Null, "塔頂顯示寶石。");
            inventory.Select(2);
            Assert.That(interactor.TrySocketGem(wind), Is.EqualTo(GemSocketResult.AlreadyHasGem), "每座塔一顆。");

            // 選取鉚釘時 T 裝填；選取空格時不做事。
            inventory.Select(1);
            interactor.UseSelectedItem();
            Assert.That(carrier.Carried, Is.EqualTo(10));
            inventory.Select(0);
            interactor.UseSelectedItem();
            Assert.That(carrier.Carried, Is.EqualTo(0));
            Assert.That(tower.Ammo, Is.EqualTo(ammoBefore + 10));

            // 鑲有寶石的鉚釘命中：火 = 灼燒、風 = 緩速（移動速度降低）。
            var spawner = Object.FindObjectOfType<EnemySpawner>();
            var enemy = spawner.Spawn("enemy_level0", "test", "spawn_southwest", "path_upper", EnemyAgent.SiegeObjective);
            yield return null;
            var health = enemy.CurrentHealth;
            Fire(enemy, fire);
            yield return WaitUntil(() => enemy.Status.IsBurning, 2f);
            var afterHit = enemy.CurrentHealth;
            yield return new WaitForSeconds(1f);
            Assert.That(enemy.CurrentHealth, Is.LessThan(afterHit), "灼燒持續扣血。");
            Assert.That(afterHit, Is.LessThan(health));

            var agent = enemy.GetComponent<NavMeshAgent>();
            var normalSpeed = agent.speed;
            Fire(enemy, wind);
            yield return WaitUntil(() => enemy.Status.IsSlowed, 2f);
            yield return null;
            Assert.That(agent.speed, Is.EqualTo(normalSpeed * wind.SlowMultiplier).Within(0.01f));
            yield return new WaitForSeconds(wind.SlowDuration + 0.2f);
            Assert.That(agent.speed, Is.EqualTo(normalSpeed).Within(0.01f), "緩速結束後恢復速度。");
        }

        [UnityTest]
        public IEnumerator SteamValves_AreOffRoadAndPointingShowsLinkLineAndOutline()
        {
            yield return LoadLevel();
            yield return null;

            var roads = Object.FindObjectOfType<RoadNetwork>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var cameraFollow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var ventInteractor = Object.FindObjectOfType<SteamVentInteractor>();
            var hint = Object.FindObjectOfType<SteamVentLinkHint>();
            var manual = Object.FindObjectsOfType<SteamVent>().Where(each => each.PlayerCanOpen).ToArray();
            Assert.That(manual.Length, Is.EqualTo(2));
            foreach (var vent in manual)
            {
                Assert.That(vent.Valve, Is.Not.Null);
                Assert.That(roads.IsOnRoad(vent.transform.position), Is.True, "管線（排氣孔）在路上。");
                Assert.That(roads.IsOnRoad(vent.Valve.position), Is.False, "開關在道路外側。");
            }

            var front = manual.OrderBy(each => each.transform.position.x).First();

            // 指向開關：顯示連線與外框；距離開關夠近即可開啟。
            var outward = front.Valve.position - front.transform.position;
            outward.y = 0f;
            Teleport(player, front.Valve.position + outward.normalized * 4f + Vector3.up * 1.5f);
            cameraFollow.LookAt(front.Valve.position + Vector3.up * 0.8f);
            ventInteractor.RefreshCurrentVent();
            Assert.That(ventInteractor.AimedVent, Is.SameAs(front));
            yield return null;
            Assert.That(hint.ShownVent, Is.SameAs(front));
            Assert.That(hint.Line.enabled, Is.True);
            Assert.That(Vector3.Distance(hint.Line.GetPosition(0), front.transform.position), Is.LessThan(1f));
            Assert.That(Vector3.Distance(hint.Line.GetPosition(1), front.Valve.position), Is.LessThan(1.5f));
            Assert.That(hint.IsOutlineVisible(front), Is.True);

            // 指向別處：提示消失。
            cameraFollow.LookAt(player.transform.position + Vector3.up * 100f);
            ventInteractor.RefreshCurrentVent();
            yield return null;
            Assert.That(hint.ShownVent, Is.Null);
            Assert.That(hint.Line.enabled, Is.False);
            Assert.That(hint.IsOutlineVisible(front), Is.False);

            // 指向管線（路上的格柵）：同樣顯示連線。
            Teleport(player, front.transform.position + new Vector3(4f, 1.5f, 0f));
            cameraFollow.LookAt(front.transform.position);
            ventInteractor.RefreshCurrentVent();
            yield return null;
            Assert.That(hint.ShownVent, Is.SameAs(front));
            Assert.That(ventInteractor.TryOpenCurrentVent(), Is.True);
            Assert.That(front.IsActive, Is.True);
        }

        [UnityTest]
        public IEnumerator Castle_StandsBehindTheGate()
        {
            yield return LoadLevel();

            var castle = GameObject.Find("Castle");
            var gate = GameObject.Find("Gate_Door");
            Assert.That(castle, Is.Not.Null);
            var renderers = castle.GetComponentsInChildren<Renderer>();
            Assert.That(renderers.Length, Is.GreaterThan(0));
            var bounds = renderers[0].bounds;
            foreach (var each in renderers)
            {
                bounds.Encapsulate(each.bounds);
            }

            var gateBounds = gate.GetComponent<Collider>().bounds;
            Assert.That(bounds.min.z, Is.GreaterThan(gateBounds.max.z), "城堡在閘門後方（北側）。");
            Assert.That(Mathf.Abs(bounds.center.x - gateBounds.center.x), Is.LessThan(1f), "城堡正對閘門。");
            Assert.That(castle.GetComponentsInChildren<Collider>().Length, Is.EqualTo(0), "背景城堡沒有碰撞。");
        }

        private static void Fire(EnemyAgent enemy, GemDefinition gem)
        {
            var origin = enemy.transform.position + Vector3.up * 3f;
            RivetProjectile.Spawn(origin, Vector3.down, enemy, 1f, 50f, null, Vector3.one * 0.3f, gem);
        }

        private static Vector3? FindValidSpot(TowerBuilder builder, Vector3 around, float maxRadius)
        {
            for (var radius = 6f; radius <= maxRadius; radius += 2f)
            {
                for (var angle = 0; angle < 360; angle += 15)
                {
                    var direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    var point = around + direction * radius;
                    if (builder.EvaluatePlacement(point, out var ground) == BuildPlacementResult.Valid)
                    {
                        return ground;
                    }
                }
            }

            return null;
        }

        private static ItemDefinition[] LoadCatalog()
        {
            var director = Object.FindObjectOfType<LevelStoryDirector>(true);
            var field = typeof(LevelStoryDirector).GetField("itemCatalog",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (ItemDefinition[])field.GetValue(director);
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

            Assert.That(condition(), Is.True, "等待條件逾時。");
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
