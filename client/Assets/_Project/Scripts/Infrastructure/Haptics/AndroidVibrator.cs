using System;
using UnityEngine;
using UnityEngine.Android;

namespace Durak.Client.Infrastructure.Haptics
{
    // VibrationEffect needs API 26, the project's minimum. The VIBRATE permission is added at build time.
    public sealed class AndroidVibrator : IVibrator, IDisposable
    {
        private readonly AndroidJavaObject _vibrator;
        private readonly AndroidJavaClass _vibrationEffect;

        public AndroidVibrator()
        {
            _vibrator = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            _vibrationEffect = new AndroidJavaClass("android.os.VibrationEffect");
        }

        public void Vibrate(int milliseconds, int amplitude)
        {
            using var effect = _vibrationEffect.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, amplitude);
            _vibrator.Call("vibrate", effect);
        }

        public void Dispose()
        {
            _vibrator.Dispose();
            _vibrationEffect.Dispose();
        }
    }
}
