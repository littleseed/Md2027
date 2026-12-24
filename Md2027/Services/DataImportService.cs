using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Md2027.Services;

public class DataImportService(IConfiguration configuration, ILogger<DataImportService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<List<string>> ImportAllAsync(string tempDataFolder)
    {
        var log = new List<string>();
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            await ImportStagioniAsync(connection, transaction, tempDataFolder, log);
            await ImportDisciplineAsync(connection, transaction, tempDataFolder, log);
            await ImportPersoneAsync(connection, transaction, tempDataFolder, log);
            await ImportSocietaAsync(connection, transaction, tempDataFolder, log);
            await ImportTessereAsync(connection, transaction, tempDataFolder, log);
            await ImportTesseratiPerSquadraAsync(connection, transaction, tempDataFolder, log);

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return log;
    }

    private static string FindFile(string folder, string prefix)
    {
        var file = Directory.GetFiles(folder, $"{prefix}_*.json").SingleOrDefault()
            ?? Directory.GetFiles(folder, $"{prefix}.json").SingleOrDefault();

        return file ?? throw new FileNotFoundException($"Nessun file trovato per '{prefix}' in {folder}");
    }

    private static async Task DeduplicateStagingAsync(SqlConnection connection, SqlTransaction transaction, string stagingTable, string[] dedupeColumns, string[] orderColumns)
    {
        var partitionBy = string.Join(", ", dedupeColumns.Select(c => $"[{c}]"));
        var orderBy = string.Join(", ", orderColumns.Select(c => $"[{c}] DESC"));

        var sql = $@"
;WITH Duplicates AS
(
    SELECT ROW_NUMBER() OVER (PARTITION BY {partitionBy} ORDER BY {orderBy}) AS RowNum
    FROM {stagingTable}
)
DELETE FROM Duplicates WHERE RowNum > 1;";

        await using var command = new SqlCommand(sql, connection, transaction) { CommandTimeout = 600 };
        await command.ExecuteNonQueryAsync();
    }

    private async Task UpsertAsync(SqlConnection connection, SqlTransaction transaction, string tableName, DataTable table, string[] keyColumns, bool hasIdentity, List<string> log, string[]? alternateKeyColumns = null)
    {
        var stagingTable = $"#Staging_{tableName}";

        await using (var createStaging = new SqlCommand($"SELECT TOP (0) * INTO {stagingTable} FROM [{tableName}];", connection, transaction))
        {
            await createStaging.ExecuteNonQueryAsync();
        }

        using (var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, transaction)
        {
            DestinationTableName = stagingTable,
            BatchSize = 5000,
            BulkCopyTimeout = 600
        })
        {
            foreach (DataColumn column in table.Columns)
            {
                bulkCopy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            }

            await bulkCopy.WriteToServerAsync(table);
        }

        // Deduplicate the staging table on the primary key, keeping only one row per key
        // (in case the source file contains the same Id more than once).
        await DeduplicateStagingAsync(connection, transaction, stagingTable, keyColumns, keyColumns);

        // Also deduplicate on the alternate unique business key (if any), keeping the row with the
        // highest primary key value (assumed to be the most recent export). Without this, two staging
        // rows with different Ids but the same alternate key (e.g. CodiceFiscale) would both pass the
        // NOT EXISTS check on INSERT and then conflict with each other against the unique index.
        if (alternateKeyColumns is { Length: > 0 })
        {
            await DeduplicateStagingAsync(connection, transaction, stagingTable, alternateKeyColumns, keyColumns);
        }

        var columnNames = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray();
        var updateColumns = columnNames.Where(c => !keyColumns.Contains(c, StringComparer.OrdinalIgnoreCase)).ToArray();

        // When matching by primary key, never overwrite the alternate unique business key columns:
        // if the source row's Id happens to coincide with a target row that currently belongs to a
        // different business entity (e.g. CodiceFiscale reused/reassigned across exports), writing the
        // source's alternate key value could collide with another, different target row that already
        // holds that same value, causing a "duplicate key" error on the UPDATE itself.
        var primaryUpdateColumns = alternateKeyColumns is { Length: > 0 }
            ? updateColumns.Where(c => !alternateKeyColumns.Contains(c, StringComparer.OrdinalIgnoreCase)).ToArray()
            : updateColumns;

        var onClause = string.Join(" AND ", keyColumns.Select(k => $"target.[{k}] = source.[{k}]"));
        var insertColumns = string.Join(", ", columnNames.Select(c => $"[{c}]"));
        var insertValues = string.Join(", ", columnNames.Select(c => $"source.[{c}]"));

        var sqlBuilder = new StringBuilder();
        if (hasIdentity)
        {
            sqlBuilder.AppendLine($"SET IDENTITY_INSERT [{tableName}] ON;");
        }

        // UPDATE: match by primary key first, then (if not matched) by the alternate unique business key.
        // Using separate UPDATE statements (instead of a single MERGE) tolerates the situation where
        // multiple staging rows would otherwise match the same target row via different key combinations.
        if (primaryUpdateColumns.Length > 0)
        {
            var updateClause = string.Join(", ", primaryUpdateColumns.Select(c => $"target.[{c}] = source.[{c}]"));

            sqlBuilder.AppendLine($@"
UPDATE target SET {updateClause}
FROM [{tableName}] AS target
INNER JOIN {stagingTable} AS source ON {onClause};");
        }

        if (alternateKeyColumns is { Length: > 0 } && updateColumns.Length > 0)
        {
            var updateClause = string.Join(", ", updateColumns.Select(c => $"target.[{c}] = source.[{c}]"));
            var alternateOnClause = string.Join(" AND ", alternateKeyColumns.Select(k => $"target.[{k}] = source.[{k}]"));
            var notAlreadyUpdatedClause = string.Join(" AND ", keyColumns.Select(k => $"target.[{k}] <> source.[{k}]"));

            sqlBuilder.AppendLine($@"
UPDATE target SET {updateClause}
FROM [{tableName}] AS target
INNER JOIN {stagingTable} AS source ON {alternateOnClause}
WHERE {notAlreadyUpdatedClause};");
        }

        // INSERT: only rows that do not already exist in the target table, matching by primary key
        // and, if present, by the alternate unique business key.
        var notExistsClauses = new List<string> { $"NOT EXISTS (SELECT 1 FROM [{tableName}] AS target WHERE {onClause})" };
        if (alternateKeyColumns is { Length: > 0 })
        {
            var alternateOnClause = string.Join(" AND ", alternateKeyColumns.Select(k => $"target.[{k}] = source.[{k}]"));
            notExistsClauses.Add($"NOT EXISTS (SELECT 1 FROM [{tableName}] AS target WHERE {alternateOnClause})");
        }

        sqlBuilder.AppendLine($@"
INSERT INTO [{tableName}] ({insertColumns})
SELECT {insertValues}
FROM {stagingTable} AS source
WHERE {string.Join(" AND ", notExistsClauses)};");

        if (hasIdentity)
        {
            sqlBuilder.AppendLine($"SET IDENTITY_INSERT [{tableName}] OFF;");
        }

        await using (var upsertCommand = new SqlCommand(sqlBuilder.ToString(), connection, transaction) { CommandTimeout = 600 })
        {
            await upsertCommand.ExecuteNonQueryAsync();
        }

        await using (var dropStaging = new SqlCommand($"DROP TABLE {stagingTable};", connection, transaction))
        {
            await dropStaging.ExecuteNonQueryAsync();
        }

        var message = $"{tableName}: elaborate {table.Rows.Count} righe (insert/update).";
        logger.LogInformation(message);
        log.Add(message);
    }

    private sealed class StagioniFile { public List<StagioneRow> Stagioni { get; set; } = new(); }
    private sealed class StagioneRow { public int Id { get; set; } public string Stagione { get; set; } = ""; }

    private async Task ImportStagioniAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "Stagioni");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<StagioniFile>(stream, JsonOptions) ?? new StagioniFile();

        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Stagione", typeof(string));

        foreach (var row in data.Stagioni)
        {
            table.Rows.Add(row.Id, row.Stagione);
        }

        await UpsertAsync(connection, transaction, "Stagioni", table, new[] { "Id" }, hasIdentity: true, log);
    }

    private sealed class DisciplineFile { public List<DisciplinaRow> Discipline { get; set; } = new(); }
    private sealed class DisciplinaRow
    {
        public int Id { get; set; }
        public int IdAttivita { get; set; }
        public string Codice { get; set; } = "";
        public string Descrizione { get; set; } = "";
    }

    private async Task ImportDisciplineAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "Discipline");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<DisciplineFile>(stream, JsonOptions) ?? new DisciplineFile();

        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("IdAttivita", typeof(int));
        table.Columns.Add("Codice", typeof(string));
        table.Columns.Add("Descrizione", typeof(string));

        foreach (var row in data.Discipline)
        {
            table.Rows.Add(row.Id, row.IdAttivita, row.Codice, row.Descrizione);
        }

        await UpsertAsync(connection, transaction, "Discipline", table, new[] { "Id" }, hasIdentity: true, log, alternateKeyColumns: new[] { "Codice" });
    }

    private sealed class PersoneFile { public List<PersonaRow> Persone { get; set; } = new(); }
    private sealed class PersonaRow
    {
        public int Id { get; set; }
        public string Cognome { get; set; } = "";
        public string Nome { get; set; } = "";
        public DateTime DataNascita { get; set; }
        public string CodiceFiscale { get; set; } = "";
        public int? IdComuneResidenza { get; set; }
    }

    private async Task ImportPersoneAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "Persone");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<PersoneFile>(stream, JsonOptions) ?? new PersoneFile();

        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Cognome", typeof(string));
        table.Columns.Add("Nome", typeof(string));
        table.Columns.Add("DataNascita", typeof(DateTime));
        table.Columns.Add("CodiceFiscale", typeof(string));
        table.Columns.Add("IdComuneResidenza", typeof(int));

        foreach (var row in data.Persone)
        {
            table.Rows.Add(row.Id, row.Cognome, row.Nome, row.DataNascita, row.CodiceFiscale, (object?)row.IdComuneResidenza ?? DBNull.Value);
        }

        await UpsertAsync(connection, transaction, "Persone", table, new[] { "Id" }, hasIdentity: true, log, alternateKeyColumns: new[] { "CodiceFiscale" });
    }

    private sealed class SocietaFile { public List<SocietaRow> Societa { get; set; } = new(); }
    private sealed class SocietaRow
    {
        public int Id { get; set; }
        public int IdComitato { get; set; }
        public string Codice { get; set; } = "";
        public string RagioneSociale { get; set; } = "";
        public string SocietaId { get; set; } = "";
        public int? AffiliazioneValida { get; set; }
        public string? NumeroIscrizioneConi { get; set; }
        public string? DataIscrizioneConi { get; set; }
        public string? CodiceSocietaConi { get; set; }
        public string? PartitaIva { get; set; }
        public string? CodiceFiscale { get; set; }
        public string? DataRegStatutoAde { get; set; }
        public string? NumRegStatutoAde { get; set; }
        public string? DataRegAttoCostitutivoAde { get; set; }
        public string? NumRegAttoCostitutivoAde { get; set; }
        public string? RegAttoCostitutivoAde { get; set; }
        public string? IscrizioneRegistroConi { get; set; }
    }

    private async Task ImportSocietaAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "Societa");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<SocietaFile>(stream, JsonOptions) ?? new SocietaFile();

        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("IdComitato", typeof(int));
        table.Columns.Add("Codice", typeof(string));
        table.Columns.Add("RagioneSociale", typeof(string));
        table.Columns.Add("SocietaId", typeof(string));
        table.Columns.Add("AffiliazioneValida", typeof(bool));
        table.Columns.Add("NumeroIscrizioneConi", typeof(string));
        table.Columns.Add("DataIscrizioneConi", typeof(string));
        table.Columns.Add("CodiceSocietaConi", typeof(string));
        table.Columns.Add("PartitaIva", typeof(string));
        table.Columns.Add("CodiceFiscale", typeof(string));
        table.Columns.Add("DataRegStatutoAde", typeof(string));
        table.Columns.Add("NumRegStatutoAde", typeof(string));
        table.Columns.Add("DataRegAttoCostitutivoAde", typeof(string));
        table.Columns.Add("NumRegAttoCostitutivoAde", typeof(string));
        table.Columns.Add("RegAttoCostitutivoAde", typeof(string));
        table.Columns.Add("IscrizioneRegistroConi", typeof(string));

        foreach (var row in data.Societa)
        {
            table.Rows.Add(
                row.Id,
                row.IdComitato,
                row.Codice,
                row.RagioneSociale,
                row.SocietaId,
                row.AffiliazioneValida is null ? DBNull.Value : row.AffiliazioneValida.Value != 0,
                (object?)row.NumeroIscrizioneConi ?? DBNull.Value,
                (object?)row.DataIscrizioneConi ?? DBNull.Value,
                (object?)row.CodiceSocietaConi ?? DBNull.Value,
                (object?)row.PartitaIva ?? DBNull.Value,
                (object?)row.CodiceFiscale ?? DBNull.Value,
                (object?)row.DataRegStatutoAde ?? DBNull.Value,
                (object?)row.NumRegStatutoAde ?? DBNull.Value,
                (object?)row.DataRegAttoCostitutivoAde ?? DBNull.Value,
                (object?)row.NumRegAttoCostitutivoAde ?? DBNull.Value,
                (object?)row.RegAttoCostitutivoAde ?? DBNull.Value,
                (object?)row.IscrizioneRegistroConi ?? DBNull.Value);
        }

        await UpsertAsync(connection, transaction, "Societa", table, new[] { "Id" }, hasIdentity: true, log, alternateKeyColumns: new[] { "Codice", "SocietaId" });
    }

    private sealed class TessereFile { public List<TesseraRow> Tessere { get; set; } = new(); }
    private sealed class TesseraRow
    {
        public long Id { get; set; }
        public int IdPersona { get; set; }
        public int IdStagione { get; set; }
        public string NumeroTessera { get; set; } = "";
        public string? TipoTessera { get; set; }
        public DateTime DataTessera { get; set; }
        public int? IdDisciplina { get; set; }
        public int IdSocieta { get; set; }
        public string? TesseratoId { get; set; }
        public string? ProdottoId { get; set; }
    }

    private async Task ImportTessereAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "Tessere");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<TessereFile>(stream, JsonOptions) ?? new TessereFile();

        var table = new DataTable();
        table.Columns.Add("Id", typeof(long));
        table.Columns.Add("IdPersona", typeof(int));
        table.Columns.Add("IdStagione", typeof(int));
        table.Columns.Add("NumeroTessera", typeof(string));
        table.Columns.Add("TipoTessera", typeof(string));
        table.Columns.Add("DataTessera", typeof(DateTime));
        table.Columns.Add("IdDisciplina", typeof(int));
        table.Columns.Add("IdSocieta", typeof(int));
        table.Columns.Add("TesseratoId", typeof(string));
        table.Columns.Add("ProdottoId", typeof(string));

        foreach (var row in data.Tessere)
        {
            table.Rows.Add(
                row.Id,
                row.IdPersona,
                row.IdStagione,
                row.NumeroTessera,
                (object?)row.TipoTessera ?? DBNull.Value,
                row.DataTessera,
                (object?)row.IdDisciplina ?? DBNull.Value,
                row.IdSocieta,
                (object?)row.TesseratoId ?? DBNull.Value,
                (object?)row.ProdottoId ?? DBNull.Value);
        }

        await UpsertAsync(connection, transaction, "Tessere", table, new[] { "Id" }, hasIdentity: true, log: log, alternateKeyColumns: new[] { "NumeroTessera" });
    }

    private sealed class TesseratiPerSquadraFile { public List<TesseratoPerSquadraRow> TesseratiPerSquadra { get; set; } = new(); }
    private sealed class TesseratoPerSquadraRow
    {
        public int IdStagione { get; set; }
        public int IdSquadra { get; set; }
        public long IdTessera { get; set; }
    }

    private async Task ImportTesseratiPerSquadraAsync(SqlConnection connection, SqlTransaction transaction, string folder, List<string> log)
    {
        var path = FindFile(folder, "TesseratiPerSquadra");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<TesseratiPerSquadraFile>(stream, JsonOptions) ?? new TesseratiPerSquadraFile();

        var table = new DataTable();
        table.Columns.Add("IdStagione", typeof(int));
        table.Columns.Add("IdSquadra", typeof(int));
        table.Columns.Add("IdTessera", typeof(long));

        foreach (var row in data.TesseratiPerSquadra)
        {
            table.Rows.Add(row.IdStagione, row.IdSquadra, row.IdTessera);
        }

        await UpsertAsync(connection, transaction, "TesseratiPerSquadra", table, new[] { "IdStagione", "IdSquadra", "IdTessera" }, hasIdentity: false, log: log);
    }
}
