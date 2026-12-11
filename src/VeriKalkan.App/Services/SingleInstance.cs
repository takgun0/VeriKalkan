namespace VeriKalkan.App.Services;

/// <summary>
/// Uygulamanın tek kopya çalışmasını sağlar. İkinci kez açılırsa
/// ilk kopyaya "pencereni göster" sinyali gönderir ve kapanır.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
#if FAKE_FIREWALL
    private const string Suffix = ".Deneme";
#else
    private const string Suffix = "";
#endif
    private const string MutexName = @"Local\VeriKalkan.TekKopya" + Suffix;
    private const string EventName = @"Local\VeriKalkan.PencereyiGoster" + Suffix;

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private RegisteredWaitHandle? _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent)
    {
        _mutex = mutex;
        _showEvent = showEvent;
    }

    /// <summary>İlk kopya isek nesneyi, değilsek null döner.</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        return new SingleInstance(mutex, new EventWaitHandle(false, EventResetMode.AutoReset, EventName));
    }

    public static void SignalFirstInstance()
    {
        if (EventWaitHandle.TryOpenExisting(EventName, out var existing))
        {
            using (existing)
                existing.Set();
        }
    }

    /// <summary>Başka bir kopya açılmaya çalışıldığında çağrılır (arka plan iş parçacığında).</summary>
    public void OnShowRequested(Action callback)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showEvent, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _showEvent.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Başka bir iş parçacığından kapatılıyorsa sahiplik bizde değildir; işletim sistemi temizler.
        }
        _mutex.Dispose();
    }
}
