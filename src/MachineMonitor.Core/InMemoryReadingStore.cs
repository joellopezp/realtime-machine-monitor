using System.Collections.Concurrent;

namespace MachineMonitor.Core;

/// <summary>Almacén en memoria con un tope de lecturas por máquina. Útil para pruebas y demos sin base de datos.</summary>
public sealed class InMemoryReadingStore : IReadingStore
{
    private readonly int _maxReadingsPerMachine;
    private readonly ConcurrentDictionary<string, Queue<MachineReading>> _readings = new();

    public InMemoryReadingStore(int maxReadingsPerMachine = 3600)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxReadingsPerMachine);
        _maxReadingsPerMachine = maxReadingsPerMachine;
    }

    public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SaveAsync(IReadOnlyCollection<MachineReading> readings, CancellationToken cancellationToken)
    {
        foreach (var reading in readings)
        {
            var queue = _readings.GetOrAdd(reading.MachineId, _ => new Queue<MachineReading>());
            lock (queue)
            {
                queue.Enqueue(reading);
                while (queue.Count > _maxReadingsPerMachine)
                {
                    queue.Dequeue();
                }
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MachineReading>> GetHistoryAsync(
        string machineId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        if (!_readings.TryGetValue(machineId, out var queue))
        {
            return Task.FromResult<IReadOnlyList<MachineReading>>([]);
        }

        lock (queue)
        {
            IReadOnlyList<MachineReading> result = queue.Where(r => r.Timestamp >= since).ToList();
            return Task.FromResult(result);
        }
    }
}
