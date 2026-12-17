# SK_GreyBeast（灰獸）— Unity（URP）匯入說明

匯出自 Blender 5.3（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。頭朝 Unity 的 +Z。

## 檔案
| 檔案 | 說明 |
|---|---|
| SK_GreyBeast.fbx | **建議用這個**：網格（20,000 面）＋ 骨架 ＋ 動畫 ＋ 嵌入貼圖 |
| SM_GreyBeast.obj ／ .mtl | 靜態版（OBJ 存不了骨架和動畫，只有休息姿勢），貼圖讀同資料夾的 T_ 檔 |
| T_GreyBeast_BaseColor | 4096²（鉚釘 1024²），**sRGB** |
| T_GreyBeast_Normal.png | **Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_GreyBeast_MaskMap.png | **sRGB 關閉**；R＝金屬度、G＝AO、B＝未用、A＝平滑度（同 T_Tower_MaskMap 規格） |

## 骨架
GreyBeast_Rig（20 根骨頭，四足：root、hips、chest、neck、head、tail.01–03、front_upper／front_lower／front_foot、back_upper／back_lower／back_foot 各 .L .R）

## 動畫 clip（FBX 內）
| Clip | 格數 | 說明 |
|---|---|---|
| `Walk` | 1–41 | 四足原地走路循環（40 格，左後→左前→右後→右前）。Loop Time 打勾，End 設 40 |

FBX 的 clip 名稱會顯示成 `GreyBeast_Rig|…|名稱`，在 Animation 分頁可以改短。24 fps。

## URP/Lit 設定
- Base Map ← T_GreyBeast_BaseColor
- Metallic Map ← T_GreyBeast_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_GreyBeast_MaskMap（URP 讀 G 通道）
- Normal Map ← T_GreyBeast_Normal
- FBX 匯入後：Inspector → Materials → **Extract Textures**／Extract Materials，再把 MaskMap 接上（FBX 只帶彩色與法線）
- Rig 分頁：Animation Type = **Generic**（非 Humanoid 規格骨架）

## 注意
- 背上的煙霧鬃毛是模型本身的形狀，會保留；會飄動的煙絲與表面起伏是 Blender 程序化效果，**不會跟著 FBX 過去**。
- 4K 貼圖可在 Unity 的 Max Size 調成 2048 省記憶體，畫質差異不大。
