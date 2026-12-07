using MachineMonitor.Core;

namespace MachineMonitor.Core.Tests;

public class SimulatedPlcReaderTests
{
    private static readonly MachineDefinition Machine = new("IMP-01", "Impresora 1", 180, "DB1.DBW0");

    [Fact]
    public async Task Produces_readings_in_a_realistic_range_and_every_kind_of_incident()
    {
        var reader = new SimulatedPlcReader(seed: 7);
        var values = new List<int>();
        var communicationErrors = 0;

        for (var i = 0; i < 2000; i++)
        {
            try
            {
                values.Add(await reader.ReadRpmAsync(Machine, CancellationToken.None));
            }
            catch (TimeoutException)
            {
                communicationErrors++;
            }
        }

        Assert.All(values, rpm => Assert.InRange(rpm, 0, 200));
        Assert.Contains(values, rpm => rpm >= 170);              // marcha normal
        Assert.Contains(values, rpm => rpm is > 90 and < 120);   // baja de velocidad
        Assert.Contains(values, rpm => rpm == 0);                // parada
        Assert.True(communicationErrors > 0, "Debe simular pérdidas de comunicación.");
    }

    [Fact]
    public async Task Same_seed_produces_the_same_sequence()
    {
        var first = await ReadSequence(new SimulatedPlcReader(seed: 1));
        var second = await ReadSequence(new SimulatedPlcReader(seed: 1));

        Assert.Equal(first, second);
    }

    private static async Task<List<string>> ReadSequence(SimulatedPlcReader reader)
    {
        var result = new List<string>();
        for (var i = 0; i < 200; i++)
        {
            try
            {
                result.Add((await reader.ReadRpmAsync(Machine, CancellationToken.None)).ToString());
            }
            catch (TimeoutException)
            {
                result.Add("timeout");
            }
        }

        return result;
    }
}
