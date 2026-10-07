using MegaCrit.Sts2.Core.Logging;
using STS2RitsuLib;

namespace EnderLilies.Scripts.Compatibility;

internal static class RitsuInteropProbe
{
    public static void LogLinkedVersion()
    {
        var assembly = typeof(RitsuLibFramework).Assembly.GetName();
        Log.Debug($"[EnderLilies] RitsuLib linked: {assembly.Name} {assembly.Version}");
    }
}
