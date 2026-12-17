# SK_Hero（主角）— Unity（URP）匯入說明

匯出自 Blender 5.3（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。正面朝 Unity 的 +Z。

## 檔案
| 檔案 | 說明 |
|---|---|
| SK_Hero.fbx | 網格（15,000 面，含右手板手）＋ 骨架 ＋ 動畫 ＋ 嵌入貼圖 |
| T_Hero_BaseColor.jpg | 4096²，**sRGB** |
| T_Hero_Normal.png | **Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_Hero_MaskMap.png | **sRGB 關閉**；R＝金屬度、G＝AO、B＝未用、A＝平滑度（同 T_Tower_MaskMap 規格） |

## 骨架
Hero_Rig（22 根骨頭，人形：root、hips、spine、chest、neck、head、shoulder／upper_arm／forearm／hand、thigh／shin／foot／toe 各 .L .R）。板手綁在右手 hand 骨上，跟著手一起動。

## 動畫 clip（FBX 內）
| Clip | 格數 | 說明 |
|---|---|---|
| `Walk` | 1–33 | 原地走路循環（32 格，第 33 格＝第 1 格）。Loop Time 打勾，End 設 32 才不會頓一下 |
| `Run` | 1–17 | 原地跑步循環（16 格，第 17 格＝第 1 格）。Loop Time 打勾，End 設 16 |

FBX 的 clip 名稱會顯示成 `Hero_Rig|…|名稱`，在 Animation 分頁可以改短。24 fps。兩個都是原地動畫（root 不前進），角色移動請用程式控制位置；Root Motion 不用開。

## URP/Lit 設定
- Base Map ← T_Hero_BaseColor
- Metallic Map ← T_Hero_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_Hero_MaskMap（URP 讀 G 通道）
- Normal Map ← T_Hero_Normal
- FBX 匯入後：Inspector → Materials → **Extract Textures**／Extract Materials，再把 MaskMap 接上（FBX 只帶彩色與法線）
- Rig 分頁：Animation Type = **Generic**（非 Humanoid 規格骨架）

## 注意
- Blender 裡的「保留體積」（Preserve Volume）蒙皮在 Unity 不存在，Unity 用一般線性蒙皮；手肘、膝蓋彎很大時關節處可能稍微變細，正常距離看不太出來。
- 4K 貼圖可在 Unity 的 Max Size 調成 2048 省記憶體，畫質差異不大。
