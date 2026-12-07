using MachineMonitor.Core;

namespace MachineMonitor.Core.Tests;

public class InMemoryReadingStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Returns_only_readings_since_the_requested_time()
    {
        var store = new InMemoryReadingStore();
        await store.SaveAsync(
            [
                new("IMP-01", 100, Start),
                new("IMP-01", 110, Start.AddSeconds(10)),
                new("COR-01", 300, Start.AddSeconds(10)),
            ],
            CancellationToken.None);

        var history = await store.GetHistoryAsync("IMP-01", Start.AddSeconds(5), CancellationToken.None);

        var reading = Assert.Single(history);
        Assert.Equal(110, reading.Rpm);
    }

    [Fact]
    public async Task Keeps_at_most_the_configured_number_of_readings_per_machine()
    {
        var store = new InMemoryReadingStore(maxReadingsPerMachine: 3);
        var readings = Enumerable.Range(0, 5)
            .Select(i => new MachineReading("IMP-01", i, Start.AddSeconds(i)))
            .ToList();

        await store.SaveAsync(readings, CancellationToken.None);
        var history = await store.GetHistoryAsync("IMP-01", Start, CancellationToken.None);

        Assert.Equal(new[] { 2, 3, 4 }, history.Select(r => r.Rpm));
    }

    [Fact]
    public async Task Unknown_machine_has_empty_history()
    {
        var store = new InMemoryReadingStore();

        var history = await store.GetHistoryAsync("NO-EXISTE", Start, CancellationToken.None);

        Assert.Empty(history);
    }
}
