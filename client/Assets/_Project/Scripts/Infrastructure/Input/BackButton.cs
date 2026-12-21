using System;
using R3;
using UnityEngine.InputSystem;

namespace Durak.Client.Infrastructure.Input
{
    // The Input System reports Android's back button and back gesture as the Escape key.
    public sealed class BackButton : IBackButton, IDisposable
    {
        private readonly InputAction _action = new("Back", InputActionType.Button, "<Keyboard>/escape");
        private readonly Subject<Unit> _pressed = new();

        public BackButton()
        {
            _action.performed += OnPerformed;
            _action.Enable();
        }

        public Observable<Unit> Pressed => _pressed;

        public void Dispose()
        {
            _action.performed -= OnPerformed;
            _action.Dispose();
            _pressed.Dispose();
        }

        private void OnPerformed(InputAction.CallbackContext context) => _pressed.OnNext(Unit.Default);
    }
}
