// Polyfill for C# 9+ init-only properties on netstandard2.1
// Required because System.Runtime.CompilerServices.IsExternalInit is only in net5.0+
#if NETSTANDARD2_1
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
#endif
