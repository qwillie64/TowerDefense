using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 灰化地面的視覺效果（只有外觀，不影響規則）：在地面上留下半透明的灰色圓斑，
    /// 圓斑出現後在 growDuration 內由小擴大到目標大小，之後一直留在原地。
    /// 圓斑使用物件池（最多 maxStains 個），數量用完時重複使用最舊的圓斑。
    /// 每個場景第一次使用時自動建立；沒有碰撞體，不影響指向與射程圈投影。
    /// </summary>
    public sealed class GreyStainField : MonoBehaviour
    {
        private const int MaxStains = 300;
        private const float GrowDuration = 3f;
        private const float StartSize = 0.6f;
        private const float MinTargetSize = 2f;
        private const float MaxTargetSize = 3.2f;
        private const float Lift = 0.13f;

        private sealed class Stain
        {
            public Transform Transform;
            public float Age;
            public float TargetSize;
        }

        private static GreyStainField _instance;
        private static Mesh _quadMesh;

        private readonly List<Stain> _stains = new List<Stain>(MaxStains);
        private readonly List<Stain> _growing = new List<Stain>();
        private Material _material;
        private int _nextReuse;

        /// <summary>目前場上的灰斑數量。</summary>
        public static int Count => _instance != null ? _instance._stains.Count : 0;

        /// <summary>在地面點留下一個灰斑；normal 為地面法線。</summary>
        public static void Spawn(Vector3 groundPoint, Vector3 normal)
        {
            if (_instance == null)
            {
                _instance = new GameObject("Grey Stains").AddComponent<GreyStainField>();
            }

            _instance.SpawnInternal(groundPoint, normal);
        }

        private void Awake()
        {
            _material = PrototypeMaterialLibrary.Get(PrototypeMaterialRole.GreyStain);
            if (_quadMesh == null)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quadMesh = quad.GetComponent<MeshFilter>().sharedMesh;
                Destroy(quad);
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void SpawnInternal(Vector3 groundPoint, Vector3 normal)
        {
            Stain stain;
            if (_stains.Count < MaxStains)
            {
                var stainObject = new GameObject("Grey Stain");
                stainObject.transform.SetParent(transform, false);
                stainObject.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
                var renderer = stainObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                stain = new Stain { Transform = stainObject.transform };
                _stains.Add(stain);
            }
            else
            {
                stain = _stains[_nextReuse];
                _nextReuse = (_nextReuse + 1) % MaxStains;
                _growing.Remove(stain);
            }

            var up = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            // Quad 的正面朝 -Z：讓 +Z 指向地面下方，正面就朝上；再繞法線隨機旋轉。
            stain.Transform.SetPositionAndRotation(
                groundPoint + up * Lift,
                Quaternion.AngleAxis(Random.Range(0f, 360f), up) * Quaternion.LookRotation(-up));
            stain.Age = 0f;
            stain.TargetSize = Random.Range(MinTargetSize, MaxTargetSize);
            stain.Transform.localScale = Vector3.one * StartSize;
            _growing.Add(stain);
        }

        private void Update()
        {
            for (var index = _growing.Count - 1; index >= 0; index--)
            {
                var stain = _growing[index];
                stain.Age += Time.deltaTime;
                var t = Mathf.Clamp01(stain.Age / GrowDuration);
                var eased = 1f - (1f - t) * (1f - t);
                stain.Transform.localScale = Vector3.one * Mathf.Lerp(StartSize, stain.TargetSize, eased);
                if (t >= 1f)
                {
                    _growing.RemoveAt(index);
                }
            }
        }
    }
}
