using System;
using System.Collections.Generic;
using UnityEngine;

namespace Durak.Client.UI.Theme
{
    [CreateAssetMenu(menuName = "Durak/UI Theme", fileName = "UiTheme")]
    public sealed class UiTheme : ScriptableObject
    {
        [Serializable]
        private struct Entry
        {
            [SerializeField] private ThemeColor _token;
            [SerializeField] private Color _color;

            public Entry(ThemeColor token, Color color)
            {
                _token = token;
                _color = color;
            }

            public ThemeColor Token => _token;
            public Color Color => _color;
        }

        [SerializeField] private List<Entry> _colors = new();

#if UNITY_EDITOR
        public event Action Changed;

        internal void NotifyChanged() => Changed?.Invoke();

        private void OnValidate() => NotifyChanged();
#endif

        public bool TryGet(ThemeColor token, out Color color)
        {
            foreach (var entry in _colors)
            {
                if (entry.Token == token)
                {
                    color = entry.Color;
                    return true;
                }
            }

            color = default;
            return false;
        }

        internal void Set(ThemeColor token, Color color)
        {
            var entry = new Entry(token, color);
            for (var i = 0; i < _colors.Count; i++)
            {
                if (_colors[i].Token == token)
                {
                    _colors[i] = entry;
                    return;
                }
            }

            _colors.Add(entry);
        }
    }
}
