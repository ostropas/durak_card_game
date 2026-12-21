using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Theme
{
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    [DisallowMultipleComponent]
    public sealed class ThemeGraphic : MonoBehaviour
    {
        [SerializeField] private UiTheme _theme;
        [SerializeField] private ThemeColor _color;

        private void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                WatchTheme(_theme);
                ScheduleRecordedApply();
                return;
            }
#endif
            ApplyTheme();
        }

        public void SetToken(ThemeColor token)
        {
            _color = token;
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            if (_theme && _theme.TryGet(_color, out var color))
            {
                GetComponent<Graphic>().color = color;
            }
        }

#if UNITY_EDITOR
        [System.NonSerialized] private UiTheme _watchedTheme;

        internal bool Uses(UiTheme theme) => _theme == theme;

        internal Color ResolveEditorColor() => _theme.TryGet(_color, out var color) ? color : Color.magenta;

        // A prefab instance takes its colour from the prefab asset, which the theme updates on save;
        // writing it here would turn every instance into an override. It owns the colour only when
        // the instance already differs from its source: the colour, the token or the theme is overridden.
        internal bool OwnsColor()
        {
            var graphic = GetComponent<Graphic>();
            if (!UnityEditor.PrefabUtility.IsPartOfPrefabInstance(graphic)
                || UnityEditor.PrefabUtility.IsAddedComponentOverride(this))
            {
                return true;
            }

            using var graphicState = new UnityEditor.SerializedObject(graphic);
            using var themedState = new UnityEditor.SerializedObject(this);
            return graphicState.FindProperty("m_Color").prefabOverride
                || themedState.FindProperty(nameof(_color)).prefabOverride
                || themedState.FindProperty(nameof(_theme)).prefabOverride;
        }

        private void OnDisable() => WatchTheme(null);

        private void OnValidate()
        {
            if (Application.isPlaying || !isActiveAndEnabled)
            {
                return;
            }

            WatchTheme(_theme);
            ScheduleRecordedApply();
        }

        private void WatchTheme(UiTheme theme)
        {
            if (_watchedTheme == theme)
            {
                return;
            }

            if (_watchedTheme)
            {
                _watchedTheme.Changed -= ScheduleRecordedApply;
            }

            _watchedTheme = theme;
            if (_watchedTheme)
            {
                _watchedTheme.Changed += ScheduleRecordedApply;
            }
        }

        // Deferred: Unity rejects Undo and graphic changes made from inside OnValidate.
        private void ScheduleRecordedApply() => UnityEditor.EditorApplication.delayCall += ApplyRecorded;

        private void ApplyRecorded()
        {
            if (!this || !_theme || Application.isPlaying || !OwnsColor())
            {
                return;
            }

            var graphic = GetComponent<Graphic>();
            var color = ResolveEditorColor();
            if (graphic.color == color)
            {
                return;
            }

            UnityEditor.Undo.RecordObject(graphic, "Apply Theme Colour");
            graphic.color = color;
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(graphic);
        }
#endif
    }
}
