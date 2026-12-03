using Il2CppInterop.Runtime.InteropTypes;

namespace Liquidwarp.Catalogue.Client;

internal static class NativeIdentity
{
    // Interface and class wrappers can refer to the same native inventory, item, or session.
    internal static bool Same(IIl2CppObjectBase left, IIl2CppObjectBase right) =>
        ReferenceEquals(left, right) || (left != null && right != null && left.Pointer == right.Pointer);
}
