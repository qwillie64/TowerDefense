using CyberWizard.Gameplay.Resources;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 鉚釘堆的外觀：一個木箱加上一疊鉚釘（RivetMesh，釘頭朝下），鉚釘數量依剩餘庫存比例顯示，庫存用完只剩空箱。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RivetPile))]
    public sealed class RivetPileVisual : MonoBehaviour
    {
        private const int RivetVisualCount = 12;

        [SerializeField] private Material crateMaterial;
        [SerializeField] private Material rivetMaterial;

        private RivetPile _pile;
        private readonly GameObject[] _rivets = new GameObject[RivetVisualCount];

        private void Awake()
        {
            _pile = GetComponent<RivetPile>();
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Crate";
            crate.transform.SetParent(transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            crate.transform.localScale = new Vector3(2.4f, 1f, 1.6f);
            Apply(crate, crateMaterial);

            for (var index = 0; index < RivetVisualCount; index++)
            {
                var rivet = new GameObject($"Rivet {index}");
                rivet.transform.SetParent(transform, false);
                rivet.AddComponent<MeshFilter>().sharedMesh = RivetMesh.Shared;
                var renderer = rivet.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = rivetMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                var column = index % 4;
                var row = index / 4;
                rivet.transform.localPosition = new Vector3(-0.8f + column * 0.55f, 1.2f, -0.45f + row * 0.45f);
                rivet.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                rivet.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
                _rivets[index] = rivet;
            }
        }

        // 在 Start 才依庫存顯示：RivetPile 的 Awake（記錄初始庫存）不一定比本元件早執行。
        private void Start()
        {
            Refresh();
        }

        private void OnEnable()
        {
            _pile = GetComponent<RivetPile>();
            _pile.PickedUp += HandlePickedUp;
        }

        private void OnDisable()
        {
            _pile.PickedUp -= HandlePickedUp;
        }

        private void HandlePickedUp(int taken, int remaining) => Refresh();

        private void Refresh()
        {
            var ratio = _pile.InitialStock > 0 ? (float)_pile.Stock / _pile.InitialStock : 0f;
            var visible = Mathf.CeilToInt(ratio * RivetVisualCount);
            for (var index = 0; index < _rivets.Length; index++)
            {
                if (_rivets[index] != null)
                {
                    _rivets[index].SetActive(index < visible);
                }
            }
        }

        private static void Apply(GameObject target, Material material)
        {
            if (material != null)
            {
                target.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }
}
