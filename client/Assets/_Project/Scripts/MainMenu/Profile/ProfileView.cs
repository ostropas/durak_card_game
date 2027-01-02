using System.Linq;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Profile
{
    [DisallowMultipleComponent]
    public sealed class ProfileView : MonoBehaviour, IProfileView
    {
        private const char NoCharacter = '\0';

        [SerializeField] private TMP_InputField _name;
        [SerializeField, Tooltip("In the order of AvatarId.")] private AvatarOption[] _avatars;
        [SerializeField] private UiButton _save;
        [SerializeField] private UiButton _cheats;
        [SerializeField] private GameObject _cheatsGroup;
        [SerializeField] private GameObject _rules;
        [SerializeField] private GameObject _failure;

        public Observable<string> NameChanged => _name.onValueChanged.AsObservable(destroyCancellationToken);

        public Observable<AvatarId> AvatarClicked =>
            Observable.Merge(_avatars.Select(static (option, index) => option.Clicked.Select(index, static (_, avatar) => (AvatarId)avatar)));

        public Observable<Unit> SaveClicked => _save.Clicked;

        public Observable<Unit> CheatsClicked => _cheats.Clicked;

        public void SetName(string playerName) => _name.SetTextWithoutNotify(playerName);

        public void SelectAvatar(AvatarId avatar)
        {
            for (var index = 0; index < _avatars.Length; index++)
            {
                _avatars[index].SetSelected(index == (int)avatar);
            }
        }

        public void SetSaveEnabled(bool enabled) => _save.SetInteractable(enabled);

        public void SetFailed(bool failed)
        {
            _rules.SetActive(!failed);
            _failure.SetActive(failed);
        }

        public void SetCheatsShown(bool shown) => _cheatsGroup.SetActive(shown);

        private void Awake()
        {
            _name.characterLimit = NicknameRules.MaxLength;
            _name.onValidateInput = static (_, _, character) => NicknameRules.IsAllowed(character) ? character : NoCharacter;
            for (var index = 0; index < _avatars.Length; index++)
            {
                _avatars[index].Show((AvatarId)index);
            }
        }
    }
}
