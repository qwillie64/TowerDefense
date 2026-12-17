# SK_Lever（拉桿）— Unity（URP）匯入說明

匯出自 Blender 5.3（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。儀表板那面朝側面（X 軸方向，跟其他模型差 90°），放進場景後依需要轉 Y 軸即可。

## 檔案
| 檔案 | 說明 |
|---|---|
| SK_Lever.fbx | **建議用這個**：網格（8,076 面）＋ 骨架 ＋ 動畫 ＋ 嵌入貼圖 |
| SM_Lever.obj ／ .mtl | 靜態版（OBJ 存不了骨架和動畫，只有休息姿勢），貼圖讀同資料夾的 T_ 檔 |
| T_Lever_BaseColor | 4096²（鉚釘 1024²），**sRGB** |
| T_Lever_Normal.png | **Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_Lever_MaskMap.png | **sRGB 關閉**；R＝金屬度、G＝AO、B＝未用、A＝平滑度（同 T_Tower_MaskMap 規格） |

## 骨架
Lever_Rig（2 根骨頭：base＝底座／齒輪／支架／扇形齒條，lever＝扁桿／ON-OFF 橫板／卡榫／握把／球；lever 繞自身 X 軸轉 76°）

## 動畫 clip（FBX 內）
| Clip | 格數 | 說明 |
|---|---|---|
| `Lever_Off` | 1 | 停在 OFF（模型原本的位置）|
| `Lever_On` | 1 | 停在 ON |
| `Lever_SwitchOn` | 1–12 | OFF → ON：先往回帶一下 → 扳過去 → 稍微超過 → 彈回定位 |
| `Lever_SwitchOff` | 1–12 | ON → OFF |

FBX 的 clip 名稱會顯示成 `Lever_Rig|…|名稱`，在 Animation 分頁可以改短。24 fps。

## URP/Lit 設定
- Base Map ← T_Lever_BaseColor
- Metallic Map ← T_Lever_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_Lever_MaskMap（URP 讀 G 通道）
- Normal Map ← T_Lever_Normal
- FBX 匯入後：Inspector → Materials → **Extract Textures**／Extract Materials，再把 MaskMap 接上（FBX 只帶彩色與法線）
- Rig 分頁：Animation Type = **Generic**（非 Humanoid 規格骨架）

## 注意
- 建議在 Animator 裡做兩個狀態 Off／On，用 Trigger 播 SwitchOn／SwitchOff 轉場；Loop Time 不要勾。
- 4K 貼圖可在 Unity 的 Max Size 調成 2048 省記憶體，畫質差異不大。
