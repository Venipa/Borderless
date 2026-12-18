using System.Runtime.InteropServices;

namespace Borderless.App.Services;

/// <summary>
/// Lowers or mutes a process's Core Audio sessions while it is in the background, then restores them.
/// </summary>
public sealed class AudioMuteService : IDisposable
{
    private static readonly Guid AudioSessionManager2Iid = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly Guid MmDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    // Per process: null = normal, 0 = mute, 1-100 = volume in percent.
    private readonly Dictionary<int, int?> _desired = new();
    private readonly Dictionary<int, int?> _applied = new();

    // Mixer level a process had before it was lowered; put back when it returns to normal.
    private readonly Dictionary<int, float> _original = new();
    private readonly object _gate = new();
    private bool _disposed;

    public void SetBackgroundVolume(int processId, int? percent)
    {
        lock (_gate)
        {
            if (_desired.TryGetValue(processId, out var desired)
                && desired == percent
                && _applied.TryGetValue(processId, out var applied)
                && applied == percent)
            {
                return;
            }

            _desired[processId] = percent;
        }

        // Mark applied even if no session yet; Refresh re-asserts for late sessions.
        Apply(processId, percent);
        lock (_gate)
        {
            _applied[processId] = percent;
        }
    }

    public void Clear(int processId)
    {
        lock (_gate)
        {
            _desired.Remove(processId);
            _applied.Remove(processId);
        }

        Apply(processId, null);
    }

