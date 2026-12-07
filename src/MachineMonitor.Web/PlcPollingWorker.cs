using MachineMonitor.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace MachineMonitor.Web;

/// <summary>
/// Ciclo principal: lee el PLC, guarda las lecturas y publica el estado de la planta por SignalR.
/// Una máquina que falla no detiene la lectura de las demás.
/// </summary>
public sealed partial class PlcPollingWorker(
    IPlcReader plcReader,
    IReadingStore store,
    MachineStateTracker tracker,
    IHubContext<MachineHub, IMachineHubClient> hub,
    IOptions<MonitorOptions> options,
    TimeProvider clock,
    ILogger<PlcPollingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await store.InitializeAsync(stoppingToken);

        var interval = TimeSpan.FromMilliseconds(Math.Max(100, options.Value.PollingIntervalMs));
        using var timer = new PeriodicTimer(interval, clock);

        do
        {
            await PollOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        var readings = new List<MachineReading>(tracker.Machines.Count);

        foreach (var machine in tracker.Machines)
        {
            try
            {
                var rpm = await plcReader.ReadRpmAsync(machine, cancellationToken);
                var reading = new MachineReading(machine.Id, rpm, clock.GetUtcNow());
                tracker.Record(reading);
                readings.Add(reading);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogReadFailed(logger, machine.Id, machine.PlcAddress, ex.Message);
            }
        }

        try
        {
            await store.SaveAsync(readings, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Si la base de datos falla, el tablero en vivo sigue funcionando.
            LogSaveFailed(logger, readings.Count, ex);
        }

        await hub.Clients.All.Snapshots(tracker.GetSnapshots());
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo leer {MachineId} ({Address}): {Reason}")]
    private static partial void LogReadFailed(ILogger logger, string machineId, string address, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "No se pudieron guardar {Count} lecturas")]
    private static partial void LogSaveFailed(ILogger logger, int count, Exception exception);
}
