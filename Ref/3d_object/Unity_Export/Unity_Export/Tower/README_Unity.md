# SM_Tower v2 ＋ T_Tower 貼圖 — Unity（URP）匯入說明

匯出自 Blender 5.2.2（FBX 7.4，公尺，Y-up，-Z forward，已烘焙軸向 → Unity 中旋轉 0、縮放 1）。
插槽朝 Unity 的 +Z（正前方）。兩個 FBX 原點相同（塔底中心），放同一位置即對齊。

## 檔案
| 檔案 | 說明 |
|---|---|
| SM_Tower.fbx | 父物件 SM_Tower ＋ `_LOD0`（1,472 tris）＋ `_LOD1`（1,088 tris）→ Unity 自動建立 LOD Group |
| SM_Tower_GemSocket.fbx | 基座正面寶石鑲座（336 tris，獨立物件） |
| T_Tower_BaseColor.png | 1024²，**sRGB**，tiling（1 張 = 2 m × 2 m，5 層砌石） |
| T_Tower_Normal.png | 1024²，**Texture Type = Normal map**，OpenGL（+Y）＝Unity 慣例 |
| T_Tower_MaskMap.png | 1024²，**sRGB 關閉**；R＝金屬度（石材為 0）、G＝AO、B＝未用、A＝平滑度 |
| T_Tower_Damage.png | 512²，**sRGB 關閉**；R／G／B＝破損第 1／2／3 階（每階包含前一階）；Wrap U＝Repeat、V＝Clamp |

## 網格資料
- `uv0`（UVMap）：tiling 石材，1 UV = 2 m；每一圈取整數張寬，接縫對得起來
- `uv1`（DamageUV）：整座塔的圓柱投影，u＝方位（接縫在塔背面，正面 u=0.5），v＝高度/6.44 → 給 T_Tower_Damage
  - 塔是玩家在遊戲中建造的動態物件，不烘焙光照貼圖 → uv1 可放心給破損用。**匯入時不要勾 Generate Lightmap UVs。**
- 頂點色 `Mask`：R＝1 為黃銅帶／爪扣（金屬區）。黃銅色 #9C8348、金屬度 1、平滑度約 0.55，由 shader 依頂點色套用。

## 在正式 M_Tower shader 完成前，先用 URP/Lit 看效果
- Base Map ← T_Tower_BaseColor
- Metallic Map ← T_Tower_MaskMap，Smoothness Source = **Metallic Alpha**
- Occlusion Map ← T_Tower_MaskMap（URP 讀 G 通道 = AO）
- Normal Map ← T_Tower_Normal，強度 **0.6**（規格 §6 上限）
- 限制：URP/Lit 讀不到頂點色 → 黃銅帶暫時會是石頭色；破損裂縫也要等 M_Tower。

## M_Tower（下一步，自訂 URP shader）會用到的參數
`_DamageStage`（0–1，在 R→G→B 間連續內插）、`_AttrColor`（HDR，裂縫發光色）、`_AttrPulse`、`_CriticalWhite`，全部走 MaterialPropertyBlock＋GPU Instancing。
Blender 預覽裡的作法相同：物件自訂屬性 `_DamageStage`／`_AttrColor` 驅動同一個材質。
