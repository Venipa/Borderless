using System.Runtime.InteropServices;

namespace Borderless.App.Services;

/// <summary>
/// Mutes Core Audio sessions for a process via WASAPI session APIs.
/// </summary>
public sealed class AudioMuteService : IDisposable
{
    private static readonly Guid AudioSessionManager2Iid = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly Guid MmDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    private readonly Dictionary<int, bool> _desiredMute = new();
    private readonly Dictionary<int, bool> _appliedMute = new();
    private readonly object _gate = new();
    private bool _disposed;

    public void SetMuteDesired(int processId, bool mute)
    {
        lock (_gate)
        {
            if (_desiredMute.TryGetValue(processId, out var desired)
                && desired == mute
                && _appliedMute.TryGetValue(processId, out var applied)
                && applied == mute)
            {
                return;
            }

            _desiredMute[processId] = mute;
        }

        // Mark applied even if no session yet; Refresh re-asserts for late sessions.
        TryApplyMute(processId, mute);
        lock (_gate)
        {
            _appliedMute[processId] = mute;
        }
    }

    public void Clear(int processId)
    {
        lock (_gate)
        {
            _desiredMute.Remove(processId);
            _appliedMute.Remove(processId);
        }

        TryApplyMute(processId, false);
    }

    public void Refresh()
    {
        Dictionary<int, bool> snapshot;
        lock (_gate)
        {
            snapshot = new Dictionary<int, bool>(_desiredMute);
        }

        foreach (var (processId, mute) in snapshot)
        {
            // Re-assert so newly created audio sessions pick up the desired mute.
            if (TryApplyMute(processId, mute))
            {
                lock (_gate)
                {
                    _appliedMute[processId] = mute;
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

        Dictionary<int, bool> snapshot;
        lock (_gate)
        {
            snapshot = new Dictionary<int, bool>(_desiredMute);
            _desiredMute.Clear();
            _appliedMute.Clear();
        }

        foreach (var processId in snapshot.Keys)
        {
            TryApplyMute(processId, false);
        }
    }

    // Raw COM vtable calls (NativeAOT has no built-in COM interop). Slots per mmdeviceapi.h / audiopolicy.h.
    private static unsafe bool TryApplyMute(int processId, bool mute)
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

                    // ISimpleAudioVolume::SetMute (slot 5)
                    var eventContext = Guid.Empty;
                    var setMute = (delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, int>)Slot(volume, 5);
                    if (setMute(volume, mute ? 1 : 0, &eventContext) == 0)
                    {
                        applied = true;
                    }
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
