using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 角色外觀模型：把模型資產（FBX）掛在宿主物件底下，取代宿主原本的幾何外觀。
    /// - 宿主的碰撞體、尋路與 Renderer 都保留，只是 Renderer 不再繪製（forceRenderingOff），
    ///   所以依 Renderer.bounds 計算的腳底高度、狀態特效範圍等維持原樣。
    /// - 模型等比例縮放到指定高度（抵銷宿主的不等比縮放），腳底對齊宿主 Renderer 的底部，正面朝宿主的 +Z。
    /// - 模型若帶 Legacy Animation，可指定循環播放的動畫。
    /// </summary>
    public sealed class CharacterModelVisual : MonoBehaviour
    {
        private const string ModelObjectName = "Model";
        private const string SmokeCardName = "SmokeWisp";

        private static readonly Dictionary<GameObject, Bounds> MeasuredBounds = new Dictionary<GameObject, Bounds>();

        private Renderer _hostRenderer;
        private Renderer[] _renderers = System.Array.Empty<Renderer>();

        /// <summary>模型的所有 Renderer（不含宿主本身）。</summary>
        public IReadOnlyList<Renderer> Renderers => _renderers;

        /// <summary>模型根物件。</summary>
        public Transform Model { get; private set; }

        /// <summary>建立時模型頂端的世界高度（供血條等放在模型上方）。</summary>
        public float TopHeight { get; private set; }

        /// <summary>模型的 Legacy Animation；模型沒有動畫時為 null。</summary>
        public Animation Animation { get; private set; }

        /// <summary>
        /// 在 host 底下建立模型。prefab 為 null 時不做任何事並回傳 null（宿主保留原本外觀）。
        /// loopClip 不為空時循環播放該動畫。
        /// </summary>
        public static CharacterModelVisual Attach(GameObject host, GameObject prefab, float height, string loopClip = null)
        {
            if (host == null || prefab == null)
            {
                return null;
            }

            var visual = host.AddComponent<CharacterModelVisual>();
            visual.Build(prefab, Mathf.Max(0.01f, height), loopClip);
            return visual;
        }

        /// <summary>顯示或隱藏模型（例如玩家倒下等待重生時）。</summary>
        public void SetVisible(bool visible)
        {
            if (Model != null && Model.gameObject.activeSelf != visible)
            {
                Model.gameObject.SetActive(visible);
            }
        }

        private void Build(GameObject prefab, float height, string loopClip)
        {
            _hostRenderer = GetComponent<Renderer>();
            var hostBottom = _hostRenderer != null ? _hostRenderer.bounds.min.y : transform.position.y;
            if (_hostRenderer != null)
            {
                _hostRenderer.forceRenderingOff = true;
            }

            var model = Instantiate(prefab, transform, false);
            model.name = ModelObjectName;
            Model = model.transform;
            Model.localRotation = Quaternion.identity;
            Model.localPosition = Vector3.zero;
            _renderers = model.GetComponentsInChildren<Renderer>(true);

            // 抵銷宿主的不等比縮放後，依模型實際大小（模型本地空間）等比例縮放到指定高度。
            var hostScale = transform.lossyScale;
            var unscale = new Vector3(SafeInverse(hostScale.x), SafeInverse(hostScale.y), SafeInverse(hostScale.z));
            Model.localScale = unscale;
            var local = MeasureLocalBounds(prefab, Model);
            var factor = local.size.y > 0.0001f ? height / local.size.y : 1f;
            Model.localScale = unscale * factor;

            // 腳底對齊宿主 Renderer 的底部；水平置中於宿主。
            var foot = Model.TransformPoint(new Vector3(local.center.x, local.min.y, local.center.z));
            Model.position += new Vector3(transform.position.x - foot.x, hostBottom - foot.y, transform.position.z - foot.z);
            TopHeight = Model.TransformPoint(new Vector3(local.center.x, local.max.y, local.center.z)).y;

            foreach (var renderer in _renderers)
            {
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    // 敵人會走出模型原本的邊界（動畫），避免被錯誤剔除。
                    skinned.updateWhenOffscreen = true;
                }
                else if (renderer.name.Contains(SmokeCardName))
                {
                    // 灰兵、灰獸附帶的煙霧片（GS_SmokeWisp）匯入後沒有動畫，只是一片平板，先隱藏。
                    renderer.enabled = false;
                }
            }

            Animation = model.GetComponent<Animation>();
            if (Animation != null && !string.IsNullOrEmpty(loopClip))
            {
                var state = Animation[loopClip];
                if (state != null)
                {
                    state.wrapMode = WrapMode.Loop;
                    Animation.Play(loopClip);
                    // 錯開起始時間，避免同一波的敵人動作完全同步。
                    state.time = Random.value * state.length;
                }
                else
                {
                    Debug.LogWarning($"{prefab.name} 沒有動畫 {loopClip}。", this);
                }
            }
        }

        private static float SafeInverse(float value) => Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;

        /// <summary>
        /// 模型身體在模型本地空間的大小（每個模型資產只量一次）。
        /// 蒙皮網格剛建立時 Renderer.bounds 以根骨骼計算，可能與實際大小差很多，所以用骨骼矩陣直接計算頂點位置；
        /// 只量蒙皮網格（煙霧片等附屬網格不計入），沒有蒙皮網格時改量一般網格。
        /// </summary>
        private static Bounds MeasureLocalBounds(GameObject prefab, Transform model)
        {
            if (MeasuredBounds.TryGetValue(prefab, out var cached))
            {
                return cached;
            }

            var hasBounds = false;
            var bounds = new Bounds();
            void Add(Vector3 world)
            {
                var point = model.InverseTransformPoint(world);
                if (hasBounds)
                {
                    bounds.Encapsulate(point);
                }
                else
                {
                    bounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
            }

            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned.Length > 0)
            {
                foreach (var renderer in skinned)
                {
                    // 以蒙皮公式計算頂點的世界位置：Σ 權重 ×（骨骼 localToWorld × bindpose）× 頂點。
                    var mesh = renderer.sharedMesh;
                    var bones = renderer.bones;
                    if (mesh == null || bones == null || bones.Length == 0)
                    {
                        continue;
                    }

                    var bindposes = mesh.bindposes;
                    var skin = new Matrix4x4[bones.Length];
                    for (var index = 0; index < bones.Length; index++)
                    {
                        skin[index] = bones[index] != null && index < bindposes.Length
                            ? bones[index].localToWorldMatrix * bindposes[index]
                            : renderer.transform.localToWorldMatrix;
                    }

                    var vertices = mesh.vertices;
                    var weights = mesh.boneWeights;
                    for (var index = 0; index < vertices.Length; index++)
                    {
                        var weight = weights[index];
                        var vertex = vertices[index];
                        var world = skin[weight.boneIndex0].MultiplyPoint3x4(vertex) * weight.weight0
                                    + skin[weight.boneIndex1].MultiplyPoint3x4(vertex) * weight.weight1
                                    + skin[weight.boneIndex2].MultiplyPoint3x4(vertex) * weight.weight2
                                    + skin[weight.boneIndex3].MultiplyPoint3x4(vertex) * weight.weight3;
                        Add(world);
                    }
                }
            }
            else
            {
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null)
                    {
                        continue;
                    }

                    foreach (var vertex in filter.sharedMesh.vertices)
                    {
                        Add(filter.transform.TransformPoint(vertex));
                    }
                }
            }

            MeasuredBounds[prefab] = bounds;
            return bounds;
        }
    }
}
