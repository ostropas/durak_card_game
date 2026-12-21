using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal interface IShapeFill
    {
        // u runs left to right, v top to bottom, both 0..1 across the shape.
        Color Sample(float u, float v);
    }
}
