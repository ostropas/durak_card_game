using System;
using System.Collections.Generic;
using Durak.Client.Core.Progress;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ProgressRangeTests
    {
        [TestCase(0f, 0.2f)]
        [TestCase(0.5f, 0.4f)]
        [TestCase(1f, 0.6f)]
        [TestCase(-1f, 0.2f)]
        [TestCase(2f, 0.6f)]
        public void Report_MapsValueIntoRange(float reported, float expected)
        {
            var target = new RecordingProgress();
            var range = new ProgressRange(target, 0.2f, 0.6f);

            range.Report(reported);

            Assert.That(target.Values, Has.Count.EqualTo(1));
            Assert.That(target.Values[0], Is.EqualTo(expected).Within(1e-5f));
        }

        private sealed class RecordingProgress : IProgress<float>
        {
            public List<float> Values { get; } = new();

            public void Report(float value) => Values.Add(value);
        }
    }
}
