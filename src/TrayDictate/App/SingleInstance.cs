namespace TrayDictate.App;

/// <summary>One TrayDictate per user session; a second launch pings the first and exits.</summary>
sealed class SingleInstance : IDisposable
{
    const string Name = @"Local\TrayDictate";
    readonly Mutex _mutex;
    readonly EventWaitHandle _ping;
    RegisteredWaitHandle? _wait;

    public bool IsFirst { get; }

    public SingleInstance()
    {
        _mutex = new Mutex(true, Name, out var created);
        IsFirst = created;
        _ping = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Ping");
    }

    public void PingFirst() => _ping.Set();

    public void OnPinged(Action action) =>
        _wait = ThreadPool.RegisterWaitForSingleObject(_ping, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _wait?.Unregister(null);
        _ping.Dispose();
        if (IsFirst) _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
