# SK_GreySoldier（灰兵）— Unity（URP）匯入說明

匯出自 Blender 5.3（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。正面朝 Unity 的 +Z。

## 檔案
| 檔案 | 說明 |
|---|---|
| SK_GreySoldier.fbx | **建議用這個**：網格（20,000 面）＋ 骨架 ＋ 動畫 ＋ 嵌入貼圖 |
| SM_GreySoldier.obj ／ .mtl | 靜態版（OBJ 存不了骨架和動畫，只有休息姿勢），貼圖讀同資料夾的 T_ 檔 |
| T_GreySoldier_BaseColor | 4096²（鉚釘 1024²），**sRGB** |
| T_GreySoldier_Normal.png | **Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_GreySoldier_MaskMap.png | **sRGB 關閉**；R＝金屬度、G＝AO、B＝未用、A＝平滑度（同 T_Tower_MaskMap 規格） |

## 骨架
GreySoldier_Rig（22 根骨頭，人形：root、hips、spine、chest、neck、head、shoulder／upper_arm／forearm／hand、thigh／shin／foot／toe 各 .L .R）

## 動畫 clip（FBX 內）
| Clip | 格數 | 說明 |
|---|---|---|
| `Walk` | 1–33 | 原地走路循環（32 格，第 33 格＝第 1 格）。Loop Time 打勾，End 設 32 才不會頓一下 |

FBX 的 clip 名稱會顯示成 `GreySoldier_Rig|…|名稱`，在 Animation 分頁可以改短。24 fps。

## URP/Lit 設定
- Base Map ← T_GreySoldier_BaseColor
- Metallic Map ← T_GreySoldier_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_GreySoldier_MaskMap（URP 讀 G 通道）
- Normal Map ← T_GreySoldier_Normal
- FBX 匯入後：Inspector → Materials → **Extract Textures**／Extract Materials，再把 MaskMap 接上（FBX 只帶彩色與法線）
- Rig 分頁：Animation Type = **Generic**（非 Humanoid 規格骨架）

## 注意
- 煙霧特效（身體起伏、流動煙紋、往上竄的煙絲）是 Blender 的程序化效果，**不會跟著 FBX 過去**；在 Unity 請用 Particle System／VFX Graph 另外做。黑灰色身體部分的 MaskMap 金屬度為 0。
- 4K 貼圖可在 Unity 的 Max Size 調成 2048 省記憶體，畫質差異不大。
