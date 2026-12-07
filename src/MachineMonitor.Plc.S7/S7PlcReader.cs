using MachineMonitor.Core;
using S7.Net;

namespace MachineMonitor.Plc.S7;

/// <summary>Conexión a un PLC Siemens (S7-300/400/1200/1500).</summary>
public sealed class S7Options
{
    /// <summary>Modelo de CPU: S7300, S7400, S71200 o S71500.</summary>
    public string CpuType { get; init; } = "S71200";

    public string Ip { get; init; } = "192.168.0.1";

    public short Rack { get; init; }

    public short Slot { get; init; } = 1;
}

/// <summary>
/// Lee las RPM de cada máquina desde un PLC Siemens usando S7netplus.
/// Comparte una sola conexión y serializa las lecturas, porque el protocolo S7 no admite pedidos concurrentes
/// sobre el mismo socket. Si la conexión se cae, la cierra y la reabre en la siguiente lectura.
/// </summary>
public sealed class S7PlcReader : IPlcReader, IDisposable
{
    private readonly global::S7.Net.Plc _plc;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public S7PlcReader(S7Options options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var cpu = Enum.Parse<CpuType>(options.CpuType, ignoreCase: true);
        _plc = new global::S7.Net.Plc(cpu, options.Ip, options.Rack, options.Slot);
    }

    public async Task<int> ReadRpmAsync(MachineDefinition machine, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(machine);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_plc.IsConnected)
            {
                await _plc.OpenAsync(cancellationToken);
            }

            var value = await _plc.ReadAsync(machine.PlcAddress, cancellationToken)
                ?? throw new InvalidOperationException($"El PLC devolvió un valor vacío para {machine.PlcAddress}.");

            return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _plc.Close();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _plc.Close();
        _gate.Dispose();
    }
}
