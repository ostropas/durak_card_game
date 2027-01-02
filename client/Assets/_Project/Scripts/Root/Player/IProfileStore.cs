using Durak.Contracts;

namespace Durak.Client.Root.Player
{
    public interface IProfileStore
    {
        ProfileChanged Load();
        void Save(ProfileChanged profile);
        void Clear();
    }
}
