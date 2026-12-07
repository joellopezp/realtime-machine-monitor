using System.Text.Json.Serialization;
using MachineMonitor.Core;
using MachineMonitor.Plc.S7;
using MachineMonitor.Storage.Sqlite;
using MachineMonitor.Web;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<MonitorOptions>()
    .Bind(builder.Configuration.GetSection(MonitorOptions.SectionName))
    .Validate(o => o.Machines.Count > 0, "Configura al menos una máquina en Monitor:Machines.")
    .Validate(o => o.Machines.Select(m => m.Id).Distinct().Count() == o.Machines.Count, "Los Id de máquina deben ser únicos.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<MonitorOptions>>().Value;
    return new MachineStateTracker(options.Machines, options.Thresholds, sp.GetRequiredService<TimeProvider>());
});

builder.Services.AddSingleton<IPlcReader>(sp =>
{
    var options = sp.GetRequiredService<IOptions<MonitorOptions>>().Value;
    return options.PlcMode.Equals("S7", StringComparison.OrdinalIgnoreCase)
        ? new S7PlcReader(options.S7)
        : new SimulatedPlcReader();
});

builder.Services.AddSingleton<IReadingStore>(sp =>
{
    var connectionString = builder.Configuration.GetConnectionString("Readings");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return new InMemoryReadingStore();
    }

    EnsureDataDirectory(connectionString);
    return new SqliteReadingStore(connectionString);
});

builder.Services.AddHostedService<PlcPollingWorker>();

builder.Services
    .AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<MachineHub>("/hubs/machines");

var api = app.MapGroup("/api/machines");

api.MapGet("/", (MachineStateTracker tracker) => tracker.GetSnapshots());

api.MapGet("/{id}/history", async (
    string id,
    int? minutes,
    MachineStateTracker tracker,
    IReadingStore store,
    TimeProvider clock,
    CancellationToken ct) =>
{
    var machine = tracker.Machines.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    if (machine is null)
    {
        return Results.NotFound();
    }

    var window = TimeSpan.FromMinutes(Math.Clamp(minutes ?? 10, 1, 24 * 60));
    var history = await store.GetHistoryAsync(machine.Id, clock.GetUtcNow() - window, ct);
    return Results.Ok(history);
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

static void EnsureDataDirectory(string connectionString)
{
    var dataSource = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource;
    var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

/// <summary>Expuesto para pruebas de integración con WebApplicationFactory.</summary>
public partial class Program;
