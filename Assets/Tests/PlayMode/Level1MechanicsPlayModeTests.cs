using System.Collections;
using System.Linq;
using CyberWizard.Core;
using CyberWizard.Gameplay.Combat;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.GameFlow;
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
    /// 第一關的機制：封印廢塔的修復、鉚釘彈藥與撿取、蒸汽排氣孔（阻擋與手動開啟）、
    /// 巨獸的鉚釘減傷與蒸汽軟化、灰化地面、南側下層改名。
    /// 輸入以元件的公開方法模擬（例如 ContinueRepair、TryLoadAmmo、TryOpenCurrentVent）。
    /// </summary>
    public sealed class Level1MechanicsPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Level_1.unity";
        private const string SpawnId = "spawn_southwest";

        private float _previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            // 自動化測試跳過開場動畫，關卡一就緒就開始。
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
        public IEnumerator Towers_StartSealedAndRepairByHoldingRForThreeSeconds()
        {
            yield return LoadLevel();

            var towers = Object.FindObjectsOfType<FixedTowerCombat>();
            Assert.That(towers.Length, Is.EqualTo(3));
            foreach (var each in towers)
            {
                Assert.That(each.IsRepaired, Is.False, $"{each.name} 一開始應為封印的廢塔。");
                Assert.That(each.Ammo, Is.EqualTo(each.InitialAmmo));
                Assert.That(each.InitialAmmo, each.TowerNumber == 9 ? Is.LessThan(50) : Is.EqualTo(50), "9 號塔因劇情彈藥較少，其餘塔 50 發。");
                Assert.That(each.RepairDuration, Is.EqualTo(3f));
                Assert.That(each.transform.Find("Seal Tape").gameObject.activeSelf, Is.True, "封印中應顯示封條。");
            }

            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var tower = AimAtTower(7);
            Assert.That(interactor.CurrentTower, Is.SameAs(tower));

            // 按住 1.5 秒：完成一半；放開：進度歸零。
            Assert.That(interactor.ContinueRepair(1.5f, true), Is.False);
            Assert.That(tower.RepairProgress, Is.EqualTo(0.5f).Within(0.001f));
            interactor.ContinueRepair(0.1f, false);
            Assert.That(tower.RepairProgress, Is.EqualTo(0f), "放開 R 後修復進度應歸零。");

            // 封印中不能升級，也不會攻擊。
            Assert.That(interactor.TryUpgrade(TowerPart.Turret), Is.EqualTo(TowerUpgradeResult.NotRepaired));

            // 連續按住滿 3 秒完成修復。
            Assert.That(interactor.ContinueRepair(1.5f, true), Is.False);
            Assert.That(interactor.ContinueRepair(1.4f, true), Is.False);
            Assert.That(interactor.ContinueRepair(0.2f, true), Is.True);
            Assert.That(tower.IsRepaired, Is.True);
            Assert.That(tower.transform.Find("Seal Tape").gameObject.activeSelf, Is.False, "修復後封條應消失。");
            Assert.That(towers.Count(each => each.IsRepaired), Is.EqualTo(1), "只修復指向的那座塔。");
        }

        [UnityTest]
        public IEnumerator Towers_ConsumeOneRivetPerShotAndStopAtZero()
        {
            yield return LoadLevel();

            var towers = Object.FindObjectsOfType<FixedTowerCombat>();
            foreach (var tower in towers)
            {
                tower.Repair();
            }

            Object.FindObjectOfType<BaseCore>().GetComponent<Vitality>().Initialize(1000000f);
            Time.timeScale = 20f;
            FixedTowerCombat emptied = null;
            yield return WaitUntil(() => (emptied = towers.FirstOrDefault(tower => tower.Ammo == 0)) != null, 60f);

            // 彈藥用完後停火：數量維持 0，不會變成負數。
            for (var frame = 0; frame < 30; frame++)
            {
                yield return null;
                Assert.That(emptied.Ammo, Is.EqualTo(0));
            }

            Assert.That(towers.All(tower => tower.Ammo >= 0 && tower.Ammo <= 50), Is.True);
            Assert.That(emptied.AmmoBar.Ratio, Is.EqualTo(0f), "彈藥用完時彈藥條為空。");
        }

        [UnityTest]
        public IEnumerator RivetPile_PickUpInZoneNineAndLoadIntoTowerWithT()
        {
            yield return LoadLevel();

            var pile = Object.FindObjectOfType<RivetPile>();
            var carrier = Object.FindObjectOfType<PlayerRivetCarrier>();
            var interactor = Object.FindObjectOfType<TowerUpgradeInteractor>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            Assert.That(pile, Is.Not.Null);
            Assert.That(carrier, Is.Not.Null);
            Assert.That(interactor.RivetCarrier, Is.SameAs(carrier));
            Assert.That(pile.Stock, Is.EqualTo(150));
            Assert.That(carrier.Carried, Is.EqualTo(0));

            // 鉚釘堆在 9 號防區的右下角（東南側）。
            var zone9 = Object.FindObjectsOfType<DefenseZone>().Single(zone => zone.ZoneNumber == 9);
            Assert.That(zone9.ContainsPoint(pile.transform.position), Is.True, "鉚釘堆應在 9 號防區內。");
            var zoneCenter = zone9.transform.position;
            Assert.That(pile.transform.position.x, Is.GreaterThan(zoneCenter.x));
            Assert.That(pile.transform.position.z, Is.LessThan(zoneCenter.z));

            // 走到鉚釘堆旁：撿到身上的上限 50。
            Teleport(player, pile.transform.position + new Vector3(1.5f, 1.5f, 0f));
            yield return null;
            yield return null;
            Assert.That(carrier.Carried, Is.EqualTo(50));
            Assert.That(pile.Stock, Is.EqualTo(100));

            // 指向塔按 T：身上的鉚釘全部放入塔中。
            var tower = AimAtTower(9);
            Assert.That(interactor.CurrentTower, Is.SameAs(tower));
            Assert.That(interactor.TryLoadAmmo(), Is.EqualTo(50));
            Assert.That(tower.Ammo, Is.EqualTo(tower.InitialAmmo + 50), "初始彈藥加上裝入的 50 發。");
            Assert.That(tower.AmmoBar.Ratio, Is.EqualTo(1f), "超過彈藥條容量時維持全滿。");
            Assert.That(carrier.Carried, Is.EqualTo(0));
            Assert.That(interactor.TryLoadAmmo(), Is.EqualTo(0), "身上沒有鉚釘時不裝填。");

            Teleport(player, pile.transform.position + new Vector3(1.5f, 1.5f, 0f));
            yield return null;
            yield return null;
            Assert.That(carrier.Carried, Is.EqualTo(50));
            Assert.That(pile.Stock, Is.EqualTo(50));
        }

        [UnityTest]
        public IEnumerator SteamVents_BlockEnemiesAndManualVentOpensWithR()
        {
            yield return LoadLevel();
            for (var frame = 0; frame < 3; frame++)
            {
                yield return null;
            }

            var vents = Object.FindObjectsOfType<SteamVent>();
            Assert.That(vents.Length, Is.EqualTo(4));
            var active = vents.Where(vent => vent.IsActive).ToList();
            var manual = vents.Where(vent => vent.PlayerCanOpen).ToList();
            Assert.That(active.Count, Is.EqualTo(2), "兩個排氣孔一開始就在噴蒸汽。");
            Assert.That(manual.Count, Is.EqualTo(2), "兩個排氣孔需要玩家手動開啟。");
            Assert.That(manual.All(vent => !vent.IsActive), Is.True);
            Assert.That(SteamVent.Active.Count, Is.EqualTo(2));

            // 運作中的排氣孔在 NavMesh 上挖洞：中心附近找不到可走的位置。
            foreach (var vent in active)
            {
                AssertBlocked(vent);
                Assert.That(SteamVent.IsInSteam(vent.transform.position + Vector3.right * 3.5f), Is.True);
                Assert.That(SteamVent.IsInSteam(vent.transform.position + Vector3.right * 8f), Is.False);
                Assert.That(vent.GetComponent<SteamVentVisual>().Steam.isPlaying, Is.True);
            }

            // 關閉的排氣孔可以通過。
            var closed = manual[0];
            Assert.That(NavMesh.SamplePosition(closed.transform.position, out _, 1.5f, NavMesh.AllAreas), Is.True);
            Assert.That(closed.GetComponent<SteamVentVisual>().Steam.isPlaying, Is.False);

            // 玩家靠近並指向，按 R 開啟。
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var cameraFollow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var ventInteractor = Object.FindObjectOfType<SteamVentInteractor>();
            Teleport(player, closed.transform.position + new Vector3(4f, 1.5f, 0f));
            cameraFollow.LookAt(closed.transform.position);
            ventInteractor.RefreshCurrentVent();
            Assert.That(ventInteractor.CurrentVent, Is.SameAs(closed), "靠近並指向時應選取排氣孔。");
            Assert.That(ventInteractor.TryOpenCurrentVent(), Is.True);
            Assert.That(closed.IsActive, Is.True);
            Assert.That(ventInteractor.TryOpenCurrentVent(), Is.False, "已開啟的排氣孔不能再開。");
            Assert.That(SteamVent.Active.Count, Is.EqualTo(3));
            for (var frame = 0; frame < 3; frame++)
            {
                yield return null;
            }

            AssertBlocked(closed);
            Assert.That(closed.GetComponent<SteamVentVisual>().Steam.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator Boss_ResistsRivetsAndIsSoftenedInSteam_PlayerDamageUnaffected()
        {
            yield return LoadLevel();
            for (var frame = 0; frame < 3; frame++)
            {
                yield return null;
            }

            var spawner = Object.FindObjectOfType<EnemySpawner>();
            var boss = spawner.Spawn("enemy_boss", "test", SpawnId, "path_upper", EnemyAgent.SiegeObjective);
            Assert.That(boss, Is.Not.Null);
            boss.Halt();
            Assert.That(boss.IsBoss, Is.True);
            Assert.That(boss.MaxHealth, Is.EqualTo(1000f));
            Assert.That(boss.GetComponent<NavMeshAgent>().speed, Is.EqualTo(3f), "巨獸速度與小兵相同。");
            Assert.That(boss, Is.InstanceOf<IRivetDamageReceiver>());

            // 平常：鉚釘減傷 10%；玩家攻擊（一般傷害）不受影響。
            Assert.That(boss.IsSoftened, Is.False);
            boss.TakeRivetDamage(100f);
            Assert.That(boss.CurrentHealth, Is.EqualTo(910f).Within(0.01f));
            boss.TakeDamage(100f);
            Assert.That(boss.CurrentHealth, Is.EqualTo(810f).Within(0.01f));

            // 在蒸汽範圍內（擋住的範圍外、蒸汽影響範圍內）：受到鉚釘傷害 +20%。
            var vent = Object.FindObjectsOfType<SteamVent>().First(each => each.IsActive);
            var steamSpot = vent.transform.position + Vector3.forward * 3.6f;
            Assert.That(NavMesh.SamplePosition(steamSpot, out var hit, 2f, NavMesh.AllAreas), Is.True);
            Assert.That(boss.GetComponent<NavMeshAgent>().Warp(hit.position), Is.True);
            Assert.That(SteamVent.IsInSteam(boss.transform.position), Is.True);
            Assert.That(boss.IsSoftened, Is.True);
            boss.TakeRivetDamage(100f);
            Assert.That(boss.CurrentHealth, Is.EqualTo(690f).Within(0.01f));
            boss.TakeDamage(100f);
            Assert.That(boss.CurrentHealth, Is.EqualTo(590f).Within(0.01f), "玩家攻擊在蒸汽中也不受影響。");

            // 小兵不受倍率影響。
            var minion = spawner.Spawn("enemy_level0", "test", SpawnId, "path_upper", EnemyAgent.SiegeObjective);
            minion.Halt();
            minion.TakeRivetDamage(10f);
            Assert.That(minion.CurrentHealth, Is.EqualTo(minion.MaxHealth - 10f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator GreyStains_AppearWhereEnemiesWalk()
        {
            yield return LoadLevel();
            Assert.That(GreyStainField.Count, Is.EqualTo(0));

            Time.timeScale = 20f;
            yield return WaitUntil(() => GreyStainField.Count > 5, 20f);
            var stain = Object.FindObjectOfType<GreyStainField>().transform.GetChild(0);
            Assert.That(stain.GetComponent<Collider>(), Is.Null, "灰斑沒有碰撞體。");
        }

        [UnityTest]
        public IEnumerator LowerLayer_IsNamedLowerAlleyNotUpperCity()
        {
            yield return LoadLevel();
            Assert.That(GameObject.Find("LowerAlleyDistrict"), Is.Not.Null);
            Assert.That(GameObject.Find("UpperCityDistrict"), Is.Null, "南側下層不是上城，上城在閘門後方。");
        }

        [UnityTest]
        public IEnumerator Intro_HoldSpaceOneSecondSkipsTheOpeningAnimation()
        {
            LevelIntroSequence.SkipIntro = false;
            yield return LoadLevel();

            var intro = Object.FindObjectOfType<LevelIntroSequence>();
            var flow = Object.FindObjectOfType<GateDefenseFlow>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var follow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var door = GameObject.Find("Gate_Door").transform;
            Assert.That(intro.IsPlaying, Is.True);
            Assert.That(intro.HoldToSkipSeconds, Is.EqualTo(1f));
            var raisedDoorY = door.position.y;

            // 開場前就按住的空白鍵不算。
            intro.HandleSkipKey(false, true, 2f);
            Assert.That(intro.IsPlaying, Is.True);
            Assert.That(intro.SkipProgress, Is.EqualTo(0f));

            // 按住 0.4 秒後放開：進度歸零，開場繼續。
            intro.HandleSkipKey(true, true, 0.1f);
            intro.HandleSkipKey(false, true, 0.3f);
            Assert.That(intro.SkipProgress, Is.EqualTo(0.4f).Within(0.001f));
            intro.HandleSkipKey(false, false, 0.02f);
            Assert.That(intro.SkipProgress, Is.EqualTo(0f));
            Assert.That(intro.IsPlaying, Is.True);

            // 長按 1 秒：跳過整段開場，閘門直接關閉、恢復玩家視角與操作並開始關卡。
            intro.HandleSkipKey(true, true, 0.5f);
            Assert.That(intro.IsPlaying, Is.True);
            intro.HandleSkipKey(false, true, 0.5f);
            Assert.That(intro.IsPlaying, Is.False, "長按 1 秒跳過開場動畫。");
            Assert.That(intro.WasSkipped, Is.True);
            Assert.That(door.position.y, Is.LessThan(raisedDoorY - 1f), "跳過後閘門已關閉。");
            Assert.That(follow.enabled, Is.True);
            Assert.That(player.InputEnabled, Is.True);
            yield return null;
            Assert.That(flow.CurrentPhase, Is.EqualTo(GamePhase.Wave), flow.FailureReason);
        }

        [UnityTest]
        public IEnumerator Intro_FadesInVisitsSpawnFogShowsGateClosingThenPansToPlayer()
        {
            LevelIntroSequence.SkipIntro = false;
            yield return LoadLevel();

            var intro = Object.FindObjectOfType<LevelIntroSequence>();
            var flow = Object.FindObjectOfType<GateDefenseFlow>();
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var follow = Object.FindObjectOfType<PrototypeCameraFollow>();
            var hud = Object.FindObjectOfType<GateDefenseHud>();
            var camera = follow.GetComponent<Camera>().transform;
            var door = GameObject.Find("Gate_Door").transform;
            var spawnPose = GameObject.Find("IntroPose_Spawn").transform;
            var gatePose = GameObject.Find("IntroPose_Gate").transform;
            Assert.That(intro, Is.Not.Null);

            // 開場中：波次尚未開始、玩家不能操作、跟隨攝影機停用、HUD 隱藏、畫面從黑幕開始。
            Assert.That(intro.IsPlaying, Is.True);
            Assert.That(flow.CurrentPhase, Is.EqualTo(GamePhase.Ready), "開場結束前不應開始波次。");
            Assert.That(player.InputEnabled, Is.False);
            Assert.That(follow.enabled, Is.False);
            Assert.That(hud.IsVisible, Is.False);
            Assert.That(intro.FadeAlpha, Is.GreaterThan(0.8f));
            var raisedDoorY = door.position.y;

            // 出生點灰霧一開始停止且清空（不預熱），到出生點時才湧出。
            var fog = GameObject.Find("Spawn_SouthWest/SpawnSmoke").GetComponent<ParticleSystem>();
            Assert.That(fog.isPlaying, Is.False);
            Assert.That(fog.particleCount, Is.EqualTo(0));
            var normalFogRate = fog.emission.rateOverTimeMultiplier;

            Time.timeScale = 4f;
            var stages = new System.Collections.Generic.List<int>();
            var closestToSpawn = float.MaxValue;
            var closestToGate = float.MaxValue;
            var fogBeforeSpawnStage = 0;
            var fogAtStageStart = -1;
            var overlayAtCut = Color.clear;
            var closedDoorY = raisedDoorY - 7.5f;
            var doorStartTime = -1f;
            var doorEndTime = -1f;
            var dropAtHalfTime = -1f;
            var sawShake = false;
            var maxDustParticles = 0;
            var doorClosedWhenDustAppeared = false;
            var deadline = Time.realtimeSinceStartup + 20f;
            while (flow.CurrentPhase != GamePhase.Wave && Time.realtimeSinceStartup < deadline)
            {
                if (intro.Stage != 0 && (stages.Count == 0 || stages[stages.Count - 1] != intro.Stage))
                {
                    stages.Add(intro.Stage);
                    if (intro.Stage == 4)
                    {
                        overlayAtCut = intro.OverlayColor;
                    }
                }

                if (intro.Stage < 3)
                {
                    fogBeforeSpawnStage = Mathf.Max(fogBeforeSpawnStage, fog.particleCount);
                }
                else if (intro.Stage == 3)
                {
                    if (fogAtStageStart < 0)
                    {
                        fogAtStageStart = fog.particleCount;
                    }
                }

                // 閘門：記錄開始下降與落到底的遊戲時間，以及下降到一半時間時已下降的距離。
                var doorY = door.position.y;
                if (doorStartTime < 0f && doorY < raisedDoorY - 0.0001f)
                {
                    doorStartTime = Time.time - Time.deltaTime;
                }

                if (doorStartTime >= 0f && doorEndTime < 0f && doorY <= closedDoorY + 0.0001f)
                {
                    doorEndTime = Time.time;
                }

                if (doorStartTime >= 0f && dropAtHalfTime < 0f && Time.time - doorStartTime >= 0.6f)
                {
                    dropAtHalfTime = raisedDoorY - doorY;
                }

                sawShake |= intro.IsShaking;
                if (intro.GateDust != null)
                {
                    if (maxDustParticles == 0)
                    {
                        doorClosedWhenDustAppeared = Mathf.Abs(raisedDoorY - door.position.y - 7.5f) < 0.01f;
                    }

                    maxDustParticles = Mathf.Max(maxDustParticles, intro.GateDust.particleCount);
                }

                closestToSpawn = Mathf.Min(closestToSpawn, Vector3.Distance(camera.position, spawnPose.position));
                closestToGate = Mathf.Min(closestToGate, Vector3.Distance(camera.position, gatePose.position));
                yield return null;
            }

            Assert.That(flow.CurrentPhase, Is.EqualTo(GamePhase.Wave), "開場結束後應開始波次。");
            Assert.That(stages, Is.EqualTo(new[] { 1, 2, 3, 4, 5 }), "開場應依序：淡入、移到出生點、灰霧湧出、閘門、移到玩家。");
            Assert.That(closestToSpawn, Is.LessThan(0.5f), "攝影機應移到左下角出生點鏡位。");

            // 灰霧：到出生點之前沒有，進入第 3 段的第一幀就已大量噴出（瞬間噴發）；轉場覆蓋為灰霧色（不是黑色）。
            Assert.That(fogBeforeSpawnStage, Is.EqualTo(0), "到出生點之前不應有灰霧。");
            Assert.That(fogAtStageStart, Is.GreaterThanOrEqualTo(180), "灰霧應從無到有瞬間噴發。");

            // 閘門：直接下降約 1.2 秒到底，由慢到快（一半時間時下降不到一半距離）。
            Assert.That(doorEndTime - doorStartTime, Is.EqualTo(1.2f).Within(0.25f), "閘門約 1.2 秒落到底。");
            Assert.That(dropAtHalfTime, Is.LessThan(7.5f * 0.4f), "閘門應由慢到快下降。");
            Assert.That(dropAtHalfTime, Is.GreaterThan(0f));
            Assert.That(intro.FogProgress, Is.EqualTo(1f).Within(0.001f));
            Assert.That(overlayAtCut.a, Is.GreaterThan(0.95f), "切到閘門時灰霧應蓋滿畫面。");
            Assert.That(overlayAtCut.r, Is.GreaterThan(0.4f), "蓋滿畫面的是灰霧色，不是黑色。");

            // 開場結束後灰霧恢復平常的噴發量並持續存在。
            Assert.That(fog.isPlaying, Is.True);
            Assert.That(fog.emission.rateOverTimeMultiplier, Is.EqualTo(normalFogRate).Within(0.001f));

            // 閘門落地後：從閘門底部散出灰塵、鏡頭震動。
            Assert.That(maxDustParticles, Is.GreaterThan(20), "閘門落地時應散出灰塵。");
            Assert.That(doorClosedWhenDustAppeared, Is.True, "灰塵應在閘門落地之後才出現。");
            Assert.That(sawShake, Is.True, "閘門落地時鏡頭應震動。");
            Assert.That(fog.main.prewarm, Is.True);
            Assert.That(closestToGate, Is.LessThan(0.5f), "應切換到閘門鏡位。");
            Assert.That(raisedDoorY - door.position.y, Is.EqualTo(7.5f).Within(0.01f), "閘門應從升起位置落下關閉。");

            // 開場結束：恢復操作與跟隨攝影機，HUD 顯示，攝影機在跟隨鏡位。
            Assert.That(intro.IsPlaying, Is.False);
            Assert.That(player.InputEnabled, Is.True);
            Assert.That(follow.enabled, Is.True);
            Assert.That(follow.GameplayActive, Is.True);
            Assert.That(hud.IsVisible, Is.True);
            follow.GetFollowPose(out var followPosition, out _);
            Assert.That(Vector3.Distance(camera.position, followPosition), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator Player_CanLookUpToNinetyDegreesAndMovesFaster()
        {
            yield return LoadLevel();

            var player = Object.FindObjectOfType<PrototypePlayerController>();
            var follow = Object.FindObjectOfType<PrototypeCameraFollow>();
            Assert.That(player.MoveSpeed, Is.EqualTo(11f), "移動速度 8 + 3。");
            Assert.That(follow.MinPitch, Is.LessThanOrEqualTo(-89f), "往上最多約 90 度。");

            // 看向正上方：俯仰角接近 -90，攝影機拉近但不鑽進地面。
            follow.LookAt(player.transform.position + Vector3.up * 100f);
            Assert.That(follow.Pitch, Is.LessThanOrEqualTo(-89f));
            var cameraPosition = follow.transform.position;
            var feet = player.GetComponent<CharacterController>().bounds.min.y;
            Assert.That(cameraPosition.y, Is.GreaterThan(feet), "往上看時攝影機不應低於玩家腳底（鑽進地面）。");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bars_TowersShowBeigeAmmoBarBelowHealthAndAllBarsAreUnlit()
        {
            yield return LoadLevel();

            foreach (var tower in Object.FindObjectsOfType<FixedTowerCombat>())
            {
                var health = tower.transform.Find("World Health Bar");
                Assert.That(health, Is.Not.Null, $"{tower.name} 應有血量條。");
                var ammoBar = tower.AmmoBar;
                Assert.That(ammoBar, Is.Not.Null, $"{tower.name} 應有彈藥條。");
                Assert.That(ammoBar.transform.parent, Is.SameAs(health), "彈藥條掛在血量條底下，跟著一起面向攝影機。");
                Assert.That(ammoBar.transform.localPosition.y, Is.LessThan(-0.1f), "彈藥條在血量條下方。");
                var beige = ammoBar.FillColor;
                Assert.That(beige.r, Is.GreaterThan(0.85f));
                Assert.That(beige.g, Is.GreaterThan(0.75f));
                Assert.That(beige.b, Is.InRange(0.45f, 0.75f), "彈藥條為米黃色。");
                Assert.That(ammoBar.Ratio, Is.EqualTo((float)tower.Ammo / tower.AmmoBarCapacity).Within(0.001f));
                if (tower.TowerNumber == 9)
                {
                    Assert.That(ammoBar.Ratio, Is.LessThan(1f), "9 號塔彈藥較少，彈藥條未滿。");
                }

                // 裝填後彈藥條跟著變長（每 5 發為 0.1）。
                var before = ammoBar.Ratio;
                tower.LoadAmmo(5);
                Assert.That(ammoBar.Ratio, Is.EqualTo(Mathf.Min(1f, before + 0.1f)).Within(0.001f), "裝填後彈藥條變長。");
            }

            // 所有數值條（塔、玩家、鍋爐、敵人）都使用不受光照的 Unlit 材質。
            var spawner = Object.FindObjectOfType<EnemySpawner>();
            var enemy = spawner.Spawn("enemy_level0", "test", SpawnId, "path_upper", EnemyAgent.SiegeObjective);
            enemy.Halt();
            yield return null;
            var bars = Object.FindObjectsOfType<WorldHealthBar>();
            Assert.That(bars.Length, Is.GreaterThanOrEqualTo(3 * 2 + 3), "三座塔（血量＋彈藥）、玩家、鍋爐、敵人。");
            foreach (var bar in bars)
            {
                foreach (var renderer in bar.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.GetComponentInParent<WorldHealthBar>() != bar)
                    {
                        continue;
                    }

                    Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("Universal Render Pipeline/Unlit"),
                        $"{bar.name}/{renderer.name} 應不受光照影響。");
                }
            }
        }

        private static void AssertBlocked(SteamVent vent)
        {
            Assert.That(NavMesh.SamplePosition(vent.transform.position, out _, 1.5f, NavMesh.AllAreas), Is.False,
                $"{vent.name} 中心附近不應有可走的 NavMesh。");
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
