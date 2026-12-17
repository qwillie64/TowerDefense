# 開發實作報告

本文件依 `CLAUDE.md` 第 3 節累積記錄每項功能的實作內容。狀態用語：**已完成**、**部分完成**、**尚未實作**、**尚未驗證**。

> 2026-11-27：敵人移動改用 NavMesh，輸入集中到 `GameInput`，並移除沒有使用的程式碼；`EnemyMovementMotor`、`GroundGravity`、`EnemyStatusController` 已刪除。下文提到這些類別的段落是當時的紀錄，詳見最後一節「技術債整理：輸入集中、敵人改用 NavMesh、移除殘留程式碼」。
>
> 2026-11-26：專案結構已調整，原本 `Assets/_Project/` 底下的資料夾移到 `Assets/` 下，本文件中的路徑已全部同步改寫。舊場景 `VerticalSlice`、`SampleScene` 以及只服務它們的程式碼已刪除。下文中提到 `VerticalSlice` 的段落是當時的紀錄，詳見「移除舊版場景與已棄用程式碼」與「專案資料夾結構調整」兩節。

---

## 第一關「鏽巷」灰盒場景（Level_1）

- 紀錄日期：2026-11-22（同日五次修訂：地圖改為 256 × 256 正方形、南側保留上城區、改為上下兩層並移除入口大門、鏽巷整體傾斜而防區保持水平、依 `Ref/level_1_map_v2.png` 改版，見「修改紀錄」）
- 狀態：**已完成**（灰盒階段）。敵人與波次見下一節；塔攻擊、升級、玩家、HUD 與小地圖見第三節「第一關塔攻擊、升級、地面路標、玩家與小地圖」（2026-11-26）。
- 需求來源：`Ref/level_1.txt`、`Ref/第一關地圖.png`；目前配置以 `Ref/level_1_map_v2.png` 為準。

### 功能目的

建立第一關的 3D 灰盒場景，用基本幾何確認地圖配置：外圍高牆、北側黃銅閘門（不可通行）、南側位於下層的上城區（以連續的斜向擋土牆分隔，兩層之間沒有通道）、北高南低的傾斜地形、Y 字形巷弄道路、建築街區、六座鍋爐、三座固定防禦塔（5、7、9 號），以及三個位於水平平台上的防區。場景只提供配置與辨識用途，鍋爐沒有任何遊戲規則。

### 使用技術

- Unity 2022.3.62f3、URP 14.0.12。**沒有新增任何外部套件。**
- 場景物件使用 Unity 內建 Primitive（Cube、Cylinder）；上層與下層地面改用 `TerracePlatform` 產生的多邊形網格，以配合斜向的上下層交界。
- 材質：URP Lit（實體物件）與 URP Unlit（半透明標示與外框線），共 18 個材質資產（新增 `Blockout_Boiler`；`Blockout_Crossroads` 目前已無物件使用，仍保留）。2026-11-26（晚） 道路改用 `Materials/Level1Environment/Env_RoadCobblestone`，`Blockout_Road` 也已無物件使用，仍保留（見「道路無縫銜接與鵝卵石路面」一節）。
- 防區：自訂 `DefenseZone` 元件，以 Ear Clipping 三角化產生填色 `Mesh`，外框使用 `LineRenderer`。
- 水平平台：自訂 `TerracePlatform` 元件，把多邊形擠出成柱體網格（頂面加側壁），並以同一個網格作為 `MeshCollider`。
- 傾斜地形：把鏽巷的地形物件放在同一個旋轉過的父物件 `SlopedTerrain` 底下，整體坡度只由這個父物件的 X 軸旋轉決定。
- 文字標籤：內建 `TextMesh` 搭配內建字型 `LegacyRuntime.ttf`（未使用 TextMeshPro，避免匯入 TMP Essentials）。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- 攝影機：正交投影，自訂 `TopDownMapCamera` 依畫面比例自動取景。2026-11-26 起這台攝影機改名為 `Minimap Camera`，執行時縮成畫面右上角的小地圖；主畫面改為跟隨玩家的第三人稱攝影機（見第三節）。
- 環境光使用 Flat 模式，不需要烘焙光照。2026-11-26 環境光與平行光已調暗，見「敵方路線發光、流動動畫與環境光調暗」一節。

### 實作方式

**新增腳本（皆在既有的 `CyberWizard.Runtime` 組件內）**

| 檔案 | 責任 |
| --- | --- |
| `Assets/Scripts/Gameplay/Level/DefenseZone.cs` | 保存防區編號與邊界頂點；在 `OnEnable`／`OnValidate` 時重建填色網格與外框線。網格標記為 `DontSave`，不寫入場景檔。 |
| `Assets/Scripts/Gameplay/Level/PolygonTriangulator.cs` | 純靜態工具：計算多邊形有向面積，並以 Ear Clipping 切分簡單多邊形（支援凹多邊形與順／逆時針輸入）。 |
| `Assets/Scripts/Gameplay/Level/FixedTower.cs` | 保存塔號，並把 Inspector 上的尺寸參數套用到基座、塔身、砲管三個子物件（2026-11-26 新增可選的砲塔樞紐與砲口）。攻擊、血量與升級由 `FixedTowerCombat` 負責（見第三節）。 |
| `Assets/Scripts/Presentation/TopDownMapCamera.cs` | 依地圖中心、地圖範圍與目前長寬比計算 Orthographic Size 與攝影機位置；只有長寬比改變時才重新計算。 |
| `Assets/Scripts/Gameplay/Level/PolygonPrism.cs` | 純靜態工具：把多邊形擠出成柱體網格資料（水平頂面加往下延伸的側壁），側壁法線一律朝外。頂面三角化沿用 `PolygonTriangulator`。 |
| `Assets/Scripts/Gameplay/Level/TerracePlatform.cs` | 水平平台（地形）：保存邊界頂點與側壁深度，產生平台網格並同步更新同物件上的 `MeshCollider`。網格標記為 `DontSave`；Inspector 修改後延到下一次 `Update` 才重建，避免在 `OnValidate` 中更新碰撞。平台與防區是分開的資料。 |
| `Assets/Tests/EditMode/PolygonTriangulatorTests.cs` | 三角化工具的 EditMode 測試（4 項）。 |
| `Assets/Tests/EditMode/PolygonPrismTests.cs` | 柱體網格工具的 EditMode 測試（3 項）：面數、深度、正面方向與法線朝外。 |

**場景階層（`Assets/Scenes/Level_1.unity`，含波次系統物件，整個場景共 124 個 GameObject（2026-11-26（晚） 六段方塊道路合併為 `Road_Network` 後為 119 個）；波次相關物件見下一節，玩家、攝影機與塔的戰鬥物件見第三節）**

```text
Main Camera                  # 2026-11-26 新增：第三人稱跟隨（PrototypeCameraFollow）+ AudioListener
Minimap Camera               # 原本的全圖俯視攝影機：TopDownMapCamera + MinimapView（右上角小地圖）
Player                       # 2026-11-26 新增，見第三節
Directional Light
Level1_Map
├─ SlopedTerrain             # 旋轉 X = −2°，北高南低；子物件使用本地座標
│  ├─ Ground                 # Ground_Upper（鏽巷地面，TerracePlatform 多邊形，南緣沿斜向擋土牆）
│  ├─ Roads                  # Road_Network（RoadNetwork，2026-11-26（晚） 取代原本六段方塊道路
│  │                         # Road_GateApproach／WestDiagonal／EastDiagonal／InnerLink／South／EastLink）
│  ├─ Walls                  # Wall_North_West/East、Wall_West、Wall_East、
│  │                         # Wall_South（斜向擋土牆，連續無缺口）
│  ├─ Gate_Brass             # Gate_Door、Gate_Pillar_*、Gate_FlankWall_*、Gate_Barrier、
│  │                         # NoPassZone_Gate（紅色禁區）、Gate_Core（Label_Gate 已於 2026-11-26 刪除）
│  ├─ Industrial             # Pipe_NorthWest、Pipe_NorthEast、Pipe_NorthEast_Riser、Pipe_East
│  └─ Buildings              # Block_Central（5 棟）、Block_West（4 棟）、Block_East（1 棟）
├─ Terraces                  # Terrace_05、Terrace_07、Terrace_09（水平平台，含 MeshCollider）
├─ DefenseZones              # DefenseZone_05、DefenseZone_07、DefenseZone_09（各含 Label）
├─ Towers                    # Tower_05、Tower_07、Tower_09（各含 Base、Body、Turret/Barrel、
│                            # Turret/Muzzle/MuzzleFlash、Label；FixedTower + FixedTowerCombat）
├─ Boilers                   # Boiler_01～06（各含 Body、Cap）
├─ UpperCityDistrict         # LowerDistrict_Ground（下層地面，墨綠色，TerracePlatform 多邊形）、
│                            # Wall_UpperCity_West/East/South（下層外圍牆）
└─ EnemyRoutes               # 見下一節
```

**座標與比例**

- 世界 +Z 為北、+X 為東。
- 地圖（含外牆）為 256 × 256 的正方形，中心在世界原點；俯視範圍為 260 × 260。
- 配置座標由參考圖 `Ref/level_1_map_v2.png` 換算：該圖是舊版場景的俯視截圖再加繪新配置，因此用圖中位置不變的 5 棟建築屋頂校正比例（約 4.72 px／單位），再量取道路中線、防區頂點、白色與橘色圓圈的位置。量測誤差約 1～2 單位。
- 地圖分成上下兩層，交界是一道斜向的擋土牆（`Wall_South`），牆中線從西牆 (−128, −92.9) 斜向延伸到東牆 (128, 13.5)，與東西向夾角約 22.6°：
  - 上層是鏽巷（戰鬥區域），位於擋土牆以北。地面整體傾斜 2°（暫定值），以世界原點為軸北高南低：地面高度約為 Z × tan 2°，北緣約 +4.4，擋土牆處約 −3.2（西端）～+0.5（東端）。
  - 下層是上城區，位於擋土牆以南，地面水平，高度 Y = −15（暫定值，修改前為 −10）。約占地圖牆內面積的三分之一。
  - 兩層在擋土牆處的高低差約 11.8（西端）～15.5（東端）。擋土牆從下層地面以下一路延伸到上層地面以上 6。
  - 擋土牆是連續的，上下層之間沒有斜坡或道路相連；敵人從鏽巷左下角的道路生成，不經過下層。
- 三個防區所在的範圍是水平平台（`Terrace_05/07/09`），不跟著地形傾斜：
  - 平台頂面高度 = 平台範圍內最高的地面高度 + 0.6；側壁往下延伸到範圍內最低的地面以下 1，因此平台在下坡（南）側會露出側壁，在上坡（北）側幾乎與地面齊平。
  - 目前頂面高度：防區 5 約 4.88、防區 7 約 3.09、防區 9 約 4.87。
  - 防區標示與塔放在對應平台的頂面上；防區內目前沒有建築（參考圖中的防區內沒有建築）。
  - 防區的原點（即標籤位置）取參考圖中「防區 5／7／9」文字的位置，邊界頂點相對於原點。
- 實體物件（塔、建築、管線、閘門、牆的厚度）維持原尺寸，只改變位置。
- `SlopedTerrain` 底下的物件會跟著地形一起傾斜 2°，包含建築與管線；在這個角度下肉眼幾乎看不出來。鍋爐與塔不在 `SlopedTerrain` 底下，保持直立。
- 道路寬度為 10（`Road_InnerLink` 為 9）。2026-11-26（晚） 起道路資料存在 `Road_Network` 的 `RoadNetwork` 元件中，寬度不變。
- 場景本身是唯一的配置資料來源：所有位置都存在各物件的 Transform 或元件欄位中，程式碼內沒有寫死任何關卡座標。

**防禦塔位置（參考圖白色圓圈）**

| 塔 | 位置 (X, Y, Z) | 砲管朝向（Y 軸） |
| --- | --- | --- |
| `Tower_05` | (−27.5, 4.88, 77.3) | 71° |
| `Tower_07` | (17.2, 3.09, 60.2) | 346° |
| `Tower_09` | (41.1, 4.87, 97.9) | 256° |

三座塔都靠近閘門前的 Y 字路口；砲管朝向是暫定值，一律對準路口 (10, 90)。

**鍋爐（參考圖橘色圓圈）**

| 鍋爐 | 位置 (X, Z) | 所在地面 |
| --- | --- | --- |
| `Boiler_01` | (−20.7, 110.9) | 防區 5 平台頂面 |
| `Boiler_02` | (−118.9, 80.1) | 鏽巷西側空地（取代原本的 `Chimney_NorthWest`） |
| `Boiler_03` | (56.2, 22.8) | 防區 7 平台頂面 |
| `Boiler_04` | (−31.7, −13.9) | 鏽巷中央三角街區 |
| `Boiler_05` | (86.9, −14.6) | 下層（上城區） |
| `Boiler_06` | (−54.1, −72.9) | 下層（上城區） |

- 每座鍋爐由 `Body`（Cylinder，直徑 8、高 6，保留預設碰撞）與 `Cap`（深色 Cylinder，直徑 4.5，無碰撞）組成。尺寸是暫定值。
- 鍋爐只是場景物件，沒有元件或遊戲規則。

**組裝方式**

場景最初由一支一次性的 Editor 腳本，在專案副本上以 Unity 批次模式產生，再把場景與材質（含 `.meta`）複製回本專案。該腳本**沒有**放進專案：若保留，重新執行會覆寫在場景中手動調整的內容。日後修改地圖請直接編輯場景。這一點與 `Ref/後續開發指南.md` 中「先改 Builder 再重建場景」的既有流程不同，該流程只適用於 `VerticalSlice` 場景（2026-11-26 該場景與 Builder 已刪除）。

**碰撞**

- 上層地面（`Ground_Upper`）、下層地面（`LowerDistrict_Ground`）與三個水平平台都有碰撞，日後可以直接在上面行走。兩層地面與平台都使用 `TerracePlatform` 產生的網格作為 `MeshCollider`。平台側壁目前沒有供角色上下的階梯或坡道。
- 保留 Primitive 預設碰撞：牆、閘門、建築、塔、管線、鍋爐本體。
- 已移除碰撞：平面道路、紅色禁區、鍋爐頂蓋（貼地標示或裝飾，避免形成多餘的高低差）。防區與文字標籤本來就沒有碰撞。
- 紅色禁區目前只是視覺標示，實際擋住通行的是閘門本體與兩側牆體。

### 遊戲呈現

- 開啟 `Level_1.unity` 後，全圖俯視畫面（北方在上、整張地圖完整入鏡）在執行時顯示於右上角的小地圖；主畫面改為跟隨玩家的第三人稱視角（2026-11-26，見第三節）。下列顏色與標籤描述以俯視畫面為準。
- 平行光由西北往東南照射，建築陰影落在東南側，上下層的高低差在俯視下可以由斜向擋土牆在下層投下的陰影看出來。
- 地形傾斜在正俯視下看不出來；從斜視角或側面可以看到鏽巷北高南低、防區平台保持水平並在南側露出側壁，以及上城區明顯低於鏽巷。
- 顏色配置：
  - 地面：深灰。
  - 道路：土黃（2026-11-26（晚） 改為鵝卵石貼圖 `Env_RoadCobblestone`）。
  - 建築：兩種灰色。
  - 高牆與擋土牆：暗紫。
  - 塔：象牙白塔身、深藍基座、黑色砲管。
  - 黃銅閘門：黃銅色。
  - 管線：鏽橘色。
  - 鍋爐：較亮的橘色圓柱，頂部有深色圓蓋，俯視下呈橘色圓環，對應參考圖的橘色圓圈。
  - 防區：半透明藍色填色加亮藍外框，底下的平台為藍灰色。
  - 閘門禁區：半透明紅色。
  - 上城區（下層）：墨綠色地面，與鏽巷的深灰地面區分。
- 場景內有文字標籤：~~「防區 5／7／9」~~（2026-11-28 依使用者要求刪除）、「5號塔／7號塔／9號塔」。原本的「黃銅閘門（無法通行）」標籤（`Label_Gate`）已於 2026-11-26 依使用者要求刪除。上城區與鍋爐不加文字標籤。
- 道路連通關係（Y 字形，取代原本的中央十字路口）：
  - 閘門 ↔ `Road_GateApproach`（X = 10）↔ 閘門前的 Y 字路口（約 Z = 90）。
  - Y 字路口 ↔ `Road_WestDiagonal`（沿防區 5 東南緣往西南）↔ 左下角與 `Road_South` 會合。
  - Y 字路口 ↔ `Road_EastDiagonal`（夾在防區 7 與防區 9 之間往東南）↔ 東側路口 (97.4, 16.0)。
  - `Road_InnerLink` 沿防區 7 西南緣，連接 `Road_WestDiagonal` (−45.9, 17.6) 與 `Road_South` (24.4, −16.4)，與兩條斜路圍出中央三角街區。
  - `Road_South` 沿擋土牆北側斜向延伸，從西牆 (−126, −82.9) 到東側路口；`Road_EastLink` 從東側路口接到東牆 (126, 19.3)。
  - 下層（上城區）與鏽巷之間沒有道路相連。敵軍從左下角 `Road_WestDiagonal` 與 `Road_South` 交會的路口出發。
  - 2026-11-26（晚）：以上六段合併為 `Road_Network` 中的四條折線，連通關係與中線位置不變，只把各段端點對齊到路口（見「道路無縫銜接與鵝卵石路面」一節）。
- 進入 Play Mode 後會自動開始兩波敵人，詳見下一節「第一關波次與閘門攻防」。

### 可調整參數

| 物件／元件 | 參數 | 用途 |
| --- | --- | --- |
| 任一地圖物件 | Transform | 位置、旋轉、大小；可在 Scene View 直接選取調整。 |
| `Tower_05/07/09` | Transform | 塔的位置與砲管朝向（Y 軸旋轉）。 |
| `FixedTower` | `towerNumber` | 塔號。 |
| `FixedTower` | `baseRadius`、`baseHeight`、`bodyRadius`、`bodyHeight`、`barrelLength`、`barrelThickness` | 基座、塔身、砲管尺寸，修改後自動套用到子物件。 |
| `DefenseZone` | `zoneNumber` | 防區編號。 |
| `DefenseZone` | `boundary` | 防區邊界頂點（相對於該物件的本地 XZ 座標），依序相連並自動封閉。 |
| `DefenseZone` | `outlineWidth`、`outlineLift` | 外框線寬度，以及外框高於填色平面的距離。 |
| `SlopedTerrain` | Transform 的 Rotation X | 鏽巷整體坡度（目前 −2，負值代表北高南低）。修改後平台、防區、塔、鍋爐與路徑點**不會**自動跟著調整高度，需要手動對齊。 |
| `TerracePlatform` | `boundary` | 平台邊界頂點（相對於該物件的本地 XZ 座標）。防區平台目前與對應防區的邊界相同，但兩者是分開的資料，修改其中一個不會影響另一個。 |
| `TerracePlatform` | `depth` | 側壁從頂面往下延伸的深度；需要深到埋入周圍地面。平台頂面高度由物件 Transform 的 Y 決定。 |
| `Ground_Upper`（`TerracePlatform`） | `boundary`、`depth` | 鏽巷地面範圍（南緣沿擋土牆中線）與側壁深度（18，需深到下層地面以下）。它在 `SlopedTerrain` 底下，所以跟著地形傾斜。 |
| `LowerDistrict_Ground` | Transform 的 Position Y、`boundary` | 下層高度（目前 −15）與範圍。修改高度後，下層外圍牆與下層鍋爐**不會**自動跟著調整。 |
| `Wall_South` | Transform | 斜向擋土牆（上下層交界）。 |
| `Boiler_01～06` | Transform；子物件 `Body`、`Cap` 的 Scale | 鍋爐位置與尺寸。 |
| `TopDownMapCamera` | `mapCenter`、`mapSize`、`padding`、`cameraHeight` | 取景範圍、邊緣留白與攝影機高度。目前為中心 (0, 0)、範圍 260 × 260、留白 1、高度 40。 |
| `Assets/Materials/Level1Blockout/*.mat` | Base Color | 各類物件顏色與半透明程度。 |

所有尺寸與位置都是灰盒暫定值，沒有對應到任何已確認的玩法數值。

### 限制與待改善事項

- **配置上的假設（需要確認）：**
  - 依使用者確認，上下層之間不需要通道，已移除斜坡；下層目前只是地形，沒有任何路線經過。
  - 參考圖中沒有中央十字路口與中央排氣孔（`Ref/level_1.txt` 原本要求的物件），因此兩者都已移除，改為參考圖中的 Y 字形路口。
  - 參考圖中的防區內只有塔與鍋爐，原本放在防區平台上的 11 棟建築（`Buildings_OnTerraces`）已全部移除。
  - 參考圖中沒有出現的儲槽與煙囪（`Tank_NorthWest`、`Tank_South`、`Chimney_NorthWest`、`Chimney_East_01/02`、`Chimney_SouthWest`）已移除；`Chimney_NorthWest` 的位置改放 `Boiler_02`。
  - 中央三角街區保留參考圖中可見的 5 棟建築；其中 `Building_Central_B3`、`C1`、`C3` 會碰到新道路，分別往外移動約 3.0、2.3、3.3，與道路保持 1 的間距。參考圖中 B3 與 C3 被塗成道路色，目前仍視為建築。
  - 鍋爐的形狀、尺寸（直徑 8、高 6）與顏色是暫定值；參考圖只標示位置。
  - 塔的砲管朝向沒有依據，暫定一律對準閘門前的 Y 字路口。
  - 下層高度 −15 是依「再低一點」暫定的（修改前 −10）。
  - 參考圖中的道路略有弧度，目前以直線段近似；東側兩條道路會合處以 `Road_EastLink` 直線接到東牆。
  - 傾斜方向假設為北高南低（往上城區方向下降），坡度 2° 是暫定值。
  - 只有防區 5、7、9 做成水平平台；中央三角街區仍跟著地形傾斜。
  - 平台頂面取範圍內最高處，所以平台的下坡側會高出地面：防區 5 南端最高約 5.8，防區 9 南緣約 3.9，防區 7 南緣約 3.3。
  - 上城區（下層）內目前只有地面與兩座鍋爐，沒有建築或道路。
  - 外牆簡化為正方形。
- ~~多段道路在交會處互相重疊，頂面同高，近距離時可能看到 Z-fighting 閃爍~~（2026-11-26（晚） 已改為單一網格、平面投影 UV，重疊處畫面相同，見「道路無縫銜接與鵝卵石路面」一節）。
- 地圖放大後物件相對變小：俯視全圖時，塔號與閘門的文字標籤在 1080p 下已難以閱讀，塔本身只剩小圓點。這些標籤附在維持原尺寸的物件上，所以沒有放大。
- 道路寬度不變而地圖放大，道路以外出現大片空地（深灰色地面）。這些空地沒有任何標示，是否可通行尚未定義。
- 防區只是視覺標示，沒有和塔建立資料關聯。~~尚未提供「某個點是否在防區內」的查詢~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）。
- ~~防區邊界只能在 Inspector 以數值編輯，沒有 Scene View 的頂點拖曳控制點。~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）新增或刪除頂點仍需在 Inspector 操作。邊界自交時不會產生填色，並在 Console 顯示警告。
- 道路本身只是可辨識的平面，沒有 NavMesh；敵人路徑與生成點見下一節。原本的入口大門物件已移除。
- 文字標籤使用內建動態字型，中文字形依賴作業系統的後備字型；在沒有中文字型的平台上可能顯示為方框。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- 塔的標籤高度固定在塔底上方 8.5，把塔身調到比這更高時，需要手動移動標籤。
- 從地圖外側的低角度看，北側平台埋在地面下的部分會從外牆底下露出來；俯視與一般斜視角看不到。
- 攝影機高度為 40，是為了讓陰影落在 URP 的 Shadow Distance 內；若使用 Shadow Distance 為 50 的 Balanced 品質設定，改高攝影機後陰影可能消失。
- `Level_1` **沒有**加入 Build Settings（`EditorBuildSettings.asset` 有尚未提交的變更，本次沒有修改它）。
- `Assets/README.md` 與 `Ref/後續開發指南.md` 記載的 EditMode 測試數量（10 項）已與實際不符：新增前實際為 11 項，現在（2026-11-26）EditMode 為 24 項、PlayMode 為 7 項。（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：`Assets/README.md` 已不寫數量；`Ref/後續開發指南.md` 已改為參照本報告。

### 驗證方式

驗證是在專案副本上以 Unity 2022.3.62f3 批次模式執行的；使用者開啟中的編輯器沒有被操作。下表為目前版本（依 `level_1_map_v2.png` 改版後）的結果。

| 項目 | 結果 |
| --- | --- |
| 腳本編譯 | 通過，沒有編譯錯誤或警告。本次沒有修改執行期腳本。 |
| 場景存檔後重新開啟檢查 | 111 個 GameObject，Missing Script 0 個，缺少材質 0 個，`DefenseZone` 3 個，`FixedTower` 3 個，`TerracePlatform` 5 個（3 個防區平台與上、下層地面），鍋爐 6 座。組裝時檢查所有元件的物件參照，沒有指向已刪除物件的參照。 |
| 平台網格與碰撞重建 | 重新開啟場景後五個平台皆有網格（防區 5：25 個三角形；防區 7：16 個；防區 9：19 個；上層地面 10 個；下層地面 10 個），`MeshCollider` 都指向重建後的網格。 |
| 防區網格重建 | 重新開啟場景後三個防區皆有填色三角形（防區 5：7 個；防區 7：4 個；防區 9：5 個），外框點數與邊界頂點數一致。 |
| 俯視攝影機取景 | 以 1:1 輸出截圖，整張地圖完整入鏡。其他長寬比本次沒有重新截圖（攝影機設定沒有修改）。 |
| 畫面辨識 | 把俯視截圖與參考圖並排檢視：三個防區的形狀、三座塔（白色圓圈）、六座鍋爐（橘色圓圈）、Y 字形道路、中央三角街區、斜向擋土牆與下層範圍都與參考圖一致；斜視截圖確認下層明顯低於鏽巷，擋土牆連續、兩層之間沒有通道。 |
| EditMode 測試 | 20 項全數通過。 |
| PlayMode 測試 | 2 項全數通過，詳見下一節。 |
| 在使用者開啟中的 Unity 編輯器內匯入並開啟場景 | **尚未驗證** |
| 在 Inspector 即時修改 `DefenseZone`、`TerracePlatform`、`FixedTower`、`TopDownMapCamera` 參數的互動行為 | **尚未驗證**（程式碼路徑已編譯，但沒有實際手動操作；`TerracePlatform` 依賴編輯模式下的 `Update` 重建網格，也尚未確認） |
| 在 Scene View 選取與拖曳各物件 | **尚未驗證** |
| 以正常速度進入 Play Mode 實際觀看 | **尚未驗證** |

### 修改紀錄

**2026-11-22　地圖改為正方形並放大**

- 修改前：地圖（含外牆）128 × 70 的長方形，7 段道路，109 個 GameObject，攝影機範圍 132 × 80。
- 修改後：地圖（含外牆）256 × 256 的正方形，11 段道路，113 個 GameObject，攝影機範圍 260 × 268。
- 做法：物件位置依新舊牆內範圍的比例換算，物件尺寸與道路寬度不變，防區邊界跟著放大。原本相鄰的道路因為拉開而斷開的地方，新增 `Road_CrossroadsNorth`、`Road_GateApproach`、`Road_South_Link`、`Road_UpperCityEntrance` 四段銜接。
- 場景檔整個重新產生，場景與材質的 GUID 不變；腳本與材質資產沒有修改。

**2026-11-22　地圖南側保留上城區**

- 修改前：整個 256 × 256 都是鏽巷，上城區入口開在地圖南緣的外牆上，入口標示突出到牆外。
- 修改後：地圖仍是 256 × 256 的正方形，但最南側 42 深的範圍保留為上城區；鏽巷南牆北移到 Z −84～−82，入口開在這道牆上；地圖南緣另有一道完整的外牆 `Wall_UpperCity_South`。
- 鏽巷的物件位置依新的牆內範圍（252 × 208）重新換算，物件尺寸與道路寬度不變。
- 新增：`UpperCityDistrict` 群組、材質 `Blockout_UpperCityGround`、外牆 `Wall_UpperCity_South`。GameObject 由 113 個變為 117 個；攝影機範圍由 260 × 268 改為 260 × 260。
- 場景檔整個重新產生，場景與既有材質的 GUID 不變；腳本沒有修改。

**2026-11-22　改為上下兩層、南側道路改斜、移除入口大門**

- 修改前：上城區與鏽巷在同一高度；南牆中央有入口大門（門柱、綠色標示、標籤）；南側道路由 `Road_South_West`、`Road_South_Link`、`Road_South_East` 三段組成。
- 修改後：
  - 上城區改在下層（Y = −10），鏽巷在上層（Y = 0）；鏽巷南牆往下延伸作為擋土牆，下層另有自己的外圍牆。
  - 入口大門的物件全部移除（`UpperCityEntrance` 群組與 `Road_UpperCityEntrance`），南牆中央不再有缺口。
  - 左下角新增斜坡 `Ramp_LowerLeft` 與 `Road_South_RampLanding`，作為敵軍從下層爬上來的位置。
  - 南側道路改為單一斜向道路 `Road_South`（左下到右上），`Road_WestAlley` 與 `Road_CentralDiagonal` 的終點改接到這條路上。
  - 平行光方向由 (55, −35, 0) 改為 (55, 145, 0)，讓南牆的陰影落在下層。
- 材質：刪除已無物件使用的 `Blockout_UpperCityEntrance`；`Blockout_UpperCityGround` 改用在下層地面。GameObject 由 117 個變為 113 個。
- 名稱：依使用者說明，該區名稱仍是「上城區」，只是位置在下層，標籤寫成「上城區（下層）」。
- 場景檔整個重新產生，場景與其餘材質的 GUID 不變；腳本沒有修改。

**2026-11-22　鏽巷整體傾斜、防區平台保持水平、移除上城區標籤**

- 修改前：鏽巷地面水平（Y = 0）；防區只是貼在地面上的半透明標示；上城區有「上城區（下層）」標籤。
- 修改後：
  - 鏽巷的地形物件移到 `SlopedTerrain` 底下，整體傾斜 2°，北高南低。
  - 新增三個水平平台 `Terrace_05/07/09`，防區標示、塔與防區內的建築改放在平台頂面上。
  - 下層外圍牆與 `Ramp_LowerLeft` 移到 `UpperCityDistrict` 群組，保持水平；斜坡頂端改接到傾斜地形的南緣，坡度由約 21° 變為約 15°。
  - 移除 `Label_UpperCityDistrict`。
- 新增程式：`PolygonPrism`、`TerracePlatform`、`PolygonPrismTests`；新增材質 `Blockout_Terrace`。既有腳本沒有修改。
- GameObject 由 113 個變為 118 個；EditMode 測試由 15 項變為 18 項。
- 場景檔整個重新產生，場景與既有材質的 GUID 不變。

**2026-11-22　依 `Ref/level_1_map_v2.png` 改版：新防區、新塔位、鍋爐、斜向上下層交界**

- 修改前：
  - 道路以中央十字路口為中心（含中央排氣孔）。
  - 上下層交界是 Z ≈ −83 的東西向南牆，下層高度 −10，深 42。
  - 三座塔在各防區中央。
  - 防區平台上有 11 棟建築。
  - 鏽巷中有儲槽與煙囪。
- 修改後：
  - 防區 5／7／9 依參考圖重新描邊。
  - 三座塔移到參考圖的白色圓圈位置。
  - 新增 6 座鍋爐（橘色圓圈）。
  - 道路改為 Y 字形加中央三角街區。
  - 上下層交界改為斜向擋土牆，下層高度改為 −15，範圍擴大到約三分之一張地圖。
  - 斜坡改為垂直穿過擋土牆。
- 新增物件：
  - 地面：`Ground_Upper`、`LowerDistrict_Ground`。
  - 道路：`Road_WestDiagonal`、`Road_EastDiagonal`、`Road_InnerLink`、`Road_EastLink`。
  - 鍋爐：`Boilers` 群組。
  - 材質：`Blockout_Boiler`。
- 刪除物件：
  - 地面：`Ground_Plateau`、`UpperCityDistrict_Ground`。
  - 道路：`Road_Crossroads_Central`、`Road_West`、`Road_WestAlley`、`Road_CrossroadsNorth`、`Road_GatePlaza`、`Road_CentralDiagonal`。
  - 地標：`Landmarks`（中央排氣孔）。
  - 工業設施：6 個儲槽與煙囪。
  - 防區平台上的建築：`Buildings_OnTerraces`，共 11 棟。
  - 其他建築：`Building_Central_A1/A2/A3/B1/C4`、`Building_South_01～04`，皆與新道路、新防區或下層重疊。
- 沿用並重新擺放的物件：
  - `Road_South`、`Road_GateApproach`、`Road_South_RampLanding`。
  - 各段牆、`Ramp_LowerLeft`。
  - 平台、防區、塔。
  - 路線與生成點（見下一節）。
- 修改方式：用一次性的 Editor 腳本在專案副本中修改場景，再把場景與新材質（含 `.meta`）複製回本專案；該腳本沒有放進專案。場景與既有材質的 GUID 不變，執行期腳本沒有修改。
- GameObject 由 148 個變為 125 個（含波次系統物件）。

**2026-11-22　移除上下層通道，敵人改由左下角道路出發（使用者指示）**

- 修改前：擋土牆在 X = −100 附近有缺口，`Ramp_LowerLeft` 與 `Road_South_RampLanding` 連接下層與鏽巷；敵人從下層斜坡底部與東牆邊兩處生成，共三條路線。
- 修改後：
  - 刪除 `Ramp_LowerLeft`、`Road_South_RampLanding`。
  - `Wall_South_West/East` 合併為一道連續的 `Wall_South`。
  - 生成點只剩左下角道路上的 `Spawn_SouthWest`。
  - 路線只剩兩條：路徑一直接到閘門；路徑二往東走到東側斜路再左轉往閘門（細節見下一節）。
- GameObject 由 125 個變為 111 個。修改方式同上（專案副本中的一次性 Editor 腳本），沒有修改執行期腳本。

**2026-11-26　刪除黃銅閘門的地面文字標籤**

- 依使用者要求刪除 `Gate_Brass/Label_Gate`（紅色禁區上的「黃銅閘門（無法通行）」文字）。
- 修改前：閘門前的紅色禁區上有白色 `TextMesh` 標籤。修改後：只剩紅色禁區底色，閘門本體、禁區、血條與 HUD 都不變。
- 做法：Unity 編輯器開著時，直接編輯場景檔，移除該物件的 GameObject、Transform、MeshRenderer、TextMesh 四個區塊，以及父物件子清單中的那一項。程式碼與測試都沒有引用這個物件。
- 驗證：在專案副本上截圖，確認文字已消失；EditMode、PlayMode 測試結果見「攻擊範圍改為 Raycast 投影網格、玩家射程放大」一節的修改紀錄。編輯器提示重新載入場景後的狀態**尚未驗證**。

---

## 第一關波次與閘門攻防

- 紀錄日期：2026-11-22
- 狀態：**已完成**（最小可玩流程）。塔攻擊、玩家、獎勵與 HUD 已於 2026-11-26 加入，見第三節；本節描述的波次與閘門規則沒有改變。
- 需求來源：`Ref/開發規劃3.txt`。路線、數值與失敗處理已向使用者確認。

### 功能目的

讓第一關「鏽巷」有實際的敵人進攻流程：
- 共兩波，每個梯隊 4 隻小兵，各梯隊沿指定路線前進。
- 小兵走到黃銅閘門前停下，持續攻擊閘門（血量 100）。
- 閘門被打破即判定失敗。

### 使用技術

- 沿用既有系統：
  - `WaveDirector`：依絕對時間開始波次。
  - `EnemySpawner`：依 ID 生成敵人。
  - `EnemyAgent`：移動與攻擊。
  - `EnemyPath`：路徑點。
  - `LevelScheduleLoader` 與 `LevelScheduleParser`：讀取並驗證 JSON。
  - `BaseCore`：可受傷目標與世界血條。
- 波次資料使用 StreamingAssets 中的 JSON，格式與既有關卡相同（version 1）。2026-11-26（晚） 起 WebGL 執行檔改用 `UnityWebRequest` 讀取，見「StreamingAssets 讀取支援 WebGL」一節。
- 小兵數值沿用既有的 `EnemyLevel0` 資產（使用者指定「舊版」數值）。
- 沒有新增外部套件。

### 實作方式

**新增檔案**

| 檔案 | 責任 |
| --- | --- |
| `Assets/StreamingAssets/Levels/level1_rust_alley.json` | 兩波的波次資料：開始時間、梯隊、生成點、路線、目標。 |
| `Assets/Scripts/Gameplay/GameFlow/GateDefenseFlow.cs` | 關卡流程：`Start` 時讀取 JSON、初始化並開始波次；監聽閘門的 `Destroyed` 與 `AllWavesCompleted`，管理 Ready → Wave → Defeat／Ended 狀態；不含 UI。 |
| `Assets/Tests/EditMode/GateDefenseEditModeTests.cs` | 波次資料內容、移動器跟隨高度（2 項）。 |
| `Assets/Tests/PlayMode/Level1GateDefensePlayModeTests.cs` | 以 20 倍速實際執行 Level_1，從生成一路驗證到失敗後停止（1 項）。 |

**修改既有檔案**（皆為向下相容的新增，`VerticalSlice` 的行為不變）

| 檔案 | 修改前 → 修改後 |
| --- | --- |
| `EnemyMovementMotor.cs` | 只在水平面移動，高度交給重力 → 新增可選的「跟隨目標高度」模式，連同 Y 一起移向路徑點，轉向時只看水平方向。預設關閉。（2026-11-27 已移除，敵人改用 NavMesh，見「技術債整理：輸入集中、敵人改用 NavMesh、移除殘留程式碼」一節） |
| `EnemyAgent.cs` | 新增 `SiegeObjective = "siege"`：走到路徑終點後停住並持續攻擊目標；目標毀壞或沒有目標時也不會離場。新增 `Halt()`：停止所有行動。`Initialize` 新增可選參數 `followPathHeight`：開啟時不加 `GroundGravity`，改由路徑點決定高度。（2026-11-27 已移除，敵人改用 NavMesh，見「技術債整理：輸入集中、敵人改用 NavMesh、移除殘留程式碼」一節） |
| `EnemySpawner.cs` | 新增 Inspector 欄位 `followWaypointHeight`（預設關閉），傳給 `EnemyAgent`。（2026-11-27 已移除，敵人改用 NavMesh，見「技術債整理：輸入集中、敵人改用 NavMesh、移除殘留程式碼」一節） |
| `WaveDirector.cs` | 新增 `StopSchedule()`：停止排程並中止尚未生成完的梯隊。 |
| `EnemyPath.cs` | 新增 `OnDrawGizmos`：在 Scene View 以橘紅色線與球顯示路徑點。 |

修改原因：
- 既有敵人移動時固定高度，只能靠 `GroundGravity` 往下落，無法爬上斜坡或傾斜的鏽巷，所以需要「跟隨路徑點高度」的移動方式。（2026-11-27 已移除，敵人改用 NavMesh，見「技術債整理：輸入集中、敵人改用 NavMesh、移除殘留程式碼」一節）
- 既有的 `attack_base` 目標在抵達後攻擊一次就離場，不符合「停住攻擊閘門」的需求，所以新增 `siege` 目標。

**場景新增物件（`Level_1.unity`）**

```text
Level1_Map
├─ SlopedTerrain/Gate_Brass
│  └─ Gate_Core              # BaseCore，血量 100；位於閘門上方，執行時在上方顯示血條
└─ EnemyRoutes
   ├─ Spawn_SouthWest        # 唯一的生成點 spawn_southwest：左下角道路 (−122.7, −2.75, −81.5)
   ├─ Path_Upper             # path_upper（路徑一），3 個路徑點 WP_00～WP_02
   └─ Path_Right             # path_right（路徑二），4 個路徑點 WP_00～WP_03
Level1_Systems               # EnemySpawner + WaveDirector + GateDefenseFlow
```

**路線**（依使用者指定；路徑點放在道路頂面，依傾斜地形換算高度）

| 路線 | 經過 | 長度 | 以速度 3 走完（計算值） |
| --- | --- | --- | --- |
| `path_upper`（路徑一） | 左下角路口 → 沿 `Road_WestDiagonal` 直接到 Y 字路口 → 閘門前 | 約 237（含生成點到第一個路徑點） | 約 79 秒 |
| `path_right`（路徑二） | 左下角路口 → 沿 `Road_South` 往東，經過第一條路 `Road_InnerLink`，到第二條路 `Road_EastDiagonal` 的路口 (97.4, 16.0) → 左轉沿 `Road_EastDiagonal` 到 Y 字路口 → 閘門前 | 約 370 | 約 123 秒 |

- 兩條路線都從左下角出發、都不經過下層，最後都經過 `Road_GateApproach`，停在閘門擋板前約 4 的位置。
- 2026-11-26（晚）：表中的 `Road_*` 方塊已合併為 `Road_Network`，各段道路中線不變（`Road_GateApproach` 與 `Road_WestDiagonal` 合併為 `GateApproach_WestDiagonal`，`Road_South` 與 `Road_EastLink` 合併為 `South_EastLink`），路線與路徑點沒有修改。
- 「第二條道路」指從左下角往東數的第二條路（東側斜路），這是向使用者確認後的解讀。
- 路線 ID 維持 `path_upper`、`path_right`；原本的 `path_east`、`Spawn_East` 已刪除。生成點 ID 由 `spawn_ramp` 改為 `spawn_southwest`。
- 閘門前的路徑點 `Path_Upper/WP_02` 沿用最初的 `WP_08` 物件，所以 `EnemySpawner.destination` 的參照沒有改變。`EnemySpawner` 的 `secondarySpawnPoint` 已清空。

**波次資料**

| 波次 | 開始時間 | 梯隊（皆由 `spawn_southwest` 生成） |
| --- | --- | --- |
| `wave_01` | 5 秒 | 路徑一 4 隻、路徑二 4 隻 |
| `wave_02` | 45 秒 | 路徑一 4 隻、路徑二 4 隻、路徑二 4 隻 |

- 第二波原本「從東側道路往上」的 4 隻，依使用者選擇改為從左下角出發、走路徑二；數量與時間沒有改變。

- 每個梯隊的生成間隔為 1 秒，目標皆為 `siege`。
- 開始時間與生成間隔是暫定值，使用者沒有指定。

**流程與資料流**

1. 進入 Play Mode：`GateDefenseFlow.Start` 讀取 JSON，交給 `WaveDirector.Initialize` 驗證。驗證內容：敵人 ID、生成點、路線都必須存在。
2. 狀態改為 Wave，開始計時；到達開始時間後，`WaveDirector` 以協程逐隻呼叫 `EnemySpawner.Spawn`。
3. `EnemyAgent` 依序走過路徑點。抵達終點後，以既有的 `EnemyMeleeAttack` 每秒對 `Gate_Core` 發射一次攻擊彈體。
4. `Gate_Core` 血量歸零，觸發 `Destroyed`，`GateDefenseFlow` 依序執行：
   - 呼叫 `WaveDirector.StopSchedule()`，停止生成。
   - 對所有存活敵人呼叫 `Halt()`。
   - 隱藏 `Gate_Door` 與 `Gate_Barrier`。
   - 狀態改為 Defeat，並在 Console 記錄 `[GateDefenseFlow] Defeat：黃銅閘門已被打破`。
5. 若所有波次清除（2026-11-26 起塔與玩家可以消滅敵人，所以可能發生），狀態改為 Ended，並記錄 Victory。
6. 2026-11-26 新增：失敗或勝利時，`GateDefenseFlow` 停用玩家操作並釋放滑鼠游標（若有設定 `player`、`cameraFollow`）。**2026-11-26（晚） 已改為**：勝敗瞬間把 `Time.timeScale` 設為 0.25，玩家操作與滑鼠視角維持啟用；`player` 欄位已移除（見「關卡結束慢動作」一節）。

### 遊戲呈現

- 進入 Play Mode 後不需要任何操作，5 秒後第一波開始。
- 小兵是紅色膠囊體，頭上有血條，全部從鏽巷左下角的道路出現，沿兩條路線前進；下層不會有小兵。
- 路徑一的小兵沿西側斜路直接往閘門走；路徑二的小兵先沿南側道路往東，走到東側斜路再左轉往閘門。
- 小兵到閘門前停下，持續向閘門發射紅色攻擊彈體，閘門上方的血條隨之減少。
- 閘門被打破後，閘門門板與擋板消失，場上小兵全部停住，不再有新的小兵出現。
- 依路線長度計算：第一波路徑一梯隊約在第 84 秒抵達閘門，第一波路徑二梯隊約在第 128 秒才會抵達。停用三座塔時實測在第 94.1 秒判定失敗（上一版為 106.4 秒），此時路徑二的小兵還在路上。
- 塔啟用但玩家不操作時，實測第 98.1 秒失敗（見第三節「限制」）。
- 小地圖（全圖俯視）上小兵只有幾個像素大，因此小地圖另外以紅點標示敵人位置。

### 可調整參數

| 位置 | 參數 | 用途 |
| --- | --- | --- |
| `level1_rust_alley.json` | `startTime`、`count`、`spawnInterval`、`spawnPointId`、`pathId`、`enemyTypeId`、`objective` | 波次時間、每梯數量、生成間隔、生成點、路線、敵人種類、目標。 |
| `Gate_Core`（`BaseCore`） | `maxHealth` | 閘門血量，目前 100。 |
| `Path_*` 的子物件 `WP_xx` | Transform | 路徑點位置；可在 Scene View 拖曳，路線以 Gizmo 線顯示。 |
| `Path_*`（`EnemyPath`） | `pathId`、`waypoints` | 路線 ID 與路徑點順序。 |
| `Spawn_SouthWest` | Transform | 生成點位置。 |
| `Level1_Systems`（`EnemySpawner`） | `spawnPointId`（`spawn_southwest`）、`secondarySpawnPointId`（目前未使用）、`paths`、`enemyDefinitions`、`baseCore`、`behaviorSettings` | 生成點 ID、可用路線、敵人定義、攻擊目標、敵人行為設定（目前未指定，使用程式預設值）。`followWaypointHeight` 已於 2026-11-27 移除。 |
| `Level1_Systems`（`LevelNavMesh`，2026-11-27 新增） | `geometryRoot`（`Level1_Map`）、代理尺寸、坡度、跨步高度、體素與圖塊大小 | 執行時烘焙 NavMesh 的範圍與參數，見最後一節。 |
| `Level1_Systems`（`GateDefenseFlow`） | `scheduleRelativePath`、`gate`、`hideWhenGateDestroyed`、`startOnPlay` | 波次檔案、閘門、破壞後隱藏的物件、是否自動開始。 |
| `Assets/Data/Enemies/EnemyLevel0.asset` | `maxHealth` 50、`moveSpeed` 3、`contactDamage` 3、`attackInterval` 1、`reward` 100（2026-11-26 由 150 改為 100） | 小兵數值。（原本同時被 `VerticalSlice` 使用，該場景已於 2026-11-26 刪除。） |

### 限制與待改善事項

- ~~沒有任何會消滅敵人的機制~~：2026-11-26 已加入塔攻擊與玩家（見第三節）。
- **重疊**：
  - 所有梯隊共用同一個生成點。同一波的路徑一與路徑二梯隊同時生成，生成當下會重疊，離開左下角路口後才分開。
  - 第二波有兩個路徑二梯隊同時生成，會兩隻一組全程重疊前進。
  - 所有小兵停在同一個閘門前的點，會疊在一起。
  - 目前沒有敵人之間的避讓。（2026-11-27 起可在 `EnemyBehaviorSettings.avoidOtherEnemies` 開啟，預設關閉，行為與之前相同。）
- ~~**路徑點與地形分開**：路徑點的高度是依目前的地形坡度算出來的。修改 `SlopedTerrain` 的角度或移動道路後，需要手動調整路徑點。~~ 2026-11-27 起敵人高度由 NavMesh 決定，路徑點只需在地面附近（4 公尺內）；但移動道路後仍需調整路徑點的水平位置。
- ~~**不走重力的敵人**：開啟 `followWaypointHeight` 的敵人不使用 `GroundGravity`，高度完全由路徑點決定。若路徑點不在地面上，敵人會懸空或陷入地面。~~ 2026-11-27 已改用 NavMesh，此限制不再存在。
- **閘門借用 `BaseCore`**：閘門目標使用既有的 `BaseCore` 元件，它的陣營是 Player、名稱含「主堡」語意。目前只有本關使用，沒有另建專用類別。
- **UI 有限**：2026-11-26 起有原型 HUD 顯示勝敗訊息（見第三節）。2026-11-27 起勝敗改由結算面板顯示，並可重新挑戰或回到選關（見「遊戲流程：初始畫面、選關與結算面板」）；同日加入 Esc 暫停面板（見「選關返回按鈕與遊玩中暫停面板」）。
- **波次時間是絕對時間**：不會等上一波清除，與既有關卡規則相同。
- **建置限制**：`Level_1` 仍未加入 Build Settings；PlayMode 測試透過編輯器 API 依路徑載入場景，只能在編輯器中執行。
- **場景組裝**：場景是用一次性的 Editor 腳本在專案副本中組裝的。該腳本沒有放進專案，後續修改請直接編輯場景。

### 驗證方式

驗證在專案副本上以 Unity 2022.3.62f3 批次模式執行，使用者開啟中的編輯器沒有被操作。

| 項目 | 結果 |
| --- | --- |
| 腳本編譯 | 通過，沒有編譯錯誤或警告。 |
| 場景組裝檢查（目前版本） | 111 個 GameObject，Missing Script 0 個，2 條路線，路徑點皆無空值。`EnemySpawner` 的 `spawnPoint`、`destination`、`baseCore`、`paths` 皆指向現有物件，`secondarySpawnPoint` 為空（刻意清空）；場景中沒有指向已刪除物件的參照。 |
| 路線截圖 | 初版在俯視截圖中暫時畫出路線（不存進場景）確認。目前版本的路線**沒有**截圖，只由下方 PlayMode 測試確認。 |
| EditMode 測試 | 20 項全數通過。波次資料測試已改為檢查：第二波的路線為路徑一、路徑二、路徑二，所有梯隊都由 `spawn_southwest` 生成。 |
| PlayMode 測試（目前版本） | 2 項全數通過：既有的 `VerticalSlice` 測試，以及 Level_1 測試。（2026-11-26 新增第三節的 5 項後，PlayMode 共 7 項，全數通過。） |

Level_1 PlayMode 測試確認了以下事項（2026-11-26 起，此測試一開始先停用三座塔，以驗證「無人防守」時的流程）：
- 兩波皆開始：第 5 秒、第 45 秒。
- 20 隻小兵全部生成。
- 每隻小兵第一次出現時，與左下角路口的水平距離都小於 8。
- 小兵的高度始終高於 −6，即沒有進入下層。
- 有小兵走到路徑二在東側斜路的轉彎點附近（2 以內）。
- 行進中小兵腳底與地面的距離始終小於 0.5。
- 第 94.1 秒閘門被打破（上一版 106.4 秒，最初 122.5 秒），狀態變為 Defeat，`Gate_Door` 已隱藏。
- 有小兵停在閘門前。
- 之後 60 幀內沒有新生成，所有小兵位置不變。

第一次執行 PlayMode 測試時失敗：結果是 Ended 而不是 Defeat。原因是 `EnemySpawner` 沒有設定攻擊目標，小兵抵達後依既有邏輯離場。修正方式有兩項：
- 組裝時設定 `baseCore`。
- `siege` 目標在沒有攻擊目標時也停在原地。

修正後重跑，兩項 PlayMode 測試皆通過。

地圖改版後的第一次 PlayMode 測試也失敗了，錯誤為 `EnemySpawner 缺少出生點或終點`：
- 原因：組裝腳本刪除並重建了路徑點，`EnemySpawner.destination` 原本指向 `Path_Upper/WP_08`，因此變成空值。
- 修正：改為沿用既有的路徑點物件。
- 結果：重跑後兩項 PlayMode 測試皆通過。

`Level1GateDefensePlayModeTests.cs` 中「從下層斜坡爬上鏽巷」的檢查已隨斜坡移除而刪除，改為上列的三項檢查：生成位置、不進入下層、路徑二的轉彎點。

尚未驗證的項目：

| 項目 | 結果 |
| --- | --- |
| 在使用者開啟中的 Unity 編輯器內以正常速度遊玩 | **尚未驗證** |
| 閘門血條、攻擊彈體在正常速度下的觀感 | **尚未驗證**（測試只檢查狀態與位置，沒有截圖） |
| `VerticalSlice` 完整遊玩 | 不再適用：該場景已於 2026-11-26 刪除。 |

---

## 第一關塔攻擊、升級、地面路標、玩家與小地圖

> 2026-11-29 更新：
> - 地面路標的顯示時機與透明度已改變（見最後一節）。
> - 小地圖邊長縮小為畫面高度的 16%。
> - 跳躍改為按住空白鍵連續跳躍（見「任務目標指引線與外框、小地圖縮小、按住空白鍵連續跳躍、移除防區外框」一節）。

- 紀錄日期：2026-11-26
- 需求來源：`Ref/開發規劃4.docx`。以下四點在實作前向使用者確認：
  - 企劃射程 8 在目前地圖打不到任何路線（三座塔離路線約 21～23），改為**射程乘上可調倍率，暫定 ×3**，塔位不動。
  - 「等級 1（max 5）」指**砲塔、塔身、塔底三個部位各自 1～5 級**，各有 4 次升級。
  - 玩家**靠近塔時**，在塔旁顯示 3D 升級提示，按 1／2／3 升級該塔。（2026-11-27 起改為「靠近且視角指向塔」，見「升級提示改為視角指向判定與塔外框」一節。）
  - 主畫面改為**移植舊場景的跟隨攝影機**，原本的全圖俯視改成**右上角小地圖**。
- 狀態：

| 項目 | 狀態 |
| --- | --- |
| 地面路標（紅色半透明箭頭串；2026-11-26 加上 Bloom 光暈與流動動畫） | **已完成** |
| 塔：自動瞄準、發射鉚釘、砲口火焰 | **已完成** |
| 塔：三部位升級與能量扣除 | **已完成** |
| 塔血量 | **部分完成**：有血量與血條，塔身升級會增加血量；但目前沒有敵人會攻擊塔 |
| 消滅敵人獲得能量 | **已完成**（Level_1 只有 Level 0 敵人，實際只用到 100） |
| 出生點灰色煙霧 | **已完成** |
| 玩家（移動、跳躍、攻擊、出生與重生位置） | **已完成**；實際鍵盤滑鼠操作**尚未驗證** |
| 跟隨攝影機、右上角小地圖、HUD | **已完成**；實際操作手感**尚未驗證** |

### 功能目的

讓第一關從「只能看著閘門被打破」變成可以遊玩的防守流程：
- 玩家在敵人出現前，就能從地面箭頭看到下一波會走哪些路線。
- 三座固定塔會自動攻擊射程內的敵人。
- 玩家可以親自攻擊敵人、用擊殺獲得的能量升級塔。

### 使用技術

- Unity 2022.3.62f3、URP 14.0.12；**沒有新增任何外部套件**。
- 數值：`ScriptableObject`（`FixedTowerProfile`），升級表為陣列，第 n 次升級取第 n 個值。
- 網格：
  - 箭頭：程式產生的 `Mesh`（每個箭頭 6 個頂點、4 個三角形）。
  - 鉚釘：程式產生的圓錐 `Mesh`（Unity 沒有內建圓錐）。
- 特效：內建 `ParticleSystem`（砲口火焰、出生點煙霧），材質使用 URP `Particles/Unlit` 加上程式產生的柔邊圓形貼圖。
- 文字：3D 升級提示使用內建 `TextMesh` 與 `LegacyRuntime.ttf`（沒有使用 TextMeshPro）。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- HUD 與小地圖標記：IMGUI（`OnGUI`），原型用。
- 小地圖：同一個場景的第二台攝影機，用 `Camera.rect`（Viewport Rect）縮到右上角；沒有使用 RenderTexture。
- 物件池：鉚釘沿用專案中 `CombatProjectile` 的 `Stack` 物件池做法。

### 實作方式

**新增腳本**（皆在 `CyberWizard.Runtime` 組件內）

| 檔案 | 責任 |
| --- | --- |
| `Scripts/Gameplay/Towers/FixedTowerProfile.cs` | 塔的初始數值、射程倍率、三部位升級表與花費；計算各等級的射程、血量、攻擊、攻速與升級花費。另含 `TowerPart` 列舉（砲塔、塔身、塔底）。 |
| `Scripts/Gameplay/Towers/FixedTowerCombat.cs` | 掛在 `Tower_05/07/09`：三部位等級、血量（`Vitality`）、血條、射程圈（2026-11-26 改為 `GroundRangeIndicator`，見「攻擊範圍改為 Raycast 投影網格」一節）；每幀從 `WaveDirector.AliveEnemies` 找射程內最近的敵人，轉動砲塔，夾角小於門檻時發射鉚釘並播放砲口火焰。`ApplyUpgrade` 只套用升級，不處理能量。 |
| `Scripts/Gameplay/Towers/TowerUpgradeInteractor.cs` | 找出玩家附近（水平距離 12 以內）最近的塔（2026-11-27 改為：視角 Raycast 指向、且水平距離 12 以內的塔）；按 1／2／3 時先檢查是否滿級、再從 `ResourceWallet` 扣能量，成功後呼叫 `ApplyUpgrade`。每次嘗試都發出 `UpgradeAttempted` 事件。 |
| `Scripts/Gameplay/Combat/RivetProjectile.cs` | 鉚釘：圓錐尖端朝飛行方向，追蹤目標直到命中造成傷害；目標中途消失時沿原方向飛到 4 秒後回收。 |
| `Scripts/Presentation/ConeMesh.cs` | 產生圓錐網格（尖端朝 +Z），整個執行期間共用一份。 |
| `Scripts/Presentation/ChevronStrip.cs` | 純計算：沿折線每隔固定距離放一個「>」箭頭，高度沿折線內插。 |
| `Scripts/Presentation/WavePathPreview.cs` | 依 `WaveDirector` 的下一波資料顯示／隱藏各路線的箭頭；同一條路線只建立一次網格。 |
| `Scripts/Presentation/TowerUpgradePrompt.cs` | 3D 升級提示面板：顯示塔號、血量、能量，以及三部位的目前等級、升級後數值與花費；同時顯示該塔射程圈（2026-11-26 起射程圈改為持續顯示，不再由提示面板控制）。內容只在狀態改變時重建。 |
| `Scripts/Presentation/MinimapView.cs` | 把俯視攝影機設成右上角正方形（邊長為畫面高度的 32%），畫外框與玩家（青色）、敵人（紅色）標記點。 |
| `Scripts/Presentation/GateDefenseHud.cs` | 原型 HUD：準星、能量、玩家與閘門血量、波次與下一波倒數、可升級的塔、操作說明、勝敗訊息（2026-11-27 起勝敗訊息移到 `LevelResultPanel`，HUD 只保留關卡無法開始的錯誤）。只讀取狀態。 |

**修改既有檔案**

| 檔案 | 修改前 → 修改後 |
| --- | --- |
| `Gameplay/Level/FixedTower.cs` | 砲管直接掛在塔底下 → 新增可選的 `turretPivot`、`muzzle`。設定後砲管與砲口改放在樞紐底下，可整組轉向；沒設定時行為不變。 |
| `Gameplay/Waves/WaveDirector.cs` | 新增 `TryGetUpcomingWave`（下一個尚未開始的波次）；`StopSchedule` 後回傳 false。 |
| `Gameplay/Enemies/EnemySpawner.cs` | 新增 `TryGetRoutePoints`（出生點＋路線所有路徑點），供箭頭使用。 |
| `Gameplay/GameFlow/GateDefenseFlow.cs` | 新增可選欄位 `player`、`cameraFollow`：波次開始時啟用滑鼠視角（鎖定游標）；勝敗時停用玩家操作並釋放游標。（2026-11-26（晚） 改為勝敗時放慢時間、不停用操作，`player` 欄位移除。） |
| `Data/Enemies/EnemyLevel0/1/2.asset`、`EnemyBoss.asset` | 擊殺獎勵 150／200／300／500 → **100／150／250／400**。 |
| `Editor/VerticalSliceSceneBuilder.cs` | 同步修改上面四個獎勵值，避免重建 VerticalSlice 時被改回。（此檔已於 2026-11-26 刪除。） |
| `Tests/PlayMode/Level1GateDefensePlayModeTests.cs` | 一開始先停用三座塔，維持驗證「無人防守時閘門被打破」。 |

**新增資產**

| 資產 | 內容 |
| --- | --- |
| `Data/Towers/FixedTowerProfile.asset` | 三座塔共用的數值表。 |
| `Materials/Level1Fx/Fx_PathArrow.mat` | URP Unlit 半透明，顏色 (1, 0.08, 0.05)，alpha 0.6。2026-11-26 曾改為 HDR 顏色 (3, 0.24, 0.15)；之後使用者在 Inspector 調為 (0.749, 0.060, 0.037)、alpha 0.5，亮度改由 `WavePathPreview.glowIntensity` 控制（見「敵方路線發光」一節的修改紀錄）。 |
| `Materials/Level1Fx/Fx_RivetMetal.mat` | URP Lit，白色，Metallic 0.35、Smoothness 0.85。 |
| `Materials/Level1Fx/Fx_MuzzleFlash.mat` | URP Particles/Unlit，Additive。 |
| `Materials/Level1Fx/Fx_Smoke.mat` | URP Particles/Unlit，Alpha 混合。 |
| `Materials/Level1Fx/Fx_PromptBackground.mat` | URP Unlit 半透明深色（升級提示背景），Render Queue 2990，畫在文字之前。 |
| `Textures/Fx/Fx_SoftCircle.png` | 128×128 柔邊白色圓形，供粒子使用。 |

**場景變更（`Level_1.unity`，111 → 124 個 GameObject）**

```text
Main Camera            # 新增：Camera（透視，FOV 60）+ PrototypeCameraFollow + AudioListener
Minimap Camera         # 原本的 Main Camera 改名：TopDownMapCamera + MinimapView，depth 10，移除 AudioListener
Player                 # 新增：Capsule + CharacterController + PrototypePlayerController
Level1_Map
├─ Towers/Tower_0X
│  ├─ Turret           # 新增：砲塔樞紐（高度 = 砲管高度）
│  │  ├─ Barrel        # 原本的砲管，移到樞紐底下
│  │  └─ Muzzle/MuzzleFlash   # 新增：發射點與砲口火焰粒子
│  └─ （元件）FixedTowerCombat  # 新增
└─ EnemyRoutes/Spawn_SouthWest/SpawnSmoke   # 新增：灰色煙霧粒子
Level1_Systems         # 新增元件：ResourceWallet、RewardService、PrototypePlayerAttack、
   │                   #   TowerUpgradeInteractor、WavePathPreview、GateDefenseHud
   └─ TowerUpgradePrompt   # 新增
```

- `EnemySpawner.player` 指向玩家：敵人在攻擊距離內會攻擊玩家（既有邏輯）。
- 場景修改用一次性的 Editor 腳本以批次模式完成，執行後已刪除，沒有留在專案中。後續修改請直接編輯場景。

**資料流**

1. 地面路標：`WavePathPreview` 每幀檢查 `WaveDirector.TryGetUpcomingWave`。
   - 有下一波、且目前沒有梯隊正在生成（`PendingSpawnCount == 0`）時，顯示該波每個梯隊的路線箭頭。
   - 該波開始生成時隱藏。排程中止（閘門被打破）後全部隱藏。
   - 結果：第一波的箭頭在關卡一開始（第一波開始前 5 秒）就出現；第一波 4 隻全部生成後（約第 8 秒）換成第二波的箭頭，一直顯示到第 45 秒第二波開始。
2. 塔攻擊：`FixedTowerCombat` 依水平距離在射程內挑最近的敵人，目標離開射程或死亡才換目標。
   - 砲塔以每秒 240° 轉向目標；俯仰限制在 ±35°。
   - 砲管與目標方向夾角小於 8° 且冷卻結束時，發射鉚釘並播放砲口火焰。
   - 冷卻 = 1 ÷ 攻速。
3. 擊殺獎勵：敵人死亡 → `WaveDirector.EnemyDefeated` → `RewardService` 把 `EnemyDefinition.reward` 加進 `ResourceWallet`。
4. 升級：`TowerUpgradeInteractor` → `ResourceWallet.TrySpend` → `FixedTowerCombat.ApplyUpgrade`。
   - 塔身升級：同時增加血量上限與目前血量。
   - 塔底升級：同步更新射程圈。

### 數值（企劃值；標「暫定」者為企劃未指定、由實作暫定）

**塔（`FixedTowerProfile.asset`）**

| 項目 | 值 |
| --- | --- |
| 初始 | 血量 200、射程 8、攻擊 10、攻速 1 發／秒；各部位等級 1，最高 5 |
| 射程倍率 | **3（暫定）**，企劃射程與塔底加成都乘上倍率：實際射程 24／27／30.3／34.2／39 |
| 塔底（射程） | +1／+1.1／+1.3／+1.6，花費 40／80／130／200 |
| 塔身（血量） | +20／+30／+60／+90，花費 40／80／130／200 |
| 砲塔（攻擊、攻速） | 攻擊 +4／+6／+8／+12、攻速 +0.2／+0.2／+0.4／+0.8，花費 40／80／130／200 |
| 鉚釘速度 | 30（暫定） |
| 鉚釘大小 | 直徑 0.45、長 1.4（暫定，`FixedTowerCombat.rivetScale`） |
| 轉向速度／開火夾角／最大俯仰 | 240°/s、8°、35°（暫定） |

**玩家**

| 項目 | 值 |
| --- | --- |
| 移動速度 | 2（企劃） |
| 血量 | 100（企劃） |
| 攻擊 | 10（企劃） |
| 攻速 | 1.5 發／秒（企劃），即間隔 0.667 秒 |
| 攻擊距離 | 3（**暫定**，沿用舊場景，企劃未指定） |
| 跳躍高度 | 2（**暫定**，沿用舊場景） |
| 重生等待 | 3 秒（**暫定**，沿用舊場景） |
| 出生／重生位置 | (19, 4.70, 103)：閘門前道路東側，面向南；避開敵人路線約 5 單位 |

**其他**

| 項目 | 值 |
| --- | --- |
| 擊殺能量 | Level 0／1／2／Boss = 100／150／250／400 |
| 初始能量 | 0（**暫定**） |
| 升級互動距離 | 12（**暫定**，玩家與塔中心的水平距離） |
| 箭頭外形 | 間距 3.5、寬 3.2、長 1.6、線條粗 0.7、離路面 0.12（暫定） |
| 出生點煙霧 | 半徑 9 的圓形範圍、每秒 22 個粒子、大小 5～10、壽命 4～7 秒、預熱（暫定）。2026-11-26（晚） 改為半徑 18、每秒 44 個、大小 10～20，見「出生點灰霧放大」一節 |
| 砲口火焰 | 一次 16 個粒子、壽命 0.06～0.14 秒、錐角 20°（暫定） |

### 遊戲呈現

- **畫面**：第三人稱視角跟在玩家（藍色膠囊）後方，滑鼠轉動視角；畫面中央有準星。
  - 右上角是全圖俯視小地圖：青色點是玩家，紅色點是敵人。
  - 左上角 HUD：能量、玩家血量、閘門血量、波次與下一波倒數、操作說明。
- **操作**：
  - WASD 移動（依攝影機方向）、空白鍵跳躍。
  - 滑鼠左鍵攻擊準星對準、且距離 3 以內的敵人（2026-11-26 放大為 4.5，之後再提升 1 倍為 9）。
  - 靠近塔時按 1 升級砲塔、2 升級塔身、3 升級塔底。（2026-11-27 起還需準星指向該塔。）
- **地面路標**：關卡開始時，兩條路線上鋪滿紅色半透明「>」箭頭，指向敵人前進方向，一路延伸到閘門前；小地圖上也看得到。
- **出生點**：地圖左下角持續冒出大片灰色煙霧，敵人從煙霧中出現。
- **塔**：敵人進入射程後，砲塔轉向敵人，發射淺灰色金屬圓錐（鉚釘），砲口有短暫的黃橘色火焰。塔頂有藍色血條。
- **升級提示**：玩家走到塔附近時（2026-11-27 起還需準星指向該塔，被指向的塔同時顯示外框）：
  - 塔的左側或右側（選靠近畫面中央的一側）出現深色半透明面板，列出三個部位的等級、升級後數值與花費。
  - 能量不足的花費顯示為紅色，足夠時為黃色；按鍵失敗時該行會短暫顯示「能量不足」或「已滿級」。
  - 地面同時顯示該塔的射程圈，HUD 也會顯示「可升級：N號塔」。（2026-11-26 起射程圈為貼地環帶，射程內有敵人時為紅色、沒有時為白色；之後又改為不論玩家遠近都持續顯示。）
- **結束**：閘門被打破或所有波次清除時，畫面中央顯示失敗或勝利訊息，玩家停止操作、滑鼠游標釋放。（2026-11-26（晚） 改為：遊戲時間放慢為 0.25 倍，玩家仍可移動、攻擊與轉動視角，游標維持鎖定。）

### 限制與待改善事項

- **防守缺口**：射程 ×3 之後，閘門前約 20 單位的道路（Y 字路口到閘門）仍不在任何塔的射程內。
  - 玩家不操作時，第 98.1 秒閘門被打破；停用三座塔時是第 94.1 秒。
  - 塔目前只能削弱敵人，閘門前必須靠玩家防守。是否調整倍率或塔位，需要依實際遊玩決定。
- **敵人不會攻擊塔**：塔的血量、塔身升級目前沒有實際作用。塔被摧毀時只會停止攻擊，沒有外觀變化。
- **獎勵值影響 VerticalSlice**：四個敵人資產與 VerticalSlice 共用，獎勵下調會影響 VerticalSlice 的經濟。（VerticalSlice 已於 2026-11-26 刪除，此項不再適用。）
  - 「100／150／250／400 按等級增加」對應到 Level 0／1／2／Boss 是實作時的推定。
- **玩家攻擊距離 3** 沿用舊場景，企劃未指定；配合移動速度 2（比敵人的 3 慢），近戰距離可能偏短。
- **鉚釘材質**：場景沒有烘焙光照或反射探針，環境反射是黑色，Metallic 0.9 時鉚釘幾乎全黑。
  - 目前降到 0.35，主要靠平行光的高光呈現金屬感。
  - 若之後烘焙光照（產生環境反射），可以把 Metallic 調高。
- **箭頭**：
  - 兩條路線的起點（出生點到第一個路徑點）完全重疊，那一小段的箭頭顏色較深。
  - ~~箭頭平放，沒有跟著 2° 坡度傾斜~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）。仍靠高出路面 0.12 避免閃爍。
- **煙霧**：出生點在地圖角落，半徑 9 的煙霧有一部分飄到外牆外的下層上方。（2026-11-26（晚） 半徑改為 18，飄出牆外的部分更多。）
- **3D 提示**：
  - ~~面板會被建築或塔擋住（TextMesh 有深度測試）~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）。
  - 塔在攝影機背後時看不到面板，只能看 HUD 的提示文字。
  - 中文字形依賴作業系統字型。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- **既有地圖標籤**：灰盒階段為俯視設計的平放文字（「5號塔」等；「防區 N」已於 2026-11-28 刪除），在第三人稱視角下會呈現傾斜或倒轉。
- **HUD 與小地圖**：使用 IMGUI，每幀產生少量字串與列舉器配置；正式 UI 需改用 UI Toolkit 或 uGUI。沒有暫停與重新開始。
- **游標**：波次進行中游標被鎖定；在編輯器中按 Esc 可釋放。沒有暫停選單。2026-11-26（晚） 起關卡結束後游標也維持鎖定（不再釋放）。
- **平台側壁**：玩家能否從各方向走到每座塔 12 以內，**尚未驗證**。平台側壁沒有階梯，有些方向可能需要跳上去。
- **建置**：`Level_1` 仍未加入 Build Settings。（2026-11-26 已加入，並且是 Build Settings 中唯一的場景。）

### 驗證方式

Unity 編輯器當時沒有開啟，所以直接在專案上以 Unity 2022.3.62f3 批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 腳本編譯 | 通過，沒有錯誤或警告。 |
| 場景組裝 | 三座塔的樞紐、砲口、粒子與元件參照皆設定完成；玩家落點由射線打到 `Ground_Upper`（y = 3.60）。場景 124 個 GameObject。 |
| EditMode 測試 | **24 項全數通過**（新增 4 項）。<br>新增項目：數值表與企劃一致（各等級累計值、花費、滿級）、箭頭網格（數量、朝上、方向與高度內插）、退化路徑、圓錐網格（尖端方向、法線朝外）。 |
| PlayMode 測試 | **7 項全數通過**（新增 5 項），詳見下方清單。 |
| 截圖檢查 | 用暫時的截圖測試（已刪除）以 `Camera.Render` 輸出 PNG 並目視確認，詳見下方清單。IMGUI 的 HUD 與小地圖標記點不會出現在 `Camera.Render` 截圖中，**沒有截圖確認**。 |

新增的 PlayMode 測試（`Level1CombatPlayModeTests.cs`）：
- **路標**：
  - 開場顯示 `wave_01` 的兩條路線，材質 alpha 0.6。
  - 第一波生成中隱藏；生成完畢後顯示 `wave_02` 的兩條路線。
  - 第二波開始後全部隱藏。
- **塔**：
  - 三座塔初始數值正確，射程 24。
  - 三座塔都鎖定過敵人、砲塔轉向目標（夾角 < 10°）、播放砲口火焰，並出現鉚釘。
  - 擊殺 ≥ 3 隻，能量 = 擊殺數 × 100。
  - 測試中把閘門血量調高，讓路徑二的敵人能走到 7、9 號塔附近。
- **升級**：
  - 閘門前不在任何塔的範圍內；移到 5 號塔旁時提示面板與射程圈出現。
  - 能量不足時升級失敗。
  - 砲塔連升 4 級後攻擊 40、攻速 2.6，第 5 次回報已滿級。
  - 塔身升級後血量 220／220；塔底升級後射程 27；每次扣款金額正確。
  - 離開後提示與射程圈消失。（2026-11-26 起射程圈持續顯示，測試改為檢查離開後射程圈仍在。）
- **玩家**：
  - 出生點在閘門前 15 以內，血量 100，站在地面上。
  - 受到 100 傷害死亡後，在出生點重生並回滿血。
- **場景**：
  - 主攝影機為跟隨攝影機（透視）。
  - 小地圖攝影機在右上角、為正方形、depth 高於主攝影機。
  - 煙霧粒子播放中，一開始就有超過 20 個粒子。

截圖確認了以下畫面：
- 開場第三人稱畫面與右上角小地圖。
- 全圖俯視：箭頭沿兩條路線到閘門。
- 出生點煙霧與箭頭特寫。
- 塔開火與砲口火焰特寫。
- 鉚釘飛行特寫：Metallic 0.9 時幾乎全黑，調整後為淺灰金屬。
- 升級提示：
  - 第一版字太大，又擋在塔前方，背景也沒有對齊文字。
  - 修正後面板放在塔側邊，背景延後一幀再依文字大小調整，字體大小改為 0.07。

第一次執行時，塔攻擊測試失敗：只有 1 座塔鎖定過敵人。
- 原因：路徑二的敵人約第 110 秒才會經過 7、9 號塔，但閘門在第 98 秒就被路徑一的敵人打破，之後所有敵人停住。
- 這是測試假設錯誤，不是程式錯誤。
- 修正：測試中把閘門血量調高。重跑後通過。

尚未驗證的項目：

| 項目 | 結果 |
| --- | --- |
| 實際鍵盤滑鼠操作：WASD、空白鍵、滑鼠視角與左鍵攻擊、1／2／3 升級 | **尚未驗證**（批次模式沒有輸入；升級由測試直接呼叫 `TryUpgrade`） |
| 正常速度下的遊玩手感與難度 | **尚未驗證** |
| HUD、小地圖標記點、準星的實際顯示 | **尚未驗證** |
| 在 Inspector 調整新參數（例如射程倍率）後的即時效果 | **尚未驗證** |
| `VerticalSlice` 受獎勵調整影響後的遊玩 | 不再適用：該場景已於 2026-11-26 刪除。 |
| 效能（大量鉚釘、粒子） | **尚未驗證** |

---

## 移除舊版場景與已棄用程式碼

- 紀錄日期：2026-11-26
- 狀態：**已完成**
- 需求來源：使用者要求刪除舊版場景，並移除相關的已棄用程式碼。刪除範圍經使用者確認為「完整清除」：除了只有舊場景使用的腳本之外，Level_1 沒有使用的玩法系統（玩家建塔、中立基地、連攜、可建造塔）也一併移除。

### 功能目的

專案已改以 `Level_1` 為主。舊的 `VerticalSlice` 原型場景、URP 範本場景，以及只服務它們的系統仍留在專案中，會增加維護成本，也讓 Level_1 的共用腳本帶著用不到的分支。

### 使用技術

- 先依型別名稱建立腳本間的引用關係，再比對場景檔中的腳本 GUID，找出 Level_1 實際用得到的腳本。
- Level_1 仍在使用、但引用了舊系統的腳本，只刪除與舊系統相關的欄位和分支。
- **沒有新增任何外部套件。**

### 實作方式

**刪除的場景與範本殘留**

- `Assets/Scenes/SampleScene.unity`（URP 範本場景）、`Assets/_Project/Scenes/VerticalSlice.unity`。
- `Assets/TutorialInfo/`、`Assets/Readme.asset`（URP 範本說明）。

**刪除的程式碼**

| 類別 | 檔案 |
| --- | --- |
| 只有 VerticalSlice 使用 | `PrototypeGameFlowController`、`PrototypeMvpSmokeDriver`、`PrototypeHudController`、`PrototypeAudioService`、`Editor/VerticalSliceSceneBuilder`（`Editor` 資料夾因此清空，一併移除） |
| 玩家建塔 | `Building/`：`PrototypeBuildController`、`TowerFactory`、`TowerPlacementValidator` |
| 可建造塔 | `Towers/`：`TowerController`、`TowerDefinition`、`TowerProjectile`、`TowerRegistry`、`ElementType` |
| 中立基地與士兵 | `Neutral/`：`NeutralOutpost`、`NeutralOutpostModule`、`SoldierAgent`、`SoldierRegistry`；`Capture/CaptureZone` |
| 連攜 | `Combo/PrototypeComboSystem` |
| 敵人意圖 | `Enemies/EnemyIntentSelector`（`EnemyIntent` 列舉一併移除） |
| 測試 | `Tests/PlayMode/VerticalSlicePlayModeTests.cs`；`PrototypeCoreEditModeTests.cs` 中測試上述系統的 6 項（level_02 資料、意圖機率、意圖選擇、塔定義、兩項放置規則） |

**刪除的資料與資產**

- `StreamingAssets/Levels/level_01.json`、`level_02.json`（舊場景的波次資料）。Level_1 使用 `level1_rust_alley.json`，予以保留。
- `Data/Towers/` 中的八個可建造塔定義（四元素 × 單體／範圍）。`FixedTowerProfile.asset` 予以保留。
- `UI/`：`PrototypeHud.uxml`、`PrototypeHud.uss`、`PrototypePanelSettings.asset`（舊 HUD；Level_1 使用 IMGUI 的 `GateDefenseHud`）。
- `Resources/PrototypePalette/` 中的 `Road`、`Neutral` 與四個元素材質。`Map`（血條底色）、`Player`、`Enemy` 予以保留。

**修改的腳本（Level_1 行為不變）**

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Gameplay/Enemies/EnemyAgent.cs` | 移除意圖選擇、佔領中立基地、攻擊塔的流程，以及 `TowerRegistry`、`NeutralOutpostModule` 參數。敵人一律沿路線前進，並攻擊玩家與閘門。Level_1 原本就沒有塔登錄與中立基地，舊流程從來不會被選到。 |
| `Scripts/Gameplay/Enemies/EnemySpawner.cs` | 移除 `towerRegistry`、`neutralModule` 欄位與 `SetNeutralModule()`，`Configure()` 不再接受塔登錄參數。（2026-11-27 `Configure()` 已整個移除。） |
| `Scripts/Gameplay/Enemies/BossAbilityController.cs` | 移除對可建造塔的範圍傷害，只保留對玩家的脈衝傷害。 |
| `Scripts/Gameplay/Enemies/EnemyBehaviorSettings.cs` | 只保留 `attackDistance`；移除佔領機率、攻擊塔機率與佔領時間。 |
| `Scripts/Gameplay/Player/PrototypePlayerAttack.cs` | 移除建造模式、連攜倍率的引用，以及瞄準敵方士兵的分支；`Configure()` 只剩玩家與攝影機兩個參數。（2026-11-27 `Configure()` 已整個移除。） |
| `Scripts/Presentation/PrototypeMaterialLibrary.cs` | `PrototypeMaterialRole` 只保留 `Map`、`Player`、`Enemy`，並移除 `GetElementRole()`。 |

**保留但 Level_1 目前沒有使用的資料**

- `Data/Enemies/` 中的 `EnemyLevel1`、`EnemyLevel2`、`EnemyBoss`、`EnemyBehaviorSettings`：屬於敵人資料，之後的關卡可能會用到。Boss 技能（`BossAbilityController`）也一併保留。
- `Assets/UI Toolkit/`（UI Toolkit 預設主題）：舊 HUD 刪除後已沒有面板使用；它屬於套件設定，因此保留。

### 遊戲呈現

Level_1 中玩家看得到的內容沒有改變。專案現在只剩 `Level_1` 一個場景。

### 限制與待改善事項

- 被刪除的玩法（建塔、中立基地、連攜、八種元素塔、舊 HUD）只能從 git 歷史找回。本次沒有 commit，這些檔案中尚未 commit 的修改不在 git 裡，只保留在本次作業的暫存備份中。
- `Ref/後續開發指南.md` 與 `Ref/開發規劃*.md` 仍描述 VerticalSlice 與 Builder 流程。這些是企劃文件，本次沒有修改。
- 程式碼中沒有任何地方引用 `Scripts/Gameplay/Resources/RewardService.cs`，但 Level_1 場景有掛載它，因此保留。

### 驗證方式

驗證結果見「敵方路線發光、流動動畫與環境光調暗」一節的驗證表；本節與下兩節的修改在同一批次中一起驗證。另外以 grep 確認，專案中已沒有任何程式碼引用被刪除的型別。

---

## 專案資料夾結構調整

- 紀錄日期：2026-11-26
- 狀態：**已完成**

### 功能目的

移除多出的一層 `Assets/_Project/`，讓專案資料夾直接位於 `Assets/` 底下。原本外層的 `Assets/Scenes/`（範本場景）已刪除，改由專案的場景資料夾取代。

### 使用技術

在檔案系統中搬移資料夾，並連同 `.meta` 一起搬移，讓 GUID 保持不變，場景、材質與 ScriptableObject 之間的引用不受影響。搬移時 Unity 編輯器已關閉。**沒有新增任何外部套件。**

### 實作方式

目前的 `Assets/` 結構：

```text
Assets/
├─ Data/                 # EnemyDefinition、FixedTowerProfile 等 ScriptableObject
├─ Materials/            # Level1Blockout、Level1Fx
├─ Resources/            # PrototypePalette（Map、Player、Enemy）
├─ Scenes/               # Level_1.unity
├─ Scripts/              # CyberWizard.Runtime（asmdef）
├─ Settings/             # URP 設定、Level1PostProcess（Bloom Volume Profile）
├─ StreamingAssets/      # Levels/level1_rust_alley.json
├─ Tests/                # EditMode、PlayMode（各自的 asmdef）
├─ Textures/
├─ UI Toolkit/           # UI Toolkit 預設主題（套件設定）
├─ README.md             # 原 _Project/README.md，內容已改寫為 Level_1 現況
└─ UniversalRenderPipelineGlobalSettings.asset
```

隨搬移一併修改的設定與程式碼：

| 檔案 | 修改 |
| --- | --- |
| `ProjectSettings/EditorBuildSettings.asset` | 移除 `VerticalSlice` 與 `SampleScene`，加入並啟用 `Assets/Scenes/Level_1.unity`。 |
| `Tests/PlayMode/Level1CombatPlayModeTests.cs`、`Level1GateDefensePlayModeTests.cs` | 場景路徑改為 `Assets/Scenes/Level_1.unity`。 |
| `Assets/README.md` | 改寫為 Level_1 的執行方式、操作方式與資料位置。 |

組件定義（asmdef）以所在資料夾為範圍，與完整路徑無關，因此不需要修改。

### 遊戲呈現

玩家看得到的內容沒有改變；Unity 的 Project 視窗中少了一層資料夾。

### 限制與待改善事項

- ~~`Ref/` 中的企劃文件仍使用 `Assets/_Project/...` 路徑。~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：`Ref/後續開發指南.md` 已更新；其他 `Ref/*.md` 沒有這個路徑，`.docx` 未檢查。
- 搬移後尚未在使用者的 Unity 編輯器中開啟，確認 Project 視窗與 Inspector 中的引用（**尚未驗證**）。批次模式下的匯入、編譯與測試都正常。

### 驗證方式

見下一節的驗證表。

---

## 敵方路線發光、流動動畫與環境光調暗

> 2026-11-29 更新：箭頭改為出兵後持續顯示、只顯示尚未行進到的路段，透明度改為依剩餘路徑 0.2～0.5，不再使用材質的 0.6（見「敵方路線箭頭：只顯示尚未行進到的路段、透明度隨剩餘路徑變化」一節）。

- 紀錄日期：2026-11-26
- 狀態：**已完成**；在使用者編輯器中的實際觀感**尚未驗證**。

### 功能目的

讓地面上的敵方路線箭頭更醒目：加上 3D 光暈（Bloom），並讓箭頭沿前進方向循環流動，直接顯示敵人的行進方向。同時調暗整體環境光，襯托發光的箭頭。

### 使用技術

- URP 14 後製：全域 `Volume` 加上 `VolumeProfile` 中的 `Bloom` 覆寫，並開啟主攝影機 `UniversalAdditionalCameraData.renderPostProcessing`。
- 箭頭材質使用 URP Unlit 的 HDR 顏色（數值大於 1）。只有超過 Bloom 門檻的像素會發光，其他物件不受影響。
- 流動動畫：每幀以 `Time.time × flowSpeed` 計算偏移量，並以箭頭間距為週期循環，重建顯示中路線的網格（使用 `Mesh.MarkDynamic` 並重用 List，不會每幀配置記憶體）。沒有使用自訂 Shader。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Presentation/ChevronStrip.cs` | `Settings` 新增 `Offset`：所有箭頭沿前進方向推進的距離，以 `Spacing` 為週期循環（`Mathf.Repeat`）。預設為 0，與原本的排列相同。 |
| `Scripts/Presentation/WavePathPreview.cs` | 每條路線保存本地座標的路線點與自己的 `Mesh`；`LateUpdate` 依目前偏移量重建顯示中路線的網格。新增 `flowSpeed` 欄位與 `FlowOffset` 屬性。顯示與隱藏的時機不變。 |
| `Materials/Level1Fx/Fx_PathArrow.mat` | `_BaseColor` 由 (1, 0.08, 0.05, 0.6) 改為 HDR (3, 0.24, 0.15, 0.6)。（已被修改紀錄中的做法取代：材質維持一般顏色，HDR 亮度在執行時套用。） |
| `Settings/Level1PostProcess.asset`（新增） | 只含 Bloom 的 Volume Profile：Threshold 1、Intensity 1.5、Scatter 0.7，並開啟 High Quality Filtering。沒有加入 Tonemapping 等其他效果，以免改變整體色調。 |
| `Scenes/Level_1.unity` | 新增 `Global Volume (Bloom)`；`Main Camera` 開啟 Post Processing（小地圖攝影機維持關閉）；調暗環境光與平行光（見下表）。 |
| `Tests/EditMode/Level1CombatEditModeTests.cs` | 新增 1 項測試，驗證偏移量會讓箭頭往前推、超過一個間距後循環，且偏移剛好一個間距時與偏移 0 相同。 |

網格重建的頂點數：每個箭頭 6 個頂點。以路線長約 250 單位、間距 3.5 計算，每條路線約 70 個箭頭（約 430 個頂點）。偏移量變化時，箭頭數量可能增減一個，因此重建前先呼叫 `Mesh.Clear()`，避免三角形索引超出頂點範圍。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| `WavePathPreview`（Level_1 場景） | `flowSpeed` | 3（暫定） | 箭頭流動速度（單位／秒）。設為 0 時箭頭靜止，也不會每幀重建網格。 |
| `Fx_PathArrow.mat` | Base Color | (0.749, 0.060, 0.037)、alpha 0.5（使用者調整） | 箭頭的色相與透明度。URP Unlit 的拾色器不是 HDR，數值會限制在 0～1。 |
| `WavePathPreview`（Level_1 場景） | `glowIntensity` | 4（暫定） | 執行時把 Base Color 的 RGB 乘上此值。結果大於 Bloom 門檻 1 的部分才會發光。 |
| `Level1PostProcess.asset` → Bloom | Threshold／Intensity／Scatter | 1／1.2／0.7（Intensity 由使用者從 1.5 調為 1.2） | 發光門檻、強度與擴散範圍。 |
| Lighting 視窗 → Environment（Flat） | Ambient Color | (0.276, 0.288, 0.312)，修改前 (0.46, 0.48, 0.52) | 環境光，約為原本的 60%（暫定）。 |
| `Directional Light` | Intensity | 0.8，修改前 1.1（暫定） | 平行光強度。 |

### 遊戲呈現

- 下一波的路線箭頭帶有紅色光暈，並以每秒 3 單位的速度持續朝閘門方向流動：新箭頭從出生點端出現，在路線終點消失。
- 整體畫面比之前暗：地面、道路與建築的亮部降低，防區的藍色仍清楚可辨。
- 其他物件（防區外框、砲口火焰等）沒有超過門檻的 HDR 顏色，所以不會發光。

### 限制與待改善事項

- ~~箭頭每走完一個間距，起點和終點會各出現、消失一個箭頭，沒有淡入淡出。~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：改為頭尾縮放（不是透明度）。
- Bloom 需要 HDR。目前使用的 High Fidelity 品質等級（Balanced 亦同）有開啟 HDR，但 **Performant 等級的 URP 設定關閉了 HDR**：在該等級下顏色會在 1 被截斷，光暈可能消失或變得很弱（**尚未驗證**）。
- 小地圖攝影機沒有開啟後製，所以小地圖上的箭頭不會發光。
- 調暗環境光後，Level_1 仍然沒有烘焙光照，金屬度高的材質在暗處會更暗。
- 在批次模式下截圖時，攝影機必須輸出到 HDR RenderTexture 才看得到 Bloom；輸出到 ARGB32 時，URP 會使用 LDR 中間緩衝，光暈不會出現。這只影響截圖驗證，不影響遊戲畫面。

### 驗證方式

使用者已關閉 Unity 編輯器，因此三項修改完成後，直接在專案上以 Unity 2022.3.62f3 批次模式執行驗證。

| 項目 | 結果 |
| --- | --- |
| 搬移後重新匯入與編譯 | 通過，沒有錯誤或警告（`warning CS` 0 筆）。 |
| EditMode 測試 | **19 項全數通過**。原本 24 項，移除 6 項已棄用系統的測試，新增 1 項箭頭偏移測試。 |
| PlayMode 測試 | **6 項中 4 項通過，2 項失敗**。原本 7 項，移除了 `VerticalSlicePlayModeTests`。失敗的兩項是 `Towers_AimFireRivetsKillEnemiesAndGrantEnergy`（預期攻擊 10，實際 20）與 `Upgrade_PlayerNearTowerUpgradesEachPartWithEnergy`（預期 14，實際 24），原因是 `Data/Towers/FixedTowerProfile.asset` 的 `attackDamage` 已經是 20，但測試仍寫死企劃值 10。本次作業前的備份中，這個值就已經是 20，與本次修改無關；測試與數值都沒有修改，等待使用者決定。 |
| 截圖檢查 | 以暫時的截圖測試（已刪除）比較修改前後：相隔 0.5 秒的兩張截圖中，箭頭位置確實往前移動；改用 HDR RenderTexture 截圖後，箭頭有明顯的紅色光暈；地面與道路比修改前暗；俯視角度下箭頭形狀仍然清楚。 |
| 在使用者編輯器中的 Scene／Game 視圖觀感、在 Inspector 調整參數的即時效果 | **尚未驗證** |
| 實際遊玩時，流動速度與光暈強度是否合適 | **尚未驗證**（目前皆為暫定值） |

### 修改紀錄

**2026-11-26　修正「地面路徑不發光」**

- 現象：使用者回報地面路徑箭頭不再發光。
- 原因：`Fx_PathArrow.mat` 的 Base Color 被改成 (0.749, 0.060, 0.037, 0.5)，Bloom 強度也由 1.5 改為 1.2，研判是在 Inspector 調整。URP Unlit 的 Base Color 拾色器不是 HDR，在 Inspector 調整後數值會被限制在 0～1，因此低於 Bloom 門檻 1，箭頭不再發光。Bloom 強度的調整不是原因。
- 修改前：亮度直接寫在材質顏色裡（HDR 3.0），只要在 Inspector 調整顏色就會失效。
- 修改後：材質只負責色相與透明度；`WavePathPreview` 新增 `glowIntensity`（暫定 4），建立箭頭時以 `MaterialPropertyBlock` 套用「材質顏色 RGB × glowIntensity、透明度不變」的 HDR 顏色，並新增 `GlowColor` 屬性。使用者調整的顏色、透明度與 Bloom 強度都保留不變。
- 場景沒有修改：`glowIntensity` 使用程式預設值 4，可以在 `WavePathPreview` 的 Inspector 調整。
- 測試：`PathArrows_ShowUpcomingWaveRoutesUntilThatWaveSpawns` 原本寫死「材質 alpha 0.6」，改為檢查 PropertyBlock 中的顏色等於 `GlowColor`、紅色分量大於 1，且透明度與材質相同。
- 限制：`glowIntensity` 只在建立箭頭網格時套用，Play Mode 中修改不會立即生效；在 Play Mode 中修改材質顏色也一樣。小地圖攝影機沒有後製，小地圖上的箭頭不發光，只會因為 HDR 值被截斷而顯得更亮。

驗證（Unity 編輯器開著，因此在專案副本上執行；副本已刪除）：

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **21 項全數通過**。 |
| PlayMode 測試 | 修正後的路標測試**通過**（第一次執行時，`Color` 經過 PropertyBlock 存取後有浮點誤差，改用容許誤差比較後通過）。其餘結果與前一輪相同：7 項中 5 項通過，失敗的 2 項仍是塔攻擊力數值問題，與本次修改無關。 |
| 截圖檢查 | 使用你目前的材質顏色（alpha 0.5）與 Bloom 1.2，實際顏色為 (3.0, 0.24, 0.15, 0.5)，箭頭的紅色光暈恢復。 |
| 在使用者編輯器中進入 Play Mode 的實際畫面 | **尚未驗證** |

---

## 攻擊範圍改為 Raycast 投影網格、玩家射程放大

- 紀錄日期：2026-11-26
- 狀態：**已完成**；在使用者編輯器中的實際觀感**尚未驗證**。
- 需求來源：使用者要求把玩家攻擊範圍放大為原本的 1.5 倍；所有物件的攻擊範圍改用「Raycast 計算範圍圓周投影到地面的點，再用 Mesh 連接」的方式呈現，取樣點暫定 25 個；範圍內沒有敵人時顯示白色，有敵人時顯示紅色。
- 實作時的假設（未另外詢問）：
  - 「所有物件」指目前有顯示攻擊範圍的物件，也就是玩家與三座固定塔。敵人只有近戰距離，沒有範圍顯示，本次沒有新增。
  - 「用 Mesh 連接」做成貼地的環帶（外緣是投影點，往圓心內縮固定寬度），而不是實心圓面，避免遮住防區與路線箭頭。

### 功能目的

原本的射程圈是固定高度的平面圓線，在傾斜地面、平台與道路上會浮空或埋入地面。改為逐點投影到實際碰撞地面後，射程邊界會貼合地形；顏色也直接告訴玩家射程內是否有敵人。

### 使用技術

- `Physics.RaycastNonAlloc`（重用緩衝區、`QueryTriggerInteraction.Ignore`）由取樣點上方往下投射。
- 動態 `Mesh`（`MarkDynamic`）建立環帶：每個取樣點 2 個頂點（外緣、內緣），相鄰點以 2 個三角形連接，最後一點接回第一點。
- 顏色以 `MaterialPropertyBlock` 設定 `_BaseColor`，所有射程圈共用同一個材質。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Presentation/GroundRangeIndicator.cs`（新增） | 射程指示元件。`SampleGround`：沿水平圓周平均取 N 點，從擁有者高度 +20 往下 Raycast（最遠 60），取最近的有效碰撞點；沒打到時使用圓心高度。`BuildRing`：由投影點建立環帶。擁有者位置／旋轉或半徑改變、或重新顯示時才重建，所以靜止的塔只在顯示與升級時計算，玩家移動時每幀 25 條 Raycast。`SetAlert(bool)` 切換白色與紅色。 |
| `Scripts/Presentation/PrototypeRangeCircle.cs`（刪除） | 舊的 `LineRenderer` 平面圓，已沒有任何使用者。 |
| `Scripts/Gameplay/Towers/FixedTowerCombat.cs` | 射程圈改用 `GroundRangeIndicator`（物件名稱仍為 `Attack Range Circle`，寬度 0.4，之後統一為 2，見修改紀錄）。每幀找目標後呼叫 `SetAlert(_target != null)`：目標無效時已重新搜尋整個射程，所以「有目標」就等於「射程內有敵人」。塔被摧毀時恢復白色。 |
| `Scripts/Gameplay/Player/PrototypePlayerAttack.cs` | `attackRange` 預設值由 3 改為 4.5（之後再改為 9，見修改紀錄）；射程圈改用 `GroundRangeIndicator`（寬度 0.15，之後統一為 2，見修改紀錄）。新增 `HasEnemyInRange`：每幀以水平距離檢查 `EnemyAgent.Active` 中是否有存活敵人在射程內。 |
| `Scripts/Gameplay/Enemies/EnemyAgent.cs` | 新增靜態清單 `EnemyAgent.Active`（`OnEnable` 加入、`OnDisable` 移除，進入 Play Mode 時清空），讓玩家不必引用 `WaveDirector` 就能查詢敵人。 |
| `Scripts/Presentation/PrototypeMaterialLibrary.cs` | 新增 `RangeIndicator` 角色。 |
| `Resources/PrototypePalette/RangeIndicator.mat`（新增） | URP Unlit 不透明白色；實際顏色由 `MaterialPropertyBlock` 覆寫。 |
| `Scenes/Level_1.unity` | `Player` 上的 `PrototypePlayerAttack.attackRange` 由 3 改為 4.5（之後再改為 9）。 |
| `Tests/EditMode/Level1CombatEditModeTests.cs` | 新增 2 項：投影會落在方塊頂面與地面、略過可受傷的角色；環帶頂點數、三角形數、高度與內縮距離，以及正面朝上。 |
| `Tests/PlayMode/Level1CombatPlayModeTests.cs` | 新增 1 項：玩家射程（目前為 9）、25 個投影點貼近腳底、開場為白色；三座塔的射程圈半徑等於塔射程；塔鎖定敵人時轉紅；玩家移到敵人旁邊時轉紅。 |

**Raycast 略過的碰撞體**：觸發器、擁有者自己（玩家本身、塔的基座與塔身）、父物件上有 `IDamageable` 的物件（敵人、玩家、塔、閘門核心），以及父物件上有 `RangeIndicatorIgnored` 標記的物件（目前是 `Buildings` 底下的所有房屋，見下方修改紀錄）。其他碰撞體都視為地面，包括牆與閘門柱。

### 可調整參數

`GroundRangeIndicator` 由程式在執行時建立，以下欄位目前只能改程式碼中的預設值（寬度由建立者傳入）；執行中可以在 Inspector 調整。

| 參數 | 目前值 | 用途 |
| --- | --- | --- |
| `sampleCount` | 50（`DefaultSampleCount`；使用者於 2026-11-28 由 25 調整） | 圓周取樣點數，也就是每次重建的 Raycast 數。 |
| `width` | 0.05，所有射程圈統一（`GroundRangeIndicator.DefaultWidth`；使用者於 2026-11-28 由 2 調整；最初塔 0.4、玩家 0.15） | 環帶寬度，由射程邊緣往內延伸。 |
| `lift` | 0.2（暫定） | 環帶高於投影點的距離。道路頂面約比地面高 0.1，而道路沒有碰撞，所以需要高於 0.1。 |
| `rayStartHeight`／`rayLength` | 20／60 | Raycast 起點高度與長度。 |
| `groundMask` | Everything | 視為地面的圖層；目前專案沒有專用的地面圖層。 |
| `idleColor`／`alertColor` | 白 (1, 1, 1)／紅 (1, 0.12, 0.08) | 範圍內沒有／有敵人時的顏色。 |
| `PrototypePlayerAttack.attackRange` | 9（原本 3，× 1.5 為 4.5，再 × 2 為 9） | 玩家攻擊範圍。 |

### 遊戲呈現

- 玩家腳下一直有白色環帶（半徑 9），貼著實際地面；有敵人進入範圍時轉為紅色。
- 三座塔的射程環帶持續顯示（見下方修改紀錄；原本只在玩家靠近時顯示），會沿著平台、道路與地面起伏；塔鎖定敵人時轉為紅色，沒有敵人時為白色。
- 25 個取樣點讓環帶呈現明顯的多邊形折線，而不是平滑的圓。

### 限制與待改善事項

- 相鄰取樣點跨過高低差（例如平台邊緣）時，兩點之間是直線，環帶會穿過平台側壁，有一小段被遮住；取樣點越少越明顯。
- 房屋已略過（見修改紀錄）；投影點打到牆或閘門柱時，環帶仍會爬到物件頂面。若也要略過這些物件，可在其群組根物件掛上 `RangeIndicatorIgnored`。
- 玩家的「射程內有敵人」以水平距離判斷，與實際攻擊條件不同：實際攻擊需要以準星瞄準敵人。
- 環帶材質不是 HDR，紅色射程圈不會產生 Bloom 光暈。
- ~~環帶位在半透明防區填色底下時，顏色會被染上藍色。~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：`lift` 由 0.2 改為 0.3。

### 驗證方式

使用者已關閉 Unity 編輯器，因此直接在專案上以 Unity 2022.3.62f3 批次模式執行驗證。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 通過，沒有錯誤或警告。 |
| EditMode 測試 | **21 項全數通過**（新增 2 項）。 |
| PlayMode 測試 | **7 項中 5 項通過**（新增 1 項，通過）。失敗的 2 項與上一節相同（`FixedTowerProfile.asset` 的攻擊力為 20，但測試寫死 10），與本次修改無關。 |
| 截圖檢查 | 以暫時的截圖測試（已刪除）確認：玩家腳下的白色環帶貼地；三座塔射程圈在無敵人時為白色；5 號塔鎖定敵人後轉紅，同時 9 號塔仍為白色；環帶沿平台與道路起伏，並看得到上述平台側壁遮擋與爬上閘門柱的情形。 |
| 實際操作時玩家射程圈跟隨移動的觀感、轉色是否清楚 | **尚未驗證** |

### 修改紀錄

**2026-11-26　塔的射程圈改為持續顯示**

- 需求：只要是有攻擊範圍的物件，範圍都持續顯示（包括塔）。
- 修改前：塔的射程圈只在玩家靠近、升級提示出現時顯示，由 `TowerUpgradePrompt` 開關。修改後：`FixedTowerCombat` 建立射程圈後就保持顯示，只有塔被摧毀時才隱藏；`TowerUpgradePrompt` 不再控制射程圈（移除 `ShowRange`）。
- 範圍：目前有攻擊範圍顯示的物件是玩家與三座塔，玩家的射程圈原本就持續顯示。敵人只有近戰攻擊距離，Boss 有脈衝技能半徑，兩者目前都沒有範圍顯示，也沒有新增。
- 效能：塔是靜止的，射程圈只在建立和升級時投影一次（25 條 Raycast），持續顯示不會增加每幀計算。
- 測試：`Upgrade_PlayerNearTowerUpgradesEachPartWithEnergy` 的「離開後射程圈消失」改為「離開後射程圈仍在」。這項測試目前會因為塔攻擊力數值問題，在更前面就失敗，所以這行檢查實際上沒有執行到。`RangeIndicators_ProjectToGroundAndTurnRedWhenEnemyInRange` 改為檢查開場時三座塔的射程圈已經顯示。

**2026-11-26　玩家攻擊距離再提升 1 倍**

- 修改前 4.5，修改後 9。修改的地方：場景中 `PrototypePlayerAttack.attackRange`、程式預設值、PlayMode 測試的期望值。玩家移到敵人旁的測試距離也由 2 改為 4。
- 瞄準用的 Raycast 長度為 100，不會限制射程 9。

**驗證（以上兩項加上刪除閘門標籤）**

Unity 編輯器開著，所以把 `Assets`、`Packages`、`ProjectSettings` 複製到暫存資料夾，在副本上以批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **21 項全數通過**。 |
| PlayMode 測試 | **7 項中 5 項通過**（不含副本中的暫時截圖測試）。失敗的 2 項仍是塔攻擊力數值問題（`FixedTowerProfile.asset` 為 20，測試寫死 10），與本次修改無關。 |
| 截圖檢查 | 開場俯視畫面中，三座塔的白色射程圈在玩家不在附近時就已顯示；閘門前已沒有文字標籤；玩家射程圈半徑明顯放大為 9。 |
| 在使用者編輯器中重新載入場景後的狀態、實際遊玩手感 | **尚未驗證** |

**2026-11-28　射程圈寬度統一為 2，投影略過房屋**

- 需求：攻擊範圍線段寬度統一為 2 單位；投影用的 Raycast 忽略房屋。狀態：**已完成**。
- 寬度：
  - 修改前：寬度由建立者傳入，塔 0.4、玩家 0.15。修改後：新增常數 `GroundRangeIndicator.DefaultWidth = 2`，作為 `width` 欄位預設值；`Create` 移除寬度參數，`FixedTowerCombat` 與 `PrototypePlayerAttack` 不再各自指定寬度。新增唯讀屬性 `Width`。
  - 環帶仍由射程邊緣往內延伸，所以射程邊界位置不變：玩家環帶覆蓋半徑 7～9，塔（射程 30）覆蓋 28～30。
- 略過房屋：
  - 新增 `Scripts/Presentation/RangeIndicatorIgnored.cs`：沒有任何欄位的標記元件，表示「此物件與子物件的碰撞體不作為射程圈投影的地面」。碰撞本身不受影響，玩家與敵人仍會被房屋擋住。
  - `GroundRangeIndicator.IsIgnored` 增加 `GetComponentInParent<RangeIndicatorIgnored>()` 檢查；Raycast 穿過房屋，改取下方最近的有效地面點。
  - `Scenes/Level_1.unity`：在 `Level1_Map/.../Buildings` 群組根物件上加入 `RangeIndicatorIgnored`，涵蓋其下所有 `Building_*`。選擇標記元件而不是新增圖層，是為了不必修改 `TagManager` 與每棟房屋的 Layer；之後新增房屋只要放在 `Buildings` 底下即可。
  - 沒有新增任何外部套件。
- 遊戲呈現：射程圈較粗、較容易看清楚；射程圈經過房屋時貼著房屋底下的地面延伸，不再爬上屋頂。從俯視角度看，被房屋蓋住的那一段會被房屋遮住。
- 限制：牆、閘門柱與管線仍視為地面（沒有要求略過）。寬度 2 時，射程內側 2 單位都被環帶覆蓋，可能遮住較多路面箭頭與防區填色，觀感**尚未驗證**。
- 測試修改：
  - EditMode 新增 `GroundRangeIndicator_SkipsSurfacesMarkedIgnored`：父物件有標記的方塊會被穿過，投影點落在下方地面。
  - PlayMode `RangeIndicators_ProjectToGroundAndTurnRedWhenEnemyInRange` 增加檢查：玩家與三座塔的射程圈寬度皆為 2；場景中的 `Buildings` 有 `RangeIndicatorIgnored`。

**驗證（本項）**

Unity 編輯器開著，所以把 `Assets`、`Packages`、`ProjectSettings` 複製到暫存資料夾，在副本上以批次模式執行；暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤。 |
| EditMode 測試 | **28 項全數通過**（新增 1 項）。 |
| PlayMode 測試 | **19 項中 15 項通過**；`RangeIndicators_…` 通過。失敗的 4 項與本次修改無關：`Towers_Aim…`、`Upgrade_PlayerNearTower…` 為已知的塔攻擊力數值問題；`Level1_DefeatShowsResultPanel…`、`Level1_VictoryShowsResultPanel…`（結算面板未顯示）在副本中還原本次修改後重跑，結果相同。 |
| 房屋略過（場景內對照） | 暫時測試把玩家移到 `Building_Central_C1` 旁，使射程圈穿過房屋：有標記時，落在房屋範圍內的 3 個投影點高度約 -1.1（地面）；暫時移除標記後重新投影，同樣 3 點高度約 2.9（屋頂）。 |
| 截圖檢查 | 俯視截圖中玩家與塔的環帶寬度約為 2 單位；玩家環帶穿過房屋時位於房屋底下，沒有爬上屋頂。 |
| 開場位置的投影 | 玩家與三座塔在開場位置的射程圈都沒有取樣點落在房屋上，所以開場畫面與修改前只差在寬度。 |
| 在使用者編輯器中重新載入場景後的狀態、寬度 2 的實際觀感 | **尚未驗證** |

---

## 黃銅大門擊垮後的破碎效果（OpenFracture）

- 紀錄日期：2026-11-26
- 狀態：**已完成**；在使用者編輯器中的實際觀感**尚未驗證**。
- 需求來源：使用者指定以 OpenFracture（https://github.com/dgreenheck/OpenFracture）實作黃銅大門被擊垮後的破碎效果。
- 範圍：只有門板 `Gate_Door` 會破碎。門前護欄 `Gate_Barrier` 仍依原設定在閘門被打破時直接隱藏。

### 功能目的

閘門被打破時，原本只是讓門板消失。改為讓門板裂成碎片並往前倒塌，讓玩家清楚看到「閘門被擊垮」。

### 使用技術

- **外部套件：OpenFracture 1.0.2**（`com.dgreenheck.openfracture`）。
  - MIT 授權，作者 Dan Greenheck。
  - 以 git URL 安裝，並鎖定 commit `6d0ddff64173193f024638c2de2dbeb8a2525965`，避免上游更新改變行為。
  - 使用其 `Fracture` 元件：以隨機平面反覆切割網格，產生指定數量的碎片，每塊碎片帶有 `Rigidbody` 與凸面 `MeshCollider`。
- **隨套件一起加入的依賴**：OpenFracture 的 `package.json` 要求 `com.unity.testtools.codecoverage 1.0.1`。Unity 2022.3 實際解析為 1.2.6，並另外帶入 `com.unity.settings-manager 2.1.0`。這兩個都是 Unity 官方套件，只用於編輯器，本專案沒有使用。
- Unity 物理：`Rigidbody.AddExplosionForce`（`ForceMode.VelocityChange`，與碎片質量無關）。

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Packages/manifest.json`、`Packages/packages-lock.json` | 新增 OpenFracture（鎖定 commit）。lock 檔由 Unity 更新，含上述兩個依賴。 |
| `Scripts/CyberWizard.Runtime.asmdef` | 以 GUID 引用 OpenFracture 的執行期組件。該組件的名稱是通用的 `RuntimeAssembly`，改用 GUID 可避免與其他套件混淆。 |
| `Scripts/Presentation/GateShatterOnDestroyed.cs`（新增） | 掛在 `Gate_Door`。監聽 `BaseCore.Destroyed`，觸發時呼叫 `Fracture.CauseFracture()`；在 OpenFracture 的 `onCompleted` 回呼中找到碎片父物件 `Gate_DoorFragments`，對每塊碎片施加一次爆炸速度。提供 `IsShattered`、`FragmentRoot` 屬性與 `Shattered` 事件（2026-11-27 因沒有訂閱者已移除）。 |
| `Scenes/Level_1.unity` | `Gate_Door` 新增 Kinematic `Rigidbody`（OpenFracture 必要元件，設為 Kinematic 讓門平時固定）、`Fracture`、`GateShatterOnDestroyed`（連到 `Gate_Core` 的 `BaseCore`）；並把 `Gate_Door` 從 `GateDefenseFlow.hideWhenGateDestroyed` 移除，清單只剩 `Gate_Barrier`。 |
| `Tests/PlayMode/Level1GateDefensePlayModeTests.cs` | 擴充既有的閘門測試：破碎前門是 Kinematic；被打破後，原門停用、`IsShattered` 為真、至少 10 塊碎片都是非 Kinematic 剛體並帶凸面碰撞體；碎片沒有被銷毀，平均位置往南（關內）移動，且至少 80% 留在地圖內。 |

**觸發方式**：`Fracture` 的 Trigger Type 設為 Collision，但沒有開啟標籤過濾。OpenFracture 只有在開啟標籤過濾時才會因碰撞破碎，所以門不會被碰撞打碎，只會由 `GateShatterOnDestroyed` 觸發。

**爆炸方向**：閘門位於地圖北緣（門在 z ≈ 127，地圖邊界在 128），北側沒有地面。第一版把碎片往北（城內）推，結果碎片全部掉出地圖。目前爆炸中心放在門的北側下方，碎片往南（關內、玩家所在側）與上方噴散，落在閘門前方。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| `Gate_Door` → `Fracture` → Fracture Options | Fragment Count | 24（暫定） | 碎片數量。本次在批次模式下測得同步切割耗時約 4～24 ms。 |
| 同上 | Inside Material | `Blockout_Brass` | 切面的材質。 |
| 同上 | Asynchronous | 關閉 | 開啟後切割會分散在多幀進行；`GateShatterOnDestroyed` 使用 `onCompleted` 回呼，兩種模式都支援。 |
| `Gate_Door` → `GateShatterOnDestroyed` | Explosion Offset | (0, −2, 3)（暫定） | 爆炸中心相對於門中心的世界座標位移。 |
| 同上 | Explosion Strength | 7（暫定） | 碎片獲得的速度變化量。 |
| 同上 | Explosion Radius／Upwards Modifier | 25／1.5（暫定） | 影響半徑；數值越大，碎片越往上噴。 |

### 遊戲呈現

閘門血量歸零的瞬間，黃銅門板裂成 24 塊不規則碎片，往閘門前方與上方噴出後倒落，散落在閘門前的紅色禁區與道路上，並一直留在場上（關卡此時已判定失敗）。兩側門柱、側牆不受影響。

### 限制與待改善事項

- 碎片切割使用隨機平面，每次破碎的形狀都不同。
- ~~碎片會永久留在場景中，沒有淡出或回收~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：10 遊戲秒後縮小消失，射程圈投影也會略過碎片。以下為原紀錄：目前關卡在閘門被打破時就結束，所以沒有影響。若之後閘門破壞後遊戲還要繼續，需要評估碎片對敵人、玩家與射程圈投影的影響（碎片不是 `IDamageable`，射程圈會投影到碎片上）。
- 少數碎片仍可能越過門往北飛出地圖（測試只要求至少 80% 留在地圖內）；~~並持續往下墜落~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：低於閘門 30 單位即移除。
- 切面材質沿用 `Blockout_Brass`，沒有另外製作斷面質感。
- 沒有破碎音效；OpenFracture 附帶的音效沒有使用。
- 套件以 git URL 安裝：在新電腦上第一次開啟專案時需要安裝 git，並能連到 GitHub。
- OpenFracture 的類別（`Fracture`、`FractureOptions` 等）沒有命名空間；目前與專案程式碼沒有衝突。
- 匯入時 Unity 會提示套件中的 `Samples` 資料夾有 `.meta` 卻沒有資料夾，這是套件本身的狀況，不影響使用。

### 驗證方式

使用者已關閉 Unity 編輯器，因此直接在專案上以 Unity 2022.3.62f3 批次模式執行驗證。

| 項目 | 結果 |
| --- | --- |
| 套件安裝與編譯 | Unity 解析並匯入 OpenFracture 與其依賴，專案與套件的編譯都沒有錯誤或警告。 |
| EditMode 測試 | **21 項全數通過**。 |
| PlayMode 測試 | **7 項中 5 項通過**。擴充後的 `Level1_MinionsClimbToGateBreakItAndThenEverythingStops` 通過。失敗的 2 項與前幾節相同（`FixedTowerProfile.asset` 的攻擊力為 20，但測試寫死 10），與本次修改無關。 |
| 截圖檢查 | 以暫時的截圖測試（已刪除）在破碎前、破碎後 0.25 秒、1 秒與 4 秒截圖：門裂成 24 塊後往前倒塌，4 秒時碎片散落在閘門前方。第一版往北推的碎片會掉出地圖，已依此修正方向。 |
| 實際遊玩中閘門被打破時的觀感、在 Inspector 調整破碎參數 | **尚未驗證** |

---

## StreamingAssets 讀取支援 WebGL

- 紀錄日期：2026-11-26（晚）
- 狀態：**已完成**（編輯器與 WebGL 腳本編譯已驗證；WebGL 執行檔實際執行**尚未驗證**）。

### 功能目的

專案要同時輸出 WebGL 與本地執行檔。WebGL 執行檔的 `Application.streamingAssetsPath` 是伺服器網址，不能用 `System.IO.File` 讀取，原本的 `File.ReadAllText` 會找不到波次 JSON，導致關卡無法開始。

### 使用技術

- `UnityWebRequest.Get` + `SendWebRequest()`（內建模組 `com.unity.modules.unitywebrequest`，專案原本就已啟用）。**沒有新增外部套件。**
- 條件編譯 `#if UNITY_WEBGL && !UNITY_EDITOR`：只有 WebGL 執行檔走網路請求；編輯器與本地執行檔照舊同步讀檔。
- 以 `IEnumerator` 表示「可能需要等待」的讀取，由呼叫端手動 `MoveNext()` 走訪。

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Assets/Scripts/Infrastructure/LevelScheduleLoader.cs` | 新增 `Load(relativePath, onCompleted)`：依平台選擇 `LoadWithWebRequest`（WebGL）或 `LoadFromFile`（其他）。新增 `LoadWithWebRequest(uri, relativePath, onCompleted)` 與 `BuildUri(relativePath)`（以 `/` 串接網址）。原有的同步 `TryLoadFromStreamingAssets` 保留，供本地讀檔與 EditMode 測試使用。 |
| `Assets/Scripts/Gameplay/GameFlow/GateDefenseFlow.cs` | `Start()` 改為 `IEnumerator Start()`，以 `while (loading.MoveNext()) yield return loading.Current;` 走訪讀取流程，完成後才初始化 `WaveDirector`、切到 `Ready` 並開始波次。 |

- 本地讀檔的列舉器不會 yield，第一次 `MoveNext()` 就結束，所以編輯器與本地執行檔的啟動時序與修改前相同（同一幀內進入 `Wave`），既有 PlayMode 測試不需要改等待方式。
- WebGL 會等待網路請求完成，這段期間 `CurrentPhase` 維持 `Starting`，HUD 不顯示勝敗訊息。
- 請求失敗或 JSON 解析失敗時，`onCompleted` 收到 `(null, 錯誤訊息)`，`GateDefenseFlow` 進入 `Failed` 並在 Console 與 HUD 顯示原因（與修改前讀檔失敗的處理相同）。
- `LoadWithWebRequest` 在所有平台都會編譯，只有 `Load()` 的選擇受條件編譯影響，因此在編輯器中也能以 `file://` 網址測試同一段程式。

### 遊戲呈現

玩家看不到差異；WebGL 版開場會多等一次網路請求（本機伺服器通常在一幀到數幀內完成）才開始倒數。

### 限制與待改善事項

- **尚未驗證**：實際建置 WebGL 並在瀏覽器（經由 HTTP 伺服器）執行。只驗證了 WebGL 平台的腳本編譯。
- 沒有逾時與重試；請求失敗就直接進入 `Failed`。
- 以 `file://` 直接開啟 WebGL 的 `index.html` 時，瀏覽器通常會擋下請求，需經由 HTTP 伺服器開啟（WebGL 本身的限制）。

### 驗證方式

| 項目 | 結果 |
| --- | --- |
| 編輯器編譯 | 通過，沒有錯誤或警告。 |
| WebGL 平台腳本編譯 | 以暫時的 Editor 腳本（已刪除）呼叫 `PlayerBuildInterface.CompilePlayerScripts`（目標 WebGL），19 個組件編譯成功，含 `CyberWizard.Runtime.dll`，沒有錯誤。 |
| EditMode：`LevelScheduleLoaderEditModeTests`（新增 3 項） | 通過：編輯器中第一次 `MoveNext()` 就同步完成並取得 2 個波次；缺檔時回報含檔名的錯誤；`BuildUri` 以 `/` 串接。 |
| PlayMode：`LevelScheduleLoaderPlayModeTests`（新增 2 項） | 通過：以 `file://` 網址呼叫 `LoadWithWebRequest`，正確解析 `level1_rust_alley`；缺檔時回報錯誤。 |
| 既有關卡流程 | `Level1_MinionsClimbToGateBreakItAndThenEverythingStops` 等 Level_1 PlayMode 測試通過，關卡照常進入 `Wave`。 |
| WebGL 執行檔實際執行 | **尚未驗證** |

---

## 道路無縫銜接與鵝卵石路面

- 紀錄日期：2026-11-26（晚）
- 狀態：**已完成**。

### 功能目的

原本六段道路是各自旋轉的扁平方塊，路口只靠互相重疊：閘門前的 Y 字路口東側斜路沒有接上閘門道路、方塊的直角從路口突出，接縫處也有 Z-fighting。本次讓路面在視覺上無縫銜接，並依 `Ref/第一關地圖.png` 的鵝卵石路面，從 `YughuesFreePavementsMaterials` 選出最接近的材質鋪在道路上。

### 使用技術

- 自訂元件 `RoadNetwork` + 純靜態工具 `RoadMeshBuilder`，以程式產生 `Mesh`（頂點、法線、切線、UV、三角形）。**沒有新增外部套件**；貼圖來自使用者已放入專案的 `YughuesFreePavementsMaterials`。
- 網格做法：每段中線產生一個矩形；折線中間的轉折點補一個外接正多邊形圓盤（24 邊，半徑為半寬），形成圓角；兩端為平頭。
- UV 採平面投影（本地 XZ ÷ 貼圖尺寸），切線固定為 (1, 0, 0, −1)。重疊的三角形取樣到完全相同的貼圖與法線，所以即使深度相同也看不出接縫或閃爍。
- 材質：URP Lit，Specular 工作流程，使用 `T_YFPM_StonesSmooth` 的 `_d`（Base Map）、`_n`（Normal Map）、`_s`（Specular Map）。

### 實作方式

| 檔案 | 責任 |
| --- | --- |
| `Assets/Scripts/Gameplay/Level/RoadMeshBuilder.cs` | `AppendPolyline(points, width, height, textureTileSize, joinSegments, ...)`：把一條折線附加到網格緩衝區；少於兩點、寬度或貼圖尺寸不大於 0 時回傳 false。 |
| `Assets/Scripts/Gameplay/Level/RoadNetwork.cs` | `[ExecuteAlways]`，保存道路清單（名稱、路寬、中線頂點），在 `OnEnable`／`OnValidate` 重建合併網格。網格標記 `DontSave`，不寫入場景檔（與 `TerracePlatform` 相同做法）。沒有碰撞。 |
| `Assets/Materials/Level1Environment/Env_RoadCobblestone.mat` | 新材質。Base Color (1, 0.9, 0.78) 讓石塊偏暖褐色以接近參考圖，Smoothness 0.5（暫定值）。 |
| `Assets/Scenes/Level_1.unity` | 刪除 `Road_GateApproach`、`Road_WestDiagonal`、`Road_EastDiagonal`、`Road_InnerLink`、`Road_South`、`Road_EastLink`；新增 `SlopedTerrain/Roads/Road_Network`（本地 Y = 0.1，與原道路頂面同高；不投射陰影、接收陰影）。GameObject 由 124 個變為 119 個。 |

**道路資料**（`Road_Network` 本地 XZ，與原道路中線相同；端點改成原道路中線的交點）

| 名稱 | 路寬 | 頂點 |
| --- | --- | --- |
| `GateApproach_WestDiagonal` | 10 | (10, 114.07) → (10, 92.07) → (−119.06, −79.92) |
| `EastDiagonal` | 10 | (10, 98.85) → (97.36, 15.98) |
| `South_EastLink` | 10 | (−126, −82.99) → (97.36, 15.98) → (126, 19.31) |
| `InnerLink` | 9 | (−45.89, 17.59) → (24.37, −16.36) |

- 交點由原本各方塊的中線計算：西斜路與閘門道路交於 (10, 92.07)，東斜路延長後交於 (10, 98.85)；左下角 (−119.06, −79.92) 與東側 (97.36, 15.98) 正好是敵人路徑點 `WP_00` 與 `path_right/WP_01` 的位置。
- 原本超出路口的部分（西斜路伸到 (−122.1, −83.9)、東斜路與南路伸過東側路口約 4）已裁掉。
- 接到另一條路的端點放在那條路的中線上，平頭的兩角落在那條路的範圍內（該路不比這條路窄時成立）；轉彎處由圓盤補滿外側。

**材質選擇**：比對套件中 20 種貼圖後，`StonesSmooth`（圓潤的鵝卵石）的形狀最接近參考圖的石板路；`Mediterranean01` 顏色較接近但石塊扁平細碎，像砌牆石。原貼圖偏灰綠，因此以 Base Color 調暖。套件原本的材質使用內建管線的 Standard (Specular setup) shader，在 URP 下會顯示為洋紅色，所以沒有直接使用，也沒有修改套件內的檔案（套件附的 URP `.unitypackage` 未匯入）。

### 可調整參數

| 物件／元件 | 參數 | 用途 |
| --- | --- | --- |
| `Road_Network` → `RoadNetwork` | `roads[].points` | 道路中線頂點（本地 XZ）。中間點自動補圓角；兩端平頭。 |
| 同上 | `roads[].width` | 路寬（目前 10，`InnerLink` 為 9）。 |
| 同上 | `textureTileSize` | 貼圖重複一次的距離，目前 4（暫定值；數值越大石塊越大）。 |
| 同上 | `joinSegments` | 轉角圓盤的邊數，目前 24。 |
| `Road_Network` Transform | Position Y | 路面高度，目前 0.1（與原方塊道路頂面相同）。 |
| `Env_RoadCobblestone` | Base Color、Smoothness、Normal 強度 | 路面色調與光澤（暫定值）。 |

### 遊戲呈現

- 路面為暖褐色鵝卵石，所有路口與轉角都連成一片，沒有缺口、突出的直角或閃爍；俯視小地圖中也能看到石紋。
- 閘門前的 Y 字路口：西斜路以圓角轉進閘門道路，東斜路直接接上閘門道路。
- 道路接到東、西外牆的兩端是平頭，不會穿出牆外。
- 敵人路線、路徑點、路線箭頭都沒有修改，箭頭仍浮在路面上方。

### 限制與待改善事項

- ~~路口內側仍是直角，沒有內側倒角~~（2026-11-28 已處理，見「街區地面材質、防區只顯示邊界、道路圓滑」）。道路仍以少數直線段加轉角圓弧表示，不是參考圖中的大弧度彎道。
- 路面只有頂面，沒有路緣石或側面；道路與地面的 0.1 高低差在一般視角看不出來。
- 平面投影 UV 使貼圖方向固定（不隨道路方向旋轉），鵝卵石沒有方向性，所以看不出差異；若改用有方向的石板貼圖需要另外處理。
- 場景沒有烘焙光照與反射探針，環境反射為黑色，路面的高光表現比套件預覽暗；顏色與光澤為暫定值，需由美術確認。
- `Blockout_Road` 材質已無物件使用，仍保留。
- 在使用者開啟中的編輯器內，Inspector 修改道路頂點後即時重建**尚未驗證**。
- `YughuesFreePavementsMaterials` 仍是未提交的新資料夾（含兩個 `.unitypackage`，約 200 MB 的 TGA 貼圖），本次沒有修改它；是否加入版本控制由使用者決定。

### 驗證方式

使用者沒有開啟 Unity 編輯器，直接在專案上以 Unity 2022.3.62f3 批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 場景修改 | 以暫時的 Editor 腳本（已刪除）建立材質、刪除六段道路、建立 `Road_Network` 並存檔。修改前的場景另存一份在暫存資料夾作為備份。 |
| EditMode：`RoadMeshBuilderTests`（新增 4 項） | 通過：直線路是一個朝上的矩形（平頭）；轉角補圓盤且覆蓋外側轉角、不超出半寬；所有頂點 UV 等於平面投影、法線朝上；無效輸入不附加資料。 |
| PlayMode：`Scene_HasFollowCameraMinimapAndSpawnSmoke`（擴充） | 通過：`Roads` 底下只剩 `Road_Network`，含 4 條道路，網格頂點數大於 16，材質為 `Env_RoadCobblestone`。 |
| 截圖檢查 | 以暫時的截圖工具（已刪除）輸出全圖俯視、五個路口特寫與兩張斜視圖，修改前後對照：Y 字路口由斷開變為相連，各路口沒有缺口或突出直角，兩端與外牆齊平，鵝卵石貼圖正確顯示（不是洋紅色）。 |
| 實際遊玩時近距離觀看路面、在 Inspector 調整道路資料 | **尚未驗證** |

---

## 出生點灰霧放大

- 紀錄日期：2026-11-26（晚）
- 狀態：**已完成**。

### 功能目的

依使用者要求，敵方出生點（`Spawn_SouthWest/SpawnSmoke`）的灰霧大小提升為 2 倍、密度提升 1 倍。

### 使用技術

內建 `ParticleSystem`（沿用既有設定與 `Fx_Smoke` 材質）。**沒有新增外部套件，沒有修改程式碼。**

### 實作方式

「大小 ×2」解讀為整團煙霧等比例放大：範圍、粒子尺寸與移動速度一起乘 2，煙霧形狀不變。等比例放大後，單位面積上的粒子覆蓋層數不變；「密度 ×2」再把每秒生成數加倍，覆蓋層數變為 2 倍。

| 參數 | 修改前 | 修改後 |
| --- | --- | --- |
| Shape（Circle）Radius | 9 | 18 |
| Start Size | 5～10 | 10～20 |
| Start Speed | 0.4～1.4 | 0.8～2.8 |
| Velocity over Lifetime（World） | X、Z：−0.4～0.4；Y：0.3～0.9 | X、Z：−0.8～0.8；Y：0.6～1.8 |
| Emission Rate over Time | 22 | 44 |
| Max Particles | 300 | 600 |

壽命（4～7 秒）、顏色、透明度、Size／Color over Lifetime 與預熱都沒有修改。以暫時的 Editor 腳本（已刪除）修改後存入場景。

### 遊戲呈現

左下角出生點的灰霧範圍直徑由約 18 變為約 36，且明顯較濃；敵人從更大片的霧中走出。路線箭頭在霧中仍可看見。

### 限制與待改善事項

- 出生點在地圖角落，半徑 18 的霧有相當大一部分飄到西牆外與擋土牆南側的下層上方。
- 同時存在的粒子約 240 個（44 × 平均壽命 5.5 秒），每個粒子更大，半透明重疊（overdraw）比修改前高；WebGL 或低階顯示卡上的效能**尚未驗證**。
- 若「密度」原意是指透明度而不是粒子數量，需要再調整 Start Color 的 Alpha。

### 驗證方式

| 項目 | 結果 |
| --- | --- |
| PlayMode：`Scene_HasFollowCameraMinimapAndSpawnSmoke`（更新） | 通過：半徑 18、尺寸 10～20、每秒 44 個、上限 600，開場預熱後粒子數大於 40。 |
| 截圖檢查 | 以暫時的 PlayMode 截圖測試（已刪除）在進入場景 10 幀後從斜上方與正上方截圖：出生點被大片濃灰霧覆蓋。 |
| 實際遊玩中的觀感與效能 | **尚未驗證** |

---

## 關卡結束慢動作

- 紀錄日期：2026-11-26（晚）
- 狀態：**已完成**。

### 功能目的

取代原本「勝利或失敗時停用玩家操作並釋放游標」的做法：結束的瞬間把遊戲時間放慢為 0.25 倍，玩家仍可操作，滑鼠視角的轉動速度也跟著變慢。

### 使用技術

- `Time.timeScale`。**沒有新增外部套件。**
- 移動、攻擊冷卻、敵人、粒子等原本就以 `Time.deltaTime`／`Time.time` 計算，自動跟著變慢。
- 滑鼠視角：`Input.GetAxis("Mouse X/Y")`（2026-11-27 起改由 `GameInput.Look` 讀取）是每幀的滑鼠位移，與時間無關，因此在 `PrototypeCameraFollow` 乘上 `Time.timeScale`。
- `Rigidbody.interpolation`：閘門碎片開啟插值，讓慢動作中的碎片平滑移動。

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Assets/Scripts/Gameplay/GameFlow/GateDefenseFlow.cs` | 移除 `EndPlayerControl()` 與 `player` 欄位；勝利（`Ended`）與失敗（`Defeat`）時改呼叫 `ApplyEndSlowMotion()`，把 `Time.timeScale` 設為 `endTimeScale`（預設 0.25）。`OnDestroy` 時若曾放慢則還原為 1，避免影響下一個場景。 |
| `Assets/Scripts/Presentation/PrototypeCameraFollow.cs` | 滑鼠靈敏度乘上 `Time.timeScale`。 |
| `Assets/Scripts/Presentation/GateShatterOnDestroyed.cs` | 碎片剛體設為 `RigidbodyInterpolation.Interpolate`。 |

- **物理步長（`Time.fixedDeltaTime`）刻意不縮小**：第一版把步長同比例縮為 0.005，結果閘門碎片的物理結果改變（碎片平均位置往北（關外）偏約 1.2，`Level1_MinionsClimbToGateBreakItAndThenEverythingStops` 的「碎片往南推」檢查失敗）；恢復原步長後連續兩次通過。因此保留原步長 0.02（慢動作中約每 0.08 秒真實時間一步），改以剛體插值維持畫面平滑。
- 結束後 `cameraFollow` 維持啟用，游標保持鎖定；HUD 照常顯示勝敗訊息。（2026-11-27 修改：判定後 2 秒真實時間出現結算面板，此時才關閉滑鼠視角、釋放游標並停用玩家操作；HUD 不再顯示勝敗訊息，見「遊戲流程：初始畫面、選關與結算面板」。）

### 可調整參數

| 物件／元件 | 參數 | 用途 |
| --- | --- | --- |
| `GateDefenseFlow` | `endTimeScale` | 勝敗瞬間套用的時間倍率，預設 0.25（範圍 0.05～1；1 表示不放慢）。 |

### 遊戲呈現

- 閘門被打破或最後一個敵人被清除的瞬間，整個遊戲變成 0.25 倍速：玩家移動、跳躍、攻擊、敵人、塔、閘門碎片與煙霧都變慢，轉動滑鼠時視角也以 1/4 的速度轉動。
- 畫面中央照常顯示「失敗」或「勝利」訊息；玩家仍可在慢動作中移動與攻擊。
- 失敗時敵人仍維持停止；勝利後場上已沒有敵人。

### 限制與待改善事項

- 慢動作會一直持續到離開場景。2026-11-27 起可從結算面板「再次挑戰」或「確認」離開場景，`OnDestroy` 會把時間倍率還原為 1。
- 結束後玩家仍可攻擊、升級塔（升級會花費能量），這些操作不會改變已判定的勝敗結果。
- 失敗後塔仍會攻擊停住的敵人；排程已停止，擊殺後不會轉為勝利。
- 慢動作期間物理步長仍是 0.02 遊戲秒；除了閘門碎片外，若之後加入其他剛體，需要一併開啟插值。
- 滑鼠靈敏度在任何時候都乘上 `Time.timeScale`，所以測試中加速到 20 倍時視角也會轉得較快（實際遊戲中平常為 1，不受影響）。
- 實際用滑鼠轉動視角的速度變化**尚未驗證**（批次模式沒有滑鼠輸入）。

### 驗證方式

| 項目 | 結果 |
| --- | --- |
| PlayMode：`Level1EndSlowMotionPlayModeTests.Victory_SlowsGameTimeAndKeepsPlayerControl`（新增） | 通過：以 20 倍速並直接擊殺所有生成的敵人，勝利瞬間 `Time.timeScale` 為 0.25、`fixedDeltaTime` 不變、`player.InputEnabled` 與 `cameraFollow.GameplayActive` 仍為 true；之後 30 幀遊戲時間前進量小於真實時間的 0.3 倍。 |
| PlayMode：`Level1_MinionsClimbToGateBreakItAndThenEverythingStops`（擴充） | 通過：失敗瞬間 `Time.timeScale` 為 0.25，玩家操作與滑鼠視角維持啟用，碎片皆開啟插值；之後恢復加速檢查碎片落點，結果與修改前相同。 |
| 滑鼠視角轉速、實際遊玩觀感 | **尚未驗證** |

---

## 本輪測試總結（2026-11-26 晚）

| 項目 | 結果 |
| --- | --- |
| EditMode 測試 | **28 項全數通過**（新增 7 項：`RoadMeshBuilderTests` 4 項、`LevelScheduleLoaderEditModeTests` 3 項）。 |
| PlayMode 測試 | **10 項中 8 項通過**（新增 3 項，皆通過）。失敗的 2 項與前幾節相同：`Towers_AimFireRivetsKillEnemiesAndGrantEnergy`、`Upgrade_PlayerNearTowerUpgradesEachPartWithEnergy`，原因是 `FixedTowerProfile.asset` 的攻擊力為 20，但測試寫死 10，與本次修改無關。 |
| 暫時檔案 | 截圖工具、場景修改腳本、WebGL 編譯檢查腳本與截圖測試都已刪除（含 `.meta`）。 |

---

## 遊戲流程：初始畫面、選關與結算面板

- 紀錄日期：2026-11-27（分支 `add_game_flow`）
- 狀態：**已完成**（最小可用流程）。第 2、3 關格子**尚未實作**（按鈕停用，不執行任何動作）。

### 功能目的

把原本只有 `Level_1` 的原型串成完整流程：初始畫面（開始／離開）→ 選關（三個關卡格子，第 1 關進入 `Level_1`）→ 遊玩 → 結算面板（勝利或失敗、再次挑戰、確認回選關）。

### 使用技術

- uGUI（`com.unity.ugui` 1.0.0，專案原本就有的內建套件）：`Canvas`（Screen Space Overlay）、`CanvasScaler`（Scale With Screen Size，參考解析度 1920 × 1080、寬高各半）、`Button`、`Image`、`Text`、`Horizontal/VerticalLayoutGroup`、`EventSystem` + `StandaloneInputModule`（專案使用舊版 Input Manager）。
- 文字使用內建字型 `LegacyRuntime.ttf`，未使用 TextMeshPro（與既有場景一致，避免匯入 TMP Essentials）。按鈕與面板使用內建 UI Sprite（`UISprite`、`Background`）。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- `SceneManager.LoadScene`（依場景名稱）、`Application.CanStreamedLevelBeLoaded` 檢查場景是否已加入 Build Settings。
- `WaitForSecondsRealtime`：結算面板延遲以真實時間計算，不受結束慢動作（`Time.timeScale` = 0.25）影響。
- `CyberWizard.Runtime` 組件新增對 `UnityEngine.UI` 的參考；`CyberWizard.PlayModeTests` 也加入 `UnityEngine.UI`。**沒有新增外部套件。**

### 實作方式

**新增場景**（Build Settings 順序：0 `MainMenu`、1 `LevelSelect`、2 `Level_1`）

| 場景 | 內容 |
| --- | --- |
| `Assets/Scenes/MainMenu.unity` | `Main Camera`（純色背景）、`EventSystem`、`Main Menu Canvas`：標題「CyberWizard TD」，畫面中央下方垂直排列「開始」「離開」兩個按鈕；`MainMenuController` 掛在 Canvas 上。 |
| `Assets/Scenes/LevelSelect.unity` | `Main Camera`、`EventSystem`、`Level Select Canvas`：畫面中央的 `Level Select Panel`（標題「選擇關卡」與三個並排的關卡格子按鈕）；`LevelSelectController` 掛在 Canvas 上。 |

**`Level_1` 新增物件**：`EventSystem`，以及 `Result Canvas`（sortingOrder 100，掛 `LevelResultPanel`）。其下的 `Result Panel`（全螢幕半透明黑底，場景中預設停用）內含 `Window`：標題 `Title`、說明 `Detail`、按鈕列「再次挑戰」「確認」。既有物件沒有修改。

場景與 UI 物件以一次性的編輯器腳本在批次模式中建立，之後腳本已刪除；之後直接在場景中編輯即可。

**新增腳本**

| 檔案 | 責任 |
| --- | --- |
| `Assets/Scripts/Infrastructure/SceneLoading.cs` | 靜態工具。`TryLoad(sceneName)`：名稱空白或未加入 Build Settings 時記錄錯誤並回傳 false，否則以 Single 模式載入。`TryReloadActive()`：以目前場景**名稱**重新載入（以編輯器 API 依路徑開啟的場景 `buildIndex` 為 -1，所以不用 index）。 |
| `Assets/Scripts/Presentation/Menus/MainMenuController.cs` | 在 `OnEnable` 綁定按鈕：「開始」→ `TryLoad(levelSelectSceneName)`；「離開」→ `Application.Quit()`（編輯器中改為停止 Play Mode）。 |
| `Assets/Scripts/Presentation/Menus/LevelSelectController.cs` | 保存 `LevelEntry[]`（按鈕 + 場景名稱）。場景名稱空白的格子設為 `interactable = false` 且不綁定任何動作；有名稱的格子按下後載入該場景。 |
| `Assets/Scripts/Presentation/LevelResultPanel.cs` | 訂閱 `GateDefenseFlow.PhaseChanged`。進入 `Ended`（勝利）或 `Defeat`（失敗）後，等待 `showDelaySeconds` 真實秒數，再設定標題文字與顏色、說明文字（失敗時使用 `GateDefenseFlow.FailureReason`），呼叫 `PrototypeCameraFollow.SetGameplayActive(false)`（關閉滑鼠視角、釋放游標）、把 `PrototypePlayerController.InputEnabled` 設為 false，最後啟用面板。「再次挑戰」→ `TryReloadActive()`；「確認」→ `TryLoad(levelSelectSceneName)`。必要參考缺少時記錄錯誤並停用自身。 |

**修改既有腳本**

| 檔案 | 修改前 → 修改後 |
| --- | --- |
| `Assets/Scripts/Presentation/GateDefenseHud.cs` | 修改前：畫面中央以 IMGUI 顯示「勝利／失敗」橫幅。修改後：勝敗改由結算面板顯示（IMGUI 永遠畫在 uGUI 之上，保留會與面板重疊）；只保留「關卡無法開始」的錯誤訊息。 |

時間倍率：離開 `Level_1` 時 `GateDefenseFlow.OnDestroy` 既有的還原邏輯會把 `Time.timeScale` 設回 1，選單與重新載入的關卡都以正常速度執行（已由測試確認）。

### 可調整參數

| 物件／元件 | 參數 | 用途 |
| --- | --- | --- |
| `MainMenu` / `MainMenuController` | `levelSelectSceneName` | 「開始」載入的場景，預設 `LevelSelect`。 |
| `LevelSelect` / `LevelSelectController` | `levels[i].button`、`levels[i].sceneName` | 每個關卡格子對應的場景；目前第 1 格為 `Level_1`，第 2、3 格留空（尚未開放）。新增關卡時填入場景名稱並加入 Build Settings 即可。 |
| `Level_1` / `LevelResultPanel` | `showDelaySeconds` | 勝敗判定後到出現面板的真實秒數，**暫定值 2**。 |
| `Level_1` / `LevelResultPanel` | `levelSelectSceneName` | 「確認」載入的場景，預設 `LevelSelect`。 |
| `Level_1` / `LevelResultPanel` | `victoryTitle`、`defeatTitle`、`victoryDetail`、`victoryColor`、`defeatColor` | 面板文字與標題顏色（預設「勝利」綠色、「失敗」紅色，沿用原 HUD 的顏色）。 |

### 遊戲呈現

- 啟動後看到深色背景、黃銅色標題「CyberWizard TD」，畫面中央下方由上到下為「開始」「離開」。
- 「開始」進入選關畫面：中央面板顯示「選擇關卡」與三個方框「第 1 關 鏽巷」「第 2 關 尚未開放」「第 3 關 尚未開放」；第 2、3 關為灰色停用狀態，點擊沒有反應。
- 點「第 1 關」進入 `Level_1`，遊玩方式與之前相同。
- 閘門被打破或清除所有波次後，先播放 0.25 倍速慢動作約 2 秒（真實時間），期間仍可操作；接著畫面變暗並出現結算視窗，標題「勝利」（綠）或「失敗」（紅），下方說明「所有波次已清除」或「黃銅閘門已被打破」。此時游標被釋放、視角與玩家操作停止。
- 「再次挑戰」重新載入 `Level_1`；「確認」回到選關畫面。

### 限制與待改善事項

- ~~選關畫面沒有「返回初始畫面」按鈕；遊玩中沒有暫停選單~~：2026-11-27 已補上，見下一節「選關返回按鈕與遊玩中暫停面板」。
- 第 2、3 關沒有場景，格子只是停用的佔位按鈕。
- 沒有關卡解鎖或進度存檔；第 1 關永遠開放。
- 場景切換為同步 `LoadScene`，沒有讀取畫面或轉場效果；`Level_1` 載入時間較長時畫面會短暫停住。
- 選單畫面為基本色塊與內建字型，尚未有美術設計；中文字形依賴作業系統字型後援（與既有 `TextMesh` 標籤相同），在非 Windows 平台的顯示**尚未驗證**。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）
- ~~結算面板出現後 HUD（左上角狀態）仍會顯示~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）；`Level_1` 若從編輯器直接開啟遊玩，「確認」仍會前往 `LevelSelect`。
- 慢動作延遲期間（約 2 秒）玩家仍可攻擊或升級塔，與先前的設計相同。
- ~~「離開」在建置版本中呼叫 `Application.Quit()`，WebGL 平台上此呼叫沒有作用。~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）：WebGL 建置版本隱藏「離開」按鈕。
- 實際以滑鼠點擊按鈕、鍵盤導覽與不同解析度下的版面**尚未驗證**（批次模式無法實際操作與檢視畫面）。

### 驗證方式

| 項目 | 結果 |
| --- | --- |
| 編譯（Unity 2022.3.62f3 批次模式） | 通過，沒有編譯錯誤。 |
| PlayMode：`GameFlowPlayModeTests.MainMenu_StartButtonLoadsLevelSelect`（新增） | 通過：「開始」在「離開」上方；觸發「開始」後使用中場景變為 `LevelSelect`。 |
| PlayMode：`GameFlowPlayModeTests.LevelSelect_FirstSlotLoadsLevel1AndOtherSlotsAreLocked`（新增） | 通過：共 3 個格子，第 2、3 格不可互動；觸發第 1 格後載入 `Level_1`，流程進入 `Wave`。 |
| PlayMode：`GameFlowPlayModeTests.Level1_VictoryShowsResultPanelAndConfirmReturnsToLevelSelect`（新增） | 通過：以 20 倍速擊殺所有敵人後判定勝利，判定瞬間面板尚未出現；延遲後面板顯示「勝利」，滑鼠視角關閉、游標為 `None`、玩家操作停用；觸發「確認」後回到 `LevelSelect`，`Time.timeScale` 為 1。 |
| PlayMode：`GameFlowPlayModeTests.Level1_DefeatShowsResultPanelAndRetryReloadsLevel`（新增） | 通過：直接打破閘門後面板顯示「失敗」並釋放操作；觸發「再次挑戰」後重新載入 `Level_1`（舊流程物件已銷毀、新流程為 `Wave`、面板隱藏、`Time.timeScale` 為 1）。第一次執行時失敗（原本用 `buildIndex` 重新載入，編輯器依路徑載入的場景為 -1），改為依名稱載入後通過。 |
| 既有測試 | EditMode **28 項全數通過**；PlayMode 既有 10 項中 8 項通過，失敗的 2 項（`Towers_AimFireRivetsKillEnemiesAndGrantEnergy`、`Upgrade_PlayerNearTowerUpgradesEachPartWithEnergy`）與上一輪相同，原因是測試寫死攻擊力 10，與本次修改無關。`Victory_SlowsGameTimeAndKeepsPlayerControl` 仍通過（面板延遲出現，判定瞬間玩家操作仍啟用）。 |
| 滑鼠實際點擊、畫面版面、建置版本的「離開」 | **尚未驗證** |

註：測試按鈕以 `Button.onClick.Invoke()` 觸發，未模擬滑鼠點擊與 `EventSystem` 射線檢測。

---

## 選關返回按鈕與遊玩中暫停面板

- 紀錄日期：2026-11-27（分支 `add_game_flow`）
- 狀態：**已完成**。

### 功能目的

- 選關畫面左上角加入箭頭按鈕，讓玩家回到初始畫面。
- 遊玩中按 Esc 暫停遊戲並顯示暫停面板，可「繼續」「重新開始」「中離」。

### 使用技術

- uGUI（與上一節相同）；返回按鈕的箭頭是內建字型的「←」字元（U+2190），不是圖片。
- `Time.timeScale = 0` 暫停；uGUI 的 `EventSystem` 與按鈕顏色過渡使用不受時間倍率影響的時間，暫停中仍可操作。
- 舊版 Input Manager：`Input.GetKeyDown(KeyCode.Escape)`。
- 沿用既有但未使用過的 `GamePhase.Paused`。**沒有新增外部套件。**

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Assets/Scripts/Gameplay/GameFlow/GateDefenseFlow.cs` | 新增 `TryPause()`：只在 `Wave` 時有效，記錄目前 `Time.timeScale` 後設為 0，進入 `Paused`。新增 `Resume()`：只在 `Paused` 時有效，還原暫停前的時間倍率並回到 `Wave`。`OnDestroy` 的還原條件從「只有結束慢動作」擴充為「結束慢動作或暫停中」，所以從暫停面板重新開始或中離時時間倍率會回到 1。 |
| `Assets/Scripts/Presentation/LevelPausePanel.cs`（新增） | 每幀檢查 `toggleKey`（預設 Esc），呼叫 `TogglePause()`：`Paused` 時恢復，否則嘗試 `flow.TryPause()`，成功才顯示面板並停用操作（`PrototypeCameraFollow.SetGameplayActive(false)` 釋放游標、`PrototypePlayerController.InputEnabled = false`）。「繼續」→ `flow.Resume()`，隱藏面板並恢復操作；「重新開始」→ `SceneLoading.TryReloadActive()`；「中離」→ `SceneLoading.TryLoad(quitSceneName)`。必要參考缺少時記錄錯誤並停用自身。 |
| `Assets/Scripts/Presentation/Menus/LevelSelectController.cs` | 新增 `backButton` 與 `mainMenuSceneName`（預設 `MainMenu`），按下載入初始畫面。 |
| `Assets/Scripts/Presentation/GateDefenseHud.cs` | 「下一波倒數」在 `Paused` 時也顯示（修改前只在 `Wave` 顯示，暫停時會消失）。 |

**場景修改**（用一次性編輯器腳本建立，腳本已刪除）

- `LevelSelect.unity`：`Level Select Canvas` 底下新增 `Back Button`（錨點左上角，距邊緣 40，120 × 100，文字「←」）。
- `Level_1.unity`：新增 `Pause Canvas`（sortingOrder 90，低於結算面板的 100），掛 `LevelPausePanel`；其下的 `Pause Panel`（全螢幕半透明黑底，預設停用）內含 `Window`：標題「暫停」與垂直排列的「繼續」「重新開始」「中離」。

### 可調整參數

| 物件／元件 | 參數 | 用途 |
| --- | --- | --- |
| `LevelSelect` / `LevelSelectController` | `mainMenuSceneName` | 返回按鈕載入的場景，預設 `MainMenu`。 |
| `Level_1` / `LevelPausePanel` | `toggleKey` | 切換暫停的按鍵，預設 `Escape`。 |
| `Level_1` / `LevelPausePanel` | `quitSceneName` | 「中離」載入的場景，**暫定 `LevelSelect`**（與結算面板「確認」相同）；若要回到初始畫面改為 `MainMenu`。 |

### 遊戲呈現

- 選關畫面左上角有「←」按鈕，按下回到初始畫面。
- 遊玩中按 Esc：遊戲完全靜止（敵人、塔、波次倒數、粒子都停住），畫面變暗並出現「暫停」視窗，游標被釋放。
- 「繼續」或再按一次 Esc：面板關閉，游標重新鎖定，以暫停前的速度繼續。
- 「重新開始」：重新載入 `Level_1`。「中離」：回到選關畫面。
- 已分出勝負（包含結束慢動作的 2 秒與結算面板）後按 Esc 不會有反應。

### 限制與待改善事項

- 暫停只在 `Wave` 狀態有效；`Ready`（目前 `startOnPlay` 開啟，會立刻進入 `Wave`）與 `Starting`（WebGL 讀取波次資料中）時按 Esc 不會暫停。
- 暫停中若閘門被打破或最後一個敵人死亡，`GateDefenseFlow` 只在 `Wave` 時處理這些事件，結果會被忽略。目前 `timeScale` 為 0 時敵人、塔與投射物都不會移動，實際上不會發生，但之後若加入不受時間倍率影響的傷害來源需要處理。
- 在 Unity 編輯器的 Game 視窗中，按 Esc 本身也會讓編輯器釋放游標；繼續後若游標沒有重新鎖定，需點一下 Game 視窗（建置版本不受影響）。
- ~~「中離」沒有確認對話框，按下立即離開~~（2026-11-28 已處理，見「待辦清理：測試修正、視覺與流程改善」）。關卡進度不保留。
- 暫停面板沒有設定選項（音量、靈敏度等）。
- 實際按 Esc、滑鼠點擊按鈕、版面與「←」字元的顯示**尚未驗證**（批次模式無法實際操作與檢視畫面；測試直接呼叫 `TogglePause()` 與 `onClick.Invoke()`）。

### 驗證方式

| 項目 | 結果 |
| --- | --- |
| 編譯（Unity 2022.3.62f3 批次模式） | 通過。 |
| PlayMode：`LevelSelect_BackButtonAtTopLeftReturnsToMainMenu`（新增） | 通過：返回按鈕錨定在左上角；觸發後回到 `MainMenu`。 |
| PlayMode：`Level1_PauseFreezesTimeAndResumeRestoresControl`（新增） | 通過：暫停後 `Paused`、`timeScale` 為 0、面板顯示、滑鼠視角關閉、游標 `None`、玩家操作停用，10 幀內 `WaveDirector.ElapsedTime` 沒有前進；「繼續」後回到 `Wave`、`timeScale` 為 1、面板隱藏、視角與操作恢復；再呼叫兩次 `TogglePause()` 可暫停與恢復。第一次執行時另外檢查繼續後游標為 `Locked` 而失敗：批次模式沒有取得焦點的視窗，Unity 不會鎖定游標，因此移除這項檢查，只檢查 `GameplayActive`。 |
| PlayMode：`Level1_PauseRestartReloadsLevelAtNormalSpeed`（新增） | 通過：暫停中「重新開始」後重新載入 `Level_1`，新流程為 `Wave`、暫停面板隱藏、`timeScale` 為 1。 |
| PlayMode：`Level1_PauseQuitReturnsToLevelSelectAtNormalSpeed`（新增） | 通過：暫停中「中離」後回到 `LevelSelect`，`timeScale` 為 1。 |
| PlayMode：`Level1_DefeatShowsResultPanelAndRetryReloadsLevel`（擴充） | 通過：失敗後呼叫 `TogglePause()` 不會進入暫停，也不會顯示暫停面板。 |
| 全部測試 | EditMode **28 項全數通過**。PlayMode 共 18 項：`GameFlowPlayModeTests` 8 項全數通過（修正游標檢查後單獨重跑）；其餘 10 項中 8 項通過，失敗的 2 項是之前就已失敗的 `Towers_AimFireRivetsKillEnemiesAndGrantEnergy`、`Upgrade_PlayerNearTowerUpgradesEachPartWithEnergy`（測試寫死攻擊力 10），與本次修改無關。 |
| 實際按鍵與滑鼠操作、畫面版面 | **尚未驗證** |

---

## 待辦清理：測試修正、視覺與流程改善

- 紀錄日期：2026-11-28
- 狀態：**已完成**（17 項）；在使用者編輯器中的實際觀感與操作**尚未驗證**。
- 需求來源：從「尚未完成項目」中列出 20 項可直接處理的工作，使用者確認執行其中 17 項（不做：射程圈跨平台邊緣補點、紅色射程圈 Bloom、塔被摧毀的外觀變化）。
- 沒有新增任何外部套件。

### 功能目的

讓測試全部通過，修正合併時遺失的結算事件，並處理已知的視覺與流程限制，讓後續修改有可靠的驗證基準。

### 實作方式

**測試與程式碼狀態**

| 項目 | 修改 |
| --- | --- |
| 結算面板不出現（錯誤修正） | `GateDefenseFlow.ChangePhase()` 在 commit `cfabbd5`（2026-11-27）中遺失 `PhaseChanged?.Invoke(phase)`，`LevelResultPanel` 收不到勝敗事件，勝利或失敗後面板永遠不顯示。已補回。`Level1_Victory…`、`Level1_Defeat…` 兩項 PlayMode 測試因此恢復通過。 |
| 塔數值測試 | `Towers_AimFire…` 與 `Upgrade_PlayerNearTower…` 原本寫死攻擊力 10、攻速 1、射程 24 等值。改為以 `tower.Profile`（`FixedTowerProfile` 資產）的 `GetDamage`／`GetShotsPerSecond`／`GetAttackRange`／`GetMaxHealth`／`TryGetUpgradeCost` 計算期望值；砲塔升級改為迴圈升到 `GetMaxLevel`。之後調整資產數值時不必改測試。EditMode 的數值表測試使用程式預設值，未修改。 |
| `GamePhase.cs` | 工作區中有一處未提交的修改（新增 `GamePhase.Paused`），HEAD 的 `GateDefenseFlow`、`GateDefenseHud`、`LevelPausePanel` 都用到它，沒有它 HEAD 無法編譯。本次沒有修改此檔，只確認它與其他程式一起可以編譯；**尚未提交**。 |
| 文件 | `Ref/後續開發指南.md`：開頭加上註記（VerticalSlice、Builder、UI Toolkit HUD 已刪除，路徑已搬到 `Assets/`），仍存在的路徑改為 `Assets/Scripts`、`Assets/Tests`，已刪除的檔案標示「已刪除」，測試數量改為參照本報告。企劃內容未修改。`Assets/README.md` 已不寫測試數量，不需修改。 |

**射程圈與碎片**

| 項目 | 修改 |
| --- | --- |
| 射程圈被防區染藍 | 防區填色在平台頂面 +0.2，`GroundRangeIndicator.lift` 原本也是 0.2，兩者同高，半透明填色會疊在環帶上。`lift` 改為 0.3，環帶高於填色，深度測試會擋下填色。環帶仍蓋在路線箭頭（+0.12）之上，與修改前相同。 |
| 碎片不作為投影地面 | `GateShatterOnDestroyed` 破碎完成後，在碎片父物件加上 `RangeIndicatorIgnored`。 |
| 碎片清除（新增 `ShatterFragmentCleanup`） | 由 `GateShatterOnDestroyed` 掛在碎片父物件上。每幀檢查碎片重心：低於「閘門高度 − `fragmentKillDepth`」立即移除；經過 `fragmentLifetime` 遊戲秒後，所有碎片在 `fragmentShrinkDuration` 內縮小到 0，再移除父物件。計時使用 `Time.deltaTime`，會跟著結束慢動作放慢。 |

**路線箭頭**

| 項目 | 修改 |
| --- | --- |
| 頭尾淡入淡出 | `ChevronStrip.Settings.FadeDistance`：箭頭中心離折線起點或終點小於此距離時，依比例縮小（`FadeScale`），比例 0 時不產生網格。配合流動動畫，新箭頭從起點逐漸放大，到終點逐漸縮小消失。箭頭材質是 URP Unlit，不讀頂點色，無法逐箭頭調透明度，所以以縮放代替。 |
| 隨坡度傾斜 | `ChevronStrip.Settings.FollowSlope`：箭頭的前後方向改用線段的 3D 方向，左右方向維持水平。路線點之間是直線內插，所以傾斜角度是路線點連線的坡度。 |
| 預設值 | 兩個設定在 `ChevronStrip.Settings.Default` 中關閉（既有測試行為不變）；`WavePathPreview` 新增 Inspector 欄位 `followSlope`（預設開）與 `fadeDistance`（預設 3.5）。 |

**升級提示**

- 新增 `Assets/Shaders/WorldOverlay.shader`（`CyberWizard/WorldOverlay`）：`ZTest Always`、`ZWrite Off`、`Queue = Overlay`、Alpha 混合；顏色為 `_BaseColor` × `_MainTex` 的 Alpha × 頂點色（`_UseVertexColor` 開啟時）。
- `Materials/Level1Fx/Fx_PromptBackground.mat` 改用此 Shader（`_BaseColor` 不變），`m_CustomRenderQueue` 改為 -1（使用 Shader 的 Overlay 佇列）。
- `TowerUpgradePrompt` 在執行時以背景材質的 Shader 建立文字材質：貼上 `LegacyRuntime` 字型貼圖、開啟頂點色（rich text 顏色）、佇列比背景高 1。動態字型重建貼圖時（`Font.textureRebuilt`）重新指定。背景材質不是此 Shader 時記錄警告並沿用字型預設材質。（2026-11-28 更新：已改用專案自帶的中文字型 `GameFont`，見「WebGL 中文字消失修復」一節。）

**防區**

- `DefenseZone.ContainsPoint(Vector3)`：把世界座標轉為防區本地座標，只比較 XZ，以射線交點計數法判斷（`PolygonContains`，凹多邊形與順時針／逆時針皆可）。剛好在邊上的點結果不保證。
- `DefenseZone.SetBoundaryPoint(int, Vector2)`：修改單一頂點並重建填色與外框。
- 新增 `Assets/Editor/DefenseZoneEditor.cs`（新的 `CyberWizard.Editor` 組件，只在編輯器中）：選取防區時，Scene View 每個頂點顯示可拖曳的球形控制點（`Handles.Slider2D`，限制在防區本地水平面）與頂點編號，支援 Undo。新增或刪除頂點仍在 Inspector 操作。

**遊戲流程與 UI**

| 項目 | 修改 |
| --- | --- |
| 結算時隱藏 HUD | `GateDefenseHud` 新增可選欄位 `resultPanel` 與 `IsVisible`；結算面板顯示時 `OnGUI` 不繪製任何內容（準星、狀態欄、提示）。`Level_1` 場景已連上 `Result Canvas` 上的 `LevelResultPanel`。 |
| WebGL 隱藏「離開」 | `MainMenuController.QuitSupported`：`Application.platform` 為 `WebGLPlayer` 時為 false，`Awake` 中隱藏「離開」按鈕。 |
| 中離確認 | `LevelPausePanel`：按「中離」時先顯示確認視窗。確認視窗在第一次需要時，於執行時複製暫停視窗（`panelRoot` 底下包含「中離」按鈕的子物件，即 `Window`），標題改為確認訊息、刪除「重新開始」，「繼續」與「中離」改為「取消」與「確定中離」，外觀與暫停視窗相同。確認視窗開啟時按 Esc 或「取消」回到暫停視窗（仍在暫停中）；「確定中離」才載入選關。找不到對應結構時記錄警告並直接中離。 |

### 可調整參數

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `GroundRangeIndicator.lift` | 0.3（原 0.2） | 環帶高於投影點的距離；需高於防區填色（+0.2）。2026-11-28 起防區預設不顯示填色，此值保留。 |
| `GateShatterOnDestroyed.fragmentLifetime` | 10 遊戲秒（暫定） | 碎片保留時間。 |
| `GateShatterOnDestroyed.fragmentShrinkDuration` | 1.5 遊戲秒（暫定） | 縮小到消失的時間。 |
| `GateShatterOnDestroyed.fragmentKillDepth` | 30（暫定） | 低於閘門此距離即視為掉出地圖；下層地面約 −15。 |
| `WavePathPreview.followSlope` | 開 | 箭頭隨坡度傾斜。 |
| `WavePathPreview.fadeDistance` | 3.5（暫定，等於箭頭間距） | 頭尾縮放距離；0 表示不縮放。 |
| `LevelPausePanel.confirmBeforeQuit` | 開 | 中離前是否確認。 |
| `LevelPausePanel.confirmMessage`／`confirmQuitLabel`／`cancelQuitLabel` | 「確定要中離嗎？目前關卡進度不會保留。」／「確定中離」／「取消」 | 確認視窗文字。 |
| `GateDefenseHud.resultPanel` | 場景中的 `LevelResultPanel` | 結算時隱藏 HUD；未設定時 HUD 永遠顯示。 |

### 遊戲呈現

- 勝利或失敗約 2 秒後出現結算面板（修正前不會出現），同時左上角狀態欄與準星消失。
- 防區內的射程圈為純白，不再偏藍。
- 路線箭頭在出生點附近從小逐漸放大，到閘門前逐漸縮小；在斜坡上跟著坡度傾斜（2° 坡度下肉眼不明顯）。
- 塔的升級提示即使被建築或塔擋住也會顯示在最上層。
- 閘門碎片噴散約 10 遊戲秒（慢動作下約 40 秒真實時間）後縮小消失；掉出地圖的碎片立即移除。實際上結算面板出現後玩家通常會離開場景，碎片清除多半看不到。
- 暫停中按「中離」先出現確認視窗。
- WebGL 版本的初始畫面沒有「離開」按鈕。
- 編輯器中選取防區時，可直接在 Scene View 拖曳邊界頂點。

### 限制與待改善事項

- 升級提示永遠在最上層，被擋住時也看得到，所以玩家可能看到牆後塔的提示（目前提示只在玩家靠近且視角指向塔時出現）。小地圖攝影機也會畫出此提示（若其 Culling Mask 包含提示所在圖層，**尚未驗證**）。
- `WorldOverlay` Shader 只在編輯器（Windows）驗證過；WebGL 建置後的顯示**尚未驗證**。
- 箭頭頭尾是縮放而非透明度變化。
- 「中離」確認視窗依賴暫停面板的結構（按鈕在 `panelRoot` 的同一個子物件下）；修改暫停面板結構時需確認仍能找到按鈕。
- WebGL 隱藏「離開」後，初始畫面只剩「開始」按鈕；若「開始」原本與「離開」並排或有版面配置，位置不會自動調整（**尚未驗證**實際版面）。
- 防區查詢只比較水平位置；尚未把塔與防區建立資料關聯。
- 防區頂點的新增與刪除仍需在 Inspector 操作。
- 碎片清除的數值為暫定值。
- `GamePhase.cs` 的必要修改尚未提交。

### 驗證方式

Unity 編輯器開著，所以把 `Assets`、`Packages`、`ProjectSettings` 複製到暫存資料夾，在副本上以 Unity 2022.3.62f3 批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告（含新的 `CyberWizard.Editor` 組件）。 |
| EditMode 測試 | **31 項全數通過**。新增 3 項：`DefenseZone_ContainsPointUsesLocalHorizontalPolygon`、`ChevronStrip_FadeShrinksArrowsNearBothEnds`、`ChevronStrip_FollowSlopeTiltsArrowsAlongSegment`。 |
| PlayMode 測試 | **20 項全數通過**，原本失敗的 4 項都已通過。新增 `FragmentCleanup_RemovesFragmentsBelowKillHeightAndShrinksTheRest`；擴充：勝敗後 HUD 隱藏、「離開」按鈕在編輯器中顯示、中離確認／取消／Esc 取消／確定中離、每座塔在同編號防區內且閘門不在任何防區內、碎片有 `RangeIndicatorIgnored` 與清除元件且最後被移除。 |
| 截圖：射程圈顏色 | 俯視 5 號塔，防區內 14 個環帶取樣點中 13 點為純白 (1, 1, 1)，1 點為 (0.94, 0.98, 1)，可能落在「防區 5」文字上；修改前的截圖為淡藍色。 |
| 截圖：升級提示 | 在攝影機與提示之間放一個大方塊，提示（背景、白字、紅色花費）仍完整顯示在方塊上方。 |
| 截圖：路線箭頭 | 出生點附近的第一個箭頭明顯較小，之後逐漸放大到原尺寸。 |
| Scene View 拖曳防區頂點、Undo | **尚未驗證**（批次模式無法操作 Scene View）。 |
| WebGL 建置後的「離開」按鈕隱藏與 Overlay Shader | **尚未驗證**。 |
| 實際遊玩觀感（箭頭傾斜、碎片消失、確認視窗版面） | **尚未驗證** |

---

## 街區地面材質、防區只顯示邊界、道路圓滑

> 2026-11-29 更新：防區外框線已依使用者要求移除，防區在遊戲中不再顯示（見「任務目標指引線與外框、小地圖縮小、按住空白鍵連續跳躍、移除防區外框」一節）。本節關於邊界線的內容是當時的紀錄。

- 紀錄日期：2026-11-28
- 狀態：**已完成**；在使用者編輯器中的實際觀感**尚未驗證**。
- 需求來源：參考概念圖 `Ref/第一關地圖.png`，把街區地面換成相符的材質；防區不需要整片藍色覆蓋與文字，只顯示邊界；詢問道路能否圓滑處理。
- 實作時的假設（未另外詢問）：
  - 「街區地面」指上層地面 `Ground_Upper` 與三座防區平台 `Terrace_05/07/09`。上城區（下層）`LowerDistrict_Ground` 沒有更換。
  - 只刪除「防區 N」文字；塔上的「N號塔」標籤保留。
  - 道路圓滑只修改道路外觀網格，不移動道路資料、敵人路徑點或 NavMesh；參考圖中的道路配置與目前場景不同，沒有重新配置道路。
- 使用的素材：專案中已有的 `YughuesFreePavementsMaterials`（`T_YFPM_SmoothSquare` 的 diffuse／normal／specular）。**沒有新增任何外部套件。**

### 功能目的

讓灰盒地面接近概念圖中深色、骯髒的工業石板質感；減少防區標示對畫面的遮擋；讓道路轉角與路口不再是尖角。

### 使用技術

- URP Lit（Specular 工作流程）材質，貼圖以平面投影 UV 鋪設。
- 網格：`PolygonPrism` 產生頂面平面投影 UV、側壁沿周長展開的 UV 與切線。
- 道路：中線轉折點以相切圓弧取代（fillet）；路口內角以「與兩條道路邊緣都相切的圓弧」補上扇形面片，並沿被接道路的實際邊緣補縫隙。

### 實作方式

| 檔案 | 修改 |
| --- | --- |
| `Materials/Level1Environment/Env_DistrictPavement.mat`（新增） | 以 `Env_RoadCobblestone.mat` 為範本（URP Lit、Specular 工作流程），換成 `T_YFPM_SmoothSquare` 的 diffuse、normal、specular 貼圖；Base Color (0.46, 0.5, 0.58) 調暗並偏冷色；Smoothness 0.35。 |
| `Scripts/Gameplay/Level/PolygonPrism.cs` | 新增多載 `TryBuild(outline, depth, textureTileSize, vertices, normals, uvs, tangents, triangles)`：頂面 UV = 本地 XZ ÷ 貼圖尺寸；側壁 U 沿周長累計、V 為高度，轉角處貼圖連續；切線使副切線指向 V 方向。原本的多載不變（不產生 UV）。 |
| `Scripts/Gameplay/Level/TerracePlatform.cs` | 新增 `textureTileSize`（預設 6），重建網格時寫入 UV 與切線。 |
| `Scripts/Gameplay/Level/DefenseZone.cs` | 新增 `showFill`（預設關閉）。關閉時停用填色的 `MeshRenderer`，只顯示外框 `LineRenderer`；填色網格仍會產生。 |
| `Scripts/Gameplay/Level/RoadMeshBuilder.cs` | 新增 `FilletPolyline`：每個中間轉折點換成與前後兩段相切的圓弧，切點離轉折點不超過前後段長度一半（必要時半徑自動縮小），圓弧每 `arcStepDegrees` 取一點。新增 `AppendJunctionFillets`：道路端點離另一條路中線 0.5 以內時視為接在該路上，兩側各補一個凹圓角。（1）沿這條路的邊緣找出離開被接道路的角點；（2）以「角點 → 被接道路實際邊緣」的弦方向迭代 4 次，讓圓弧終點落在被接道路的實際邊緣上（被接道路在該處是彎的時，切線會偏離邊緣）；（3）以角點為中心的扇形面片覆蓋圓角，並沿被接道路的實際邊緣補上弦與邊緣之間的縫隙。圓角受兩條路在該方向的剩餘長度限制。原本的 `AppendPolyline` 不變。 |
| `Scripts/Gameplay/Level/RoadNetwork.cs` | 新增 `cornerRadius`（20）、`junctionRadius`（8）、`arcStepDegrees`（6）。重建時先把每條路的中線圓滑化，再用圓滑後的中線建立路面與路口圓角。 |
| `Scenes/Level_1.unity` | `Ground_Upper` 與 `Terrace_05/07/09` 的材質由 `Blockout_Ground`／`Blockout_Terrace` 改為 `Env_DistrictPavement`。刪除 `DefenseZone_05/07/09` 底下的 `Label`（TextMesh「防區 N」）物件。 |

### 可調整參數

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `TerracePlatform.textureTileSize` | 6（暫定） | 地面石板貼圖重複一次的距離。 |
| `Env_DistrictPavement` Base Color／Smoothness | (0.46, 0.5, 0.58)／0.35（暫定） | 地面色調與光澤。 |
| `DefenseZone.showFill` | 關 | 是否顯示整片半透明填色。 |
| `RoadNetwork.cornerRadius` | 20（暫定） | 轉角圓弧的中線半徑；需大於半路寬（5）內側邊緣才是圓弧。0 表示不圓滑。 |
| `RoadNetwork.junctionRadius` | 8（暫定） | 路口內角的圓角半徑；0 表示不補。 |
| `RoadNetwork.arcStepDegrees` | 6 | 圓弧取點間隔；越小越圓滑、頂點越多。 |

### 遊戲呈現

- 街區地面與防區平台是深灰藍色、帶污漬的方形石板，平台側壁也貼上相同石板。
- 防區只剩亮藍色邊界線，沒有整片藍色與「防區 N」文字。
- 道路在閘門前的 Y 字路口、兩條內側連接路的兩端、東側會合處都有圓滑的喇叭口；閘門前主路的轉彎由折角改為圓弧。

### 限制與待改善事項

- 地圖中的道路配置與概念圖不同（概念圖是環繞中央街區的大弧度道路），本次只做圓滑化，沒有重新配置。
- 西南角主路接到南側道路的地方，離南側道路的起點（西牆）只有約 7.6，圓角受剩餘長度限制而較小，加上出生點灰霧遮擋，外觀接近斜切。
- 圓角只處理「端點接在另一條路上」的路口；兩條路十字交叉（中線互相穿過）的情況不會補圓角（目前沒有這種路口）。
- 只修改外觀網格：敵人沿原本的路徑點與 NavMesh 移動，轉角時可能稍微走在圓弧外側的地面上。
- 地面材質與其他灰盒物件（牆、建築方塊）風格仍不一致；色調、亮度與貼圖尺寸為暫定值。
- 上城區（下層）地面沒有更換。
- `Blockout_Ground.mat`、`Blockout_Terrace.mat`、`Blockout_ZoneFill.mat` 在場景中已沒有被顯示（`Blockout_ZoneFill` 仍掛在防區上但不顯示），仍保留。

### 驗證方式

Unity 編輯器開著，所以把 `Assets`、`Packages`、`ProjectSettings` 複製到暫存資料夾，在副本上以 Unity 2022.3.62f3 批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **34 項全數通過**。新增：`Fillet_ReplacesCornerWithTangentArcAndKeepsEnds`、`JunctionFillet_RoundsBothInnerCornersOfTJunction`、`TryBuild_WithUv_ProjectsTopAndUnrollsSidesAlongPerimeter`；`DefenseZone_ContainsPoint…` 加上「預設不顯示填色」檢查。 |
| PlayMode 測試 | **21 項全數通過**。新增 `Scene_DistrictGroundUsesPavementZonesShowOnlyOutlineAndRoadsAreRounded`：4 個街區平台使用 `Env_DistrictPavement` 且網格有 UV；3 個防區停用填色、外框啟用、沒有 TextMesh；道路網格頂點數大於 200。 |
| 既有測試配合使用者的修改 | 使用者在 commit `9a9e777` 把 `GroundRangeIndicator.DefaultSampleCount` 改為 50、`DefaultWidth` 改為 0.05，但測試仍寫死 25 與 2。`GroundRangeIndicator_BuildsClosedUpwardRing` 與 `RangeIndicators_…` 改為引用這兩個常數。 |
| 截圖檢查 | 全圖俯視、各路口特寫、防區 5 斜角與玩家視角：地面為灰藍石板；防區只有邊界；閘門前 Y 字路口內角為連續圓弧（修正前曾出現細長縫隙與小凸起，已修正）；東側會合處與內側連接路兩端都有圓角。 |
| 第一次選錯貼圖 | 第一次套用的是 `StonesFlat`（黃綠苔蘚石塊，對照表索引數錯一格），截圖發現後改為 `SmoothSquare`。 |
| 在使用者編輯器中重新載入場景後的狀態、Inspector 調整道路參數後的即時重建 | **尚未驗證** |

---

## 第一關 v3 配置預覽場景（Level_1_v3_Layout）

- 紀錄日期：2026-11-28
- 狀態：**部分完成**。只完成供使用者檢查的靜態配置；敵人波次、路線、遊戲流程與 HUD **尚未實作**。`Level_1` 沒有修改。
- 需求來源：使用者提供 `Ref/level_1_map_v3.png`（預計更新的地圖概念），要求先開新場景把物件擺出來檢查。
- 使用者確認的事項：
  - 地圖寬 256，高依圖片比例（約 157）。
  - 敵人出生點：西側下方入口、東側入口（只放標記，不設定波次）。
  - 全部平坦，沒有上下層與傾斜。
  - 左右防區外側的黑色粗線是「防區與一般街區的分界」，線外是普通街區，不屬於防區。
- 實作時的假設（未另外詢問）：
  - 圖例沿用 v2：白色圓圈是防禦塔、橘色圓圈是鍋爐。
  - 閘門前路口的小白點是玩家起點。
  - 上方兩塊深灰區中殘留的細藍線、白線，以及零星小點，視為舊圖殘跡，沒有擺放物件。
  - 圖片外框與北牆之間的深色帶（北牆外側）不在可遊玩範圍；閘門位於北牆中央往北凹的凹口內。
  - 防區與塔暫時以位置命名（West／Center／East，防區編號 1／2／3），正式編號未定。

### 功能目的

在正式改版 `Level_1` 之前，先把 v3 的牆、閘門、道路、防區、塔、鍋爐與出生點擺在一個獨立場景中，讓使用者確認比例與位置。

### 使用技術

- 一次性的 Editor 組裝腳本（只在專案副本中以批次模式執行，**沒有加入專案**），以 `SerializedObject` 設定既有元件的資料欄位，存成新場景。
- 既有元件：`TerracePlatform`（地面）、`RoadNetwork`（道路與圓滑）、`DefenseZone`（防區邊界）。
- 座標由參考圖量取：純 Python 解碼 PNG、依顏色分類像素（道路米色、防區淡藍、牆紫色、閘門黃色、白色、橘色），再逐列逐欄掃描色塊邊界。外牆中心線 x 8.5～1466.5 px 對應 -128～128，比例約 0.1756 單位／像素；量測誤差約 1～2 px（0.2～0.4 單位）。
- **沒有新增任何外部套件。**

### 實作方式

**場景內容（`Assets/Scenes/Level_1_v3_Layout.unity`）**

| 物件 | 內容 |
| --- | --- |
| `Ground` | 256 × 157.1 的平面（`TerracePlatform`，深度 1，`Env_DistrictPavement`，有 `MeshCollider`）。 |
| `Walls` | 外牆矩形；北牆在圖中 y≈69（世界 z≈68.1），中央 x 672.5～859.5 px（約 32.8 單位寬）往北凹到外牆；牆厚 2、高 6（沿用 Level_1）。 |
| `Gate_Brass` | 弧形閘門：圓心 (766, 117.2) px、半徑 103.2 px（約 18.1 單位），往北凸，以 10 段黃銅方塊組成（高 8、厚 1.5），兩端各一根柱（2.5 × 10）。只有外觀，沒有 `BaseCore`、破碎效果或碰撞以外的功能。 |
| `Roads/Road_Network` | 11 條道路，見下表；路網預設轉角半徑 6、路口圓角 4（各路多半有自己的設定）。 |
| `DefenseZones` | `DefenseZone_West`、`DefenseZone_East` 為矩形；`DefenseZone_Center` 為正圓（64 點，半徑約 20.9），貼齊中央圓環內緣。只顯示邊界線。（2026-11-28 修改，見修改紀錄） |
| `Towers` | `Tower_West`、`Tower_East`、`Tower_Center`：與 Level_1 相同尺寸的基座、塔身、砲管（只有外觀，沒有戰鬥元件），砲管朝向閘門前路口。 |
| `Boilers/Boiler_01` | 中央防區內，與 Level_1 相同外觀（直徑 8）。圖中的橘色圓直徑約 10.4 單位，目前沿用 8。 |
| `Markers` | `PlayerStart`（藍色膠囊，面向南）、`EnemySpawn_West`、`EnemySpawn_East`（紅色圓盤，放在牆內側）。都沒有碰撞。 |
| `Main Camera` | 俯視正交攝影機（size 84），可直接在 Game 視窗看到全圖。 |
| `Directional Light` | 方向與 Level_1 相同；環境光為 Level_1 的 Flat 色。 |

**道路（像素座標 → 世界座標，寬度為世界單位）**

| 名稱 | 寬 | 說明 |
| --- | --- | --- |
| `Gate_Main` | 16.9 | 閘門凹口往南到東西橫路；路口圓角 17，形成大喇叭口。 |
| `Cross_EastWest` | 6.1 | 東西橫路，x 258～1368 px。 |
| `Ring_Link` | 9 | 東西橫路中央往南接到圓環頂端；兩端路口圓角 6。 |
| `Center_Ring` | 9 | 正圓環：圓心 (765, 640) px，中線半徑 144.4 px（約 25.4 單位），96 段，首尾相接於最西點。 |
| `South_Stem` | 13 | 圓環最南點往南到南牆（止於牆邊）；路口圓角 6。 |
| `West_Column` | 3.5 | 橫路西端往南，直角轉往東接到西側入口道路。 |
| `West_Upper` | 3.2 | 從西牆內側往東、往北再往東接到 `West_Column`，直角轉角。止於牆邊（不是入口）。 |
| `West_Lower_Entrance` | 2.4 | 西側入口：從西牆往東、往北，再於 y 700 px 水平接到圓環，直角轉角。 |
| `East_Entrance` | 6.5 | 東側入口：從東牆往西。 |
| `East_Column` | 3.4 | 橫路東端往南接到東側入口道路。 |
| `East_Lower` | 2.6 | 從東側入口道路往南，再於 y 769.5 px 水平往西接到圓環，直角轉角。 |

**程式修改**

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Gameplay/Level/RoadNetwork.cs` | `RoadPath` 新增 `squareCorners`（直角轉角，見修改紀錄）、`cornerRadius`、`junctionRadius`（預設 -1 表示沿用路網設定；0 表示不圓滑或不補圓角）。Level_1 既有的道路資料沒有這兩個欄位，載入後為 -1，外觀不變。 |
| `Scripts/Gameplay/Level/RoadMeshBuilder.cs` | `AppendJunctionFillets` 新增多載：每條路各自指定路口圓角半徑。原本的單一半徑版本改為呼叫此多載。 |
| `Tests/EditMode/RoadMeshBuilderTests.cs` | `JunctionFillet_…` 增加每條路各自半徑的檢查：圓角由「接上去的那條路」決定，支路為 0 時不補。 |

### 可調整參數

場景中的配置資料都可在 Inspector 直接修改：`Road_Network` 的每條道路（中線點、寬度、`cornerRadius`、`junctionRadius`）、各 `DefenseZone` 的邊界頂點（可在 Scene View 拖曳）、`Ground` 的邊界、塔、鍋爐與標記的位置。

### 遊戲呈現

- 開啟 `Level_1_v3_Layout` 後，Game 視窗是全圖俯視：灰藍色石板地面、外牆與北側凹口、弧形黃銅閘門、鵝卵石道路、三個防區邊界、三座塔、中央鍋爐、玩家起點與兩個敵人出生點。
- 這個場景**不能遊玩**：沒有玩家控制、敵人、波次、HUD，也沒有加入 Build Settings。

### 限制與待改善事項

- **與草圖的差異（依使用者要求拉直與改圓）：** 中央改為正圓防區與同心圓環；左右防區為矩形；小路為直角轉角；東側小路改走防區下方接到圓環。主幹道接東西橫路的大喇叭口保留。
- **止於牆邊的道路：** `West_Upper` 與 `South_Stem` 在草圖中通到牆邊，但牆上沒有開口，目前視為止於牆邊。
- **出生點與牆：** 出生點標記放在牆內側，外牆沒有開口。
- **沒有建築：** 草圖中街區沒有畫出建築，場景中沒有擺放建築。
- **組裝腳本不在專案中：** 依專案規範（關卡座標不寫死在程式中），組裝腳本只在副本中執行過，沒有加入專案。之後調整請直接修改場景；若要重新產生，腳本暫存於本機暫存資料夾，可能已被清除。

### 驗證方式

Unity 編輯器開著，所以在專案副本上以 Unity 2022.3.62f3 批次模式組裝場景與測試，再把場景檔（含 `.meta`）複製回專案。暫時的截圖測試與組裝腳本只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 組裝 | 成功，Console 沒有錯誤；防區邊界都能三角化（沒有「邊界自交」警告）。 |
| 場景參考 | 場景中的 3 種腳本（`TerracePlatform`、`RoadNetwork`、`DefenseZone`）與 15 種材質的 GUID 都能在專案中找到。 |
| EditMode 測試 | **34 項全數通過**。 |
| PlayMode 測試 | **21 項全數通過**（Level_1 的道路與場景檢查不受新欄位影響）。 |
| 截圖檢查 | 全圖俯視與 v3 草圖並排比對：牆、凹口與弧形閘門、主幹道喇叭口、東西橫路、中央環路、南端支路、兩側小路、三個防區、三座塔、鍋爐與出生點的位置都與草圖一致。特寫確認閘門、環路南端、西側與東側小路的轉角與路口圓滑；西側上方小路接口原本鼓起一塊，已把該路的圓角半徑調小。 |
| 在使用者編輯器中開啟場景的狀態 | **尚未驗證** |

### 修改紀錄

**2026-11-28　道路、防區與街區拉直；中央改為正圓防區與圓環**

- 需求：讓道路、防區、街區的形狀筆直一些；小徑用直道拼成轉角；中間防區改成正圓形，周圍道路改為圓弧。
- 修改前：防區照草圖描邊（不規則多邊形、水滴形）；中央環路由 13 個點圓滑而成；小路轉角有圓角或斜切；東側小路往北繞進環路右側，與東防區左下角重疊。
- 修改後：
  - 左右防區改為矩形：西 x 425～574 px、東 x 942～1068 px，上緣都在 y 447 px（東西橫路下緣），下緣分別為 729、755 px。
  - 中央防區改為正圓：圓心 (765, 640) px、半徑 118.8 px（約 20.9 單位），同時容納鍋爐與中央塔，且不碰到東西兩座塔。圓心 x 對齊閘門主幹道。
  - 中央道路改為同心圓環 `Center_Ring`（寬 9，內緣即圓形防區邊界）。以 `Ring_Link` 從東西橫路接到圓環頂端，`South_Stem` 從圓環最南點往南。
  - 小路（`West_Column`、`West_Upper`、`West_Lower_Entrance`、`East_Entrance`、`East_Column`、`East_Lower`）全部改為直角轉角，路口不補圓角。`West_Column` 的斜切改為直角。
  - `East_Lower` 改為沿 y 769.5 px 往西直接接到圓環，避開東防區。
  - 街區是道路之間的地面，隨道路與防區拉直而變成直角形狀；沒有另外的街區物件。
  - 塔、鍋爐、閘門、牆與出生點位置不變。
- 程式修改：
  - `RoadPath.squareCorners`：中間轉折點改為直角（斜接）轉角，每段延伸「半寬 × tan(轉角 / 2)」到兩條外緣的交點，不補圓盤；轉角大於 90° 時延伸量上限為兩倍半寬。對應 `RoadMeshBuilder.AppendPolyline` 的新多載（`squareJoins`）。
  - `RoadMeshBuilder` 判斷「接在哪條路上」時，略過剛好落在對方端點上的情況（兩條路首尾相接不是 T／Y 字路口）。這是為了讓 `Ring_Link` 正確辨識接在東西橫路上，而不是接在終點相同的 `Gate_Main` 上。Level_1 的路口都接在對方中段，不受影響。
  - 新增 EditMode 測試 `SquareJoins_MakeSharpRightAngleCornerWithoutDisc`：直角轉角只有兩個矩形、外角是尖角、內角外側與端點外不被覆蓋。
- 驗證（專案副本、批次模式；暫時的截圖測試與組裝腳本只存在於副本中）：
  - EditMode **35 項全數通過**，PlayMode **21 項全數通過**。
  - 組裝時沒有錯誤或「邊界自交」警告。
  - 俯視總覽（與草圖同比例）與圓環、西側特寫：圓環沒有可見接縫，圓形防區貼齊圓環內緣；小路轉角內外都是方角；東側小路不再穿過東防區。
  - 在使用者編輯器中開啟場景的狀態：**尚未驗證**。若編輯器已開啟此場景，會提示從磁碟重新載入。

---

## 防區改號與敵人目標改為 3 號鍋爐（Level_1）

- 紀錄日期：2026-11-28
- 狀態：**已完成**；實際遊玩觀感**尚未驗證**。
- 需求來源：使用者要求回到 Level_1：
  - 防區由左到右改為 7、9、5，並同步修改相關物件名稱。
  - 敵人的目標不再是黃銅閘門，改為中間的 3 號鍋爐：敵人沿各自路線走到鍋爐北方後攻擊。
  - 鍋爐被摧毀時播放破碎（分裂）效果，並判定失敗。
- **舊章節編號對照：** 本日之前的章節中，防區、平台與塔的編號都是舊編號。舊 5 號（左）= 新 7 號，舊 7 號（中）= 新 9 號，舊 9 號（右）= 新 5 號。舊章節內容沒有逐一改寫。
- 實作時的假設（未另外詢問）：
  - 「相關物件」包含防區、平台與塔：塔的編號跟著所在防區改，塔上的「N號塔」標籤同步修改。
  - 鍋爐血量沿用閘門的 100（**暫定值**）。
  - 黃銅閘門保留為不可通行的場景物件，不再受攻擊，也不再有破碎效果。
  - 「中間 3 號鍋爐」指地圖中央的 `Boiler_03`。它位在中間平台北緣，**在 9 號防區邊界外**（防區北緣 z≈59.7，鍋爐 z≈71.5）。
- **沒有新增任何外部套件。**

### 實作方式

**防區改號（`Scenes/Level_1.unity`）**

| 原名稱 | 新名稱 | 位置 |
| --- | --- | --- |
| `DefenseZone_05`、`Terrace_05`、`Tower_05`（5號塔） | `DefenseZone_07`、`Terrace_07`、`Tower_07`（7號塔） | 左 |
| `DefenseZone_07`、`Terrace_07`、`Tower_07`（7號塔） | `DefenseZone_09`、`Terrace_09`、`Tower_09`（9號塔） | 中 |
| `DefenseZone_09`、`Terrace_09`、`Tower_09`（9號塔） | `DefenseZone_05`、`Terrace_05`、`Tower_05`（5號塔） | 右 |

`DefenseZone.zoneNumber`、`FixedTower.towerNumber` 與標籤 TextMesh 一起修改。升級提示與 HUD 的塔號由 `TowerNumber` 讀取，自動跟著改變。

**敵人目標改為 3 號鍋爐**

| 項目 | 修改 |
| --- | --- |
| 防守目標 | 原本閘門上的 `Gate_Core`（`BaseCore`，血量 100）移到 `Boiler_03` 底下，改名 `Boiler_Core`，位在鍋爐頂端（本地 y 6.6）。流程、生成器、HUD、破碎元件原本都參照這個元件，所以參照不變。敵人的發射物飛向此點，血條在其上方。 |
| 敵人路線 | `Path_Upper` 的 `WP_02` 與 `Path_Right` 的 `WP_03`（原本都在閘門前 (10, 109.9)）移到鍋爐北方 (14.4, 2.9, 78)，距鍋爐中心 6.5、在鍋爐外側。敵人先沿原本的路線走到 Y 字路口，再往南走到這一點，停下後持續攻擊（`siege`）。`EnemySpawner.destination` 參照的就是 `Path_Upper/WP_02`，跟著改變。 |
| 破碎效果 | `Gate_Door` 上的 Rigidbody（Kinematic）、OpenFracture `Fracture`（24 塊）與破碎元件移到 `Boiler_03/Body`。切面材質由 `Blockout_Brass` 改為 `Blockout_Boiler`；爆炸中心改為本體中心正下方 3（原本在門的北側下方）。`Gate_Door` 只剩外觀與碰撞。 |
| 破碎元件改名 | `GateShatterOnDestroyed` 改名為 `ShatterOnDestroyed`（保留 `.meta`，GUID 不變），欄位 `gate` 改為 `target`（`FormerlySerializedAs`）。 |
| 失敗流程 | `GateDefenseFlow`：欄位 `gate` 改為 `defenseTarget`，`hideWhenGateDestroyed` 改為 `hideWhenTargetDestroyed`（都保留舊欄位名稱的相容）。新增 `defeatReason`，場景中設為「3號鍋爐已被摧毀」，取代寫死的「黃銅閘門已被打破」。隱藏清單由 `Gate_Barrier` 改為鍋爐頂蓋 `Cap`（本體由 OpenFracture 自行停用）。類別名稱 `GateDefenseFlow` 沒有改。 |
| HUD | `GateDefenseHud`：欄位 `gate` 改為 `defenseTarget`，新增 `targetLabel`（場景中為「3號鍋爐」），狀態欄顯示「3號鍋爐血量：x/100」。 |
| 波次資料 | `level1_rust_alley.json` 的說明改為「進攻中間的 3 號鍋爐」，波次內容不變。 |

### 可調整參數

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `Boiler_Core` 的 `BaseCore.maxHealth` | 100（暫定，沿用閘門） | 鍋爐血量。 |
| `Path_Upper/WP_02`、`Path_Right/WP_03` 位置 | (14.4, 2.9, 78) | 敵人攻擊鍋爐的站位。 |
| `Boiler_03/Body` 的 `Fracture` → Fragment Count | 24 | 碎片數量。 |
| `ShatterOnDestroyed.explosionOffset／explosionStrength／explosionRadius／upwardsModifier` | (0, -3, 0)／7／25／1.5（暫定） | 碎片噴散方向與力道。 |
| `GateDefenseFlow.defeatReason`、`GateDefenseHud.targetLabel` | 「3號鍋爐已被摧毀」、「3號鍋爐」 | 結算面板失敗原因、HUD 名稱。 |

### 遊戲呈現

- 防區、塔與標籤由左到右為 7、9、5。
- 敵人從左下角出發，沿兩條路線到閘門前的 Y 字路口，再往南走到 3 號鍋爐北側停下並發射攻擊。
- 鍋爐頂端有血條，HUD 顯示「3號鍋爐血量」。
- 鍋爐被摧毀時：本體裂成碎片噴散，頂蓋消失；遊戲時間放慢為 0.25 倍，約 2 秒後出現結算面板，失敗原因為「3號鍋爐已被摧毀」。碎片約 10 遊戲秒後縮小消失。
- 黃銅閘門維持原樣，不可通行、不會被攻擊。
- 無人防守時，鍋爐在第二波期間約 90～97 秒被摧毀（批次測試記錄，加速 20 倍執行）。

### 限制與待改善事項

- 所有敵人都停在同一個點（鍋爐北方），會疊在一起；與先前停在閘門前的行為相同。
- 敵人從 Y 字路口離開道路、橫越平台北側的空地走到鍋爐，這段沒有道路與路線箭頭以外的提示。
- 鍋爐位在 9 號防區邊界外；若希望鍋爐在防區內，需要調整防區邊界或鍋爐位置。
- 爆炸力道沿用閘門的數值，截圖中破碎初期碎片噴散不明顯；觀感**尚未驗證**，可調整 `explosionStrength`。
- `GateDefenseFlow`、`GateDefenseHud` 的類別名稱仍有 Gate 字樣，沒有改名以免影響範圍擴大。
- 舊章節中的防區、塔號為舊編號（見上方對照），沒有逐一改寫。

### 驗證方式

Unity 編輯器開著，所以把 `Assets`、`Packages`、`ProjectSettings` 複製到暫存資料夾，在副本上以批次模式執行；暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **35 項全數通過**。 |
| PlayMode 測試 | **21 項全數通過**。 |
| 主要 PlayMode 測試改寫 | `Level1_MinionsClimbToGateBreakItAndThenEverythingStops` 改為 `Level1_MinionsReachBoilerNorthDestroyItAndThenEverythingStops`，確認以下各點：防守目標是 `Boiler_03` 底下的 `Boiler_Core`；閘門沒有破碎元件；兩條路線終點相同且在鍋爐北方外側；時限內鍋爐被摧毀並判定失敗，失敗原因為「3號鍋爐已被摧毀」；鍋爐本體停用、頂蓋隱藏，閘門與護欄不受影響；碎片數量、物理設定與清除行為；60 幀後碎片比破碎當下更往四周散開；有敵人停在鍋爐北方。 |
| 其他測試修改 | 升級測試改用 7 號塔（原 5 號塔，同一座塔）。玩家出生點改以閘門位置判斷（距離 30 以內）。新增「防區由左到右為 7、9、5、名稱與編號一致」「鍋爐位於左右防區之間」的檢查；閘門不在防區內改用 `Gate_Door` 的位置。 |
| 截圖檢查 | 暫時測試在鍋爐血量低於 60% 時，從北方斜視截圖：敵人站在鍋爐北側。鍋爐被摧毀後：本體出現裂片、頂蓋消失。 |
| 實際遊玩中的攻擊與破碎觀感、結算面板文字 | **尚未驗證**（結算面板文字由既有 PlayMode 測試間接涵蓋） |

---

## 第一關機制：蒸汽排氣孔、巨獸、封印廢塔、鉚釘彈藥、灰化、天亮

> 2026-11-29 更新：9 號塔初始彈藥改為 15（劇情需求），塔的血量條下方新增米黃色彈藥條（見「9 號塔初始彈藥 15、塔的彈藥條、數值條不受光照影響」一節）。

- 紀錄日期：2026-11-28
- 狀態：**已完成**；實際遊玩手感**尚未驗證**。
- 需求來源：使用者依《前三章》差異清單確認的項目：
  1. 蒸汽完全無法通過；部分管線需要玩家手動開啟（靠近＋指向＋按 R）。
  2. 巨獸：血量 1000、速度同小兵、鉚釘減傷 10%，玩家攻擊不受影響。
  3. 巨獸在蒸汽中：受到鉚釘傷害 +20%，玩家攻擊不受影響。
  6. 塔要修復才能用：靠近＋指向＋按住 R 持續 3 秒。
  7. 每座塔初始 50 發鉚釘；9 號防區右下角有鉚釘可撿，放入塔中用靠近＋指向＋按 T。
  8. 灰化地面（只有外觀）。
  9. 勝利時天亮。
  12. 南側下層不是上城，改名。
  - 第 4、5、10、11 項依使用者指示略過。
- 實作時的假設（未另外詢問）：
  - **排氣孔位置：** 共 4 個，都放在敵人路線的道路中線上（暫定）。2 個開場就在運作（A 路南段、C 路），2 個需手動開啟（B 路、A 路北段靠近閘門前路口）。
  - **排氣孔範圍：** 阻擋半徑 2.5，蒸汽影響半徑 4.5。敵人會從道路兩側繞過，所以巨獸經過時一定會進入影響範圍。
  - **手動排氣孔：** 只能開啟、不能關閉。
  - **巨獸的鉚釘倍率：** 「+20%」解讀為在蒸汽中受到鉚釘傷害的倍率是 1.2（取代平常的 0.9），而不是 0.9 × 1.2。
  - **巨獸波次：** 第三波，第 85 秒出現，走路徑一（與其他敵人相同，目標 3 號鍋爐）。沿用既有 Boss 的脈衝技能（每 5 秒對 5 單位內的玩家造成 8 傷害）。
  - **鉚釘撿取：**
    - 走到鉚釘堆 3 單位內自動撿取。
    - 身上最多 50 發，鉚釘堆總庫存 150 發（暫定）。
    - 按 T 一次放入身上全部鉚釘，塔沒有容量上限。
  - **修復：** 必須連續按住 R；放開、轉開視角或換一座塔都會讓進度歸零。封印中的塔不攻擊、不能升級，但射程圈照常顯示。
  - **巨獸外觀：** 軟化時外觀變淡，提示鉚釘這時打得動。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Infrastructure/GameInput.cs` | 新增 `InteractPressed`／`InteractHeld`（R）、`LoadAmmoPressed`（T）。 |
| `Gameplay/Player/PlayerAim.cs`（新增） | 「視角指向」共用工具：從攝影機沿準心 Raycast，略過觸發器、玩家與敵人，回傳最近的碰撞體。塔互動與蒸汽閥互動共用；原本塔互動內的同一段程式改為呼叫它。 |
| `Gameplay/Level/SteamVent.cs`（新增） | 排氣孔狀態：運作中時啟用 `NavMeshObstacle`（Carving），在 NavMesh 上挖洞，敵人完全無法通過並自動繞路。靜態 `IsInSteam(位置)` 查詢是否在任一運作中排氣孔的影響半徑內。`TryOpen()` 供玩家開啟。在 `Start` 貼到下方地面（地面碰撞在各自的 OnEnable 才產生）。 |
| `Presentation/SteamVentVisual.cs`（新增） | 地面格柵（方塊碰撞體供指向）、手動排氣孔的黃銅閥門手輪、白色蒸汽粒子柱（程式建立，使用 `Fx_Smoke` 材質）。 |
| `Gameplay/Level/SteamVentInteractor.cs`（新增） | 靠近（6 單位）並指向排氣孔時按 R 開啟；`CurrentVent` 供 HUD 顯示提示。 |
| `Gameplay/Combat/IRivetDamageReceiver.cs`（新增）、`RivetProjectile.cs` | 鉚釘命中時，目標若實作此介面就呼叫 `TakeRivetDamage`，否則照舊 `TakeDamage`。玩家攻擊走 `TakeDamage`，所以不受倍率影響。 |
| `Data/EnemyDefinition.cs` | 新增 `rivetDamageMultiplier`、`softenedBySteam`、`steamRivetDamageMultiplier` 與 `GetRivetDamageMultiplier(inSteam)`。 |
| `Gameplay/Enemies/EnemyAgent.cs` | 實作 `TakeRivetDamage`（乘上倍率）；`IsSoftened`＝會被軟化且在蒸汽中；軟化時以 `MaterialPropertyBlock` 調淡外觀。生成時掛上灰斑軌跡。 |
| `Data/Enemies/EnemyBoss.asset` | 血量 300 → 1000、速度 1.6 → 3（同小兵）、鉚釘倍率 0.9、蒸汽中 1.2。 |
| `StreamingAssets/Levels/level1_rust_alley.json` | 新增 `wave_03`：第 85 秒 1 隻 `enemy_boss`，路徑一。 |
| `Gameplay/Towers/FixedTowerCombat.cs` | 新增封印與彈藥：`startRepaired`（預設 false）、`repairDuration`（3）、`initialAmmo`（50）；`AdvanceRepair`／`CancelRepair`／`Repair`／`LoadAmmo`。未修復時不攻擊、`ApplyUpgrade` 失敗；每次發射扣 1 發，0 發時停火。 |
| `Presentation/TowerSealVisual.cs`（新增） | 塔身中段 6 圈黃黑相間的封條加黃銅封牌，修復後隱藏。材質為新增的 `Resources/PrototypePalette/SealTape*.mat`、`SealPlate.mat`。 |
| `Gameplay/Towers/TowerUpgradeInteractor.cs` | 按住 R 修復（`ContinueRepair`）、按 T 裝填（`TryLoadAmmo`），升級結果新增 `NotRepaired`。 |
| `Gameplay/Player/PlayerRivetCarrier.cs`（新增） | 玩家身上的鉚釘數量與容量（50）。 |
| `Gameplay/Resources/RivetPile.cs`、`Presentation/RivetPileVisual.cs`（新增） | 鉚釘堆：玩家進入 3 單位內自動撿取到容量上限；外觀為木箱加一疊鉚釘，數量依剩餘庫存比例顯示。 |
| `Presentation/GreyStainField.cs`、`GreyStainTrail.cs`（新增） | 敵人每走 2 單位，在腳下地面留下一個灰色圓斑，3 秒內由 0.6 擴大到 2～3.2 後停留。最多 300 個，用完重複使用最舊的。材質為新增的 `GreyStain.mat`（柔邊圓形、半透明，繪製順序在路線箭頭之前）。 |
| `Presentation/DawnTransition.cs`（新增） | 掛在平行光上；勝利（Ended）後 2 秒真實時間內，把光色、強度（0.8 → 1.6）、角度與環境光漸變為黎明。 |
| `Presentation/TowerUpgradePrompt.cs`、`GateDefenseHud.cs` | 提示面板顯示塔內鉚釘、身上鉚釘、封印與修復進度；HUD 顯示身上鉚釘、指向排氣孔時的「按 R 開啟蒸汽閥」，並更新操作說明。 |
| `Scenes/Level_1.unity` | 新增 `Level1_Systems/SteamVents`（4 個排氣孔）、`RivetPile_Zone09`（(64, 3.09, 18)，9 號防區東南角）。`Player` 加上 `PlayerRivetCarrier`，`Level1_Systems` 加上 `SteamVentInteractor`，平行光加上 `DawnTransition`。生成器加入巨獸定義，連上塔互動與 HUD 的新欄位。南側下層 `UpperCityDistrict` 改名為 `LowerAlleyDistrict`（下層廢巷），三面牆改為 `Wall_LowerAlley_*`，材質 `Blockout_UpperCityGround` 改名為 `Blockout_LowerAlleyGround`（GUID 不變）。 |

**配合使用者在編輯器中的場景修改**

使用者在編輯器中調整了 Level_1 並存檔：`Boiler_03` 移到 (21.5, 66.48)、`Tower_09` 移到 (5.3, 53)、刪除 `Gate_Barrier`。本次的場景修改都在這個版本上進行，沒有覆蓋這些變更。兩條路線的鍋爐攻擊點跟著移到鍋爐北方 (21.5, 2.9, 73)，距鍋爐中心 6.5。閘門破碎測試改為不檢查已刪除的 `Gate_Barrier`。

### 可調整參數（皆為暫定值）

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `SteamVent.startActive／playerCanOpen` | 見上 | 是否一開始運作、是否需玩家開啟。 |
| `SteamVent.blockRadius／effectRadius` | 2.5／4.5 | 敵人無法通過的半徑（NavMesh 實際挖洞再加上代理半徑 0.5）／視為在蒸汽中的半徑。 |
| `SteamVentInteractor.interactionRadius` | 6 | 開啟蒸汽閥的距離。 |
| `EnemyBoss`：`maxHealth／moveSpeed／rivetDamageMultiplier／steamRivetDamageMultiplier` | 1000／3／0.9／1.2 | 巨獸數值。 |
| `wave_03.startTime` | 85 秒 | 巨獸出現時間。 |
| `FixedTowerCombat.startRepaired／repairDuration／initialAmmo` | false／3 秒／50 | 封印、修復時間、初始鉚釘。 |
| `PlayerRivetCarrier.capacity` | 50 | 身上最多攜帶量。 |
| `RivetPile.stock／pickupRadius` | 150／3 | 鉚釘堆庫存與撿取距離。 |
| `DawnTransition.duration／dawnLightColor／dawnIntensity／dawnEulerAngles／dawnAmbientColor` | 2 秒／(1, 0.78, 0.58)／1.6／(18, -70, 0)／(0.58, 0.52, 0.5) | 天亮效果。 |

### 遊戲呈現

- 開場三座塔纏著黃黑封條，不會攻擊。玩家靠近並指向塔，按住 R 三秒修復後封條消失，塔開始自動攻擊。
- 塔每發射一次少一發鉚釘，打完就停火。玩家到 9 號防區東南角的鉚釘箱撿鉚釘（2026-12-17 起鉚釘箱在任務二開始時才出現），回到塔旁指向並按 T 裝填。提示面板與 HUD 顯示塔內與身上的鉚釘數。
- 道路上有冒白煙的排氣孔，敵人會繞開。另外兩個關閉的排氣孔有黃銅閥門，玩家指向並按 R 開啟後開始噴蒸汽，敵人改道。
- 第 85 秒巨獸出現。鉚釘對它減傷 10%；它經過蒸汽時外觀變淡，這時受到的鉚釘傷害是平常原始傷害的 1.2 倍。玩家攻擊一律不受影響。
- 敵人走過的地面留下逐漸擴大的灰斑。
- 勝利時光線在 2 秒內轉為暖色的黎明，再出現結算面板。

### 限制與待改善事項

- **排氣孔位置是暫定值**，需依實際玩法調整。手動排氣孔一旦開啟就不能關閉。
- **蒸汽在敵人身上開啟時：** 敵人站在剛開啟的排氣孔上時會被 NavMesh 挖洞推開，路線重新規劃。觀感**尚未驗證**。
- 灰斑只有外觀；300 個上限用完後會重複使用最舊的灰斑。
- 巨獸的「軟化」只以外觀變淡表示，沒有其他特效。
- 鉚釘堆庫存用完後不會補充；塔沒有彈藥上限。
- 天亮只改光照，沒有天空盒或後製變化。
- 小說中「巨獸被引到十字路口的蒸汽」、多出生點等項目依指示略過。
- 舊章節中「上城區」指的是南側下層，現已改名為「下層廢巷」（`LowerAlleyDistrict`）；舊章節沒有逐一改寫。

### 驗證方式

Unity 編輯器開著，所以在專案副本上以批次模式執行；暫時的除錯與截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **35 項全數通過**（波次資料測試改為三波，並檢查第三波為巨獸）。 |
| PlayMode 測試 | **28 項全數通過**，新增 `Level1MechanicsPlayModeTests` 7 項，涵蓋以下行為：<br>• 塔開場封印、50 發；按住 1.5 秒得到 50% 進度，放開歸零，連續 3 秒完成修復；封印中不能升級。<br>• 每發射一次扣 1 發，0 發時停火。<br>• 撿取鉚釘到 50、庫存遞減；按 T 裝填全部；鉚釘堆位在 9 號防區東南側。<br>• 運作中排氣孔中心附近沒有 NavMesh，手動排氣孔以 R 開啟後才阻擋並噴蒸汽，不能重複開啟。<br>• 巨獸 1000 血、速度 3；鉚釘 100 → 實際 90；蒸汽中鉚釘 100 → 120；玩家傷害不變；小兵不受倍率影響。<br>• 灰斑隨敵人移動出現且沒有碰撞體。<br>• 南側下層已改名。<br>既有測試的修改：攻擊／升級／射程圈測試先修復塔；路線箭頭測試加入第三波；勝利測試確認天亮完成、光線變亮。 |
| 除錯 | 第一次執行時，有兩個排氣孔沒有貼到地面：`Awake` 早於地面碰撞建立。已改到 `Start` 貼地。 |
| 截圖檢查 | 運作中排氣孔的白色蒸汽柱、封印塔的黃黑封條與封牌、鉚釘箱與鉚釘、沿敵人路線的灰斑都正常顯示。鉚釘箱一開始沒有顯示鉚釘（初始化順序問題），已修正。 |
| 實際按鍵操作（R、T）、蒸汽與巨獸互動的手感、天亮觀感 | **尚未驗證**（批次模式沒有鍵盤輸入；測試直接呼叫對應方法） |

---

## 第一關開場動畫、視角上仰 90°、玩家移動速度 +3

- 紀錄日期：2026-11-28
- 狀態：**已完成**；實際觀感**尚未驗證**。
- 需求來源：使用者要求校正遊戲流程與操作：
  - 開始前由黑幕淡入顯示地圖。
  - 接著播放開場動畫：攝影機先移到左下角敵人出生點，黑幕逐漸產生並擴大，切到閘門並顯示閘門關閉，再平滑移到玩家視角，之後開始正式遊戲。
  - 玩家視角向上最多可看 90°。
  - 玩家移動速度 +3。
- 實作時的假設（未另外詢問）：
  - ~~「黑幕逐漸產生並擴大」做成畫面中央出現一個柔邊黑色圓斑，擴大到全黑。~~ 已依使用者回饋改為出生點灰霧逐漸湧出（見修改紀錄）。
  - ~~閘門關閉做成閘門先升起 7.5 單位，再分 6 段落下（「一格一格往下降」）。~~ 已依使用者更正改為直接下降，由慢到快，約 1.2 秒（見修改紀錄）。
  - 鏡位：全圖俯視、出生點、閘門前三個，皆為暫定值。
  - 開場不能跳過（沒有要求）。
  - 上仰極限設為 -89.5°（正上方 90° 會使旋轉退化）。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Presentation/LevelIntroSequence.cs`（新增） | 開場流程（協程，使用遊戲時間）：<br>1. 黑幕淡入（1.5 秒），全圖鏡位。<br>2. 平滑移到出生點鏡位（3 秒），停留 0.8 秒。<br>3. 出生點灰霧從無到有瞬間噴發，停留 2 秒（見修改紀錄）。<br>4. 切到閘門鏡位，灰霧色淡出（0.8 秒），閘門由慢到快直接落下（1.2 秒）；落地後從閘門底部散出約 2 秒灰塵、鏡頭震動 0.4 秒，停留 2 秒。<br>5. 從閘門鏡位平滑移到跟隨攝影機的鏡位（2 秒），啟用跟隨攝影機與玩家操作，呼叫 `GateDefenseFlow.StartLevel()` 開始波次。<br>開場期間停用 `PrototypeCameraFollow` 與玩家操作。黑幕是程式建立的 Screen Space Overlay Canvas（排序 1000）。閘門在 `Start` 才升起，讓 NavMesh 以關閉的閘門烘焙。靜態 `SkipIntro` 為 true 時不播放，關卡一就緒（`Ready`）就在同一幀開始，時機與原本 `startOnPlay` 相同。 |
| `Presentation/PrototypeCameraFollow.cs` | 俯仰範圍改為 Inspector 欄位：`minPitch` -89.5（往上看約 90°，原本只能到 +10°，也就是略往下）、`maxPitch` 65。新增攝影機碰撞：玩家與攝影機之間被地面、牆或建築擋住時，攝影機拉近到擋住處前方 0.25；玩家本身與可受傷的物件不算。往上看時攝影機會貼近地面，不會鑽進地面。新增 `GetFollowPose`／`SnapToFollowPose`，供開場銜接；yaw 改為第一次使用時初始化（開場期間元件是停用的）。 |
| `Presentation/GateDefenseHud.cs` | 新增 `intro` 欄位；開場播放中隱藏 HUD。 |
| `Gameplay/Player/PrototypePlayerController.cs` | 新增唯讀 `MoveSpeed`。 |
| `Scenes/Level_1.unity` | 新增 `Level1_Systems/LevelIntro`（`LevelIntroSequence`）與三個鏡位標記：`IntroPose_Overview` (0, 170, -150) 看向 (0, 0, 20)、`IntroPose_Spawn` (-95, 22, -105) 看向出生點附近、`IntroPose_Gate` (10, 9, 100) 看向閘門。`GateDefenseFlow.startOnPlay` 改為 false（由開場決定開始時機）。玩家 `moveSpeed` 8 → 11。HUD 連上開場元件。 |
| 測試 | 所有載入 Level_1 的 PlayMode 測試在 SetUp 設定 `LevelIntroSequence.SkipIntro = true`。 |

### 可調整參數

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `LevelIntroSequence` 各段時間 | 1.5／3／0.8／2／0.8／1.2／2／2 秒 | 淡入、移到出生點、停留、灰霧噴發後停留、閘門淡出、閘門落下、落地後停留（灰塵）、移到玩家。總長約 13.3 秒。 |
| `gateRaiseHeight` | 7.5 | 閘門升起高度（落下 1.2 秒，由 `gateCloseDuration` 控制）。 |
| `IntroPose_*` 的位置與旋轉 | 見上 | 三個鏡位，可在 Scene View 直接移動、旋轉。 |
| `PrototypeCameraFollow.minPitch／maxPitch／collisionLayers` | -89.5／65／預設圖層 | 俯仰範圍與攝影機碰撞。 |
| `PrototypePlayerController.moveSpeed` | 11（原 8） | 玩家移動速度。 |

### 遊戲呈現

- 進入第一關時畫面全黑，淡入全圖俯視後，鏡頭飛到左下角冒著灰霧的出生點。
- 原本乾淨的出生點突然噴出一大團灰霧、鏡頭緩慢推進，灰霧蓋滿畫面後切到閘門前：升起的黃銅閘門由慢到快一口氣落下關上，落地時底部翻起一陣灰塵，鏡頭震了一下。
- 鏡頭轉到玩家肩後，HUD 出現，可以開始操作，第一波倒數開始。
- 遊玩中滑鼠往上可以一路看到正上方；攝影機被地面擋住時會拉近。
- 玩家移動明顯變快（11）。

### 限制與待改善事項

- 開場不能跳過；從暫停面板「重新開始」或結算面板「再次挑戰」時也會重播開場。
- 開場使用遊戲時間；若之後在開場中改變時間倍率，開場速度會跟著變。
- 出生點鏡位畫面有一大半被出生點灰霧遮住，鏡位可能需要調整。
- 攝影機碰撞讓攝影機在牆邊、建築旁會拉近；在狹窄處的觀感**尚未驗證**。
- 閘門升起期間，閘門的碰撞也跟著升起。開場期間沒有敵人，所以不影響。

### 驗證方式

Unity 編輯器開著，所以在專案副本上以批次模式執行；暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **35 項全數通過**。 |
| PlayMode 測試 | **30 項全數通過**。新增 2 項：<br>• `Intro_FadesInVisitsSpawnDarkensShowsGateClosingThenPansToPlayer`：開場中為 Ready、玩家不能操作、跟隨攝影機停用、HUD 隱藏、黑幕不透明；依序經過 1～5 段；攝影機到達出生點與閘門鏡位（誤差 0.5 內）；黑斑擴大到 100%；閘門落下 7.5；結束後開始波次、恢復操作、HUD 顯示、攝影機在跟隨鏡位。<br>• `Player_CanLookUpToNinetyDegreesAndMovesFaster`：速度 11、俯仰下限 ≤ -89；看向正上方時俯仰 ≤ -89，攝影機不低於玩家腳底。 |
| 截圖檢查 | 依序截取全圖、出生點、閘門落下中、閘門落下後、玩家視角的鏡頭畫面，構圖正確。黑幕是 UI 疊層，批次截圖拍不到，改由測試檢查不透明度與黑斑進度。 |
| 實際開場觀感（黑幕、黑斑、閘門節奏）、滑鼠上仰與攝影機碰撞的手感 | **尚未驗證** |

### 修改紀錄

**2026-11-28　出生點改為灰霧湧出；閘門落地改為灰塵＋鏡頭震動**

- 需求：
  - 出生點那一段要的是「灰霧逐漸產生」，不是多一團黑色圓圈。
  - 閘門關閉不需要脈衝效果（Map Pulse Effect），改成關閉後約 2 秒從閘門底部散出的灰塵，加上 0.4 秒鏡頭震動。
- 灰霧：
  - 修改前：第 3 段是畫面中央的黑色柔邊圓斑擴大到全黑。
  - 修改後：開場一開始先把出生點灰霧（`SpawnSmoke`）停止並清空，同時暫時關閉預熱，否則一播放就是滿的。鏡頭到達出生點時那裡是乾淨的。
  - 第 3 段開始播放灰霧，噴發量在 3 秒內由平常的 0.3 倍增加到 2.5 倍，鏡頭往前推進 8 單位。最後 0.8 秒疊上灰霧色 (0.6, 0.6, 0.62) 的全螢幕淡入，切到閘門後再由灰霧色淡出，轉場中沒有黑色。
  - 開場結束時把噴發量與預熱恢復原狀，灰霧繼續存在於遊戲中。
  - 移除黑色圓斑與相關貼圖欄位。
- 閘門落地：
  - 移除脈衝效果。
  - 新增灰塵：程式建立的粒子系統，沿整個門寬、位在閘門底部朝關內的一側，往關內噴出並帶隨機方向。一開始爆發 120 顆，之後每秒 60 顆持續約 0.6 秒，每顆存活 1.2～2 秒，結束後自動移除，材質為 `Fx_Smoke`。
  - 新增鏡頭震動：0.4 秒、幅度 0.35，隨時間遞減，結束時回到原位。
  - 閘門落地後的停留時間由 0.6 秒改為 2 秒，讓灰塵可以被看到。
- 新增參數：`spawnFog`、`fogGrowDuration`（3）、`fogCoverDuration`（0.8）、`fogStartRate`（0.3）、`fogPeakRate`（2.5）、`fogDollyDistance`（8）、`fogCoverColor`、`gateDustMaterial`、`gateDustDuration`（2）、`gateDustColor`、`shakeDuration`（0.4）、`shakeAmplitude`（0.35）。皆為暫定值。
- 限制：
  - 出生點在地圖角落，灰霧有一大部分在外牆外側，畫面主要由最後的灰霧色淡入蓋滿。
  - 灰塵與震動的觀感**尚未驗證**。
- 驗證（專案副本、批次模式）：
  - EditMode **35 項**、PlayMode **30 項**全數通過。
  - 開場測試改為檢查：到出生點前灰霧為 0；第 3 段灰霧粒子由少變多（超過 30）；切到閘門時覆蓋層不透明且為灰霧色（不是黑色）；開場後灰霧噴發量與預熱恢復；閘門落地後才出現灰塵（超過 20 顆）；有鏡頭震動。
  - 截圖：鏡頭到達出生點時沒有灰霧，之後灰霧逐漸湧出。閘門落地後底部翻起一道塵帶並往外散開。第一次的灰塵太小、一半在門後，已把發射位置移到門的關內側並加大。

**2026-11-28　灰霧改為瞬間噴發；閘門改為直接下降**

- 使用者更正：
  - 灰霧是從無到有瞬間噴發出來，不是逐漸湧出。
  - 閘門關閉是直接下降，由慢到快，約 1.2 秒完成。
- 灰霧：
  - 修改前：3 秒內噴發量由 0.3 倍漸增到 2.5 倍。
  - 修改後：第 3 段第一幀就一次發射 200 顆粒子（`fogBurstCount`），噴發量直接設為 2.5 倍。之後停留 2 秒（`fogHoldDuration`，取代 `fogGrowDuration`），最後 0.8 秒灰霧色蓋滿畫面。移除 `fogStartRate`。
- 閘門：
  - 修改前：分 6 段落下，共 3 秒。
  - 修改後：整片直接下降，位移與時間平方成正比（等加速，由慢到快），1.2 秒到底（`gateCloseDuration`）。移除 `gateSteps`。
  - 落地後的灰塵與鏡頭震動不變。
- 開場總長約 16 秒 → 約 13.3 秒。
- 驗證（專案副本、批次模式）：
  - EditMode **35 項**、PlayMode **30 項**全數通過。
  - 開場測試改為檢查：進入第 3 段的第一幀灰霧粒子 ≥ 180（瞬間噴發）；閘門從開始下降到落到底約 1.2 秒（誤差 0.25 秒內）；下降一半時間時下降距離小於總距離的 40%（由慢到快）。
  - 截圖：灰霧噴發約 0.25 秒後已是一大團。閘門下降中為整片落下。
  - 噴發與落下的實際節奏觀感**尚未驗證**。

---

## WebGL 中文字消失修復

- 紀錄日期：2026-11-28
- 狀態：**已完成**。主選單、選關畫面和關卡 HUD 已在實際 WebGL 輸出中驗證；其餘文字見「驗證方式」。
- 需求來源：使用者要求修復 WebGL 輸出版本中文字消失的問題。
- 原因：
  - 所有文字原本都使用 Unity 內建字型（場景 UI Text 用 `Arial`，`TowerUpgradePrompt` 用 `LegacyRuntime.ttf`，IMGUI HUD 用預設字型）。這些字型沒有中文字形。
  - 桌面版（Windows）會自動向作業系統借中文字型，所以看起來正常。
  - WebGL 在瀏覽器中執行，沒有系統字型可借，中文字因此整個消失；英文與數字不受影響。
- 做法：專案自帶一個含中文的字型，所有文字都改用它。
- **沒有新增任何外部套件。** 新增的字型檔是 Noto Sans TC（SIL Open Font License 1.1，可隨遊戲散布）。來源是 Windows 內建的 `C:\Windows\Fonts\NotoSansTC-VF.ttf`，也可從 notofonts/noto-cjk 取得。產生子集使用本機的 fontTools（Python），只在開發時使用，不是遊戲依賴。

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Tools/Fonts/build_cjk_font.py`（新增） | 產生字型子集：<br>1. 可變字型預設粗細是 100（極細），先固定為 400（Regular）。<br>2. 字集只保留：ASCII、Latin-1、常用標點、箭頭與幾何符號、CJK 標點、全形字元、Big5 常用字（約 5,401 字），以及專案文字檔（`.cs`／`.unity`／`.asset`／`.json`／`.md` 等，含 Unity YAML 的 `\uXXXX` 跳脫碼）中出現的所有字。<br>3. 移除 OpenType 排版表與直排表，保留版權與授權名稱。<br>完整字型約 11.4 MB，子集約 1.8 MB。 |
| `Assets/Resources/Fonts/NotoSansTC-Regular-Subset.ttf`（新增） | 產生的字型（動態字型，包含字型資料）。放在 `Resources` 底下，讓程式建立的文字也能載入。 |
| `Assets/Resources/Fonts/NotoSansTC-OFL.txt`（新增） | 字型的版權聲明與 OFL 1.1 授權全文（OFL 要求隨字型散布）。 |
| `Presentation/GameFont.cs`（新增） | 靜態類別 `GameFont.Default`：從 `Resources` 載入遊戲字型並快取。找不到時記錄錯誤並退回內建字型。 |
| `Presentation/GateDefenseHud.cs` | IMGUI 的面板與橫幅樣式指定 `font = GameFont.Default`。 |
| `Presentation/TowerUpgradePrompt.cs` | 3D 升級提示（`TextMesh`）改用 `GameFont.Default`；文字材質的建立方式不變。 |
| `Scenes/MainMenu.unity`、`LevelSelect.unity`、`Level_1.unity` | 共 19 個 UI Text 的字型從內建 `Arial` 改為新字型（3＋5＋11 個）。暫停面板的按鈕是執行時從場景中的按鈕複製的，跟著使用新字型。 |
| `Tests/EditMode/GameFontEditModeTests.cs`（新增）、EditMode 測試組件 | 新增 3 項測試（見驗證方式）；EditMode 測試組件加入 `UnityEngine.UI` 參考。 |

### 新增文字時的注意事項

- 字型只包含上述字集。新增 Big5 常用字以外的字（例如罕用字、特殊符號）時，該字會在 WebGL 上消失。
- EditMode 測試 `GameFont_CoversAllProjectText` 會掃描程式字串常值、場景、資料資產和關卡 JSON，列出字型缺少的字。測試失敗時執行 `python Tools/Fonts/build_cjk_font.py` 重新產生字型即可。
- 新增 UI Text 時請選用 `NotoSansTC-Regular-Subset` 字型。測試 `BuildScenes_AllUiTextUsesTheGameFont` 會檢查建置清單中所有場景的 Text 與 TextMesh。

### 遊戲呈現

- WebGL 版的主選單、選關畫面、暫停與結算面板、HUD、塔的升級提示都使用含中文的字型。
- 桌面版的中文字型從 Windows 系統字型改為 Noto Sans TC，字形略有不同。
- Noto Sans TC 的行高比 Arial 大。現有 UI Text 都設為超出範圍時照常顯示（Overflow），所以文字不會被裁掉，但可能比原本略高。

### 限制與待改善事項

- 字型子集約 1.8 MB，會增加 WebGL 下載量。
- 字集只涵蓋 Big5 常用字和目前專案用到的字；之後新增的罕用字需重新產生字型（有測試提醒）。
- 只有 Regular 一種粗細；UI 的粗體由 Unity 從 Regular 模擬產生。
- 產生腳本預設使用 Windows 內建的 Noto Sans TC 可變字型；在其他電腦上需要指定來源字型路徑。
- WebGL 執行時瀏覽器主控台有一則 `ERROR: Shader`（沒有附帶 Shader 名稱）。與字型無關，是否原本就存在**尚未確認**。

### 驗證方式

Unity 編輯器開著，所以在專案副本上以批次模式執行；暫時加入的輸出與截圖程式只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 字型子集 | fontTools 檢查：專案中出現的所有非 ASCII 字元都在字型內（缺少 0 個）；粗細為 400，不再是可變字型。 |
| EditMode 測試 | **38 項全數通過**。新增 3 項：<br>• `GameFont_LoadsTheBundledChineseFont`：`GameFont.Default` 是專案自帶的動態字型。<br>• `BuildScenes_AllUiTextUsesTheGameFont`：建置清單中三個場景的所有 Text／TextMesh 都使用遊戲字型。<br>• `GameFont_CoversAllProjectText`：程式字串常值、場景、資料資產、關卡 JSON 中的所有字元，字型都有（`Font.HasCharacter`）。 |
| PlayMode 測試 | **30 項全數通過**。 |
| WebGL 實際輸出 | 以 Unity 2022.3.62f3 輸出 WebGL（為了能用本機伺服器開啟，副本中暫時關閉壓縮）：**輸出成功**。用本機 HTTP 伺服器與 Chrome 無頭模式（SwiftShader）開啟並截圖：<br>• 主選單：「開始」按鈕中文正常。<br>• 選關畫面：「選擇關卡」、「第 1 關 鏽巷」、「尚未開放」、「←」都正常。<br>• 第一關（跳過開場）：HUD（IMGUI）的能量、血量、波次、鉚釘、操作說明中文都正常。 |
| 暫停面板、結算面板、塔的升級提示在 WebGL 上的顯示 | 沒有截到，**尚未驗證**；使用相同字型，場景與程式引用已由測試確認。 |

---

## 第一關教學流程：劇情對話、任務提示、依任務推進波次

> 2026-11-29 更新：教學流程已改為依 StreamingAssets 的劇情 JSON 執行。`Level1TutorialFlow` 改名改寫為 `LevelStoryDirector`，佔位文字與 Inspector 中的任務文字都已移除（見「第一關劇情資料化」一節）。本節是當時的紀錄。
>
> 2026-11-29 更新：
> - 任務另外加上從玩家到目標的黃色指引線與目標外框。
> - 任務提示條原本避開的小地圖已縮小為一半。
> - 劇情結束後改為放開空白鍵才恢復操作。
>
> 見「任務目標指引線與外框、小地圖縮小、按住空白鍵連續跳躍、移除防區外框」一節。

- 紀錄日期：2026-11-29
- 狀態：**已完成**；實際按鍵操作與遊玩節奏**尚未驗證**。
- 需求來源：`Ref/開發規劃5.txt`。
  - 第一關仍屬教學，流程為：開始 → 劇情 → 任務一（開啟 9 號塔），完成後才往下 → 第一波 → 任務二（拾取彈藥補充砲塔），完成後才往下 → 第二波 → 其餘塔開放解鎖 → 第三波（Boss 靠近塔前的管線時，才開放開啟管線）。
  - 劇情：遊戲正式開始後先播放文字對話（內容待定），目前依序顯示 test1 → test2 → test3。
  - 劇情文字框：在畫面下方，不延伸到畫面邊界，按空白鍵跳下一句。
  - 任務提示：畫面上方一條半透明黑色長條，中間上排是任務標題，下排小字是說明，任務達成後關閉。
- 實作時的假設（未另外詢問）：
  - **「遊戲正式開始」：** 開場動畫結束、`GateDefenseFlow` 進入 Wave 之後。
  - **「開啟 9 號塔」：** 就是既有的修復（按住 R 三秒）。
  - **任務二的完成條件：** 對任一座塔按 T 且實際裝入至少 1 發。
  - **任務二的出現時機：** 第一波的敵人全部生成並清除之後。
  - **「其餘塔開放解鎖」的時機：** 第二波清除之後。開放前，其餘塔按住 R 不會累計修復進度。
  - **「塔前的管線」：** `SteamVent_RoadA_North_Manual`，位在 9 號塔與 7 號塔前方、巨獸行經的 A 路北段。巨獸進入它 25 單位內時，兩個手動蒸汽閥同時開放。開放前，兩個閥都不能開啟。
  - **開放蒸汽閥時：** 規劃書沒有列出任務，這裡額外顯示一則「緊急任務：開啟蒸汽閥」提示，開啟任一閥後關閉。
  - **任務完成後的倒數：** 任務完成後不會立刻出兵，而是倒數幾秒（暫定值）。任務一後 5 秒，任務二後 10 秒，其餘塔開放後 30 秒（讓玩家有時間修復另外兩座塔）。
  - **劇情期間停用玩家操作：** 空白鍵同時是跳躍鍵。
  - **劇情不能整段略過：** 一次跳一句。
  - **任務文字：** 使用暫定文字，可在 Inspector 修改。
- **沒有新增任何外部套件。**

### 使用技術

- uGUI（`Canvas` Screen Space Overlay、`CanvasScaler` 依畫面高度縮放、`Image`、`Text`）。介面由程式在執行時建立，字型使用 `GameFont.Default`（WebGL 上才有中文字）。
- C# 事件串接各系統：`GateDefenseFlow.PhaseChanged`、新增的 `WaveDirector.WaveStarted`、`FixedTowerCombat.Repaired`、`TowerUpgradeInteractor.AmmoLoadAttempted`、`SteamVentInteractor.VentOpened`、`StoryDialogueBox.Finished`。
- 教學步驟以 `enum TutorialStep` 的狀態機管理。
- 「完成後才往下」的做法：暫停波次排程的時鐘，而不是改寫波次資料。

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Gameplay/GameFlow/Level1TutorialFlow.cs`（新增） | 教學狀態機，依序經過 `Story` → `RepairFirstTower` → `FirstWave` → `ReloadAmmo` → `SecondWave` → `FinalWave` → `OpenSteamValve` → `Completed`。<br>• **Start：** 鎖定三座塔的修復與兩個手動蒸汽閥。<br>• **進入 Wave：** 暫停時鐘、停用玩家操作、播放劇情。<br>• **劇情結束：** 下一幀恢復操作（避免最後一次空白鍵觸發跳躍），開放 9 號塔，顯示任務一。<br>• **修復完成：** 關閉提示，把下一波調到 5 秒內，恢復時鐘。<br>• **第一波開始（`WaveStarted`）：** 立即暫停時鐘。<br>• **波次清除：** 顯示任務二。<br>• **裝填完成：** 下一波調到 10 秒內，恢復時鐘。<br>• **第二波：** 開始時同樣暫停時鐘；清除後開放其餘塔，下一波調到 30 秒內，恢復時鐘。<br>• **第三波：** 每幀檢查場上的巨獸（`EnemyAgent.IsBoss`）是否進入塔前管線的半徑內，進入時開放蒸汽閥並顯示提示，玩家開啟任一閥後結束教學。<br>• **關卡結束：** 勝利、失敗或無法開始時，收起對話與提示。<br>• **其他：** 劇情期間每幀維持停用操作（暫停面板恢復時會重新啟用操作）。靜態 `SkipTutorial` 供自動化測試跳過教學。 |
| `Presentation/StoryDialogueBox.cs`（新增） | 劇情文字框。<br>• **版面：** 底部置中，寬度為畫面的 60%，高 190，離底部 48（參考解析度 1920×1080）。右下角顯示「空白鍵 繼續 n/總數」。<br>• **操作：** 空白鍵（`GameInput.AdvanceDialoguePressed`）跳下一句；`Time.timeScale` 為 0（暫停）時不接受按鍵。<br>• **方法：** `Play`／`Advance`／`Close`，最後一句之後觸發 `Finished`。 |
| `Presentation/MissionBanner.cs`（新增） | 任務提示條。<br>• **版面：** 畫面頂端置中、寬度為畫面的 46%（避開右上角小地圖）、高 128，背景為黑色、不透明度 55%。標題 36 號金色粗體，說明 22 號淺灰，皆置中。<br>• **方法：** `Show`／`Hide`；`ScreenHeight` 回傳提示條占用的螢幕像素高度，供 HUD 使用；`ScreenRect` 供測試檢查位置。 |
| `Presentation/RuntimeOverlayUi.cs`（新增） | 上面兩個介面共用的建立工具，負責建立 Canvas、面板和文字。不加 `GraphicRaycaster`，所以介面不會攔截滑鼠。 |
| `Gameplay/Waves/WaveDirector.cs` | 新增四項：<br>• `HoldClock`／`ReleaseClock`／`IsClockHeld`：暫停期間時間不前進、不開始新波次；已開始的波次照常生成敵人，勝利判定不受影響。<br>• `AdvanceClockToNextWave(秒)`：讓下一波在指定秒數內開始，只會提前、不會延後。<br>• `WaveStarted` 事件。<br>• 開始波次的迴圈每次都會檢查暫停，避免同時間的下一波跟著開始。 |
| `Gameplay/Towers/FixedTowerCombat.cs` | 新增 `RepairLocked`：鎖定時 `AdvanceRepair` 不累計進度，設為鎖定時進度歸零。預設不鎖定。 |
| `Gameplay/Level/SteamVent.cs` | 新增 `OpenLocked`；鎖定時 `CanBeOpenedByPlayer` 為 false，`TryOpen` 失敗。預設不鎖定。 |
| `Infrastructure/GameInput.cs` | 新增 `AdvanceDialoguePressed`（空白鍵）。 |
| `Presentation/GateDefenseHud.cs` | 新增三項顯示變化：<br>• 時鐘暫停時，波次列顯示「下一波：完成目前目標後開始」，不顯示倒數秒數。<br>• 指向鎖定的塔時顯示「尚未開放修復」；指向鎖定的蒸汽閥時顯示「蒸汽閥尚未開放」。<br>• 任務提示顯示時，狀態欄往下移到提示條下方，避免互相遮擋。新增 `missionBanner` 欄位。 |
| `Presentation/TowerUpgradePrompt.cs` | 塔旁的 3D 提示面板：鎖定的塔顯示「封印中的廢塔，尚未開放修復」。 |
| `Scenes/Level_1.unity` | 新增 `Level1_Systems/Tutorial`，掛上 `Level1TutorialFlow`、`StoryDialogueBox`、`MissionBanner`，並連好以下參考：<br>• 流程、波次、玩家。<br>• 9 號塔（任務一），5、7 號塔（第二波後開放）。<br>• 塔互動、蒸汽閥互動。<br>• 兩個手動蒸汽閥，以及觸發用的 A 路北段管線。<br>HUD 連上 `MissionBanner`。 |
| 測試 | 既有載入 Level_1 的 5 個 PlayMode 測試類別，在 SetUp 設定 `Level1TutorialFlow.SkipTutorial = true`，行為與原本相同。新增 `Level1TutorialPlayModeTests`（見驗證方式）。 |

### 可調整參數（皆為暫定值）

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `Level1TutorialFlow.openingLines` | test1／test2／test3 | 劇情句子（內容待定）。 |
| `repairMission`／`reloadMission`／`ventMission` | 見場景 | 三則任務提示的標題與說明。 |
| `firstTower`／`otherTowers` | 9 號塔／5、7 號塔 | 任務一的塔／第二波後開放的塔。 |
| `countdownAfterRepair／countdownAfterReload／countdownAfterUnlock` | 5／10／30 秒 | 任務完成或開放後，最多幾秒開始下一波。 |
| `manualVents`／`bossTriggerVent`／`bossTriggerRadius` | 兩個手動閥／A 路北段／25 | 巨獸接近哪個管線、多近時開放哪些閥。 |
| `StoryDialogueBox.widthRatio／height／bottomMargin／fontSize／continueHint／sortingOrder` | 0.6／190／48／34／「空白鍵 繼續」／-10 | 文字框版面（以 1920×1080 為參考）。 |
| `MissionBanner.widthRatio／height／titleFontSize／descriptionFontSize／backgroundColor／sortingOrder` | 0.46／128／36／22／黑色 55%／-10 | 任務提示版面。 |

兩個介面的 Canvas 排序都是 -10，低於場景中的暫停面板與結算面板（0），所以暫停時會被面板蓋住。

### 遊戲呈現

1. 開場動畫結束、鏡頭回到玩家後，畫面下方出現半透明黑色對話框，依序顯示 test1、test2、test3，按空白鍵換句。這段期間不能移動或攻擊，HUD 顯示「下一波：完成目前目標後開始」。
2. 對話結束後，畫面上方出現「任務一：開啟 9 號塔」。其他塔指向時顯示「尚未開放修復」，按住 R 沒有反應。9 號塔修復完成後提示消失，5 秒後第一波出兵。
3. 第一波全部清除後，出現「任務二：補充彈藥」。第二波要等玩家撿鉚釘並裝填某座塔後，再過 10 秒才出兵。
4. 第二波清除後，5、7 號塔開放修復，30 秒後巨獸出現。
5. 巨獸沿 A 路接近 9 號塔前的管線時，出現「緊急任務：開啟蒸汽閥」，這時蒸汽閥才能開啟。開啟後提示消失。
6. 批次截圖確認了版面：文字框在畫面下方中央，左右留白；任務條在畫面頂端置中，標題與說明置中，中文正常，沒有遮住右上角的小地圖。

### 限制與待改善事項

- 劇情內容是佔位文字（test1～3），沒有角色名稱、頭像或逐字顯示效果。
- 劇情不能整段略過。從暫停面板「重新開始」時，會重播開場與教學。
- 其餘塔開放時沒有另外的提示，玩家要靠 HUD 或塔旁面板的文字才知道。需要時可以加一則任務提示。
- 教學期間，JSON 中第二、三波的 `startTime` 不再決定出兵時間，改由任務完成後的倒數決定；跳過教學時才照 JSON 時間出兵。
- 第三波如果巨獸在接近管線前就被打倒，蒸汽閥會一直鎖著。
- 第一關的關卡流程寫在 `Level1TutorialFlow` 中（步驟順序是程式，文字與參數可在 Inspector 調整）；其他關卡需要教學時再評估改為資料驅動。
- 任務提示條寬度為畫面的 46%：4:3 以上的畫面比例不會碰到右上角的小地圖（測試在批次模式的畫面尺寸下檢查）。更窄的畫面比例可能重疊。HUD 狀態欄在提示期間會往下移。
- 任務說明較長時會換成兩行；目前三則說明在 1920×1080 下都是一行，其他解析度的排版**尚未驗證**。
- 實際按鍵（空白鍵換句、按住 R、T、R 開閥）**尚未驗證**；測試直接呼叫對應方法。

### 驗證方式

Unity 編輯器沒有開啟，所以直接在專案上以批次模式執行；暫時的截圖測試已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **38 項全數通過**（含字型涵蓋測試：新增的中文字都在字型內）。 |
| PlayMode 測試 | **33 項全數通過**（原有 30 項＋新增 3 項）：<br>• `Tutorial_StoryThenMissionsGateEachWaveInOrder`：從劇情走到教學結束（含任務條在頂端置中、不遮住小地圖），逐段檢查順序、鎖定、時鐘暫停與提示內容（細節見下表）。<br>• `Tutorial_DefeatDuringStoryClosesDialogue`：劇情中鍋爐被摧毀時，對話框關閉、教學結束。<br>• `Tutorial_SkippedLeavesTowersAndVentsUnlocked`：跳過教學時不鎖定塔與閥，時鐘不暫停。 |
| 截圖檢查 | 以暫時的 PlayMode 測試把兩個介面改成 Screen Space Camera 後擷取 1920×1080 畫面：文字框在底部中央，左右留白，右下有「空白鍵 繼續 1/3」；任務條在頂端置中，標題金色、說明淺灰。<br>第一版任務條是畫面頂端整條，會遮住右上角小地圖的上緣，已改為置中寬 46%，並加入測試。 |
| 實際按鍵操作、教學節奏、與小地圖和 IMGUI HUD 疊在一起的實際畫面 | **尚未驗證**（批次模式沒有鍵盤輸入；IMGUI 與 Overlay 介面拍不到） |

`Tutorial_StoryThenMissionsGateEachWaveInOrder` 逐段檢查的內容：

| 階段 | 檢查內容 |
| --- | --- |
| 劇情 | 劇情依序為 test1→test2→test3；期間玩家不能操作、時鐘不前進、塔與閥都鎖定；文字框在畫面下方且不碰左右邊界。 |
| 任務一 | 只開放 9 號塔，7 號塔按住 R 不會修復；任務一完成前 10 秒內不出兵。 |
| 第一波與任務二 | 第一波開始後時鐘暫停；清除後出現任務二；任務二完成前 30 秒內不出第二波；撿鉚釘並裝填後恢復。 |
| 第二波 | 第二波清除後才開放 5、7 號塔；第三波在 30 秒內開始。 |
| 第三波 | 巨獸實際沿路線走到塔前管線 25 單位內時，蒸汽閥才開放並出現提示；開閥後提示關閉、教學結束。 |

---

## 任務目標指引線與外框、小地圖縮小、按住空白鍵連續跳躍、移除防區外框

- 紀錄日期：2026-11-29
- 狀態：**已完成**；實際觀感與按鍵手感**尚未驗證**。
- 需求來源：使用者要求以下四項：
  1. 任務需要與物件互動時，從物件中心到玩家中心以 LineRenderer 連一條黃色細線，並在目標物件加上半透明黃色外框；任務完成後消失。
  2. 小地圖邊長縮小為原本的 0.5 倍。
  3. 開放按住空白鍵連續跳躍。
  4. 移除防區的外框顯示元件，相關程式碼一併移除。
- 實作時的假設（未另外詢問）：
  - **任務二（撿鉚釘裝填）的目標會切換：** 身上沒有鉚釘時指向 9 號防區的鉚釘箱，撿到後改指向 9 號塔（任務一修復的塔）。用完鉚釘又沒裝填時，再指回鉚釘箱。
  - **蒸汽閥任務：** 指向觸發用的 A 路北段蒸汽閥（塔前的管線）。
  - **指引線永遠畫在最上層：** 被建築擋住時仍看得到方向，所以也會畫在玩家身上。
  - **連續跳躍：** 按住空白鍵時，每次落地立即再跳，高度與單次跳躍相同。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Presentation/MissionTargetGuide.cs`（新增） | 任務目標指引。<br>• **方法：** `SetTarget(Transform)`／`Clear()`。<br>• **指引線：** 程式建立的 `LineRenderer`，世界座標兩點，起點是玩家 `CharacterController.bounds.center`，終點是目標中心；每幀在 `LateUpdate` 更新起點。<br>• **目標中心：** 所有描框網格的包圍盒中心。<br>• **外框：** 固定塔只描塔底、塔身、砲管；其他物件描底下所有網格（鉚釘箱、蒸汽閥的格柵與閥門）。外框物件在第一次指定時建立，之後只切換啟用。 |
| `Presentation/OutlineMeshUtility.cs`（新增） | 從 `TowerOutlineHighlighter` 抽出的反向外殼外框建立工具（平滑法線網格副本＋遮罩／外殼兩個材質），塔的選取外框與任務外框共用。 |
| `Presentation/TowerOutlineHighlighter.cs` | 改用 `OutlineMeshUtility`，行為不變。 |
| `Shaders/TowerOutline.shader` | 新增三個屬性：`_SrcBlend`、`_DstBlend`（混合模式）、`_StencilPass`（Stencil 寫入方式）。預設值 One／Zero／Keep，與原本的不透明外框相同。半透明外框設為 SrcAlpha／OneMinusSrcAlpha 加 Replace：外殼畫過的像素會被標記，重疊的三角形不會重複疊色。 |
| `Materials/Level1Fx/Fx_MissionTargetOutline.mat`（新增） | 半透明黃色外框：顏色 (1, 0.85, 0.15, 0.55)，寬 5 像素。 |
| `Materials/Level1Fx/Fx_MissionGuideLine.mat`（新增） | 指引線：沿用 `CyberWizard/WorldOverlay`（永遠畫在最上層），顏色 (1, 0.85, 0.15, 0.9)。 |
| `Gameplay/GameFlow/Level1TutorialFlow.cs` | 新增 `missionGuide`、`rivetPile` 欄位。顯示任務時同時指定目標，完成任務或關卡結束時 `Clear`。任務二期間每幀依身上鉚釘切換目標。劇情結束後改為「放開空白鍵」才恢復操作，避免連續跳躍讓關閉對話的那一下觸發跳躍。 |
| `Infrastructure/GameInput.cs`、`Gameplay/Player/PrototypePlayerController.cs` | `JumpPressed`（按下瞬間）改為 `JumpHeld`（持續按住）；在地面且按住空白鍵就起跳。 |
| `Presentation/MinimapView.cs`、`Scenes/Level_1.unity` | `sizeRatio` 0.32 → 0.16（邊長為畫面高度的 16%）。 |
| `Gameplay/Level/DefenseZone.cs` | 移除外框線：`LineRenderer` 必要元件、`outlineWidth`、`outlineLift`、`RebuildOutline`。防區只保留邊界資料（`ContainsPoint`）與預設關閉的填色。 |
| `Scenes/Level_1.unity`、`Scenes/Level_1_v3_Layout.unity` | 各刪除 3 個防區的 `LineRenderer` 元件與外框欄位。`Level_1` 的 `Level1_Systems/Tutorial` 新增 `MissionTargetGuide`（玩家、兩個新材質、沿用 `Fx_TowerOutlineMask`），教學流程連上指引與鉚釘箱。 |
| 測試 | 教學測試在三個任務檢查指引線與外框；小地圖測試檢查邊長；兩個防區測試改為檢查沒有外框線（細節見驗證方式）。 |

### 可調整參數（皆為暫定值）

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `MissionTargetGuide.lineWidth` | 0.06 | 指引線寬度（世界單位）。 |
| `Fx_MissionGuideLine` 的 `_BaseColor` | (1, 0.85, 0.15, 0.9) | 指引線顏色。 |
| `Fx_MissionTargetOutline` 的 `_OutlineColor`／`_OutlineWidth` | (1, 0.85, 0.15, 0.55)／5 | 任務外框顏色（含透明度）與寬度（像素）。 |
| `MinimapView.sizeRatio` | 0.16（原 0.32） | 小地圖邊長占畫面高度的比例。 |

### 遊戲呈現

- 任務一出現時，玩家身上拉出一條黃色細線連到 9 號塔，塔的輪廓加上半透明黃框。修好後線與框消失。
- 任務二先連到鉚釘箱；撿到鉚釘後改連到 9 號塔；裝填後消失。
- 巨獸接近時，連到塔前的蒸汽閥；開閥後消失。
- 小地圖只剩原本的一半大小。
- 按住空白鍵會一直跳。
- 防區不再顯示邊界線，遊戲中看不到防區範圍。

### 限制與待改善事項

- 指引線是一條直線，不沿道路，也會穿過建築與玩家身體。
- 同一座塔同時是任務目標又被選取時，任務外框與選取外框都只畫在塔外圍，先畫的那一個會蓋住另一個。
- 防區外框移除後，原本的外框材質 `Materials/Level1Blockout/Blockout_ZoneOutline.mat` 已沒有任何物件使用。它是資產，不是程式碼，所以沒有刪除；確認不再需要時可以刪除。
- 小地圖縮小後，玩家與敵人標記點的像素大小沒有改。
- 按住空白鍵連續跳躍的實際手感**尚未驗證**：批次模式無法模擬按鍵。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **38 項全數通過**。防區測試改為不加 `LineRenderer`。 |
| PlayMode 測試 | **33 項全數通過**。<br>• 教學測試在任務一、任務二、蒸汽閥任務檢查：目標正確、目標有外框、指引線啟用、線寬 ≤ 0.1、黃色、起點在玩家中心、終點在目標中心。任務二撿到鉚釘後改指 9 號塔、鉚釘箱外框消失。每個任務完成後指引線與外框都移除。<br>• 小地圖邊長為畫面高度的 16%。<br>• 3 個防區都沒有 `LineRenderer`。 |
| 截圖檢查 | 任務一時，黃色細線從玩家膠囊中心連到 9 號塔中心，塔輪廓有黃色外框，任務條正常。 |
| 連續跳躍、指引線在實際遊玩中的觀感 | **尚未驗證** |

---

## 敵方路線箭頭：只顯示尚未行進到的路段、透明度隨剩餘路徑變化

- 紀錄日期：2026-11-29
- 狀態：**已完成**；實際觀感**尚未驗證**。
- 需求來源：使用者要求「永遠只顯示尚未行進到的路徑，且箭頭透明度與剩餘路徑長度成反比（透明度最小值為 0.5，最大值 0.2）」。數值有歧義，已詢問並確認：
  - **透明度：** 數值是指不透明度（alpha）。剩餘路徑越短越不透明，整條路線都還沒走時是 0.2，接近終點時最高 0.5。
  - **顯示範圍：** 出兵前照舊預告整條路線；出兵後不再隱藏，只顯示該路線上最前面的敵人還沒走到的部分。該路線的敵人全部消失後隱藏。
- 實作時的假設（未另外詢問）：
  - **反比公式：** alpha = 0.2 × 路線總長 ÷ 剩餘長度，限制在 0.2～0.5。剩餘 40% 時就達到 0.5。
  - **行進距離只增不減：** 以每條路線上最前面的敵人計算；敵人被蒸汽推開或去打玩家時，箭頭不會倒退。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Presentation/WavePathPreview.cs` | 改寫顯示邏輯，每幀依序處理：<br>1. **預告：** 下一波尚未開始且沒有梯隊在生成時，列出下一波的路線（與原本相同）。<br>2. **計算行進距離：** 每個存活的敵人依自己的出生點與道路 ID 找到路線，把位置水平投影到路線折線上，得到沿路線的距離。只在上次距離往前 20、往後 5 單位的範圍內找，避免跳到路線上其他靠近的路段。距離只增不減，每條路線取最大值。<br>3. **決定顯示：** 有預告或有敵人的路線才顯示。網格只用「行進距離 → 終點」這一段重建。箭頭流動的偏移量扣掉行進距離，所以起點跟著敵人移動時，箭頭仍固定在路面上流動、不會跳動。<br>4. **設定顏色：** 依剩餘長度算透明度，寫入 `MaterialPropertyBlock` 的 `_BaseColor`（RGB 仍是材質顏色 × 發光強度）。<br>新增 `minAlpha`（0.2）、`maxAlpha`（0.5）、`progressSearchAhead`（20）欄位；新增 `AlphaForRemaining`（靜態公式）、`TryGetRouteState`（測試用）。 |
| `Gameplay/Enemies/EnemyAgent.cs`、`EnemySpawner.cs` | 敵人記錄生成時的 `SpawnPointId`、`PathId`，由生成器在 `Initialize` 時傳入，讓路標知道敵人走哪條路線。 |
| `Tests/EditMode/Level1CombatEditModeTests.cs` | 新增 `PathArrows_AlphaIsInverselyProportionalToRemainingLength`：剩 100%／80%／50%／40%／10%／0% 時分別為 0.2／0.25／0.4／0.5／0.5／0.5。 |
| `Tests/PlayMode/Level1CombatPlayModeTests.cs` | `PathArrows_ShowUpcomingWaveRoutesUntilThatWaveSpawns` 改寫為 `PathArrows_PreviewThenShowOnlyUntravelledRouteWithAlphaRisingTowardTheEnd`（見驗證方式）。 |

### 可調整參數

| 參數 | 目前值 | 用途 |
| --- | --- | --- |
| `WavePathPreview.minAlpha` | 0.2 | 整條路線都還沒走時的透明度，也是反比公式的係數。 |
| `WavePathPreview.maxAlpha` | 0.5 | 透明度上限。 |
| `WavePathPreview.progressSearchAhead` | 20 | 每幀投影時往前尋找的距離（暫定值）。 |

### 修改前後差異

| 項目 | 修改前 | 修改後 |
| --- | --- | --- |
| 顯示時機 | 只在下一波出兵前預告，該波開始生成就全部隱藏。 | 出兵後持續顯示有敵人的路線，只顯示最前面敵人的前方。 |
| 透明度 | 固定使用材質的 0.6。 | 0.2～0.5，隨剩餘路徑變短而提高。 |
| 網格更新 | `flowSpeed` 為 0 時不重建網格。 | 顯示中的路線每幀重建（路線只有 2 條，成本很小）。 |

### 遊戲呈現

- 出兵前，兩條路線都有淡淡的紅色箭頭（透明度 0.2）。
- 敵人出發後，敵人身後的箭頭消失，前方的箭頭繼續流動。
- 敵人越接近鍋爐，剩下的箭頭越清楚：剩一半時 0.4，剩 40% 以下為 0.5。
- 路線上的敵人全部被消滅，而且沒有下一波預告時，箭頭消失。

### 限制與待改善事項

- 每條路線只看最前面的敵人。後面的敵人還在路線前段時，它們腳下沒有箭頭。
- 同一條路線同時有預告（下一波）與行進中的敵人時，以行進中的敵人裁切，下一波的整條預告不會另外顯示。
- 透明度在剩 40% 時就到上限 0.5，前 60% 的路程變化較小（0.2 → 0.33）。需要線性變化可以改公式。
- 敵人偏離路線很遠（例如追打玩家）時，投影可能不準；行進距離只增不減，所以不會倒退，但可能略為超前。
- 實際觀感**尚未驗證**。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **39 項全數通過**（新增透明度公式測試）。 |
| PlayMode 測試 | **33 項全數通過**。改寫後的路標測試依序檢查：<br>• **出兵前：** 兩條路線顯示，透明度 0.2，RGB 為發光顏色。<br>• **出兵後：** 兩條路線持續顯示，沒有預告。<br>• **8 秒後：** 路徑一的行進距離增加超過 5 單位；透明度提高，且等於公式值；行進距離與最前面敵人的實際位置相差 3 以內；網格所有頂點都在行進距離之後（誤差 3）。<br>• **預告：** 第二、三波的預告照常。<br>• **最後：** 最後一波開始後沒有預告；敵人全部消滅後，所有箭頭隱藏。 |
| 截圖檢查 | 俯視截圖：出兵前，兩條路線從出生點一路都有箭頭。出兵約 15 秒後，出生點到最前面敵人之間沒有箭頭，敵人前方照常顯示。 |
| 實際遊玩中的觀感 | **尚未驗證** |

---

## 9 號塔初始彈藥 15、塔的彈藥條、數值條不受光照影響

> 2026-11-29 更新：使用者之後在編輯器中把 9 號塔的初始彈藥改為 25。測試改為讀取場景設定值，不再寫死 15。

- 紀錄日期：2026-11-29
- 狀態：**已完成**；實際觀感**尚未驗證**。
- 需求來源：使用者要求三項：
  - 為了劇情需求，9 號塔的初始彈藥只有 15。
  - 所有塔的血量條下方加上米黃色的彈藥量條。
  - 所有血量條不受光照影響。
- 實作時的假設（未另外詢問）：
  - **彈藥條的滿格：** 塔沒有彈藥上限，所以以 50 發（原本的初始量）為滿格。超過 50 發時維持全滿；9 號塔開場 15 發，顯示 30%。
  - **米黃色：** 暫定 RGB (0.96, 0.87, 0.62)。
  - **「所有血量條」：** 塔、玩家、3 號鍋爐、敵人的血量條，加上新的彈藥條，都改為不受光照影響。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Scenes/Level_1.unity` | `Tower_09` 的 `FixedTowerCombat.initialAmmo` 50 → 15。其餘塔維持預設 50。 |
| `Resources/WorldBars/WorldBarUnlit.mat`（新增） | 不透明的 URP Unlit 材質，作為數值條材質的樣板。放在 `Resources` 底下，確保輸出時包含 Unlit Shader。 |
| `Presentation/WorldHealthBar.cs` | 背景與填色改用 Unlit 材質，顏色在任何光照下都相同，背景與填色也不投射陰影。<br>• **顏色：** 原本的角色色（`PrototypeMaterialRole`）只取 Base Color，所以藍、紅等顏色與原本相同。<br>• **材質共用：** 同色的材質副本以靜態字典共用，不會每個條各建一份。<br>• **新增 API：** `Create(owner, offset, Color, width)` 多載、`CreateAttached`（在既有條的正下方掛另一條，跟著一起面向攝影機）、`SetFillColor`、`RoleColor`，以及 `Ratio`、`FillColor`、`FillRenderer` 屬性。 |
| `Gameplay/Towers/FixedTowerCombat.cs` | 血量條建立後，以 `CreateAttached` 在下方 0.22 單位建立「World Ammo Bar」。`Ammo` 改為屬性，每次改變（初始化、發射、裝填）都更新彈藥條。新增 `ammoBarCapacity`（50）、`ammoBarColor`（米黃色）欄位，以及 `AmmoBar`、`AmmoBarCapacity`。 |
| `Tests/PlayMode/Level1MechanicsPlayModeTests.cs`、`Level1CombatPlayModeTests.cs` | 初始彈藥的檢查改為 9 號塔 15、其餘 50；裝填測試改為 15 + 50 = 65；新增數值條測試（見驗證方式）。 |

### 可調整參數

| 元件／參數 | 目前值 | 用途 |
| --- | --- | --- |
| `Tower_09` 的 `FixedTowerCombat.initialAmmo` | 15 | 劇情需求的初始彈藥。 |
| `FixedTowerCombat.ammoBarCapacity` | 50（暫定） | 彈藥條全滿代表的鉚釘數。 |
| `FixedTowerCombat.ammoBarColor` | (0.96, 0.87, 0.62) | 彈藥條顏色。 |

### 遊戲呈現

- 每座塔的藍色血量條下方多一條米黃色彈藥條；發射時變短，裝填時變長。
- 9 號塔開場只有 15 發，彈藥條約三成，教學第一波中很快就會打完，引導玩家去撿鉚釘。
- 塔、玩家、鍋爐、敵人的血量條在陰影或天亮光照下顏色都相同，不再變暗。

### 限制與待改善事項

- 彈藥條以 50 發為滿格，裝填超過 50 發時看不出多出的量；塔旁的 3D 提示面板仍顯示實際數字。
- 數值條仍會被建築擋住（深度測試照常），只是不受光照影響。
- 實際觀感**尚未驗證**。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **39 項全數通過**。 |
| PlayMode 測試 | **34 項全數通過**。新增 `Bars_TowersShowBeigeAmmoBarBelowHealthAndAllBarsAreUnlit`：<br>• 每座塔的彈藥條掛在血量條底下、位置在下方、顏色為米黃色、比例等於彈藥 ÷ 50；9 號塔為 0.3；裝填 5 發後比例增加 0.1（最多 1）。<br>• 場上所有數值條（三座塔的血量與彈藥、玩家、鍋爐、生成的敵人）的材質都是 `Universal Render Pipeline/Unlit`。<br>既有測試的修改：<br>• 9 號塔初始為 15 發。<br>• 裝填後為 65 發，彈藥條全滿。<br>• 彈藥用完時彈藥條為空。 |
| 截圖檢查 | 9 號塔上方是藍色血量條，下方米黃色彈藥條約三成；左側 7 號塔的彈藥條全滿。 |
| 實際觀感 | **尚未驗證** |

---

## 第一關劇情資料化：劇情 JSON 移到 StreamingAssets、依 sequence 執行

- 紀錄日期：2026-11-29
- 狀態：**已完成**；實際遊玩流程**尚未驗證**。
- 2026-12-13 更新：所有對話已換成新劇本，`intro_cutscene`、`ammo_depleted_dialogue`、`unlock_remaining_towers`、`outro_cutscene` 已移除，任務二標題與說明已改寫。下文的台詞與對話 id 是當時的紀錄，詳見文末「第一關劇本更新：第 1～5 段」與「第一關劇本更新：第 6 段、殘敵提示、第 7 段」。
- 需求來源：使用者提供 `Ref/level_01_rusty_alley.json`（第一關劇情：對話、任務、波次、解鎖、巨獸階段、結尾），要求改成更合理的格式並放到 StreamingAssets。
- 原始檔 `Ref/level_01_rusty_alley.json` 沒有修改。

### 格式調整（`StreamingAssets/Levels/level1_rust_alley_story.json`）

| 原始格式 | 新格式與原因 |
| --- | --- |
| 對話與任務直接寫在 sequence 的每一步裡 | 對話（`dialogues`）與任務（`quests`）各自定義、帶 `id`，sequence 只以 `id` 引用。內容與流程分開，方便改文字或調整順序。 |
| 步驟類型混合（`dialogue_and_unlock`、`boss_wave` 內含 phases） | 拆成五種單純步驟：`dialogue`、`quest`、`wave`、`unlock`、`toast`。原本的 `dialogue_and_unlock` 拆成對話＋解鎖＋提示；`boss_wave` 拆成波次＋通訊＋任務 3a＋解鎖主閥門＋通訊＋任務 3b。 |
| `combat_wave` 重複寫敵人種類與出生點 | 波次內容只在波次 JSON 中定義，劇情只引用 `waveId`，避免兩份資料不一致。原始檔中的 `ash_soldier_basic`、`pipe_front`／`pipe_left`／`pipe_back` 與目前的波次資料不同（見限制）。 |
| 任務的完成條件沒有寫出 | 每個任務加上 `completion`：`repair_tower`、`load_ammo`、`boss_near`（含 `radius`）、`open_valve`，以及 `target`、`guideTarget`。 |
| 對話沒有區分是否打斷操作 | `mode`：`blocking`（停用操作、空白鍵換句、播完才往下）、`radio`（戰鬥中通訊、自動換句、不停用操作）。巨獸出現與巨獸靠近的兩段設為 `radio`，因為當下正在戰鬥。 |
| 欄位名稱混用（`level_id`、`event_id`） | 統一為 camelCase（`storyId`、`levelId`），與既有的波次 JSON 一致，可直接用 `JsonUtility` 解析。 |
| 結尾對話是 sequence 最後一步 | 改為 `victoryDialogueId`，在勝利時才播放（失敗時不播）。 |
| 一開始哪些東西鎖定沒有寫出 | 新增 `initiallyLocked`。 |

另外新增 `version: 1`。`levelId` 對應波次 JSON 的 `level1_rust_alley`；原本的 `level_01` 保留為 `storyId`。`levelName` 鏽巷燈芯、`playerCharacter`、`nextLevelId` 照原樣保留。所有台詞、任務標題與說明一字未改。

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Data/LevelStoryData.cs`（新增） | DTO（`LevelStoryDto`、`StoryDialogueDto`、`StoryLineDto`、`StoryQuestDto`、`StoryStepDto`）與 `LevelStoryParser`。解析後檢查以下項目，任何一項不符就回報錯誤：<br>• 版本、sequence 不可為空。<br>• 對話與任務 id 不可重複；對話模式、完成條件類型必須是支援的值。<br>• 需要目標的任務必須有 target，`boss_near` 的 radius 必須大於零。<br>• sequence 引用的對話與任務 id 必須存在，unlock 必須有 targets，toast 必須有文字。 |
| `Infrastructure/StreamingAssetsText.cs`（新增） | 讀取 StreamingAssets 文字檔：編輯器與本地執行檔直接讀檔；WebGL 用 `UnityWebRequest`（與波次 JSON 相同的方式）。 |
| `Gameplay/GameFlow/LevelStoryDirector.cs`（由 `Level1TutorialFlow.cs` 改名改寫，沿用原本的 GUID） | 劇情流程從寫死的步驟改為依 JSON 執行：<br>• **讀取與鎖定：** `Start` 讀取並解析 JSON，套用 `initiallyLocked`。<br>• **開始：** 關卡進入 Wave 時先暫停波次排程，再以協程依序執行 sequence。<br>• **wave 步驟：** 恢復排程，並把該波調到 `countdown` 秒內開始；`waitUntilCleared` 為 true 時，該波一開始就暫停排程，直到清除。<br>• **quest 步驟：** 每幀檢查完成條件並更新指引（身上有鉚釘時改用 `guideTargetWhenCarrying`）。<br>• **場景對照表：** JSON 中的 id 由 Inspector 的 `bindings` 對應到場景物件，解鎖時依物件上的元件設定 `RepairLocked` 或 `OpenLocked`。<br>• **勝利：** 等 2 秒（真實時間）後播放結尾對話，播完前 `IsBlockingResult` 為 true。<br>• **失敗：** 收起所有劇情畫面。<br>• **讀取失敗：** 記錄錯誤並恢復排程，關卡照常進行，只是沒有劇情與鎖定。<br>`SkipTutorial` 改名為 `SkipStory`。 |
| `Presentation/StoryDialogueBox.cs` | 每句上方顯示說話者（金色）。新增自動換句模式（`Play(lines, autoAdvanceSeconds)`），這個模式不使用空白鍵、也不顯示「空白鍵 繼續」。 |
| `Presentation/SystemToast.cs`（新增） | 系統提示：畫面上方、任務提示條下方，顯示指定秒數後淡出，暫停時停住。 |
| `Presentation/LevelResultPanel.cs` | 新增 `story` 欄位：勝利後等結尾對話播完才顯示面板。 |
| `Scenes/Level_1.unity` | `Level1_Systems/Tutorial` 改名為 `LevelStory`，劇情流程欄位改寫（JSON 路徑、參考與 6 筆 id 對照），新增 `SystemToast`，結算面板連上劇情流程。 |
| 測試 | 新增 EditMode `LevelStoryEditModeTests`（2 項）；`Level1TutorialPlayModeTests` 改名改寫為 `Level1StoryPlayModeTests`（4 項）；其他測試改用 `LevelStoryDirector.SkipStory`。 |

**場景 id 對照（`LevelStoryDirector.bindings`）**

| 劇情 id | 場景物件 |
| --- | --- |
| `tower_05`／`tower_07`／`tower_09` | `Tower_05`／`Tower_07`／`Tower_09` |
| `rivet_pile_zone09` | `RivetPile_Zone09` |
| `steam_pipe_valve_front` | `SteamVent_RoadA_North_Manual`（塔前的管線） |
| `steam_pipe_valve_road_b` | `SteamVent_RoadB_Manual` |

### 與先前教學流程的差異

| 項目 | 修改前 | 修改後 |
| --- | --- | --- |
| 劇情 | 佔位文字 test1～3 | 劇本中的開場 4 句，附說話者。 |
| 第一波清除後 | 直接出現任務二 | 先播放「彈藥打光」對話，再出現任務二。 |
| 第二波清除後 | 直接開放其餘塔 | 播放對話 → 開放 5、7 號塔 → 系統提示「其餘防禦塔已開放解鎖……」。 |
| 巨獸出現 | 沒有提示 | 通訊（自動換句）＋任務 3a「引誘巨獸靠近蒸汽管線」。 |
| 巨獸靠近 | 兩個手動蒸汽閥都開放，顯示自訂的「緊急任務」 | 只開放塔前主閥門（依劇本 `unlock_interactable`），通訊＋任務 3b「開啟高壓蒸汽管線！」。B 路的手動閥整關都不開放。 |
| 勝利 | 直接顯示結算 | 天亮 2 秒後播放結尾 5 句，播完才顯示結算面板。 |
| 任務文字 | 寫在場景 Inspector | 來自劇情 JSON。 |

### 可調整參數

| 位置 | 參數 | 目前值 |
| --- | --- | --- |
| 劇情 JSON | wave 步驟的 `countdown` | 5／10／30 秒 |
| 劇情 JSON | 任務 3a 的 `radius` | 25 |
| 劇情 JSON | radio 對話的 `lineSeconds` | 巨獸出現 6 秒、巨獸靠近 5 秒 |
| 劇情 JSON | toast 的 `seconds` | 4 秒 |
| `LevelStoryDirector` | `defaultRadioLineSeconds`／`defaultToastSeconds`／`victoryDialogueDelay` | 4／4／2 秒 |
| `LevelStoryDirector` | `bindings` | 見上表 |

### 限制與待改善事項

- **與劇本不一致、尚未實作的部分：**
  - **任務二的互動物件：** 劇本中的 `house_mo`、`stall_fin`、`boiler_kids`（民宅、攤位、鍋爐房小孩）場景中沒有。目前沿用 9 號防區的鉚釘箱，這三個 id 保存在 `plannedInteractables`，執行時不使用。
  - **出生點與敵人種類：** 劇本中的出生點 `pipe_front`／`pipe_left`／`pipe_back` 與敵人 `ash_soldier_basic` 沒有放進劇情 JSON。目前的波次只有左下角一個出生點與 `enemy_level0`。
  - **巨獸 boss_id：** 劇本為 `ash_behemoth`，目前的巨獸是 `enemy_boss`。
  - **台詞與數值的差異：** 任務 3a 說「普通攻擊無法破防」、通訊說「一般砲擊完全彈開了」；目前的數值是鉚釘傷害 90%、玩家攻擊不受影響，台詞與數值不一致。
  - **任務一描述中的「（0/1）」：** 固定文字，不會隨進度更新。
  - **關卡名稱：** 選關畫面的關卡名稱仍是波次 JSON 的「鏽巷」，劇本名稱「鏽巷燈芯」只存在劇情資料中。
  - **`nextLevelId`（level_02）：** 讀入但沒有使用，目前沒有第二關。
- **巨獸太早被打倒：** 巨獸在靠近主閥門前被打倒時，任務 3a 不會完成，劇情停在那一步。勝利後照常播放結尾對話。
- **radio 對話被取代：** radio 對話播放中若遇到新的對話，會直接被取代。
- **讀取檔案的程式碼：** `StreamingAssetsText` 與 `LevelScheduleLoader` 的讀檔方式相同但沒有共用。為了不更動既有的波次讀取與測試，沒有重構。
- **使用者在編輯器中的修改：** 9 號塔的 `initialAmmo` 由 15 改為 25，已保留。相關測試改為讀取場景設定值（`FixedTowerCombat.InitialAmmo`），不再寫死 15。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行。暫時的截圖測試只存在於副本中，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| 字型 | 劇情中的所有中文字都在現有字型子集中，不需重新產生。 |
| EditMode 測試 | **41 項全數通過**。新增 2 項：<br>• 劇情 JSON 可解析；波次步驟依序對應波次 JSON；sequence 順序符合劇本；開場 4 句、結尾 5 句；巨獸通訊為 radio。<br>• 解析器拒絕以下錯誤資料：版本錯誤、引用不存在的對話、不支援的步驟、不支援的對話模式、`boss_near` 缺 radius、`repair_tower` 缺 target。 |
| PlayMode 測試 | **35 項全數通過**。`Level1StoryPlayModeTests` 4 項（見下表）。 |
| 修正 | 路線箭頭測試第一次執行時逾時：加速期間第一波敵人在 82 秒攻破鍋爐（第三波 85 秒），排程停止。已在測試開頭把鍋爐血量調高，與其他測試相同。 |
| 截圖檢查 | 開場對話框上方有金色的「諾拉（通訊）」、下方台詞自動換行、右下「空白鍵 繼續 1/4」。任務提示顯示「重啟9號廢棄防禦塔」與說明，黃色指引線連到 9 號塔。系統提示顯示在任務提示下方（截圖時手動觸發）。 |
| 實際按鍵操作、radio 通訊的閱讀時間、結尾對話與天亮的銜接 | **尚未驗證** |

`Level1StoryPlayModeTests` 的 4 項：

| 測試 | 檢查內容 |
| --- | --- |
| 整段劇情 | 依序走完並逐段檢查：<br>• 所有劇情 id 都有場景物件。<br>• 對話的說話者與台詞來自 JSON。<br>• 任務完成前不出兵，波次期間暫停排程。<br>• 彈藥耗盡與解鎖對話的時機。<br>• 系統提示的文字。<br>• 巨獸通訊自動換句且不停用操作；任務 3a 沒有指引。<br>• 巨獸實際走到主閥門 25 內才開放主閥門，B 路的閥仍鎖定。<br>• 開閥後劇情結束。 |
| 勝利 | 快速走完劇情後勝利：結尾對話出現、說話者為葛雷夫、共 5 句；播放中結算面板不出現，播完才出現。 |
| 開場中失敗 | 對話框關閉，沒有結尾對話。 |
| 跳過劇情 | 塔與閥都不鎖定，排程不暫停。 |

---

## 開場劇情長按空白鍵 1 秒跳過

- 紀錄日期：2026-11-29
- 狀態：**已被取代**（2026-12-06）：長按跳過改為只用於開場鏡頭動畫，劇情文字只能每按一下換一句。見文末「長按跳過改為開場動畫；開場鏡位調整」。以下保留原始紀錄。
- 需求來源：使用者要求開場劇情可以長按空白鍵 1 秒跳過。
- 實作時的假設（未另外詢問）：
  - **「開場劇情」：** 指關卡開始後的開場對話（`intro_cutscene`）。開場鏡頭動畫（`LevelIntroSequence`）仍不能跳過。
  - **只開放開場對話：** 其他對話（彈藥耗盡、解鎖、結尾）不能長按跳過。
  - **短按改為放開時換句：** 為了和長按區分，可跳過的對話改成短按在「放開」時換一句；不可跳過的對話維持「按下」就換句。
  - **長按時間：** 以真實時間計算，不受慢動作影響。
  - **按鍵要在對話期間按下：** 對話出現前就按住的空白鍵不算（例如剛好在連續跳躍），避免一開始就被跳過。
- **沒有新增任何外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| 劇情 JSON | `intro_cutscene` 加上 `"skippable": true`。 |
| `Data/LevelStoryData.cs` | `StoryDialogueDto` 新增 `skippable`（只用於 blocking 對話）。 |
| `Infrastructure/GameInput.cs` | 新增 `AdvanceDialogueHeld`、`AdvanceDialogueReleased`（空白鍵）。 |
| `Presentation/StoryDialogueBox.cs` | `Play` 新增 `skippable` 參數。按鍵處理移到公開方法 `HandleAdvanceKey(pressed, held, released, deltaTime)`，由 `Update` 每幀呼叫，測試可直接呼叫：<br>• **不可跳過：** 按下就換句（與原本相同）。<br>• **可跳過：** 對話中按下後開始累計，按住滿 `holdToSkipSeconds`（1 秒）就呼叫 `SkipAll`（關閉並觸發 `Finished`）；未滿就放開則換一句。<br>文字框底邊新增 6 像素高的金色進度條顯示長按進度。可跳過時，提示改為「空白鍵 繼續｜長按 1 秒跳過　n/總數」。新增 `IsSkippable`、`SkipProgress`、`WasSkipped`。 |
| `Gameplay/GameFlow/LevelStoryDirector.cs` | 播放 blocking 對話時傳入 `skippable`。跳過與正常播完一樣進行下一步；跳過時通常還按著空白鍵，仍等放開後才恢復操作，不會觸發跳躍。 |

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| `StoryDialogueBox` | `holdToSkipSeconds` | 1 秒 | 長按跳過所需時間（真實時間）。 |
| `StoryDialogueBox` | `skipProgressColor` | 金色 | 進度條顏色。 |
| 劇情 JSON | 各對話的 `skippable` | 只有開場為 true | 哪些對話可跳過。 |

### 遊戲呈現

- 開場對話右下角顯示「空白鍵 繼續｜長按 1 秒跳過」。
- 短按空白鍵放開後換下一句；按住時文字框底邊的金色條由左往右填滿，滿 1 秒就關閉整段對話，直接出現任務一。

### 配合使用者修改的波次資料

使用者在編輯器外修改了 `StreamingAssets/Levels/level1_rust_alley.json`：

| 波次 | 修改後的配置 |
| --- | --- |
| 第一波 | 路徑一 4 隻 |
| 第二波 | 路徑一 8 隻、路徑二 2 隻 |
| 第三波 | 巨獸 1 隻（路徑一）＋路徑二 4 隻 |

資料沒有改回原本的值，以下三個寫死舊配置的測試改為依資料或不變的規則檢查：

- **`GateDefenseEditModeTests.Level1Schedule_HasTwoMinionWavesThenBossWave`：** 只檢查三波、依序開始、前兩波都是小兵、第三波有一隻走路徑一的巨獸、所有梯隊使用左下出生點與兩條既有路線。
- **`PathArrows_...`：** 預告與行進中的路線改為讀取波次 JSON 判斷，不再假設第一波走兩條路線。
- **`Level1_MinionsReachBoilerNorthDestroyItAndThenEverythingStops`：** 第一波已沒有走路徑二的敵人，改為測試開始時另外生成一隻走路徑二的敵人，檢查它經過東側斜路的轉彎點。

### 限制與待改善事項

- 開場鏡頭動畫仍不能跳過。
- 可跳過的對話改為放開時換句，按下到換句之間有一點延遲。
- 實際按鍵手感**尚未驗證**：批次模式無法模擬按鍵，測試直接呼叫 `HandleAdvanceKey`。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **41 項全數通過**。劇情測試新增：只有開場對話可跳過。 |
| PlayMode 測試 | **36 項全數通過**。<br>新增 `Story_HoldSpaceOneSecondSkipsTheOpening`：<br>• 對話開始前就按住的空白鍵不累計。<br>• 按住 0.4 秒時進度為 0.4 且不換句，放開後換到第二句。<br>• 再按住滿 1 秒時整段關閉、`WasSkipped` 為 true，接著進入任務一並恢復操作。<br>結尾對話測試新增：結尾不可跳過，按下即換句。 |
| 第一次執行 | 3 個 PlayMode 測試與 1 個 EditMode 測試失敗：其中 3 個是寫死舊波次配置（見上），1 個是新測試換句後才檢查說話者的錯誤。修正後全數通過。 |

---

## 開發規劃 6：起步加速、擊倒巨獸獎勵與建塔、寶石、物品欄、道路外側開關、背景城堡

依 `Ref/開發規劃6.txt` 與使用者確認的規則實作：
- 建塔：準心自由擺放，只能放在街區上，距玩家不超過 15。
- 新塔：建好立即運作，仍需鉚釘。
- 寶石：火 = 灼燒，風 = 緩速。
- T 鍵：依物品欄選取格決定行為。

### 1. 玩家起步加速

> **2026-12-17 已移除：** 依使用者要求改回固定速度，`accelerationTime`、`decelerationTime`、`NextSpeedRamp` 與對應的 EditMode 測試都已刪除，見「固定移動速度、主角站姿、丟扳手攻擊、天空迷霧、平台降低與假房子」。

- **功能目的：** 每次起步從靜止逐漸加速，約 0.5 秒到達最快速度。
- **使用技術：** 線性插值，靜態純函式 `PrototypePlayerController.NextSpeedRamp`，方便測試。沒有使用外部套件。
- **實作方式：**
  - `_speedRamp` 每幀增加 `deltaTime / accelerationTime`，上限 1。
  - 實際速度為 `moveSpeed × _speedRamp`。
  - 沒有方向輸入、重生、輸入被鎖定時，`_speedRamp` 歸零。
- **可調參數：** `accelerationTime`，預設 0.5 秒，暫定；0 表示不加速。
- **遊戲呈現：** 起步有短暫加速感；放開方向鍵立即停下。
- **限制：** 停下時沒有減速過程（規劃未要求）。

### 2. 擊倒第一隻巨獸：獎勵、開放建塔、60 秒建造階段、第二大波

- **功能目的：** 第一大波結束後給玩家資源與整備時間，再迎接第二大波（`wave_bonus_01~03`）。
- **使用技術：** 擴充劇情 JSON 格式與 `LevelStoryDirector`，並使用波次時鐘的 `HoldClock` / `AdvanceClockToNextWave`。
- **實作方式：**
  - 任務新增完成條件 `defeat_boss`，以及 `endWhenBossDefeated` 欄位：巨獸若在任務 3a / 3b 完成前被擊倒，這兩個任務直接結束，避免卡關。
  - 新增步驟：
    - `reward`：發放能量與物品，物品以 `itemId` 對照 `itemCatalog`。
    - `build_phase`：暫停排程，倒數期間在任務提示條顯示剩餘秒數。
  - wave 步驟新增 `holdSchedule`：該波開始後暫停排程，但劇情不等清除。`wave_03` 使用它，讓第二大波等到建造階段結束才開始。
  - 劇情順序：任務 3b 之後接
    1. 任務 3c「擊倒巨獸」
    2. 獎勵 500 能量與火、風寶石
    3. 解鎖 `tower_builder`、`gem_socket`
    4. 60 秒建造階段
    5. `wave_bonus_01`（倒數 0）
    6. 之後 `wave_bonus_02`、`wave_bonus_03` 依 startTime 差距，分別在 20 秒、55 秒後開始。
- **遊戲呈現：**
  - 擊倒巨獸時顯示獎勵提示，能量增加 500（另有巨獸本身的擊殺能量）。
  - 物品欄出現兩顆寶石。
  - 任務提示條顯示「整備時間」與倒數。
- **修改前後差異：** 原本打完 `wave_03` 並開啟蒸汽閥後，劇情就結束。
- **配合使用者的波次資料：**
  - `level1_rust_alley.json` 已有 6 波，`wave_bonus_01` 起使用 `enemy_level1`。
  - 場景 `EnemySpawner.enemyDefinitions` 原本只登錄 Level 0 與巨獸，導致關卡開始時報錯「使用未知敵人」。已補登錄 `EnemyLevel1`、`EnemyLevel2`。
- **限制：**
  - 只處理第一隻巨獸；`wave_bonus_03` 的兩隻巨獸沒有額外劇情。
  - 波次 JSON 的 `description` 仍寫「共三波」，這是使用者的檔案，未修改。

### 3. 建造防禦塔（`TowerBuilder`）

- **功能目的：** 擊倒巨獸後，玩家可用 300 能量在街區上自由建塔。
- **使用技術：**
  - `Physics.Raycast` 取得準心落點；圓周 8 點取樣確認整個塔底都在街區上。
  - `RoadNetwork.IsOnRoad`：點到道路中心線線段的距離，與「半寬 + 間距」比較。
  - `Physics.CheckCapsule` 檢查重疊。
  - 以停用的模板物件 `Instantiate` 新塔。
  - 沒有使用外部套件。
- **實作方式：**
  - B 切換建塔模式；建塔模式中停用玩家攻擊。
  - `EvaluatePlacement` 依序檢查，結果為 `BuildPlacementResult`：
    1. 街區地面（`buildableSurfaces`），不符為 NoSurface
    2. 道路，不符為 OnRoad
    3. 玩家距離 ≤ 15，不符為 TooFar
    4. 高低差 ≤ 1.5，不符為 Uneven
    5. 重疊，不符為 Blocked
    6. 能量，不符為 NotEnoughEnergy
  - 左鍵建造：扣款，複製 `Tower_BuildTemplate`（9 號塔的停用副本），設定塔號 11 起，啟用後登錄到 `TowerUpgradeInteractor`，最後離開建塔模式。
- **可調參數：** 以下皆為暫定值。
  - `buildCost`：300
  - `maxBuildDistance`：15
  - `roadClearance`：0.5
  - `maxHeightDifference`：1.5
  - `footprintRadius`
  - 模板的 `initialAmmo`：20，且 `startRepaired`
- **遊戲呈現：**
  - 半透明圓柱預覽：綠色表示可建，紅色表示不可建。預覽同時顯示射程圈。
  - HUD 顯示不可建的原因。
  - 新塔可升級、可裝填、可鑲嵌寶石。
- **限制：**
  - 道路判定以中心線近似，彎道外緣可能有誤差。
  - 新塔不能拆除或移動。
  - 新塔沒有出現在小地圖的特別標記（尚未驗證小地圖呈現）。

### 4. 寶石鑲嵌與狀態效果

- **功能目的：** 火、風寶石讓塔的鉚釘附加灼燒或緩速。
- **使用技術：**
  - `GemDefinition`（繼承 `ItemDefinition` 的 ScriptableObject）
  - `IGemEffectReceiver` 介面
  - 純 C# 類別 `EnemyStatusEffects`
  - `NavMeshAgent.speed` 乘上緩速倍率
- **實作方式：**
  - 選取寶石後，指向塔按 T，呼叫 `TowerUpgradeInteractor.TrySocketGem`。
  - `FixedTowerCombat.TrySocketGem` 的條件：塔存活、已修復、尚未鑲嵌。成功後從物品欄移除寶石，並在塔頂產生 `TowerGemVisual`（旋轉、上下浮動的菱形）。
  - 開火時，寶石傳給 `RivetProjectile`；命中時呼叫 `ApplyGemEffect`。
  - 灼燒：取較高的每秒傷害，重新計時。傷害透過 `TakeRivetDamage` 造成，所以套用巨獸 0.9 倍率。
  - 緩速：取較低的倍率，重新計時。
  - 敵人顏色優先順序：軟化 > 灼燒（橘）> 緩速（青綠）。
- **可調參數：** 以下皆為暫定值，位於 `Assets/Data/Items/`。
  - 火：每秒 5、持續 3 秒。
  - 風：速度 × 0.6、持續 2.5 秒。
- **遊戲呈現：** 塔的升級提示顯示寶石欄位（已鑲嵌的寶石名稱，或「未鑲嵌（T 鑲嵌X）」），以及鑲嵌成功或失敗的回饋。
- **限制：**
  - 寶石鑲嵌後無法取下或更換。
  - 沒有命中特效，只有敵人變色。

### 5. 物品欄（快捷列）

- **功能目的：** 顯示所有撿到的物品（鉚釘、寶石），以滾輪切換選取格。
- **使用技術：**
  - `PlayerInventory`：5 格，`Slot` 結構，提供 `Changed` / `SelectionChanged` 事件。
  - `InventoryHotbarView`：執行時建立的 uGUI。
  - `GameInput.HotbarScrollStep` 讀取滑鼠滾輪。
- **實作方式：**
  - `Add`：先疊加到同種物品的格子，再放進最左邊的空格。
  - `Remove`：從最右邊的格子開始扣。
  - `PlayerRivetCarrier` 改為把鉚釘存在物品欄（上限 50 不變）。
  - T 鍵依選取格決定行為：
    - 鉚釘：裝填
    - 寶石：鑲嵌
    - 空格：不動作
- **遊戲呈現：**
  - 畫面下方中央顯示 5 格，預設選取最左格。
  - 選取格有金色外框，上方顯示物品名稱。
  - 鉚釘在格子左下角顯示數量。
  - 劇情對話框上移（`bottomMargin` 48 改為 140），避免和物品欄重疊。
- **限制：** 物品不能丟棄或拖曳換格。

### 6. 蒸汽管線開關移到道路外側、連線提示

- **功能目的：** 開關不再擋在路中央；指向開關或管線時，顯示兩者的關聯。
- **使用技術：** `LineRenderer`、反向外殼描邊（`OutlineMeshUtility`）、`BoxCollider` 讓開關可被準心指到。
- **實作方式：**
  - `SteamVent` 新增 `valve` 子物件，`SteamVentVisual` 在該位置建立閥桿與手輪。
  - 開關位置：
    - `SteamVent_RoadA_North_Manual`：Terrace_07 側 (−15.34, 4.88, 70.75)
    - `SteamVent_RoadB_Manual`：Terrace_05 側 (63.10, 4.87, 58.78)
  - `SteamVentInteractor.AimedVent` 指向開關或管線都算；靠近其中一個（`interactionRadius` 內）就可按鍵開啟。
  - `SteamVentLinkHint`：指向時畫一條青色細線，從管線連到開關，並替兩者加上描邊。
  - 任務 3b 的指引改為指向開關（`steam_pipe_valve_front_switch`）。
- **遊戲呈現：** 開關立在道路旁的街區上；準心對準開關或管線時，出現細線與描邊。
- **限制：** 開關位置由程式一次性擺放，可在編輯器移動 `Valve` 子物件調整。

### 7. 閘門後方的 3D 城堡

- **功能目的：** 以 `Ref/3d_object` 的城堡模型作為閘門後方背景。
- **實作方式：**
  - 模型匯入到 `Assets/Art/Castle/`：`Castle.fbx`、33 張貼圖（最大 2048）、13 個 URP Lit 材質。
  - 場景新增 `Backdrop_UpperCity`：城堡縮放 1.5，以閘門 x=10 為中心，放在閘門後方（z 約 186）；另加一片沒有碰撞的地面。
  - 調整：原始材質使用金屬度貼圖，畫面幾乎全黑，已移除金屬度貼圖並把 smoothness 設為 0.35。
- **限制：**
  - 原始貼圖約 300 MB，會增加專案大小。
  - 城堡只是背景，沒有碰撞與 LOD。

### 修改的主要檔案

- **新增：**
  - `Data/ItemDefinition.cs`
  - `Data/GemDefinition.cs`
  - `Gameplay/Items/PlayerInventory.cs`
  - `Gameplay/Combat/IGemEffectReceiver.cs`
  - `Gameplay/Enemies/EnemyStatusEffects.cs`
  - `Gameplay/Towers/TowerBuilder.cs`
  - `Presentation/TowerGemVisual.cs`
  - `Presentation/InventoryHotbarView.cs`
  - `Presentation/SteamVentLinkHint.cs`
  - `Assets/Data/Items/*.asset`
  - 寶石、預覽、連線的材質
  - `Assets/Art/Castle/`
- **修改：**
  - `PrototypePlayerController`
  - `PrototypePlayerAttack`
  - `GameInput`
  - `PlayerRivetCarrier`
  - `FixedTowerCombat`
  - `FixedTower`
  - `RivetProjectile`
  - `EnemyAgent`
  - `TowerUpgradeInteractor`
  - `RoadNetwork`
  - `SteamVent`
  - `SteamVentVisual`
  - `SteamVentInteractor`
  - `LevelStoryData`
  - `LevelStoryDirector`
  - `GateDefenseHud`
  - `TowerUpgradePrompt`
  - `level1_rust_alley_story.json`
  - `Level_1.unity`
- **文件：** `Ref/基本設定統整.txt` 已全面更新，並新增「五、波次設定參數說明」。

### 驗證方式

使用者的 Unity 未開啟，因此直接在專案上以批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤。 |
| EditMode 測試 | **47 項全數通過**。<br>新增 `Plan6EditModeTests`，涵蓋：<br>• 加速曲線<br>• 物品欄疊加、空格與循環選取<br>• 鉚釘存放<br>• 寶石資產<br>• 灼燒總傷害與緩速到期<br>• 新步驟解析<br>劇情與波次測試已更新為 6 波。 |
| PlayMode 測試 | **40 項全數通過**。<br>新增 `Level1Plan6PlayModeTests`，涵蓋：<br>• 建塔：道路、距離、能量各項不可建原因，以及建造扣 300<br>• 寶石經 T 鍵鑲嵌與狀態效果<br>• 物品欄顯示<br>• 開關在道路外側與連線提示<br>• 城堡位置<br>劇情測試延伸至：擊倒巨獸 → 獎勵 → 解鎖 → 60 秒建造階段 → 第二大波，並確認 `wave_bonus_02` 約 20 秒後開始。 |
| 第一次執行 PlayMode | 36 項失敗：場景未登錄 `enemy_level1`，關卡開始即報錯。補登錄後剩 3 項，皆為寫死舊值（3 波）或測試取點錯誤，修正後全數通過。 |
| 畫面截圖 | 以暫時測試截圖確認以下項目（暫時測試已刪除）：<br>• 城堡位置<br>• 開關在路旁且連線與描邊顯示<br>• 建塔綠色預覽<br>• 物品欄（鉚釘 37、火、風，選取格外框）<br>• 塔頂寶石<br>• 新塔建成 |
| **尚未驗證** | 以下需在編輯器中實際遊玩確認：<br>• 實際按鍵與滾輪手感<br>• 起步加速體感<br>• 建塔預覽在各地形的判定準確度<br>• 灼燒與緩速的平衡<br>• 完整遊玩第二大波的難度 |

---

## 長按跳過改為開場動畫；開場鏡位調整

- 紀錄日期：2026-12-06
- 需求來源：
  - 使用者指出長按空白鍵應跳過「開場動畫」，劇情文字只能單按空白鍵繼續。
  - 開場初始鏡頭要放大一些，減少看到虛空的比例。
  - 看灰煙的鏡頭要改成從地圖內往外看。
- **沒有新增任何外部套件。**

### 修改前後差異

| 項目 | 修改前 | 修改後 |
| --- | --- | --- |
| 開場鏡頭動畫（`LevelIntroSequence`） | 不能跳過 | 長按空白鍵 1 秒（真實時間）跳過 |
| 開場對話（`intro_cutscene`） | 短按放開換句，長按 1 秒跳過整段 | 與其他對話相同：每按一下換一句，不能跳過 |
| 全圖鏡位 `IntroPose_Overview` | (0, 170, −150)，俯角 45° | (0, 135, −84.7)，俯角 51.6° |
| 出生點鏡位 `IntroPose_Spawn` | (−95, 22, −105)，從地圖外側（南方）看灰霧 | (−86.7, 29.3, −45.5)，俯角 32.2°、朝西南；從地圖內沿道路看灰霧 |

### 實作方式

- **`LevelIntroSequence`：**
  - 開場期間每幀呼叫 `HandleSkipKey(pressed, held, unscaledDeltaTime)`。按鍵要在開場期間按下才開始累計，按住滿 `holdToSkipSeconds` 就呼叫 `Skip()`，中途放開則歸零。
  - `Skip()` 的處理：
    1. 停止所有開場協程。
    2. 閘門直接放到關閉位置。
    3. 呼叫原本的 `Finish()`：隱藏覆蓋層、恢復灰霧設定、啟用跟隨攝影機與玩家操作、開始關卡。
  - 開場覆蓋層右下角顯示「長按空白鍵 跳過」，畫面底邊有金色長按進度條。
- **`StoryDialogueBox`：** 移除長按跳過、放開換句與進度條。`HandleAdvanceKey(bool pressed)` 按一下換一句。`Play` 不再有 `skippable` 參數。
- **其他移除：**
  - 劇情資料的 `skippable` 欄位：`StoryDialogueDto` 與 JSON 的 `intro_cutscene`。
  - `GameInput` 中對話用的 Held、Released，改為 `SkipIntroPressed` 與 `SkipIntroHeld`。
- **鏡位：** 只修改 `Level_1.unity` 中兩個鏡位 Transform 的位置與旋轉，仍可在 Scene View 調整。

### 可調整參數

- `LevelIntroSequence.holdToSkipSeconds`：1 秒，暫定。
- `skipHint`：提示文字。
- `skipProgressColor`：進度條顏色。

### 遊戲呈現

- 開場鏡頭動畫期間，右下角顯示跳過提示。按住空白鍵時底部進度條填滿，滿 1 秒後直接切到玩家視角，接著開場對話。
- 開場對話每按一次空白鍵換一句。
- 全圖鏡頭更貼近地圖，紅色虛空只剩上方兩角。
- 灰霧鏡頭位於地圖內的道路上方，朝西南看向出生點與道路盡頭的灰霧。

### 限制與待改善事項

- 跳過時若灰霧還沒噴發，灰霧會從無開始，而不是瞬間大量噴出。這不影響遊戲。
- 灰霧鏡頭的上方仍可看到一部分虛空背景（地圖外沒有遠景）。
- 實際按鍵手感**尚未驗證**：批次模式無法模擬按鍵，測試直接呼叫 `HandleSkipKey`。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| EditMode 測試 | **47 項全數通過**。已移除檢查 `skippable` 的斷言。 |
| PlayMode 測試 | **41 項全數通過**。 |
| 新增 `Intro_HoldSpaceOneSecondSkipsTheOpeningAnimation` | • 開場前就按住的不算。<br>• 按住 0.4 秒後放開會歸零。<br>• 按住滿 1 秒後開場結束、`WasSkipped` 為 true，閘門已落下，跟隨攝影機與操作已恢復，關卡進入波次階段。 |
| 改寫 `Story_OpeningDialogueAdvancesOneLinePerPressAndCannotBeSkipped` | • 持續按住 120 幀不換句，也不會跳過。<br>• 每按一下換一句，第 4 句後進入任務一。 |
| 開場鏡位截圖 | 以暫時測試截圖檢查全圖鏡頭，以及灰霧噴發中的出生點鏡頭（暫時測試已刪除）。原有開場動畫測試仍通過。 |

---

## Debug 模式：主選單開關與任務跳躍按鈕

- 紀錄日期：2026-12-06
- 需求來源：使用者要求加上 Debug 選項，Debug 模式中畫面右側顯示一直列按鈕，可分別跳到不同任務階段。
- 使用者確認的規則：
  - 開關放在主選單，記錄在 PlayerPrefs。
  - 原地跳躍，只能往後跳。
  - 只列任務。
- **沒有新增任何外部套件。**

### 功能目的

開發與測試時不必從頭玩，可直接跳到後面的任務，例如巨獸或建造階段。

### 使用技術

- **設定儲存：** `PlayerPrefs`。
- **介面：** 執行時建立 uGUI，透過 `RuntimeOverlayUi`：
  - 新增 `CreateButton`。
  - 新增 `EnablePointer`，為 Canvas 加上 GraphicRaycaster。
- **跳躍流程：** 協程。

### 實作方式

- **`DebugSettings`（Infrastructure）：** 靜態屬性 `Enabled`，存於 PlayerPrefs `debug_mode_enabled`。
- **`MainMenuController`：** 左下角建立「Debug 模式：開／關」按鈕，按下切換設定。`showDebugToggle` 可關閉此按鈕。
- **`StoryDebugPanel`：** 位於 Level_1 的 `Level1_Systems/StoryDebugPanel`。
  - Debug 模式關閉時，元件在 Awake 停用。
  - 劇情讀取完成後，依 `LevelStoryDirector.QuestStepIndices` 為每個任務建立一顆按鈕，排在畫面右側、垂直置中。
  - 目前步驟的按鈕顯示金色；已經過的任務與目前任務的按鈕停用。
  - 遊戲中游標被鎖定，按住左 Alt 才會釋放游標，同時停用滑鼠視角與攻擊；放開後恢復。
- **`LevelStoryDirector.DebugJumpTo(stepIndex)`：**
  1. 停止目前的 sequence，收起對話、任務提示、指引，並暫停排程。
  2. 目標之前、到目前步驟為止的步驟不播放，但保留結果：
     - unlock、reward 直接套用。
     - quest 的結果直接成立（`repair_tower` 修好目標塔）。
     - dialogue、toast、build_phase 略過。
  3. 波次處理：
     - 目標之前最近的 wave 步驟若不等待清除（第一關是巨獸波 `wave_03`），視為目標任務的戰場：尚未開始就以倒數 0 立即開始；已經開始就保留場上敵人。
     - 其他中間的波次由 `WaveDirector.DebugSkipWave` 標記為已開始但不生成敵人，並以 `DebugClearField` 清除場上敵人（不給擊殺能量）。
  4. 從目標步驟繼續執行劇情。
- **`WaveDirector`：** 新增 `IsWaveStarted`、`DebugSkipWave`、`DebugClearField`。
- **`GameInput`：** 新增 `DebugCursorHeld`（左 Alt）。

### 遊戲呈現

- 主選單左下角有切換按鈕。
- 開啟 Debug 模式後進入第一關，畫面右側顯示「Debug：跳到任務（按住左 Alt 點選）」，下方 5 顆任務按鈕（後續已改為 6 顆，見「任務 4：抵禦剩餘敵軍；Debug 跳躍設定能量」）。
- 按下按鈕後立即進入該任務，任務提示條隨之更新。

### 可調整參數

`StoryDebugPanel` 的以下欄位，皆為暫定值：

- 按鈕寬度 380、按鈕高度 52、按鈕間距 8、右側邊距 16、字級 22
- 按鈕顏色、目前步驟顏色

### 限制與待改善事項

- 只能往後跳。往前需要重新進入關卡。
- 停用按鈕與一般按鈕的顏色差異不大。
- 跳過時不重現任務過程的副作用：
  - 跳過 `open_valve` 不會開啟蒸汽閥。
  - 跳過「裝填彈藥」不會改變彈藥。
- Debug 設定存在玩家電腦的 PlayerPrefs，正式發佈時需要決定是否隱藏主選單的按鈕（`showDebugToggle`）。
- 實際用滑鼠點擊與左 Alt 釋放游標**尚未驗證**：批次模式無法模擬滑鼠，測試直接呼叫 `Jump` 與 `onClick.Invoke`。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤。 |
| EditMode 測試 | **47 項全數通過**。 |
| PlayMode 測試 | **44 項全數通過**。<br>新增 `StoryDebugPanelPlayModeTests` 三項：<br>• 主選單切換按鈕：左下角，切換設定與文字。<br>• Debug 關閉時不顯示面板。<br>• 依序跳到任務 2、3a、3c：<br>　– 任務 2：塔已修好，第一波略過，場上無敵人，不能往回跳。<br>　– 任務 3a：其餘塔已開放，巨獸波立即開始，排程維持暫停。<br>　– 任務 3c：巨獸保留，蒸汽閥已開放。<br>　– 擊倒巨獸後照常發放獎勵並進入建造階段，所有按鈕停用。 |
| 畫面截圖 | 以暫時測試確認右側按鈕列的位置、文字與目前任務的金色標示（暫時測試已刪除）。 |

---

## 可提升項目調整：停止減速、寶石特效、建塔判定、城堡資源、外圍遠景

- 紀錄日期：2026-12-06
- 需求來源：使用者同意先進行「可提升項目」中除了 Debug 按鈕強化與字型補字以外的五項。
- **沒有新增任何外部套件。**

### 1. 停止減速

> **2026-12-17 已移除：** 與起步加速一起刪除，放開方向鍵立即停下。

- **修改前後差異：** 原本放開方向鍵立即停下；現在沿最後的移動方向滑行，在 `decelerationTime` 秒內線性減速到 0。重生或輸入被鎖定時仍立即歸零。
- **實作方式：**
  - `PrototypePlayerController.NextSpeedRamp` 新增減速參數，放開時改為遞減。
  - 有輸入時記錄世界座標的移動方向 `_moveDirection`；沒有輸入時沿用該方向。
- **可調參數：** `decelerationTime`，0.15 秒，暫定。0 表示立即停下。

### 2. 寶石命中與狀態特效

- **使用技術：** 執行時建立的 `ParticleSystem`，使用加亮粒子材質 `Fx_MuzzleFlash`。
- **實作方式：**
  - `EnemyAgent` 新增 `GemEffectApplied` 事件。
  - `EnemySpawner` 新增欄位 `statusEffectMaterial`；生成敵人時加上 `EnemyStatusEffectVisual`。
  - `EnemyStatusEffectVisual` 每幀讀取 `EnemyStatusEffects`，開關以下特效：
    - 命中時：一次噴出 24 顆寶石顏色的火花。
    - 灼燒中：身上往上飄的火星。
    - 緩速中：腳下一圈旋轉、緩慢下落的光點。
  - 特效顏色取自寶石的 `IconColor`。
- **限制：** 命中火花很短暫，截圖中沒有拍到，只以測試確認有發射。灼燒與緩速特效已從截圖確認。

### 3. 建塔判定與格線對齊

- **修改前後差異：** `RoadNetwork.IsOnRoad` 原本用道路中線估算；現在以實際產生的路面網格三角形判斷，含轉角圓弧與路口圓角。
- **實作方式：**
  - 重建網格時記錄每個三角形的 XZ 外框，用來快速排除。
  - margin 大於 0 時，再檢查半徑 margin 圓周上的 12 個取樣點。
  - 網格尚未產生時，仍使用原本的中線估算。
- **建塔對齊：** `TowerBuilder` 新增 `snapSize`（1 單位，暫定），準心位置先對齊格線再判斷。
- **限制：** 圓周取樣比路面窄的細節（小於取樣間距）可能漏判；第一關的道路寬約 10，沒有此問題。

### 4. 城堡資源

- **處理內容：**
  - 刪除 11 張沒有使用的 MetallicSmoothness 貼圖（材質已移除金屬度貼圖）。
  - 其餘 22 張貼圖由 4096×4096 縮小為 1024×1024：以 Unity 批次模式在專案副本上分兩次雙線性縮小，保留原始資料，不做色彩空間轉換。
  - 匯入上限改為 1024。
  - `Assets/Art/Castle/Textures` 由約 263 MB 降到約 19 MB。原始檔仍在 `Ref/3d_object`。
- **LOD：** 沒有加入。城堡是固定的背景，畫面中一直可見，而且沒有低面數模型可切換；若之後效能有問題，需要另外製作低模。

### 5. 地圖外圍遠景（遮住虛空）

- **實作方式：** 新增 `CityBackdrop` 元件，放在 `Backdrop_UpperCity/Backdrop_City`。
  - 以 `[ExecuteAlways]` 即時產生 DontSave 網格，編輯器中也看得到，但不寫入場景檔。
  - 網格分兩個子網格：
    - 建築：以固定種子在地圖範圍外隨機擺放的方塊剪影，面向地圖中心，避開城堡區域。
    - 地面：低於地圖的一大片暗色地面。
  - 沒有碰撞，不投射陰影。
  - 新材質：`Env_CitySilhouette`、`Env_OuterGround`。
- **可調參數：** 以下皆為暫定值。
  - 地圖範圍半徑：±140
  - 外半徑：340
  - 避開區域：城堡
  - 建築數量：170
  - 種子：7
  - 底面：12～32
  - 高度：20～75
  - 地面：大小 1100，高度 −23
- **遊戲呈現：** 全圖鏡頭、灰霧鏡頭與遊戲中的視角，原本的紅色虛空改為暗色城市剪影與地面；天空仍是原本的暗紅色。
- **限制：** 建築是單色方塊，沒有窗戶或細節。

### 驗證方式

使用者的 Unity 編輯器開著，所以在專案副本上以批次模式執行，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤或警告。 |
| EditMode 測試 | **47 項全數通過**。加速測試新增減速：一半時間為一半速度、不會變負、0 表示立即停下。 |
| PlayMode 測試 | **47 項全數通過**。<br>新增 `Level1PolishPlayModeTests` 三項：<br>• 生成的敵人帶有特效。命中時發射火花，灼燒與緩速期間特效播放，效果結束後停止。<br>• 路面網格三角形中心都判定在路上、網格外不在路上，排氣孔與開關的判定不變；格線對齊。<br>• 遠景建築超過 100 棟，所有建築頂點都在地圖範圍與城堡區域外，沒有碰撞、不投射陰影，地面低於地圖最低處。 |
| 畫面截圖 | 已確認以下畫面（暫時測試已刪除）：<br>• 全圖、灰霧、側面、城堡方向的遠景<br>• 縮小後的城堡貼圖外觀<br>• 灼燒與緩速粒子 |
| **尚未驗證** | • 停止減速的實際手感<br>• 特效在實際戰鬥中的辨識度與效能（大量敵人同時灼燒時） |

---

## 任務 4：抵禦剩餘敵軍；Debug 跳躍設定能量

- 紀錄日期：2026-12-06
- 需求來源：使用者要求把擊倒巨獸之後的內容稱作「任務 4：抵禦剩餘敵軍」，加入 Debug 跳躍欄；每次跳躍將能量設為該進度之前能從敵軍獲得的能量總和。
- **沒有新增外部套件。**

### 功能目的

- 擊倒巨獸後的獎勵、建造階段與其餘波次原本沒有任務提示。現在歸為任務 4，玩家在第二大波期間看得到目標。
- 讓 Debug 跳躍後的能量接近正常遊玩到該進度時的狀況，方便測試建塔與升級。

### 實作方式

- **劇情資料（`level1_rust_alley_story.json`）：**
  - 新任務 `quest_04_defend_remaining`，標題「抵禦剩餘敵軍」，完成條件 `clear_all_waves`。
  - `sequence` 最後（`wave_bonus_01` 之後）加入此任務步驟。
  - 每個任務新增 `number` 欄位（1、2、3a、3b、3c、4），Debug 按鈕以此顯示編號。
  - 任務 4 設 `beginsAfter: quest_03c_defeat_boss`：任務 3c 之後的所有步驟（獎勵、開放建塔、建造階段、波次）都屬於任務 4。
- **`LevelStoryData`：**
  - `StoryQuestDto` 新增 `number`、`beginsAfter` 與完成條件常數 `ClearAllWaves`。
  - 解析時接受 `clear_all_waves`（不需要 target），並檢查 `beginsAfter` 指向已定義的任務。
- **`LevelStoryDirector`：**
  - `clear_all_waves` 以 `WaveDirector.IsScheduleComplete`（已觸發 AllWavesCompleted）判斷。
  - 所有波次清除時，勝利與任務 4 完成發生在同一幀。勝利處理會停止劇情，所以此時若停在最後一個步驟且任務已達成，`IsSequenceFinished` 設為 true。
  - `GetDebugJumpIndex`：任務有 `beginsAfter` 時，跳躍落點為該任務步驟的下一步。任務 4 的落點是獎勵步驟。
  - `DebugJumpTo` 修改：
    - 跳過「擊倒巨獸」任務時，巨獸波不再視為進行中的戰場，場上敵人一併清除。
    - 中間的獎勵步驟只發放物品，不加能量。
    - 跳躍完成後呼叫 `GetDebugEnergyBefore`，直接設定能量。
  - `GetDebugEnergyBefore(stepIndex, excludedWaveIndex)` 計算以下兩項總和：
    - 目標之前所有波次的擊殺能量（不含仍在進行的戰場波次）。
    - 目標之前 reward 步驟的能量。
- **其他：**
  - `WaveDirector.GetWaveRewardTotal(waveId)`：依波次資料與 `EnemySpawner.GetReward` 計算整波擊殺能量。
  - `ResourceWallet.DebugSetBalance`。
  - `StoryDebugPanel`：按鈕儲存跳躍落點，標籤改用任務編號。

### 遊戲呈現

- 建造階段結束、第二大波開始後，任務提示條顯示「抵禦剩餘敵軍」。所有波次清除即勝利，結尾對話照舊。
- Debug 面板共 6 顆按鈕：任務 1、2、3a、3b、3c、4。
- 按「任務 4」會清除巨獸與場上敵人，發放火、風寶石並開放建塔，然後從 60 秒建造階段開始。
- 每次跳躍後的能量（以目前數值計算）：

| 跳到 | 能量 |
| --- | --- |
| 任務 1 | 0 |
| 任務 2 | 400 |
| 任務 3a、3b、3c | 1400（巨獸波仍在進行，不計入） |
| 任務 4 | 2200 + 巨獸獎勵 500 = 2700 |

### 限制與待改善事項

- 依需求，能量是「設定」而不是累加：
  - 不含初始能量 100。
  - 跳躍前在進行中波次擊殺所得的能量會被覆蓋。
- 巨獸獎勵 500 不是擊殺能量，但屬於擊倒巨獸的報酬，所以計入。若只算擊殺能量，任務 4 為 2200。
- 建造階段的提示條仍顯示「整備時間」標題，任務 4 的提示條在建造階段結束後才出現。

### 驗證方式

使用者的編輯器開著，所以在專案副本上以批次模式執行，副本已刪除。

| 項目 | 結果 |
| --- | --- |
| 編譯 | 沒有錯誤。 |
| EditMode 測試 | **47 項全數通過**。劇情解析測試新增：步驟順序含任務 4，以及任務 4 的編號、標題、完成條件、`beginsAfter`。 |
| PlayMode 測試 | **48 項全數通過**。<br>• 跳躍測試改為 6 顆按鈕，並檢查「任務 3a」「任務 4：抵禦剩餘敵軍」的標籤，以及跳到任務 2、3a 後的能量。<br>• 新增 `Panel_JumpToQuest4StartsAfterBossWithEnemyEnergy`：從 3a 跳到 4 後巨獸清除、建造階段開始、可建塔，能量為前三波擊殺能量加 500；建造階段結束後任務 4 顯示。<br>• 完整劇情測試改為等到任務 4 出現、提示條標題為「抵禦剩餘敵軍」。<br>• 快速通關測試確認勝利後 `IsSequenceFinished` 為 true，結尾對話照常播放。 |
| **尚未驗證** | Debug 面板 6 顆按鈕在實際畫面中的排列（沒有截圖，只以測試確認位置順序）。 |

---

## 第一關劇本更新：第 1～5 段

- 紀錄日期：2026-12-13
- 狀態：**已完成**（第 1～5 段）。第 6 段「解決巨獸」與第 7 段「城主府來人收尾」當時依使用者要求沒有修改；同日稍後已加入，見下一節「第一關劇本更新：第 6 段、殘敵提示、第 7 段」。
- 需求來源：使用者提供 `黃銅燈芯_第一關_劇本.docx`，要求把遊戲劇本換成新劇本，第 6 段開始不要改。
- 使用者確認的處理方式：
  - **塔的順序：** 玩法不動（仍是任務一先修 9 號塔，第二波後開放 5、7 號塔），新劇本中的 7 號與 9 號對調以配合現有玩法。
  - **補彈藥：** 新劇本沒有「鉚釘打光、找老墨和鰭嬸」的對話。保留任務二，刪除對話，任務文字不再提到居民。
  - **旁白卡與情境句：** 全部放進對話框，說話者欄顯示「旁白」。
  - **第 1 段時機：** 維持現有流程，開場鏡頭動畫結束後才播。
- **使用技術：** 只修改劇情資料 `StreamingAssets/Levels/level1_rust_alley_story.json`，沿用既有的 `LevelStoryDirector`／`StoryDialogueBox`，沒有修改遊戲程式碼；沒有使用外部套件。字型子集以既有的 `Tools/Fonts/build_cjk_font.py` 重新產生。

### 劇本與遊戲流程對照

| 劇本 | 對話 id（模式） | 播放時機 |
| --- | --- | --- |
| 旁白卡：前情提要、第一關・鏽巷燈芯、地區規則 | `intro_prologue`（blocking，9 頁） | 開場鏡頭動畫結束後 |
| 第 1 段：廢鍋爐管路、警報、天空裂開 | `intro_segment_01`（blocking，8 句） | 緊接旁白卡 |
| 第 2 段：灰兵進攻、看見 9 號廢塔 | `intro_segment_02`（blocking，9 句） | 緊接第 1 段；播完開放 9 號塔、出現任務一 |
| 第 3 段前半：割斷封條、諾拉修塔、塔亮起開火 | `segment_03_tower_09`（blocking，4 句） | 任務一完成（9 號塔修好）後，第一波倒數前 |
| （無對話） | — | 第一波清除後直接出現任務二 |
| 第 3 段中段：分頭打開五號和七號塔 | `segment_03_remaining_towers`（blocking，2 句） | 第二波清除後；播完開放 5、7 號塔 |
| 第 3 段結尾＋第 4 段：歡呼、巨獸爬出、鉚釘彈開 | `boss_spawn`（radio，6 句，每句 6 秒） | 第三波（巨獸波）開始時 |
| 第 5 段：巨獸怕蒸汽、諾拉去開主閥 | `boss_near_pipe`（radio，5 句，每句 5 秒） | 巨獸走到塔前主閥門 25 單位內，開放主閥門時 |
| 第 6、7 段 | 當時未修改；已由下一節加入 | — |

### 修改內容

| 檔案 | 內容 |
| --- | --- |
| `StreamingAssets/Levels/level1_rust_alley_story.json` | • 移除 `intro_cutscene`、`ammo_depleted_dialogue`、`unlock_remaining_towers`。<br>• 新增 `intro_prologue`、`intro_segment_01`、`intro_segment_02`、`segment_03_tower_09`、`segment_03_remaining_towers`。<br>• `boss_spawn`、`boss_near_pipe` 沿用 id 與模式，內容換成新劇本。<br>• 任務二：標題「搜集替代彈藥與零件」→「補充砲塔彈藥」，說明改為「前往鉚釘箱拿取鉚釘，並返回補充 9 號塔」。<br>• `sequence`：開場改為三段對話；任務一之後加入第 3 段前半；第一波後的對話移除；第二波後的對話換成第 3 段中段。波次、解鎖、任務、獎勵與建造階段不變。 |
| `Resources/Fonts/NotoSansTC-Regular-Subset.ttf` | 重新產生，補上新劇本用到的「・」（U+30FB）。其他新字原本就在子集中。 |
| `Tests/EditMode/LevelStoryEditModeTests.cs` | 步驟順序與各段句數改為新劇本；確認彈藥耗盡對話已移除、`boss_near_pipe` 為 radio。 |
| `Tests/PlayMode/Level1StoryPlayModeTests.cs` | 完整劇情測試改為依序檢查旁白卡、第 1、2 段、修好 9 號塔後的第 3 段前半、第一波後直接進入任務二，以及第二波、巨獸出現、巨獸靠近時的新台詞。開場測試改為三段對話逐句換句。`AdvanceToEnd` 改為只播完目前這段（原本的迴圈會接著把緊接開始的下一段也播完）。 |

**與原文的差異（台詞以外的部分照原文）：**

- 7、9 號對調：「掛著「9」號牌的廢塔」「維克割斷九號塔的封條」「九號塔的觀景窗亮起橘光」「兩人分頭打開五號和七號塔」「七號是我修的」。
- 原文第 3 段的「七號塔的觀景窗亮起橘光，鉚釘砲開火。灰兵還在從裂口掉下來，兩人分頭打開五號和九號塔。」拆成兩句，分屬兩個播放時機。
- 兩句過長的旁白（63、67 字）在句號處各拆成兩頁，文字不變。對話框寬約 31 個字，原本會換成三行、超出文字區；拆開後最長一頁 52 字（兩行）。
- 劇本的段落標題（例如「天空裂開前＋正在裂開｜東鏽巷・廢鍋爐管路｜夜」）與登場角色表沒有放進遊戲。

### 遊戲呈現

- 開場鏡頭動畫結束後，對話框依序顯示旁白卡、第 1 段、第 2 段，共 26 頁，每按一次空白鍵換一頁，期間不能操作。說話者欄顯示「旁白」「維克」「諾拉」「維克（自白）」「灰兵」。
- 修好 9 號塔後先播 4 句第 3 段前半，播完才開始第一波倒數。
- 巨獸出現與靠近主閥門的兩段維持戰鬥中自動換句、不停用操作。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| 劇情 JSON | `boss_spawn.lineSeconds` | 6 秒（暫定，沿用舊值） | 第 4 段每句顯示時間；6 句共 36 秒。 |
| 劇情 JSON | `boss_near_pipe.lineSeconds` | 5 秒（暫定，沿用舊值） | 第 5 段每句顯示時間；5 句共 25 秒。 |

### 限制與待改善事項

- **劇情與畫面的時間差：**
  - 第 1 段的警報、天空裂開、閘門落下，在畫面上已由開場鏡頭動畫演完，台詞在動畫之後才出現（依使用者選擇）。
  - 第 3 段「三座塔守住街口，裂口不再掉下灰兵」放在第三波開始時播放，但第三波除了巨獸還有 4 個灰兵。
  - 第 3 段中段「兩人分頭打開五號和七號塔」「七號是我修的」在玩家實際修好 5、7 號塔之前播放；遊戲中兩座塔都由玩家修。
  - 第 5 段的「巨獸踩斷路邊的鍋爐管」只有文字，沒有對應的演出；諾拉去開主閥、維克撬開四個接頭，在遊戲中仍是玩家開一個塔前主閥門（任務 3b）。
- **任務文字：** 任務 3a「普通攻擊無法破防，等待巨獸靠近塔前的蒸汽管線」在第 5 段「牠怕蒸汽」之前就提到蒸汽管線，沒有修改。任務二的 `plannedInteractables`（`house_mo`、`stall_fin`、`boiler_kids`）是舊劇本的規劃，執行時不使用，保留未刪。
- **radio 對話被取代：** 巨獸若在第 4 段 36 秒播完前就走到主閥門，第 4 段會被第 5 段取代。測試中巨獸約 54 秒（遊戲時間）才到，但玩家若讓巨獸更早到達（例如被推進），仍可能發生。
- ~~**結尾：** 第 6、7 段沒有修改，舊結尾仍提到新劇本中沒有出現的老墨與廣播。~~ 已由下一節換成第 7 段。

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 台詞比對 | 以腳本把 docx 第 1～5 段與旁白卡的每一句和 JSON 比對：除了上述 7、9 號對調與拆句外，全部一字相同。 |
| 字型 | 檢查新劇情的所有字元：原子集只缺「・」，重新產生後涵蓋。 |
| EditMode 測試 | **47 項全數通過**（含更新後的 `LevelStoryEditModeTests` 與字型涵蓋測試 `GameFontEditModeTests`）。 |
| PlayMode 測試 | **48 項全數通過**（含 `Level1StoryPlayModeTests` 4 項與 Debug 面板跳躍測試）。拆分長旁白前後各跑一次，兩次皆全數通過。 |
| 巨獸到達時間 | 在完整劇情測試中暫時記錄：第三波開始到巨獸進入主閥門 25 單位內約 54 秒（遊戲時間），長於第 4 段的 36 秒。記錄程式已移除。 |
| 對話框排版 | 只以字數計算（寬約 31 字、文字區約兩行），**尚未截圖驗證**。 |
| 實際按鍵遊玩、閱讀節奏 | **尚未驗證** |

---

## 第一關劇本更新：第 6 段、殘敵提示、第 7 段

- 紀錄日期：2026-12-13
- 狀態：**已完成**。
- 需求來源：使用者要求第 6 段播放結束後多一個提示，然後開始剩下的波次；全部完成之後再播放第 7 段。
- 使用者確認的處理方式：
  - **順序：** 擊倒巨獸 → 第 6 段 → 獎勵與開放建塔 → 60 秒整備時間 → 提示 → 剩下的波次。保留原本的獎勵與整備時間。
  - **提示文字：** 使用者原文為「請繼續殘餘敵黨！」，確認後補上動詞，改為「請繼續消滅殘餘敵黨！」。
- 第 6、7 段台詞取自 `黃銅燈芯_第一關_劇本.docx`，一字未改；第 7 段最後加上劇本結尾的「第一關・完」（旁白，不含 ◆ 符號）。
- **使用技術：** 只修改劇情資料，沿用既有的 `dialogue`、`toast` 步驟與 `victoryDialogueId`，沒有修改遊戲程式碼；沒有使用外部套件。新台詞的字元都已在字型子集中，不需重新產生。

### 修改內容

| 檔案 | 內容 |
| --- | --- |
| `StreamingAssets/Levels/level1_rust_alley_story.json` | • 新增 `segment_06_boss_defeated`（blocking，4 句）。<br>• 舊結尾 `outro_cutscene`（葛雷夫要銬人、老墨與居民、廣播、諾拉通訊）換成 `segment_07_outro`（blocking，5 句），`victoryDialogueId` 指向它。<br>• `sequence`：任務 3c（擊倒巨獸）之後加入第 6 段對話；建造階段之後、`wave_bonus_01` 之前加入 toast「請繼續消滅殘餘敵黨！」（4 秒）。 |
| `Tests/EditMode/LevelStoryEditModeTests.cs` | 步驟順序加入第 6 段與提示；檢查提示文字與位置、第 6 段 4 句、第 7 段 5 句、`victoryDialogueId`。 |
| `Tests/PlayMode/Level1StoryPlayModeTests.cs` | 完整劇情測試：擊倒巨獸後先出現第 6 段（不能操作、尚未開放建塔、建造階段未開始），播完才發獎勵；任務 4 出現時提示為「請繼續消滅殘餘敵黨！」。勝利測試：結尾第一句為旁白「閘門升起……」。 |
| `Tests/PlayMode/StoryDebugPanelPlayModeTests.cs` | 擊倒巨獸與跳到任務 4 之後，先播完第 6 段再檢查建造階段與能量。新增 `FinishDialogue` 輔助方法。 |

### 修改前後差異

| 時機 | 修改前 | 修改後 |
| --- | --- | --- |
| 擊倒巨獸 | 立即發獎勵、開放建塔、進入整備時間 | 先播第 6 段，播完才發獎勵、開放建塔、進入整備時間 |
| 整備時間結束 | 直接開始第二大波，出現任務 4 | 顯示提示「請繼續消滅殘餘敵黨！」，同時開始第二大波，出現任務 4 |
| 勝利 | 2 秒後播舊結尾 5 句 | 2 秒後播第 7 段 5 句，播完才顯示結算面板 |
| Debug 跳到任務 4 | 從獎勵開始 | 從第 6 段開始（任務 4 的 `beginsAfter` 落點是任務 3c 的下一步，現在是第 6 段）；能量先設為前三波擊殺能量，第 6 段播完後照常加上獎勵 500，總額與修改前相同 |

### 遊戲呈現

- 巨獸倒下後畫面下方出現第 6 段對話，按空白鍵換句，期間不能操作。
- 整備時間倒數結束時，畫面上方出現「請繼續消滅殘餘敵黨！」4 秒，任務提示條同時換成「抵禦剩餘敵軍」。
- 所有波次清除後約 2 秒播放第 7 段，最後一句「第一關・完」，播完顯示結算面板。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| 劇情 JSON | 殘敵提示的 `seconds` | 4 秒（暫定，與其他提示相同） | 提示顯示時間。 |

### 限制與待改善事項

- **第 6 段播放時場上可能還有敵人：** 巨獸波（`wave_03`）另有 4 個灰兵。第 6 段是 blocking 對話，只停用玩家操作，不暫停遊戲；若灰兵還沒被消滅，對話期間會繼續前進、被塔攻擊。
- **第 6 段的畫面：** 「四道蒸汽交叉噴」「諾拉渾身濕透跑回來」只有文字，沒有對應演出；遊戲中只有玩家開啟的一個主閥門。
- **第 7 段的畫面：** 閘門升起、葛雷夫出場、許可證等只有文字，沒有對應演出。
- **提示與整備時間：** 提示在整備時間結束「之後」顯示，第二大波同時開始，提示不會提前預告。

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 字型 | 新台詞的字元全部在現有字型子集中。 |
| EditMode 測試 | **47 項全數通過**（含更新後的 `LevelStoryEditModeTests`、字型涵蓋測試）。 |
| PlayMode 測試 | **48 項全數通過**（含 `Level1StoryPlayModeTests` 的完整劇情與勝利測試、`StoryDebugPanelPlayModeTests` 的跳躍測試）。 |
| 實際按鍵遊玩、第 6 段期間殘存灰兵的情況 | **尚未驗證** |

---

## 塔頂寶石改用寶石模型（Gem.fbx）

- 紀錄日期：2026-12-15
- 狀態：**已完成**。
- 需求來源：使用者提供 `Docs/寶石.fbx`，要求替換現有的寶石。
- 實作時的假設（未另外詢問）：
  - **「現有的寶石」：** 指鑲在塔頂的寶石外觀（`TowerGemVisual`）。物品欄的寶石只有色塊與文字，沒有 3D 外觀，未修改。
  - **使用哪個模型：** FBX 中有 5 種屬性（Arcane、Fire、Frost、Lightning、Wind）× 3 個等級，另有 3 個無屬性基本型 `SM_Gem_Lv1～3`。同一等級各屬性的網格形狀相同（Lv1 六角形切面、Lv2 圓形、Lv3 六芒星）。遊戲目前只有火、風兩種寶石且沒有等級，所以火寶石用 `PV_Lv1_Fire`、風寶石用 `PV_Lv1_Wind`。
  - **材質：** FBX 內的材質都是白色、沒有貼圖，沒有使用。原本的寶石材質（`Fx_GemFire`、`Fx_GemWind`）是不受光的純色，套在模型上只看得到剪影，所以另做受光材質。
- **沒有使用外部套件。**

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Art/Gem/Gem.fbx`（新增） | 從 `Docs/寶石.fbx` 複製（`Docs` 中的原檔保留）。匯入設定：不匯入動畫（原檔帶 225 個在 Blender 中交叉指派的動畫片段）、不匯入材質、相機與燈光。 |
| `Art/Gem/Materials/Gem_Fire.mat`、`Gem_Wind.mat`（新增） | URP Lit：Metallic 0、Smoothness 0.9，加上發光。火：底色 (1, 0.42, 0.12)、發光 (1.1, 0.32, 0.06)；風：底色 (0.3, 0.95, 0.72)、發光 (0.2, 0.95, 0.65)。發光值為暫定。 |
| `Data/GemDefinition.cs` | 新增 `gemMesh`（塔頂寶石模型，未設定時用方塊）與 `gemModelSize`（模型最長邊大小，預設 1.8）。 |
| `Presentation/TowerGemVisual.cs` | 有設定模型時建立 `MeshFilter`／`MeshRenderer`，依網格邊界縮放到 `gemModelSize`，並讓網格中心對齊浮動中心；沒有模型時沿用原本的 45° 方塊。旋轉、上下浮動、不投影、沒有碰撞體都不變。 |
| `Data/Items/Item_GemFire.asset`、`Item_GemWind.asset` | 指定模型（`PV_Lv1_Fire`／`PV_Lv1_Wind`）、大小 1.8，材質改為新的 `Gem_Fire`／`Gem_Wind`。 |

資產設定與截圖使用暫時的 Editor 腳本與 PlayMode 測試，驗證後已刪除。

### 修改前後差異

- 修改前：塔頂是旋轉 45° 的方塊（菱形），邊長 1.3，不受光的純色材質。
- 修改後：塔頂是六角形切面寶石，最長邊 1.8，正面朝水平方向，繞垂直軸旋轉時會輪流看到正面與側面；受光，帶發光。

### 遊戲呈現

鑲嵌寶石後，塔頂浮著一顆六角形寶石（火為橘色、風為青綠色），緩慢旋轉、上下浮動。轉到側面時呈細長的菱形。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| `GemDefinition` | `gemMesh` | `PV_Lv1_Fire`／`PV_Lv1_Wind` | 換成 `PV_Lv2_*`、`PV_Lv3_*` 即可改用其他等級的外形。 |
| `GemDefinition` | `gemModelSize` | 1.8 | 寶石大小。 |
| `Gem_Fire.mat`／`Gem_Wind.mat` | 底色、發光、Smoothness | 見上表 | 發光太強會蓋掉切面，太弱則在暗處不明顯。 |

### 限制與待改善事項

- 原本的 `Fx_GemFire.mat`、`Fx_GemWind.mat` 已不再被引用，但沒有刪除。
- FBX 中的 Frost、Lightning、Arcane 與 Lv2、Lv3 模型目前沒有用到。
- 發光較強，切面在截圖中只隱約可見；Level_1 沒有烘焙光照與反射，Smoothness 的高光效果有限。
- 物品欄沒有寶石的 3D 圖示。

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 模型檢查 | 以暫時的 Editor 腳本列出 FBX 的網格、節點與材質，並逐一算繪 Lv1～3 的外形。 |
| 截圖 | 暫時的 PlayMode 測試在 Level_1 修好 9、7 號塔並鑲入火、風寶石，從斜上方截圖：寶石在塔頂上方、大小與塔身相稱，火為橘色、風為青綠色，旋轉中可看到正面六角形與側面。 |
| EditMode 測試 | **47 項全數通過**（含 `Plan6EditModeTests` 對寶石材質的檢查），編譯沒有錯誤或警告。 |
| PlayMode 測試 | **48 項全數通過**（含 `Level1Plan6PlayModeTests` 的寶石鑲嵌測試；暫時的截圖測試刪除後執行）。 |
| 實際遊玩中的觀感、WebGL 上的顯示 | **尚未驗證** |

---

## 加入新模型：主角、灰兵、灰獸、拉桿、鉚釘

> **2026-12-17 更新：** 五個模型已換成 `Ref/3d_object/Unity_Export` 的新版（同檔名覆蓋），單色暫定材質改為貼圖材質；灰兵、灰獸的動畫改用新版的 `Walk`（片段名仍為 `Loop`）；`GreySmoke.mat` 已刪除，`Brass.mat` 改名為 `Lever_Body.mat`；拉桿網格與鉚釘網格重新產生。見「模型貼圖、砲塔換成 SM_Tower、未解鎖砲塔黑灰漸白」。

- 紀錄日期：2026-12-17
- 狀態：**部分完成**。主角、灰兵、灰獸、拉桿、鉚釘已換上模型；`砲台白模.blend` **尚未匯入**（見限制）。
- 需求來源：使用者把新素材放在 `Ref/3d_object/`，要求加入目前遊戲。
- 使用者確認的處理方式：
  - **灰兵：** 三種一般敵人（enemy_level0／1／2）都用灰兵模型，以大小區分；巨獸用灰獸。
  - **材質：** 五個模型都沒有貼圖，先用單色暫定材質，之後有貼圖再換。
- `Ref/3d_object/Castle.zip` 已在 2026-12-06 匯入（`Art/Castle`），這次沒有處理。`Ref/` 的原檔都沒有修改。
- **沒有使用外部套件。**

### 素材內容與對應

| 素材 | 匯入位置 | 內容 | 遊戲中的用途 |
| --- | --- | --- | --- |
| `主角.fbx` | `Art/Player/Player.fbx` | 蒙皮網格（22 根骨骼）、`Walk`、`Run` 動畫 | 玩家（維克）外觀 |
| `灰兵.fbx` | `Art/GreySoldier/GreySoldier.fbx` | 蒙皮網格（22 根骨骼）、1 段循環動作、煙霧片 `GS_SmokeWisp` | enemy_level0／1／2 外觀 |
| `灰獸.fbx` | `Art/GreyBeast/GreyBeast.fbx` | 四足蒙皮網格（20 根骨骼）、1 段循環動作、煙霧片 | 巨獸（enemy_boss）外觀 |
| `拉桿.fbx` | `Art/Lever/Lever.fbx` → `Lever.prefab` | 底座＋把手（2 根骨骼）、`Lever_Off`／`On`／`SwitchOn`／`SwitchOff` | 蒸汽閥開關（取代閥桿與手輪） |
| `鉚釘.fbx` | `Art/Rivet/Rivet.fbx` → `Resources/Models/RivetMesh.asset` | 單一網格（釘頭＋釘身） | 塔射出的鉚釘、鉚釘箱中的鉚釘（取代圓錐） |
| `砲台白模.blend` | 未匯入 | — | — |

### 匯入設定

- 不匯入相機與燈光（原檔各帶一組）。
- 動畫改為 Legacy，只保留需要的片段並改名：主角 `Walk`、`Run`；灰兵、灰獸 `Loop`；拉桿 `Off`、`On`（只用來取把手角度）。原檔中由 Blender 交叉指派產生的多餘片段不匯入。
- 主角、灰兵、灰獸開啟 Read/Write：執行時要讀頂點以量出模型的實際大小（見實作方式）。
- 材質重新對應到新的暫定材質（URP Lit，Metallic 0）：

| 材質 | 底色 | Smoothness |
| --- | --- | --- |
| `Art/Player/Materials/Player_Body` | (0.82, 0.76, 0.66) 米白 | 0.3 |
| `Art/GreySoldier/Materials/GreySoldier_Body` | (0.42, 0.43, 0.45) 灰 | 0.2 |
| `Art/GreyBeast/Materials/GreyBeast_Body` | (0.36, 0.36, 0.38) 深灰 | 0.25 |
| `Art/Lever/Materials/Brass` | (0.75, 0.56, 0.22) 黃銅 | 0.55 |
| `Art/GreySoldier/Materials/GreySmoke` | 半透明灰（URP Unlit） | — |

### 實作方式

| 檔案 | 內容 |
| --- | --- |
| `Presentation/CharacterModelVisual.cs`（新增） | 把模型掛在宿主物件底下：<br>• 宿主的碰撞體、尋路與 Renderer 都保留，Renderer 設 `forceRenderingOff`（不繪製，但 `bounds` 仍可用）。依 Renderer 計算的腳底高度、狀態特效範圍不受影響。<br>• 模型抵銷宿主的不等比縮放後，等比例縮放到指定高度，腳底對齊宿主 Renderer 的底部，水平置中。<br>• 模型大小以蒙皮公式（骨骼矩陣 × bindpose × 權重）直接計算頂點位置，每個模型只量一次並快取。原因：剛建立的蒙皮網格 `Renderer.bounds` 以根骨骼計算，比實際大約 100 倍；`BakeMesh` 則小約 100 倍，兩者都不可靠。<br>• 循環播放指定的 Legacy 動畫，起始時間隨機錯開。<br>• 名稱含 `SmokeWisp` 的煙霧片隱藏（匯入後沒有動畫，只是一片平板）。<br>• 蒙皮網格設 `updateWhenOffscreen`，避免動畫時被錯誤剔除。 |
| `Data/EnemyDefinition.cs` | 新增 `modelPrefab`、`modelHeight`。 |
| `Gameplay/Enemies/EnemySpawner.cs` | 生成時若有 `modelPrefab`，以 `CharacterModelVisual` 掛上模型並播放 `Loop`。 |
| `Gameplay/Enemies/EnemyAgent.cs` | 新增 `SetModel(renderers, topHeight)`：狀態變色（蒸汽軟化、灼燒、緩速）改套用在模型的蒙皮網格上；血條放在模型頂端上方 0.4。沒有模型時行為不變。 |
| `Presentation/PlayerModelVisual.cs`（新增，掛在 Level_1 的 `Player`） | 掛上主角模型。依 `CharacterController.velocity` 的水平速度：低於 0.3 停在走路第一格（模型沒有待機動畫）；0.3～6 播 `Walk`；6 以上播 `Run`。播放速度依移動速度調整（0.5～2 倍）。玩家倒下等待重生時，模型跟著膠囊一起隱藏。 |
| `Presentation/LeverVisual.cs`（新增） | 把手樞紐在「關」「開」兩個角度之間轉動（0.46 秒，SmoothStep）。 |
| `Art/Lever/Lever.prefab`、`LeverBase.asset`、`LeverHandle.asset`（新增） | 拉桿的蒙皮網格依骨骼權重拆成底座與把手兩個一般網格，高度正規化為 1、底部在原點。把手的「關」「開」角度取自 `Lever_Off`、`Lever_On`（繞 X 軸約 -38°、+38°）。拆成一般網格的原因：任務目標指引與蒸汽連線提示的外框只描 `MeshFilter` 網格。 |
| `Presentation/SteamVentVisual.cs` | 新增 `leverPrefab`、`leverHeight`（1.6）。有設定拉桿時以拉桿取代閥桿與手輪，排氣孔運作中扳到「開」，停止時回到「關」。指向用的碰撞方塊不變。Level_1 的 4 個 `SteamVentVisual` 都已設定拉桿（只有可由玩家開啟的 2 個會顯示開關）。 |
| `Presentation/RivetMesh.cs`（新增）、`Resources/Models/RivetMesh.asset`（新增） | 鉚釘模型烘焙成與圓錐相同大小的網格（長寬高 -0.5～0.5，釘身朝 +Z、釘頭在 -Z），原本以圓錐設定的縮放（塔的 `rivetScale`）可直接沿用。找不到資產時退回圓錐。 |
| `Gameplay/Combat/RivetProjectile.cs`、`Presentation/RivetPileVisual.cs` | 網格由 `ConeMesh` 改為 `RivetMesh`；材質沿用原本的設定。 |
| `Data/Enemies/*.asset` | 模型與高度：level0 灰兵 2.0、level1 灰兵 2.3、level2 灰兵 2.6、巨獸灰獸 3.0（高度為暫定值）。 |

資產設定、拉桿拆分、鉚釘烘焙使用暫時的 Editor 腳本，截圖使用暫時的 PlayMode 測試，完成後都已刪除。

### 遊戲呈現

- 玩家是米白色的主角模型，移動時依速度走路或跑步，停下時站立。
- 灰兵為灰色人形，三種一般敵人大小不同；巨獸為深灰色的四足犀牛形灰獸。都會播放循環動作，受蒸汽、灼燒、緩速時整個模型變色。
- 蒸汽閥的開關是黃銅拉桿，開啟後把手扳到另一側。
- 塔射出的與鉚釘箱中的鉚釘都是鉚釘外形（釘頭＋圓頭釘身）。

### 可調整參數

| 位置 | 參數 | 目前值 | 用途 |
| --- | --- | --- | --- |
| `EnemyDefinition` | `modelPrefab`、`modelHeight` | 見上表 | 敵人外觀與大小；`modelPrefab` 清空即回到原本的幾何外形。 |
| `PlayerModelVisual` | `modelHeight` | 1.9 | 主角大小（膠囊高 2）。 |
| `PlayerModelVisual` | `moveThreshold`／`runThreshold` | 0.3／6 | 開始走路、改為跑步的速度。 |
| `PlayerModelVisual` | `walkReferenceSpeed`／`runReferenceSpeed` | 4／11 | 動畫原速對應的移動速度。 |
| `SteamVentVisual` | `leverPrefab`／`leverHeight` | `Lever.prefab`／1.6 | 拉桿外觀與大小。 |
| `LeverVisual` | `switchDuration` | 0.46 秒 | 扳動時間。 |

### 限制與待改善事項

- **`砲台白模.blend` 尚未匯入：** Unity 匯入 `.blend` 需要電腦上裝有 Blender，這台電腦沒有。請從 Blender 匯出 FBX 後再加入，或安裝 Blender。
- **沒有貼圖：** 全部使用單色暫定材質。
- **動畫：**
  - 灰兵、灰獸只有一段循環動作，移動、攻擊、停止時都播放同一段。
  - 主角沒有待機、跳躍、攻擊動畫。
  - 拉桿使用程式轉動，沒有用模型中的 `SwitchOn`／`SwitchOff` 片段。
- **煙霧片：** 灰兵、灰獸附帶的 `GS_SmokeWisp` 已隱藏。原檔中驅動煙霧的 `GS_SmokeFlowA/B` 是空節點，匯入後沒有效果。
- **碰撞與外觀不一致：** 碰撞與受擊判定仍是原本的幾何大小。灰兵比膠囊寬；巨獸模型（約 3.9 × 3.7 × 3.8）比碰撞方塊（2 × 2.5 × 2）大。
- **效能：** 灰兵約 2.4 萬頂點、灰獸約 2.3 萬頂點、主角約 1.3 萬頂點，都是蒙皮網格並設 `updateWhenOffscreen`，大量敵人同時出現時 CPU 負擔較高，尚未量測。開啟 Read/Write 也會多占一份網格記憶體。
- **鉚釘比例：** 鉚釘網格正規化成與圓錐相同的長寬比。塔的 `rivetScale`（0.45, 0.45, 1.4）會把鉚釘拉長，與原模型比例不同。
- **飛行中的鉚釘：** 截圖測試沒有拍到塔射出的鉚釘（測試時塔沒有在時限內開火），外觀**尚未截圖驗證**；網格與鉚釘箱相同。
- **Level_1 場景：** 以 Editor 腳本開啟、修改並存檔。場景原本就有使用者尚未提交的修改，無法從 git diff 單獨區分本次的變更；本次只新增 `PlayerModelVisual` 並設定 4 個 `SteamVentVisual.leverPrefab`。

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。

| 項目 | 結果 |
| --- | --- |
| 模型檢查 | 以暫時的 Editor 腳本列出五個 FBX 的網格、骨骼、材質、動畫與節點，並從正面、側面、斜角算繪，確認正面朝 +Z、沒有貼圖。 |
| 截圖（暫時的 PlayMode 測試） | Level_1 中：<br>• 四種敵人各生成一隻：模型高度 2.2、2.5、2.9、3.7（含動作），腳底在地面，動畫播放中，原本的幾何不顯示，煙霧片已隱藏。<br>• 主角靜止時站立；以速度 3 移動時播 `Walk`、速度 11 時播 `Run`，面向移動方向。<br>• 拉桿「關」「開」兩種姿勢正確，外框能描出底座與把手。<br>• 鉚釘箱中的鉚釘為鉚釘外形。 |
| 修正 | 第一次截圖時模型縮成約 0.02 單位（`Renderer.bounds` 放大 100 倍造成）；改用 `BakeMesh` 後變成約 200 倍大；最後改以蒙皮公式計算後正確。 |
| EditMode 測試 | **47 項全數通過**，編譯沒有錯誤或警告。 |
| PlayMode 測試 | **48 項全數通過**（暫時的截圖測試刪除後執行；含敵人生成、狀態變色、蒸汽閥、鉚釘箱與塔的相關測試）。 |
| 實際遊玩、WebGL 上的顯示與效能、飛行中的鉚釘 | **尚未驗證** |

## 固定移動速度、主角站姿、丟扳手攻擊、天空迷霧、平台降低與假房子

**2026-12-17**

需求：鉚釘箱等任務到了才出現；東側蒸汽閥要能開；街區太空曠，用假房子方塊填滿，並降低平台讓玩家跳得上去；主角開場是靜止站姿；移動改回固定速度並刪除加速程式；主角攻擊改為向前丟扳手並做簡易扳手模型；天空加上三色（暗桃紅、暗紫、黑）動態迷霧，速度可調，勝利時淡出並關閉。

與使用者確認的選擇：

- 平台：維持水平，降到最低可行高度。
- 東側蒸汽閥：與塔前主閥門同時開放。
- 扳手：朝準心直線丟出，不鎖定敵人。
- 假房子：以一般地面為主，防區平台只放邊緣。

### 1. 鉚釘箱任務二才出現

- **功能目的：** 鉚釘箱在劇情要求補充彈藥時才出現，避免玩家提早拿鉚釘。
- **實作方式：**
  - `LevelStoryDirector.SetLocked` 新增一種目標：有 `RivetPile` 元件的物件鎖定時 `SetActive(false)`，開放時 `SetActive(true)`。
  - 劇情 JSON：`initiallyLocked` 加入 `rivet_pile_zone09`；`quest_02_refill_ammo` 之前加一個 `unlock` 步驟。
- **遊戲呈現：** 開場到第一波結束都看不到鉚釘箱；任務二「補充砲塔彈藥」開始時出現，任務指引照舊指向它。
- **限制：** 跳過劇情（`SkipStory`）時不會套用 `initiallyLocked`，鉚釘箱一開始就在。

### 2. 東側蒸汽閥可開啟

- **問題：** `SteamVent_RoadB_Manual`（`steam_pipe_valve_road_b`）在 `initiallyLocked` 中，但劇情從未開放它，所以永遠打不開。
- **修改：** 劇情中開放 `steam_pipe_valve_front` 的 `unlock` 步驟同時開放 `steam_pipe_valve_road_b`，也就是巨獸接近時兩個手動閥一起可用。

### 3. 固定移動速度

- **修改前後差異：** 原本起步 0.5 秒線性加速、放開後 0.15 秒減速滑行；現在有輸入時立即以 `moveSpeed`（場景 11）移動，放開立即停下。
- **實作方式：** 刪除 `PrototypePlayerController` 的 `accelerationTime`、`decelerationTime`、`_speedRamp`、`_moveDirection` 與 `NextSpeedRamp`。方向輸入以 `Vector2.ClampMagnitude` 限制長度 1，斜向不會比較快。場景中殘留的兩個序列化欄位值會被 Unity 忽略。
- **測試：** 刪除 `Plan6EditModeTests.SpeedRamp_...`。

### 4. 主角開場站姿

- **問題：** 匯入的 `Animation` 預設 `playAutomatically`，開場會自動播放第一段動畫；靜止時停在走路動畫第 0 格，那一格是跨步姿勢。
- **實作方式：**
  - `PlayerModelVisual` 在建立模型後關閉 `playAutomatically` 並停止動畫。
  - 新增 `idlePoseTime`：靜止時停在走路動畫的這個時間點，速度 0，並立即 `Sample()`。以暫時的 Editor 腳本取樣走路動畫，找出左右腳距離最近的時間點 0.431 秒，設在場景上。
  - 新增 `IsIdle` 屬性，靜止時為 true。
- **限制：** 模型沒有真正的待機動畫，站姿是走路動畫中雙腳交會的一格，呼吸等細微動作沒有。

### 5. 丟扳手攻擊與扳手模型

- **功能目的：** 主角攻擊改為朝準心丟出扳手，不需要先鎖定敵人。
- **使用技術：** `Physics.SphereCastAll` 判定命中，`Mesh.CombineMeshes` 組合方塊做模型。沒有使用外部套件。
- **實作方式：**
  - `Gameplay/Combat/WrenchProjectile.cs`（新增）：
    - 沿直線以 `wrenchSpeed` 飛行，模型繞自身左右軸翻轉。
    - 每幀以半徑 0.35 的球形掃描本幀路徑，取最近的碰撞體，略過丟出者（玩家）與觸發器。起點就重疊的碰撞體只算敵人，避免一出手就撞到腳下地面。
    - 打中敵人造成 `damage`；打中牆、房屋、地面或飛滿射程都會消失。
    - 不使用物件池：攻擊間隔 0.5 秒，同時最多只有幾支扳手。
  - `PrototypePlayerAttack`：
    - 刪除鎖定目標的 `FindAimedTarget`，按攻擊鍵且冷卻結束就呼叫 `Throw()`。
    - 出手點在玩家腳底上方 `throwHeight`（1.3）、往前 0.6。
    - 方向：從出手點指向準心對到的點（攝影機射線第一個非玩家碰撞體）；沒有對到東西時朝攝影機前方 100 單位處。游標鎖定時準心在畫面中央，否則用滑鼠位置。
    - `Throw(Vector3? direction)` 可指定方向，供測試使用。
    - 射程圈與「範圍內有敵人變紅」照舊。
  - 扳手模型 `Assets/Art/Wrench/`：
    - `WrenchMesh.asset`：6 個方塊組合，長約 1，+Z 端是開口扳手頭，-Z 端是兩個交錯 45° 的方塊（近似圓環端）。
    - `Materials/Wrench_Steel.mat`：URP Lit，灰色金屬。
    - `Wrench.prefab`：只有網格與材質，沒有碰撞體。
- **可調參數（`PrototypePlayerAttack`，暫定值）：**

| 欄位 | 值 | 用途 |
| --- | --- | --- |
| `wrenchPrefab` | `Wrench.prefab` | 扳手外觀。 |
| `wrenchSpeed` | 24 | 飛行速度（單位／秒）。 |
| `wrenchSpinSpeed` | 900 | 翻轉速度（度／秒）。 |
| `throwHeight` | 1.3 | 出手高度。 |
| `damage`、`attackInterval`、`attackRange` | 10、0.5、9 | 沿用原值；射程即飛行距離。 |

- **遊戲呈現：** 按攻擊鍵時，扳手從主角胸前朝準心翻轉飛出，打中第一個敵人就消失並扣血。沒有敵人時也能丟出。
- **限制：**
  - 主角沒有丟擲動作，模型手上原本拿著的扳手也不會消失。
  - 扳手會被房屋、牆與平台側壁擋下；準心對著很遠的天空時，方向是攝影機前方 100 單位處，與玩家位置的視差可能讓扳手稍微偏離準心。
  - 原本的追蹤投射物 `CombatProjectile` 仍供敵人使用，未修改。

### 6. 天空三色動態迷霧

- **功能目的：** 天空換成黑、暗紫、暗桃紅流動的迷霧，勝利時淡出。
- **使用技術：** URP HLSL 自訂 Shader（3D Value Noise、5 階 FBM、兩層 domain warping），`RenderPipelineManager.beginCameraRendering`。沒有使用外部套件或貼圖。
- **實作方式：**
  - `Assets/Shaders/SkyFog.shader`（`CyberWizard/SkyFog`）：
    - 以視線方向取樣 3D 雜訊，時間乘上 `_Speed` 讓雜訊流動。
    - 主體在黑與暗紫之間混合，扭曲最強處疊上暗桃紅流紋，部分區域再壓暗。
    - `Background` 佇列、`ZTest Always`、不寫入深度、`Cull Front`（畫球的內側），所有場景物件都畫在迷霧前面。
    - `_Alpha` 控制整體不透明度。
  - `Assets/Scripts/Presentation/SkyFogDome.cs`（新增）：
    - 執行時建立內建球體網格，依網格實際半徑換算縮放，使天空球半徑為 `radius`（400，小於攝影機遠裁切面 600）。內建球體網格的半徑不是 0.5，第一次用 0.5 換算時球體超出遠裁切面，天空中央出現破洞，已修正。
    - `LateUpdate` 讓球心跟著主攝影機。
    - `beginCameraRendering` 時只對主攝影機顯示，小地圖攝影機看不到。
    - 訂閱 `GateDefenseFlow.PhaseChanged`，進入 `Ended`（勝利）時以真實時間在 `fadeDuration` 秒內把 `_Alpha` 降到 0，然後關閉物件。失敗（`Defeat`／`Failed`）時不淡出。
    - 材質在執行時複製一份，不修改材質資產。
  - `Assets/Materials/Sky/SkyFog.mat`：迷霧材質。
  - `Level_1` 新增根物件 `SkyFog`（`SkyFogDome`），設定材質、`GateDefenseFlow` 與 Main Camera。
- **可調參數：**

| 位置 | 欄位 | 值 | 用途 |
| --- | --- | --- | --- |
| `SkyFogDome` | `flowSpeed` | 0.05 | 流動速度，寫入材質 `_Speed`；執行中也可用 `FlowSpeed` 屬性調整。 |
| `SkyFogDome` | `fadeDuration` | 3 秒 | 勝利淡出時間。 |
| `SkyFogDome` | `radius` | 400 | 天空球半徑。 |
| `SkyFog.mat` | `_ColorDark`／`_ColorMid`／`_ColorAccent` | 黑 (0.01, 0.005, 0.015)／暗紫 (0.16, 0.04, 0.24)／暗桃紅 (0.5, 0.06, 0.2) | 三種顏色。 |
| `SkyFog.mat` | `_Scale`、`_Warp`、`_AccentAmount` | 2.2、1.6、0.8 | 雲紋大小、扭曲強度、桃紅比例。 |

- **遊戲呈現：** 天空是緩慢流動的黑紫雲霧，夾雜暗桃紅流紋，遠景建築與城堡畫在前面。勝利時迷霧在 3 秒內淡出，露出原本的暗紅底色，與天亮的光線變化同時進行。
- **限制：**
  - 迷霧只依視線方向計算，沒有視差與體積感。
  - 每個像素做約 20 次 FBM 取樣（15 次雜訊 × 5 階），在低階 GPU 或 WebGL 上的效能**尚未量測**。
  - 淡出後露出的是攝影機的純色背景（暗紅），不是天亮的天空。

### 7. 防區平台降低

- **功能目的：** 讓玩家能從地面跳上防區平台（跳躍高度 2）。
- **實作方式：** 以暫時的 Editor 腳本：
  1. 在每個平台的多邊形內每 0.5 取樣一次地面與道路高度，取最高值 + 0.12 作為新的頂面（平台頂面維持水平，不能再低，否則北緣的地面會穿出平台）。
  2. 三個平台都下降 0.48：`Terrace_07` 4.88 → 4.40、`Terrace_09` 3.09 → 2.61、`Terrace_05` 4.87 → 4.39。
  3. 站在平台上的物件一起下降：`Tower_05/07/09`、`Boiler_01`、`Boiler_03`、`DefenseZone_05/07/09`、`RivetPile_Zone09`。
- **遊戲呈現：** 平台北緣（地形高處）只比地面高約 0.1，可以直接走或跳上去；越往南高差越大。
- **限制：** 地形北高南低，平台維持水平時南緣仍很高。各平台邊緣與地面的最大高差：`Terrace_09` 約 2.8、`Terrace_05` 約 3.4、`Terrace_07` 約 5.4。超過跳躍高度 2 的路段仍跳不上去，需要從北側上平台。

### 8. 街區假房子

- **功能目的：** 填滿空曠的街區。
- **實作方式：** 以暫時的 Editor 腳本產生，固定亂數種子 20261217，結果存在場景中（執行時不再產生）：
  - 父物件 `Level1_Map/SlopedTerrain/Buildings/FakeHouses`，位在既有的 `Buildings` 底下，所以射程圈投影會略過、NavMesh 會把房子當障礙。
  - 一般地面：每 7 單位放一個候選點（隨機偏移 ±1），房子底面 3.6～6.4 見方，高 2.5～7。
  - 防區平台：沿每條邊、往內 4 與 10.5 單位，每 8 單位放一個候選點，房子底面 3.6～6 見方，高 2.5～5；平台中央保留給建塔。
  - 每棟房子要同時符合：
    - 底面外擴 1.2（平台上不外擴）的範圍內，最上層都是預期的地面（`Ground_Upper` 或該平台），而且不碰到道路（暫時為道路網格加上 MeshCollider 判定，判定後移除）。
    - 與塔（12）、鍋爐（7）、蒸汽閥（6）、鉚釘箱（7）、玩家出生點（7）、閘門（10）、出生點（10）、敵人路線節點（6）與路段（4）保持距離，也不與原有建築和其他假房子重疊。
  - 約 35% 的房子加一層較窄的上層。材質隨機使用原有的 `Blockout_BuildingA`／`B`。
  - 共 173 棟：一般地面 57 棟，平台邊緣 116 棟。每棟都是內建 Cube，帶 BoxCollider，標記為 Static。
- **遊戲呈現：** 道路兩側與平台外緣排滿高低不一的灰色方塊房子，平台中央空著；房子有碰撞，可以跳上較矮的房子。
- **限制：**
  - 房子會擋住扳手與玩家移動；敵人走道路，目前的測試沒有受到影響，但沒有實際遊玩確認路線。
  - 要調整配置時需重新執行產生程式（已刪除）或手動編輯場景中的物件。
  - 約 200 個物件，沒有合併網格；效能**尚未量測**。

### 修改檔案

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Gameplay/Player/PrototypePlayerController.cs` | 改為固定速度，刪除加速與減速。 |
| `Scripts/Gameplay/Player/PrototypePlayerAttack.cs` | 改為丟扳手。 |
| `Scripts/Gameplay/Combat/WrenchProjectile.cs`（新增） | 扳手飛行與命中。 |
| `Scripts/Presentation/PlayerModelVisual.cs` | 關閉自動播放、`idlePoseTime`、`IsIdle`。 |
| `Scripts/Presentation/SkyFogDome.cs`（新增）、`Shaders/SkyFog.shader`（新增）、`Materials/Sky/SkyFog.mat`（新增） | 天空迷霧。 |
| `Scripts/Gameplay/GameFlow/LevelStoryDirector.cs` | 鉚釘箱的鎖定與開放。 |
| `StreamingAssets/Levels/level1_rust_alley_story.json` | 鉚釘箱鎖定與開放、東側蒸汽閥開放。 |
| `Art/Wrench/`（新增） | 扳手網格、材質、Prefab。 |
| `Scenes/Level_1.unity` | 平台與其上物件降低、`FakeHouses`、`SkyFog`、`wrenchPrefab`、`idlePoseTime`。 |
| `Tests/EditMode/Plan6EditModeTests.cs` | 刪除起步加速測試。 |
| `Tests/EditMode/LevelStoryEditModeTests.cs`、`Tests/PlayMode/Level1StoryPlayModeTests.cs` | 鉚釘箱任務二才出現、東側蒸汽閥與主閥門同時開放。 |
| `Tests/PlayMode/Level1PlayerAndSkyPlayModeTests.cs`（新增） | 見下方驗證。 |

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。暫時的 Editor 腳本與截圖測試都已刪除。

| 項目 | 結果 |
| --- | --- |
| 新增 PlayMode 測試 | • 開場 `PlayerModelVisual.IsIdle` 為 true。<br>• 對玩家前方 6 單位的敵人丟扳手：扳手有模型，打中後消失，敵人扣血；沒有目標時扳手沿直線飛行。<br>• 場景有 `SkyFog`，材質是 `CyberWizard/SkyFog`，調整 `FlowSpeed` 會寫入材質，天空球跟著主攝影機；讓 `GateDefenseFlow` 進入 `Ended` 後 0.5 秒開始淡出，之後淡出完成並關閉物件。<br>• `FakeHouses` 超過 100 棟並在 `RangeIndicatorIgnored` 底下；三個平台頂面比最高的邊緣地面高 0～2。 |
| 截圖（暫時的 Editor 腳本與 PlayMode 測試） | • 俯視與斜視：假房子避開道路、塔、鍋爐，平台中央空著。<br>• 天空：黑、暗紫、暗桃紅三色迷霧，城堡與遠景在前面；淡出途中迷霧變淡。<br>• 主角站姿雙腳併攏。<br>• 慢動作中拍到扳手從主角胸前飛出。 |
| EditMode 測試 | **46 項全數通過**（刪除 1 項起步加速測試），編譯沒有錯誤或警告。 |
| PlayMode 測試 | **51 項全數通過**（新增 3 項；含劇情流程中鉚釘箱任務二才出現、東側蒸汽閥與主閥門同時開放，以及既有的敵人路線、閘門攻防測試）。 |
| 實際以滑鼠準心丟扳手的手感、跳上平台與房子的手感、迷霧流動速度觀感、WebGL 上的迷霧效能、真正打贏關卡時的淡出 | **尚未驗證**（測試以反射呼叫 `ChangePhase(Ended)` 模擬勝利）。 |

## 模型貼圖、砲塔換成 SM_Tower、未解鎖砲塔黑灰漸白

> **2026-12-17 更新：** 塔已移除砲管（外觀與碰撞），本段中「砲管照舊」「外框與變色包含砲管」的描述已不適用，見「HUD 數據版面移到左上角、操作說明移到左下角、砲塔移除砲管」。

**2026-12-17**

需求：把 `Ref/3d_object/Unity_Export/` 中模型的貼圖加上去；未解鎖（封印）的砲塔呈黑灰色，解鎖（修復）過程慢慢變白。

與使用者確認：匯出資料夾中的貼圖對應新版模型的 UV，所以五個模型（主角、灰兵、灰獸、拉桿、鉚釘）一起換成新版；砲塔也一起換成新的 `SM_Tower`。

### 1. 新版模型與貼圖材質

- **功能目的：** 角色與道具從單色暫定材質改為正式貼圖。
- **使用技術：** `ModelImporter`（材質重新對應、動畫片段、Read/Write）、`TextureImporter`、URP/Lit。沒有使用外部套件。
- **實作方式：** 以暫時的 Editor 腳本（已刪除）處理：
  - **模型：** 新版 FBX 以原檔名覆蓋：
    - `SK_Hero.fbx` → `Art/Player/Player.fbx`
    - `SK_GreySoldier.fbx` → `Art/GreySoldier/GreySoldier.fbx`
    - `SK_GreyBeast.fbx` → `Art/GreyBeast/GreyBeast.fbx`
    - `SK_Lever.fbx` → `Art/Lever/Lever.fbx`
    - `SM_Rivet.fbx` → `Art/Rivet/Rivet.fbx`

    GUID 不變，場景與資料的參照不用改。
  - **貼圖：** 複製到各模型資料夾的 `Textures/`。
    - BaseColor 為 sRGB。
    - Normal 設為 Normal map。
    - MaskMap 關閉 sRGB。
    - `T_Tower_Damage` 關閉 sRGB，U 方向 Repeat、V 方向 Clamp。
    - 全部 Max Size 2048（原檔 4096）。
  - **材質（URP/Lit）：** 依匯出說明設定：
    - Base Map 接 BaseColor。
    - Metallic Map 接 MaskMap，Smoothness Source 為 Metallic Alpha。
    - Occlusion Map 接 MaskMap。
    - Normal Map 接 Normal。

    | 材質 | 用於 |
    | --- | --- |
    | `Player_Body` | 主角 |
    | `GreySoldier_Body` | 灰兵 |
    | `GreyBeast_Body` | 灰獸 |
    | `Lever_Body`（原 `Brass`） | 拉桿 |
    | `Rivet_Body`（新增） | 鉚釘 |
    | `Tower_Stone`（新增，法線強度 0.6） | 砲塔 |

    FBX 內嵌的材質全部重新對應到上述材質，FBX 自帶的材質與貼圖不使用。
  - **鉚釘材質：** 場景沒有天空盒與反射探針，金屬度 1 的鉚釘只會反射黑色，看起來幾乎全黑。所以 `Rivet_Body` 不接 Metallic Map，改用固定金屬度 0.35、平滑度 0.45。
  - **動畫：**
    - 主角 `Walk` 1.333 秒、`Run` 0.667 秒。
    - 灰兵、灰獸以新版的 `Walk` 建立名為 `Loop` 的循環片段，`EnemySpawner` 不用改。
    - 拉桿 `Off`／`On`。
    - 主角、灰兵、灰獸、拉桿、鉚釘開啟 Read/Write（蒙皮尺寸計算、網格切分需要）。
  - **主角站姿：** 依新版走路動畫重新取樣雙腳最靠近的時間點，`idlePoseTime` 改為 0.417 秒。
  - **拉桿：** 新版是 2 根骨頭的蒙皮網格。依每個頂點權重最大的骨頭，把三角形分成底座（6480 面）與把手（1596 面），在 `Off` 姿勢下烘焙。
    - 結果寫回 `LeverBase.asset`／`LeverHandle.asset`，GUID 不變。
    - 把手樞紐位置與 `offRotation`（-38.1°）、`onRotation`（37.9°）取自 lever 骨頭在 `Off`／`On` 片段中的姿勢。
    - 新版的原點在底座中間，整體往上移 0.49，讓底部貼地。
  - **鉚釘網格：** 以新版 `SM_Rivet` 重新產生 `Resources/Models/RivetMesh.asset`。
    - 長、寬、高各自縮放到 -0.5～0.5，尖端朝 +Z。
    - 塔與鉚釘箱的鉚釘材質改為 `Rivet_Body`；`Fx_RivetMetal` 不再被場景使用，檔案保留。
- **遊戲呈現：**
  - 主角是棕髮、吊帶褲、手拿扳手的貼圖外觀。
  - 灰兵、灰獸有金屬與煙灰質感。
  - 拉桿是木箱底座加黃銅齒輪與握把。
  - 鉚釘是黃銅色。
- **限制：**
  - 新版灰兵、灰獸的煙霧效果是 Blender 程序化效果，沒有帶過來（匯出說明也註明）。
  - 貼圖與 FBX 合計約 250 MB：FBX 各內嵌一份 4K 貼圖，每個約 18 MB；MaskMap PNG 每張約 15～18 MB。這會增加版本庫大小。建置只包含實際參照的貼圖，並以 2048 壓縮，但建置大小尚未量測。
  - 拉桿改用程式轉動，沒有使用模型中的 `Lever_SwitchOn`／`SwitchOff` 回彈動作。
  - 碰撞與受擊判定仍是原本的幾何大小。

### 2. 砲塔換成 SM_Tower

- **功能目的：** 砲塔使用正式模型（石砌塔身＋基座正面寶石鑲座）。
- **實作方式：**
  - `Presentation/TowerModelVisual.cs`（新增，加在 `Tower_05/07/09` 與 `Tower_BuildTemplate`）：
    - `Awake` 時在塔底下建立 `Tower Model`（`SM_Tower.fbx`）與 `Gem Socket Model`（`SM_Tower_GemSocket.fbx`），等比縮放 2 倍。
    - 移除 `LODGroup` 並停用 `_LOD1`，只用 LOD0，因為外框需要單一網格。
    - 灰盒的基座與塔身圓柱只關掉 `Renderer`，碰撞體保留，所以指向、互動、NavMesh 與建塔判定的方式不變。砲管照舊。
  - `FixedTower` 新增 `VisualParts`／`SetVisualParts`，預設為基座、塔身、砲管。`TowerOutlineHighlighter` 與 `MissionTargetGuide` 改為描 `VisualParts`，所以外框與任務指引描的是模型、鑲座與砲管。
  - **尺寸：** 模型高 6.44、底部半徑 1.38、塔身半徑約 0.85，放大 2 倍後高約 12.9。四座塔的 `FixedTower` 尺寸改為與模型相符：

    | 欄位 | 修改前 | 修改後 |
    | --- | --- | --- |
    | `baseRadius` | 4 | 2.8 |
    | `baseHeight` | 1 | 1 |
    | `bodyRadius` | 3 | 1.8 |
    | `bodyHeight` | 7 | 11.88 |

    砲管高度（塔身 75%）落在模型的冠部；封條纏在塔身中段；塔頂寶石浮在模型頂端上方。
  - `SM_Tower`、`SM_Tower_GemSocket` 開啟 Read/Write（外框計算平滑法線需要），不產生 Lightmap UV（uv1 留給破損貼圖）。
- **可調參數（`TowerModelVisual`）：** `towerModel`、`gemSocketModel`、`modelScale`（2）。
- **限制：**
  - URP/Lit 讀不到頂點色，黃銅帶與爪扣暫時是石頭色；破損貼圖 `T_Tower_Damage` 與 `_DamageStage` 等參數需要自訂的 M_Tower Shader，**尚未實作**。
  - 塔變高（8 → 12.9）、變細，碰撞範圍縮小；玩家建塔的間距（`FootprintRadius` 4 → 2.8）也隨之變小。這是外觀改動帶來的玩法影響，請在遊玩時確認。
  - 砲管仍是灰盒方塊。

### 3. 未解鎖砲塔黑灰色、修復過程漸白

- **功能目的：** 讓玩家一眼看出哪些塔還沒解鎖，並看到修復進度。
- **實作方式：** `TowerModelVisual.Update` 讀取 `FixedTowerCombat.RepairProgress`（修復完成為 1）：
  - 顯示值以 `colorChangeSpeed`（每秒 1.5）追上修復進度。
  - 以 `MaterialPropertyBlock` 把 `_BaseColor` 設為 `lockedColor`（0.2, 0.2, 0.22）到 `unlockedColor`（白色）之間的插值。
  - 套用在塔身模型、鑲座與砲管上，不修改材質資產。
  - 只在顯示值改變時寫入，修復完成後不再每幀更新。
- **遊戲呈現：**
  - 封印的塔是近乎黑色的石塔。
  - 玩家按住 R 修復時，塔隨進度逐漸變亮；中途放開，修復進度歸零，塔會慢慢變回黑灰。
  - 修復完成時回到石材原色。
  - 開場就已修復的塔（`startRepaired`，例如玩家建的塔）直接是原色。
- **可調參數：** `lockedColor`、`unlockedColor`、`colorChangeSpeed`。

### 修改檔案

| 檔案 | 修改 |
| --- | --- |
| `Art/Player`、`Art/GreySoldier`、`Art/GreyBeast`、`Art/Lever`、`Art/Rivet` | FBX 換新版、`Textures/`（新增）、材質改為貼圖材質；拉桿網格與 Prefab 重新產生。 |
| `Art/Tower/`（新增） | `SM_Tower.fbx`、`SM_Tower_GemSocket.fbx`、貼圖、`Tower_Stone.mat`。 |
| `Resources/Models/RivetMesh.asset` | 以新版鉚釘重新產生。 |
| `Scripts/Presentation/TowerModelVisual.cs`（新增） | 砲塔模型與解鎖顏色。 |
| `Scripts/Gameplay/Level/FixedTower.cs` | `VisualParts`。 |
| `Scripts/Presentation/TowerOutlineHighlighter.cs`、`MissionTargetGuide.cs` | 改描 `VisualParts`。 |
| `Scenes/Level_1.unity` | 四座塔加上 `TowerModelVisual` 並更新尺寸；鉚釘材質；`idlePoseTime`。 |
| `Tests/PlayMode/Level1PlayerAndSkyPlayModeTests.cs` | 新增砲塔模型與解鎖顏色測試。 |

### 驗證方式

使用者的編輯器沒有開著，直接在專案上以批次模式執行。暫時的 Editor 腳本與截圖測試都已刪除。

| 項目 | 結果 |
| --- | --- |
| 匯入檢查 | 列出新版 FBX 的節點、網格、骨頭、動畫與材質，確認重新對應後只使用新材質，動畫片段名稱與長度正確。 |
| 截圖（暫時的 PlayMode 測試） | • 9 號塔：封印時近黑，修復一半時明顯變亮，修復完成為石材原色；其他封印的塔仍是黑灰。<br>• 主角、灰兵、灰獸貼圖正確，腳底在地面。<br>• 拉桿「關」「開」姿勢正確，外框能描出。第一次截圖時底座陷入地面，已上移修正。<br>• 鉚釘箱的鉚釘第一次幾乎全黑，調整金屬度後為黃銅色。 |
| 新增 PlayMode 測試 | 9 號塔有 `Tower Model`、`Gem Socket Model`；塔身圓柱的 Renderer 關閉、碰撞體保留；`VisualParts` 包含模型與砲管。封印時解鎖程度 0，模型 `_BaseColor` 為暗色；修復一半約 0.5；修復完成為 1，顏色為白色。 |
| EditMode 測試 | **46 項全數通過**，編譯沒有錯誤或警告。 |
| PlayMode 測試 | **52 項全數通過**（新增 1 項）。 |
| 實際遊玩的修復手感、塔變高後的視野與建塔間距、飛行中的鉚釘外觀、WebGL 上的貼圖記憶體與建置大小 | **尚未驗證** |

## HUD 數據版面移到左上角、操作說明移到左下角、砲塔移除砲管

**2026-12-17**

需求：
- 左上方的數據版面貼齊左上角，由上到下顯示能量、玩家血量、主鍋爐血量、目前波次、場上敵人。
- 操作說明放到畫面左下角。
- 塔不需要砲管。

### 1. HUD 版面

- **使用技術：** IMGUI（`GUI.Box`、`GUIStyle.CalcSize`），沿用原本的 `GateDefenseHud`。沒有使用外部套件。
- **修改前後差異：** 原本是一個從 (12, 12) 開始的大面板，內容依序是能量、玩家、防守目標、波次與場上敵人（同一行）、互動提示，最後是操作說明；任務提示條出現時整個面板往下移。現在拆成三個面板：

| 面板 | 位置 | 內容 |
| --- | --- | --- |
| 數據版面 | 貼齊左上角 (0, 0) | 能量、玩家血量、主鍋爐血量、目前波次（括號內為下一波倒數或「完成目前目標後」）、場上敵人，每項一行。 |
| 操作說明 | 貼齊左下角 | 三行較小的灰字：移動／跳躍／丟扳手／切換物品（／B 建塔）、指向塔的操作、指向蒸汽管線的操作。 |
| 互動提示 | 操作說明正上方 | 身上鉚釘、指向塔的修復或升級提示、蒸汽閥提示、建塔狀態；沒有內容時不顯示。 |

- **實作方式：**
  - `DrawStatusPanel` 改為畫三個面板。
  - 文字分別由 `BuildStatusText`（公開，供測試使用）、`BuildHintText`、`BuildHelpText` 產生。
  - 新增 `StatusPanelRect`、`HelpPanelRect`、`HintPanelRect`，記錄最近一次繪製的位置。
  - 數據版面固定在左上角，不再因任務提示條往下移。任務提示條置中、寬 46%，左邊界在畫面寬度約 27% 處；數據版面每項一行，比較窄，不會碰到提示條。因此刪除了不再使用的 `missionBanner` 欄位，`MissionBanner.ScreenHeight` 的說明也一併更新。
  - 操作說明的攻擊改寫為「滑鼠左鍵 朝準星丟扳手」，與丟扳手攻擊一致。
  - 防守目標名稱欄位 `targetLabel` 改名為 `defenseTargetLabel`，預設「主鍋爐」。使用者的編輯器開著 Level_1，所以沒有直接修改場景檔；場景中舊欄位的值（「3號鍋爐」）因此不再套用，Unity 下次存檔時會移除。
- **限制：**
  - 故事對話框在畫面下方左右留邊，左下角的操作說明與互動提示可能和對話框重疊，**尚未驗證**。
  - 數據版面與小地圖（右上角）、物品欄（下方中央）不在同一區域。

### 2. 砲塔移除砲管

- **實作方式（`TowerModelVisual.Awake`）：**
  - 停用砲管物件（`Barrel`），外觀與碰撞都移除，也不再列入外框與變色。
  - 砲塔樞紐與砲口照舊，鉚釘仍從砲口射出。
  - 砲口原本在砲管前端（塔中心外 5.6）。現在移到 `muzzleDistance`（2.4，塔冠外緣），鉚釘從塔冠射出，不會憑空從塔外出現。
  - 塔號標籤（`Label`）原本在 y = 8.5，被較高的模型擋在裡面。現在移到模型頂端上方 `labelHeightAboveTop`（0.5），即 y = 13.38。
  - 砲口與標籤都在執行時以程式調整，沒有修改場景檔（使用者的編輯器開著 Level_1）。
- `FixedTower` 新增 `Muzzle` 唯讀屬性。
- **可調參數（`TowerModelVisual`）：** `muzzleDistance`（2.4）、`labelHeightAboveTop`（0.5）。

### 修改檔案

| 檔案 | 修改 |
| --- | --- |
| `Scripts/Presentation/GateDefenseHud.cs` | 三個面板、`BuildStatusText`、`defenseTargetLabel`，刪除 `missionBanner`。 |
| `Scripts/Presentation/MissionBanner.cs` | 只改說明文字。 |
| `Scripts/Presentation/TowerModelVisual.cs` | 停用砲管、移動砲口與塔號標籤。 |
| `Scripts/Gameplay/Level/FixedTower.cs` | `Muzzle` 屬性。 |
| `Tests/PlayMode/Level1PlayerAndSkyPlayModeTests.cs` | 新增 HUD 文字順序測試；砲塔測試改為檢查砲管已停用。 |
| `Tests/PlayMode/Level1CombatPlayModeTests.cs` | 塔的外框由 3 個（基座、塔身、砲管）改為 2 個（塔身模型、寶石鑲座）。 |

### 驗證方式

使用者的 Unity 編輯器在本次工作途中開啟了專案。因此把 `Assets`、`Packages`、`ProjectSettings`、`Library` 複製到暫存資料夾，在副本上以批次模式驗證，沒有修改使用者開著的場景。

| 項目 | 結果 |
| --- | --- |
| 新增 PlayMode 測試 | `BuildStatusText` 共 5 行，依序以「能量」「玩家血量」「主鍋爐血量」「目前波次」「場上敵人」開頭。塔的砲管物件已停用，且不在 `VisualParts` 中。 |
| 測試修正 | 第一次執行有 3 項失敗，都是測試本身的問題，已修正：<br>• 外框數量測試仍預期 3 個。<br>• `Transform` 會被 NUnit 當成集合比較，改用參考相等。<br>• 批次模式下 `WaitForEndOfFrame` 不會結束，造成逾時，已改用一般的影格等待。 |
| EditMode 測試 | **46 項全數通過**，編譯沒有錯誤或警告。 |
| PlayMode 測試 | **53 項全數通過**（新增 1 項）。 |
| HUD 版面實際位置（左上角、左下角）與文字是否被裁切、與對話框是否重疊；砲口移到塔冠後的鉚釘飛行外觀；塔號標籤位置 | **尚未驗證**：批次模式不會呼叫 `OnGUI`，也無法擷取 IMGUI 畫面，需在編輯器中進入 Play 確認。 |
