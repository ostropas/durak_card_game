using System;

namespace Durak.Client.Infrastructure.Loading
{
    public interface ILoadingScreen : IProgress<float>
    {
        void Show();
        void Hide();
    }
}
