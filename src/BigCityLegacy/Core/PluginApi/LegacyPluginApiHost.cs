using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using BepInEx;
using BepInEx.Bootstrap;
using BigCityLegacy.Api;

internal static class LegacyPluginApiHost
{
    private static int thread;
    internal static int AuthorityDepth { get; private set; }
    internal static void Authoritative(Action action)
    { CheckThread(); AuthorityDepth++; try { action(); } finally { AuthorityDepth--; } }
    private sealed class Job
    {
        internal LegacyPluginContext Owner; internal Action Action;
        internal readonly TaskCompletionSource<bool> Completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private static readonly ConcurrentQueue<Job> jobs = new ConcurrentQueue<Job>(), internalJobs = new ConcurrentQueue<Job>();
    internal static Task Invoke(LegacyPluginContext owner, Action action)
    {
        if (action == null) throw new ArgumentNullException(nameof(action));
        if (Thread.CurrentThread.ManagedThreadId == thread) { owner.Check(); action(); return Task.CompletedTask; }
        var job = new Job { Owner = owner, Action = action };
        lock (jobs)
        {
            if (owner.IsDisposed) throw new ObjectDisposedException(owner.Plugin.Guid);
            var queue = owner.Internal ? internalJobs : jobs;
            if (queue.Count >= (owner.Internal ? 32 : 224)) throw new InvalidOperationException("Unity dispatch queue is full.");
            queue.Enqueue(job);
        }
        return job.Completion.Task;
    }
    internal static void CancelJobs(LegacyPluginContext owner)
    { lock (jobs) foreach (var job in jobs.Concat(internalJobs).Where(j => j.Owner == owner)) job.Completion.TrySetCanceled(); }
    private static readonly Dictionary<string, LegacyPluginContext> contexts = new Dictionary<string, LegacyPluginContext>(StringComparer.OrdinalIgnoreCase);
    internal static void Initialize() { thread = Thread.CurrentThread.ManagedThreadId; }
    internal static void CheckThread()
    { if (thread == 0 || thread != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("BCL Plugin API must be used on the Unity thread after BCL Awake."); }
    internal static LegacyPluginDescriptor Describe(BaseUnityPlugin owner)
    {
        if (!owner || owner.Info?.Metadata == null) return null;
        var attr = (LegacyPluginApiAttribute)Attribute.GetCustomAttribute(owner.GetType(), typeof(LegacyPluginApiAttribute));
        if (attr == null) return null;
        string guid = owner.Info.Metadata.GUID;
        if (string.IsNullOrWhiteSpace(guid) || guid.Length > 128 || guid != guid.Trim() || guid.Any(char.IsControl) ||
            attr.ApiProtocolVersion < 1 || attr.ProtocolVersion < 1 || !Enum.IsDefined(typeof(LegacyPluginFeatureLevel), attr.FeatureLevel)) throw new ArgumentException("Invalid plugin API declaration: " + guid);
        return new LegacyPluginDescriptor { Guid = owner.Info.Metadata.GUID, Name = owner.Info.Metadata.Name, Version = owner.Info.Metadata.Version.ToString(),
            ApiProtocolVersion = attr.ApiProtocolVersion, ProtocolVersion = attr.ProtocolVersion, FeatureLevel = attr.FeatureLevel };
    }
    internal static ILegacyPluginContext Create(BaseUnityPlugin owner)
    {
        CheckThread();
        if (!LegacyCompatibility.IsFullMode) throw new NotSupportedException("Plugin API requires the supported PC game version.");
        var descriptor = Describe(owner) ?? throw new ArgumentException("Declare LegacyPluginApiAttribute on the BepInPlugin class.");
        if (descriptor.ApiProtocolVersion != LegacyPluginApi.ProtocolVersion) throw new NotSupportedException("Unsupported BCL API protocol: " + descriptor.ApiProtocolVersion);
        if (owner == BigCityLegacyPlugin.Instance) throw new ArgumentException("BCL uses an internal context.");
        if (!Chainloader.PluginInfos.TryGetValue(descriptor.Guid, out var info) || info.Instance != null && info.Instance != owner)
            throw new InvalidOperationException("Only the registered BepInEx plugin instance may own this context.");
        if (!owner.isActiveAndEnabled) throw new InvalidOperationException("Cannot register a disabled plugin.");
        if (contexts.TryGetValue(descriptor.Guid, out var existing))
        { if (existing.Owner != owner) throw new InvalidOperationException("Duplicate plugin GUID."); return existing; }
        var context = new LegacyPluginContext(owner, descriptor, false); contexts.Add(descriptor.Guid, context); return context;
    }
    internal static LegacyPluginContext InternalContext { get; private set; }
    internal static void CreateInternal(BigCityLegacyPlugin owner)
    {
        InternalContext = new LegacyPluginContext(owner, new LegacyPluginDescriptor { Guid = BigCityLegacyPlugin.PluginGuid, Name = BigCityLegacyPlugin.PluginName,
            Version = VersionInfo.ModVersionName, ApiProtocolVersion = LegacyPluginApi.ProtocolVersion, ProtocolVersion = 1, FeatureLevel = LegacyPluginFeatureLevel.ClientOptional }, true);
    }
    internal static IEnumerable<LegacyPluginDescriptor> Declarations(bool includeDisabled = false)
    {
        // Include code declarations even when plugins don't need a context on this side.
        foreach (var info in Chainloader.PluginInfos.Values.ToArray())
        {
            if (info?.Instance == null || !info.Instance.isActiveAndEnabled) continue;
            LegacyPluginDescriptor d = null;
            try { d = Describe(info.Instance); } catch (Exception ex) { BigCityLegacyPlugin.Log?.LogWarning(ex.Message); }
            if (d != null && (includeDisabled || LegacyPlugins.GetStatus(d.Guid).IsEnabled)) yield return d;
        }
    }
    internal static LegacyPluginContext Find(string guid)
    {
        if (InternalContext != null && string.Equals(guid, InternalContext.Plugin.Guid, StringComparison.OrdinalIgnoreCase)) return InternalContext;
        contexts.TryGetValue(guid, out var context); return context;
    }
    internal static void Remove(LegacyPluginContext context) { if (contexts.TryGetValue(context.Plugin.Guid, out var current) && current == context) contexts.Remove(context.Plugin.Guid); }
    internal static void Tick()
    {
        foreach (var context in contexts.Values.ToArray())
            if (!context.Owner || !context.Owner.isActiveAndEnabled) context.Dispose();
        for (int i = 0; i < 64; i++)
        {
            if (!internalJobs.TryDequeue(out var job) && !jobs.TryDequeue(out job)) break;
            if (job.Completion.Task.IsCompleted) continue;
            try { job.Owner.Check(); job.Action(); job.Completion.TrySetResult(true); }
            catch (Exception ex) { job.Completion.TrySetException(ex); }
        }
        LegacyPluginTransport.Tick();
    }
    internal static void Shutdown()
    { foreach (var context in contexts.Values.ToArray()) context.Dispose(); InternalContext?.Dispose(); InternalContext = null; LegacyPluginTransport.StopServer(); LegacyPluginTransport.StopClient(); }
}
