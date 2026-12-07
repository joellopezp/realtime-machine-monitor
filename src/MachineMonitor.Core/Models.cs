namespace MachineMonitor.Core;

/// <summary>Estado que se muestra en el semáforo del dashboard.</summary>
public enum MachineStatus
{
    /// <summary>Verde: la máquina gira cerca de su velocidad nominal.</summary>
    Running,

    /// <summary>Amarillo: gira, pero por debajo del umbral esperado.</summary>
    Degraded,

    /// <summary>Rojo: la máquina está detenida.</summary>
    Stopped,

    /// <summary>Gris: no hay lecturas recientes del PLC (falla de comunicación).</summary>
    Offline,
}

/// <summary>Una máquina física y la dirección del PLC donde se publica su velocidad.</summary>
/// <param name="Id">Identificador corto y estable, por ejemplo "IMP-01".</param>
/// <param name="Name">Nombre que se muestra en el dashboard.</param>
/// <param name="NominalRpm">Velocidad de trabajo esperada.</param>
/// <param name="PlcAddress">Dirección S7 de la variable de RPM, por ejemplo "DB1.DBW0".</param>
public sealed record MachineDefinition(string Id, string Name, int NominalRpm, string PlcAddress);

/// <summary>Una lectura de RPM tomada del PLC.</summary>
public sealed record MachineReading(string MachineId, int Rpm, DateTimeOffset Timestamp);

/// <summary>Lo que el dashboard necesita para pintar una tarjeta de máquina.</summary>
public sealed record MachineSnapshot(
    string MachineId,
    string Name,
    int? Rpm,
    int NominalRpm,
    MachineStatus Status,
    DateTimeOffset? LastReadingAt);

/// <summary>Umbrales que convierten RPM en un color del semáforo.</summary>
public sealed class StatusThresholds
{
    /// <summary>Por debajo de este porcentaje de la velocidad nominal la máquina pasa a amarillo.</summary>
    public double DegradedBelowRatio { get; init; } = 0.8;

    /// <summary>Con esta velocidad o menos la máquina se considera detenida.</summary>
    public int StoppedAtOrBelowRpm { get; init; } = 5;

    /// <summary>Si no llega una lectura válida en este tiempo, la máquina pasa a gris.</summary>
    public TimeSpan OfflineAfter { get; init; } = TimeSpan.FromSeconds(10);
}
