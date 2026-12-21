// netstandard2.1 and Unity's profile lack this type; the compiler needs it for records and init-only setters.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