    public void Refresh()
    {
        Dictionary<int, int?> snapshot;
        lock (_gate)
        {
            snapshot = new Dictionary<int, int?>(_desired);
        }

        foreach (var (processId, percent) in snapshot)
        {
            // Re-assert so newly created audio sessions pick up the level too.
            if (Apply(processId, percent))
            {
                lock (_gate)
                {
                    _applied[processId] = percent;
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        List<int> processIds;
        lock (_gate)
        {
            processIds = [.. _desired.Keys];
            _desired.Clear();
            _applied.Clear();
        }

        foreach (var processId in processIds)
        {
            Apply(processId, null);
        }
    }

    private bool Apply(int processId, int? percent)
    {
        float? original;
        lock (_gate)
        {
            original = _original.TryGetValue(processId, out var saved) ? saved : null;
        }

        var applied = TryApply(processId, percent, ref original);
        lock (_gate)
        {
            if (percent is > 0 && original is { } level)
            {
                _original[processId] = level;
            }
            else if (applied || percent is null)
            {
                _original.Remove(processId);
            }
        }

        return applied;
    }

    /// <summary>Never raises a session above the level it had: 30% on an app already at 20% leaves it at 20%.</summary>
    internal static float LoweredLevel(float original, int percent) => Math.Min(original, percent / 100f);

    // Raw COM vtable calls (NativeAOT has no built-in COM interop). Slots per mmdeviceapi.h / audiopolicy.h.
    private static unsafe bool TryApply(int processId, int? percent, ref float? original)
    {
        var initHr = CoInitializeEx(IntPtr.Zero, CoInitMultithreaded);
        IntPtr enumerator = 0, device = 0, manager = 0, sessions = 0;
        var applied = false;
        try
        {
            var clsid = MmDeviceEnumeratorClsid;
            var iid = MmDeviceEnumeratorIid;
            if (CoCreateInstance(&clsid, IntPtr.Zero, ClsCtxInProcServer, &iid, &enumerator) != 0)
            {
                return false;
            }

            // IMMDeviceEnumerator::GetDefaultAudioEndpoint (slot 4)
            if (Call<int, int, IntPtr>(enumerator, 4, EDataFlowRender, ERoleMultimedia, &device) != 0 || device == 0)
            {
                return false;
            }

            // IMMDevice::Activate (slot 3)
            var managerIid = AudioSessionManager2Iid;
            var activate = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, IntPtr, IntPtr*, int>)Slot(device, 3);
            if (activate(device, &managerIid, ClsCtxInProcServer, IntPtr.Zero, &manager) != 0 || manager == 0)
            {
                return false;
            }

            // IAudioSessionManager2::GetSessionEnumerator (slot 5)
            var getEnum = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(manager, 5);
            if (getEnum(manager, &sessions) != 0 || sessions == 0)
            {
                return false;
            }

            // IAudioSessionEnumerator::GetCount (3), GetSession (4)
            var count = 0;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(sessions, 3))(sessions, &count);
            var getSession = (delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)Slot(sessions, 4);
            for (var i = 0; i < count; i++)
            {
                IntPtr control = 0;
                if (getSession(sessions, i, &control) != 0 || control == 0)
                {
                    continue;
                }

                IntPtr control2 = 0, volume = 0;
                try
                {
                    var control2Iid = AudioSessionControl2Iid;
                    if (Marshal.QueryInterface(control, in control2Iid, out control2) != 0)
                    {
                        continue;
                    }

                    // IAudioSessionControl2::GetProcessId (slot 14)
                    uint sessionPid = 0;
                    var getPid = (delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(control2, 14);
                    if (getPid(control2, &sessionPid) != 0 || (int)sessionPid != processId)
                    {
                        continue;
                    }

                    var volumeIid = SimpleAudioVolumeIid;
                    if (Marshal.QueryInterface(control, in volumeIid, out volume) != 0)
                    {
                        continue;
                    }

                    // ISimpleAudioVolume: SetMasterVolume (3), GetMasterVolume (4), SetMute (5)
                    var eventContext = Guid.Empty;
                    var setLevel = (delegate* unmanaged[Stdcall]<IntPtr, float, Guid*, int>)Slot(volume, 3);
                    var getLevel = (delegate* unmanaged[Stdcall]<IntPtr, float*, int>)Slot(volume, 4);
                    var setMute = (delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, int>)Slot(volume, 5);
                    var ok = true;
                    if (percent is > 0)
                    {
                        float current;
                        if (original is null && getLevel(volume, &current) == 0)
                        {
                            original = current;
                        }

                        ok &= setLevel(volume, LoweredLevel(original ?? 1f, percent.Value), &eventContext) == 0;
                        ok &= setMute(volume, 0, &eventContext) == 0;
                    }
                    else
                    {
                        if (original is { } level)
                        {
                            ok &= setLevel(volume, level, &eventContext) == 0;
                        }

                        ok &= setMute(volume, percent == 0 ? 1 : 0, &eventContext) == 0;
                    }

                    applied |= ok;
                }
                finally
                {
                    Release(volume);
                    Release(control2);
                    Release(control);
                }
            }
        }
        catch
        {
            // Audio sessions come and go; ignore transient COM failures.
        }
        finally
        {
            Release(sessions);
            Release(manager);
            Release(device);
            Release(enumerator);
            if (initHr >= 0)
            {
                CoUninitialize(); // balanced only when this call initialized COM (S_OK / S_FALSE)
            }
        }

        return applied;
    }

    private static unsafe IntPtr Slot(IntPtr comObject, int index) => (*(IntPtr**)comObject)[index];

    private static unsafe int Call<T1, T2, T3>(IntPtr comObject, int slot, T1 a, T2 b, T3* c)
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged =>
        ((delegate* unmanaged[Stdcall]<IntPtr, T1, T2, T3*, int>)Slot(comObject, slot))(comObject, a, b, c);

    private static void Release(IntPtr comObject)
    {
        if (comObject != 0)
        {
            Marshal.Release(comObject);
        }
    }

    private const int EDataFlowRender = 0;
    private const int ERoleMultimedia = 1;
    private const uint ClsCtxInProcServer = 0x1;
    private const uint CoInitMultithreaded = 0x0;

    private static readonly Guid MmDeviceEnumeratorIid = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid AudioSessionControl2Iid = new("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D");
    private static readonly Guid SimpleAudioVolumeIid = new("87CE5498-68D6-44E5-9215-6DA47EF883D8");

    [DllImport("ole32.dll")]
    private static extern unsafe int CoCreateInstance(Guid* clsid, IntPtr outer, uint context, Guid* iid, IntPtr* instance);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint coInit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
}
