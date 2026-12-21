using System;

namespace Durak.Client.UI.Layout
{
    [Flags]
    public enum SafeAreaEdges
    {
        None = 0,
        Top = 1,
        Bottom = 2,
        Left = 4,
        Right = 8,
        All = Top | Bottom | Left | Right,
    }
}
