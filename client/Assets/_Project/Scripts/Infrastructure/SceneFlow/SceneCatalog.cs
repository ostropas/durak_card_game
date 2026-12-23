using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.SceneFlow
{
    [CreateAssetMenu(menuName = "Durak/Scene Catalog", fileName = "SceneCatalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField] private AssetReference _mainMenu;
        [SerializeField] private AssetReference _gameplay;

        public AssetReference MainMenu => _mainMenu;
        public AssetReference Gameplay => _gameplay;
    }
}
