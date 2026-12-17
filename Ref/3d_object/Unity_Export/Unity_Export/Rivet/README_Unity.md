# SM_Rivet（鉚釘）— Unity（URP）匯入說明

匯出自 Blender 5.3（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。尖端朝 Unity 的 +Z。

## 檔案
| 檔案 | 說明 |
|---|---|
| SM_Rivet.fbx | **建議用這個**：網格（2,064 面）＋ 骨架 ＋ 動畫 ＋ 嵌入貼圖 |
| SM_Rivet.obj ／ .mtl | 靜態版（OBJ 存不了骨架和動畫，只有休息姿勢），貼圖讀同資料夾的 T_ 檔 |
| T_Rivet_BaseColor | 4096²（鉚釘 1024²），**sRGB** |
| T_Rivet_Normal.png | **Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_Rivet_MaskMap.png | **sRGB 關閉**；R＝金屬度、G＝AO、B＝未用、A＝平滑度（同 T_Tower_MaskMap 規格） |

## 骨架
無（靜態道具／投射物）

## 動畫 clip（FBX 內）
| Clip | 格數 | 說明 |
|---|---|---|
| — | — | 無動畫 |

FBX 的 clip 名稱會顯示成 `|…|名稱`，在 Animation 分頁可以改短。24 fps。

## URP/Lit 設定
- Base Map ← T_Rivet_BaseColor
- Metallic Map ← T_Rivet_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_Rivet_MaskMap（URP 讀 G 通道）
- Normal Map ← T_Rivet_Normal
- FBX 匯入後：Inspector → Materials → **Extract Textures**／Extract Materials，再把 MaskMap 接上（FBX 只帶彩色與法線）
- Rig 分頁：Animation Type = **Generic**（非 Humanoid 規格骨架）

## 注意
- 全長約 8 cm，尖端朝 Unity 的 +Z（飛行方向），原點在重心附近，可直接當投射物旋轉／前進。
- 4K 貼圖可在 Unity 的 Max Size 調成 2048 省記憶體，畫質差異不大。
