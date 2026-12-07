using System.Collections.Concurrent;

namespace MachineMonitor.Core;

/// <summary>
/// Guarda la última lectura válida de cada máquina y arma el estado actual de la planta.
/// Una lectura fallida no borra la anterior: la máquina pasa a gris sola cuando la lectura envejece.
/// </summary>
public sealed class MachineStateTracker
{
    private readonly IReadOnlyList<MachineDefinition> _machines;
    private readonly StatusThresholds _thresholds;
    private readonly TimeProvider _clock;
    private readonly ConcurrentDictionary<string, MachineReading> _lastReadings = new();

    public MachineStateTracker(
        IReadOnlyList<MachineDefinition> machines,
        StatusThresholds thresholds,
        TimeProvider clock)
    {
        _machines = machines ?? throw new ArgumentNullException(nameof(machines));
        _thresholds = thresholds ?? throw new ArgumentNullException(nameof(thresholds));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public IReadOnlyList<MachineDefinition> Machines => _machines;

    public void Record(MachineReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        _lastReadings[reading.MachineId] = reading;
    }

    public IReadOnlyList<MachineSnapshot> GetSnapshots()
    {
        var now = _clock.GetUtcNow();

        return _machines
            .Select(machine =>
            {
                _lastReadings.TryGetValue(machine.Id, out var last);
                var status = StatusClassifier.Classify(
                    last?.Rpm, machine.NominalRpm, last?.Timestamp, now, _thresholds);

                return new MachineSnapshot(
                    machine.Id, machine.Name, last?.Rpm, machine.NominalRpm, status, last?.Timestamp);
            })
            .ToList();
    }
}
