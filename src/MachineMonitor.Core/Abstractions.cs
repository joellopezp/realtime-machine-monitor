namespace MachineMonitor.Core;

/// <summary>Fuente de lecturas de velocidad. Hay una implementación real (Siemens S7) y una simulada.</summary>
public interface IPlcReader
{
    /// <summary>Lee las RPM actuales de una máquina. Lanza una excepción si el PLC no responde.</summary>
    Task<int> ReadRpmAsync(MachineDefinition machine, CancellationToken cancellationToken);
}

/// <summary>Persistencia del histórico de lecturas.</summary>
public interface IReadingStore
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task SaveAsync(IReadOnlyCollection<MachineReading> readings, CancellationToken cancellationToken);

    Task<IReadOnlyList<MachineReading>> GetHistoryAsync(
        string machineId, DateTimeOffset since, CancellationToken cancellationToken);
}
