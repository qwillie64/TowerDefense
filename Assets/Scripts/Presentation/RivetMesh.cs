using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 鉚釘網格：由 Art/Rivet/Rivet.fbx 烘焙成 Resources/Models/RivetMesh.asset，
    /// 大小與圓錐（<see cref="ConeMesh"/>）相同：長、寬、高都在 -0.5～0.5 之內，釘身尖端朝 +Z、釘頭在 -Z。
    /// 所以原本以圓錐設定的縮放（例如塔的 rivetScale）可以直接沿用。找不到資產時退回圓錐。
    /// </summary>
    public static class RivetMesh
    {
        public const string ResourcePath = "Models/RivetMesh";

        private static Mesh _shared;

        public static Mesh Shared
        {
            get
            {
                if (_shared == null)
                {
                    _shared = Resources.Load<Mesh>(ResourcePath);
                    if (_shared == null)
                    {
                        Debug.LogWarning($"找不到鉚釘網格 Resources/{ResourcePath}，改用圓錐。");
                        _shared = ConeMesh.Shared;
                    }
                }

                return _shared;
            }
        }
    }
}
