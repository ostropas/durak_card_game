using System;

namespace Durak.Client.Core.Progress
{
    public sealed class ProgressRange : IProgress<float>
    {
        private readonly IProgress<float> _target;
        private readonly float _from;
        private readonly float _to;

        public ProgressRange(IProgress<float> target, float from, float to)
        {
            _target = target;
            _from = from;
            _to = to;
        }

        public void Report(float value)
        {
            var clamped = Math.Clamp(value, 0f, 1f);
            _target.Report(_from + (_to - _from) * clamped);
        }
    }
}
