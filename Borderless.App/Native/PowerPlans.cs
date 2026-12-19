using System.Runtime.InteropServices;

namespace Borderless.App.Native;

/// <summary>A power plan installed on this PC, with the name Windows shows.</summary>
public sealed record PowerPlan(Guid Id, string Name);

internal static unsafe class PowerPlans
{
    private const uint AccessScheme = 16;

    public static List<PowerPlan> List()
    {
        var plans = new List<PowerPlan>();
        Guid id;
        for (uint i = 0, size = (uint)sizeof(Guid); PowerEnumerate(IntPtr.Zero, null, null, AccessScheme, i, &id, ref size) == 0; i++, size = (uint)sizeof(Guid))
        {
            plans.Add(new PowerPlan(id, ReadName(id)));
        }

        return plans;
    }

    public static Guid? Active()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out var id) != 0)
        {
            return null;
        }

        var result = *id;
        Marshal.FreeHGlobal((IntPtr)id);
        return result;
    }

    public static bool Activate(Guid id) => PowerSetActiveScheme(IntPtr.Zero, &id) == 0;

    private static string ReadName(Guid id)
    {
        uint size = 0;
        _ = PowerReadFriendlyName(IntPtr.Zero, &id, null, null, null, ref size);
        var buffer = new byte[size + 2];
        fixed (byte* name = buffer)
        {
            return size > 0 && PowerReadFriendlyName(IntPtr.Zero, &id, null, null, name, ref size) == 0
                ? new string((char*)name)
                : id.ToString();
        }
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerEnumerate(IntPtr root, Guid* scheme, Guid* subGroup, uint access, uint index, Guid* buffer, ref uint size);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr root, Guid* scheme, Guid* subGroup, Guid* setting, byte* buffer, ref uint size);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr root, out Guid* scheme);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr root, Guid* scheme);
}
