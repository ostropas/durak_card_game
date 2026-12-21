using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.SceneFlow
{
    [CreateAssetMenu(menuName = "Durak/Scene Catalog", fileName = "SceneCatalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField] private AssetReference _mainMenu;

        public AssetReference MainMenu => _mainMenu;
    }
}
