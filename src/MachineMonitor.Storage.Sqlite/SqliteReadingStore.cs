using System.Globalization;
using MachineMonitor.Core;
using Microsoft.Data.Sqlite;

namespace MachineMonitor.Storage.Sqlite;

/// <summary>Guarda el histórico de RPM en SQLite. Cada ciclo de lectura se inserta en una sola transacción.</summary>
public sealed class SqliteReadingStore(string connectionString) : IReadingStore
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS machine_readings (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                machine_id  TEXT    NOT NULL,
                rpm         INTEGER NOT NULL,
                read_at_utc TEXT    NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_machine_readings_machine_time
                ON machine_readings (machine_id, read_at_utc);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SaveAsync(IReadOnlyCollection<MachineReading> readings, CancellationToken cancellationToken)
    {
        if (readings.Count == 0)
        {
            return;
        }

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO machine_readings (machine_id, rpm, read_at_utc) VALUES ($machineId, $rpm, $readAt);";
        var machineId = command.Parameters.Add("$machineId", SqliteType.Text);
        var rpm = command.Parameters.Add("$rpm", SqliteType.Integer);
        var readAt = command.Parameters.Add("$readAt", SqliteType.Text);

        foreach (var reading in readings)
        {
            machineId.Value = reading.MachineId;
            rpm.Value = reading.Rpm;
            readAt.Value = ToSortableUtc(reading.Timestamp);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MachineReading>> GetHistoryAsync(
        string machineId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT machine_id, rpm, read_at_utc
            FROM machine_readings
            WHERE machine_id = $machineId AND read_at_utc >= $since
            ORDER BY read_at_utc;
            """;
        command.Parameters.AddWithValue("$machineId", machineId);
        command.Parameters.AddWithValue("$since", ToSortableUtc(since));

        var result = new List<MachineReading>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new MachineReading(
                reader.GetString(0),
                reader.GetInt32(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)));
        }

        return result;
    }

    // Formato ISO fijo en UTC: así la comparación de texto en SQLite también ordena por fecha.
    private static string ToSortableUtc(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
