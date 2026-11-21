// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System.ComponentModel;
using System.Reflection;
using System.Reflection.Metadata;
using Qt.DotNet;

[assembly: MetadataUpdateHandler(typeof(MTest_HotReload.HotReloadMonitor))]

namespace MTest_HotReload
{
    // Counts the calls the runtime makes after it applied a C# edit. The adapter's own handler
    // runs on the same path, so a count above 0 shows that it ran, too.
    internal static class HotReloadMonitor
    {
        public static int clearCacheCalls;
        public static int updateApplicationCalls;
        public static event Action Updated;

        public static void ClearCache(Type[] _) => Interlocked.Increment(ref clearCacheCalls);

        public static void UpdateApplication(Type[] _)
        {
            Interlocked.Increment(ref updateApplicationCalls);
            Updated?.Invoke();
        }
    }

    public class Probe : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public Probe()
        {
            HotReloadMonitor.Updated += Refresh;
            Refresh();
        }

        public string Message { get; private set; }
        public string Handlers { get; private set; }
        public string Overload { get; private set; }
        public string Lookup { get; private set; }
        public string Hooks { get; private set; }
        public string Process { get; private set; }

        public string EditStatus { get; private set; } = "Ready";

        public void ChangeMessage() => EditSource(TestSource.ChangeMessage);
        public void AddOverload() => EditSource(TestSource.AddOverload);

        private void EditSource(Action edit)
        {
            try {
                edit();
                EditStatus = "Source saved. Press Hot Reload to apply changes.";
            } catch (Exception e) {
                EditStatus = e.Message;
            }
            PropertyChanged?.Invoke(this, new(nameof(EditStatus)));
        }

        public void Refresh()
        {
            Message = HotReloadSubject.MessageText();
            Handlers = $"ClearCache {HotReloadMonitor.clearCacheCalls},"
                + $" UpdateApplication {HotReloadMonitor.updateApplicationCalls}";
            Overload = SelectedOverload();
            Lookup = LookupGeneration();
            Hooks = AppContext.GetData("STARTUP_HOOKS") as string ?? "(none)";
            Process = $"pid {Environment.ProcessId},"
                + $" updates supported: {MetadataUpdater.IsSupported}";
            foreach (var name in new[] {
                nameof(Message), nameof(Handlers), nameof(Overload), nameof(Lookup),
                nameof(Hooks), nameof(Process) }) {
                PropertyChanged?.Invoke(this, new(name));
            }
        }

        // Resolves Choice.Select for a string argument the way native code does, through the
        // adapter and its lookup cache, and names the parameter type of the method it chose.
        private static string SelectedOverload()
        {
            try {
                var function = Adapter.ResolveStaticMethod(
                    typeof(Choice).AssemblyQualifiedName, nameof(Choice.Select), 2,
                    [new(typeof(int)), new(typeof(string))]);
                var getMember = typeof(Adapter).GetMethod("GetMember",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (getMember?.Invoke(null, [function]) is not MethodInfo method)
                    return "(adapter has no GetMember)";
                return $"Select({method.GetParameters()[0].ParameterType.Name})";
            } catch (Exception e) {
                return $"error: {e.GetBaseException().Message}";
            }
        }

        private static object _firstLookup;

        // The adapter replaces its lookup cache on every metadata update.
        private static string LookupGeneration()
        {
            var field = typeof(Adapter).GetField("_MethodLookup",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (field == null)
                return "(adapter has no lookup cache)";
            var current = field.GetValue(null);
            _firstLookup ??= current;
            return ReferenceEquals(_firstLookup, current) ? "unchanged" : "replaced";
        }
    }
}
