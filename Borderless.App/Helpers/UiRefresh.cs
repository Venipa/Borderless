using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Borderless.App.Helpers;

/// <summary>
/// Bridges CommunityToolkit view models to AwAUI: any PropertyChanged / CollectionChanged in the
/// watched object graph schedules one coalesced re-render of every subscribed component.
/// </summary>
public static class UiRefresh
{
    private static readonly HashSet<object> Subscribed = new(ReferenceEqualityComparer.Instance);
    private static readonly List<object> Roots = [];
    private static event Action? Changed;
    private static int _queued;

    /// <summary>Components call this in OnMount with their Invalidate; dispose in OnUnmount.</summary>
    public static IDisposable Subscribe(Action invalidate)
    {
        Changed += invalidate;
        return new Unsubscriber(invalidate);
    }

    /// <summary>Watches <paramref name="root"/> and every app object / collection reachable from it.</summary>
    public static void Watch(object root)
    {
        Roots.Add(root);
        Rescan();
    }

    /// <summary>Request a re-render without a model change (e.g. window shown).</summary>
    public static void Request()
    {
        if (Interlocked.Exchange(ref _queued, 1) == 1)
        {
            return;
        }

        UiDispatch.Post(() =>
        {
            Volatile.Write(ref _queued, 0);
            Rescan();
            Changed?.Invoke();
            // Model changes start the UI's transitions (page, editor, rows, toggles): run them at full refresh rate.
            Native.FramePacing.PumpFor(BorderlessApp.MainWindowHandle, TimeSpan.FromMilliseconds(320));
        });
    }

    private static void Rescan()
    {
        var reachable = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var root in Roots)
        {
            Walk(root, reachable, depth: 0);
        }

        foreach (var gone in Subscribed.Where(o => !reachable.Contains(o)).ToList())
        {
            Detach(gone);
        }

        foreach (var added in reachable.Where(o => !Subscribed.Contains(o)).ToList())
        {
            Attach(added);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only walks Borderless.App types; the csproj roots this assembly (TrimmerRootAssembly).")]
    private static void Walk(object? node, HashSet<object> seen, int depth)
    {
        if (node is null || depth > 6 || !seen.Add(node))
        {
            return;
        }

        if (node is IEnumerable items and INotifyCollectionChanged)
        {
            foreach (var item in items)
            {
                if (IsAppType(item))
                {
                    Walk(item, seen, depth + 1);
                }
            }
        }

        if (!IsAppType(node))
        {
            return;
        }

        foreach (var prop in node.GetType().GetProperties())
        {
            if (prop.GetIndexParameters().Length != 0
                || !(typeof(INotifyPropertyChanged).IsAssignableFrom(prop.PropertyType)
                     || typeof(INotifyCollectionChanged).IsAssignableFrom(prop.PropertyType)
                     || prop.PropertyType.IsInterface))
            {
                continue;
            }

            object? value;
            try
            {
                value = prop.GetValue(node);
            }
            catch
            {
                continue;
            }

            if (value is INotifyPropertyChanged or INotifyCollectionChanged)
            {
                Walk(value, seen, depth + 1);
            }
        }
    }

    private static bool IsAppType(object? o) =>
        o?.GetType().Namespace?.StartsWith("Borderless.App", StringComparison.Ordinal) == true;

    private static void Attach(object o)
    {
        Subscribed.Add(o);
        if (o is INotifyPropertyChanged npc)
        {
            npc.PropertyChanged += OnPropertyChanged;
        }

        if (o is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged += OnCollectionChanged;
        }
    }

    private static void Detach(object o)
    {
        Subscribed.Remove(o);
        if (o is INotifyPropertyChanged npc)
        {
            npc.PropertyChanged -= OnPropertyChanged;
        }

        if (o is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged -= OnCollectionChanged;
        }
    }

    private static void OnPropertyChanged(object? sender, PropertyChangedEventArgs e) => Request();

    private static void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Request();

    private sealed class Unsubscriber(Action invalidate) : IDisposable
    {
        public void Dispose() => Changed -= invalidate;
    }
}
