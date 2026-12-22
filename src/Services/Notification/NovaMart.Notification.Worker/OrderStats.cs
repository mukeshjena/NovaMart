namespace NovaMart.Notification.Worker;

// THREAD SAFETY: several threads update these numbers at the same time.
public sealed class OrderStats
{
    private int _processed;
    private readonly object _gate = new();
    private readonly Dictionary<string, decimal> _revenueByType = [];

    public int Processed => _processed;

    public void Count() => Interlocked.Increment(ref _processed);   // atomic add, no lock needed

    public decimal Add(string type, decimal amount)
    {
        lock (_gate)   // only one thread at a time may touch the dictionary
        {
            _revenueByType.TryGetValue(type, out var current);
            return _revenueByType[type] = current + amount;
        }
    }
}
