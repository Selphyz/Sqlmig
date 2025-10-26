using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.Management.Common;
using Microsoft.SqlServer.Management.Sdk.Sfc;
using Microsoft.SqlServer.Management.Smo;

using Spectre.Console;
using Sqlmig.Core.Abstractions;
using Sqlmig.Core.Execution;
using Sqlmig.Core.Models;

namespace Sqlmig.Providers.SqlServer;

/// <summary>
/// SQL Server provider using SMO (SQL Server Management Objects).
/// </summary>
public class SqlServerProvider : IDatabaseProvider
{
    public string Name => "mssql";

    public async Task DumpAsync(string connectionString, DumpOptions options, string outputPath, CancellationToken ct)
    {
        await AnsiConsole.Status()
            .StartAsync("Connecting to SQL Server...", async ctx =>
            {
                var connection = new SqlConnection(connectionString);
                var serverConnection = new ServerConnection(connection);
                var server = new Server(serverConnection);

                // Get database name from options or connection string
                var databaseName = options.Database;
                if (string.IsNullOrWhiteSpace(databaseName))
                {
                    var builder = new SqlConnectionStringBuilder(connectionString);
                    databaseName = builder.InitialCatalog;
                }

                if (string.IsNullOrWhiteSpace(databaseName))
                {
                    throw new ArgumentException("Database name must be specified either in options or connection string");
                }

                ctx.Status($"Dumping database: {databaseName}");

                var database = server.Databases[databaseName];
                if (database == null)
                {
                    throw new InvalidOperationException($"Database '{databaseName}' not found");
                }

                // Configure scripter options
                var scripter = new Scripter(server)
                {
                    PrefetchObjects = true
                };

                ConfigureScriptingOptions(scripter.Options, options);

                // Collect objects to script
                var objectsToScript = new List<Urn>();

                // Tables
                ctx.Status("Collecting tables...");
                foreach (Microsoft.SqlServer.Management.Smo.Table table in database.Tables)
                {
                    if (!table.IsSystemObject)
                    {
                        objectsToScript.Add(table.Urn);
                    }
                }

                // Views
                ctx.Status("Collecting views...");
                foreach (View view in database.Views)
                {
                    if (!view.IsSystemObject)
                    {
                        objectsToScript.Add(view.Urn);
                    }
                }

                // Stored Procedures
                if (options.IncludeProgrammability)
                {
                    ctx.Status("Collecting stored procedures...");
                    foreach (StoredProcedure sp in database.StoredProcedures)
                    {
                        if (!sp.IsSystemObject)
                        {
                            objectsToScript.Add(sp.Urn);
                        }
                    }

                    // User-Defined Functions
                    ctx.Status("Collecting functions...");
                    foreach (UserDefinedFunction udf in database.UserDefinedFunctions)
                    {
                        if (!udf.IsSystemObject)
                        {
                            objectsToScript.Add(udf.Urn);
                        }
                    }
                }

                ctx.Status($"Scripting {objectsToScript.Count} objects...");

                // Generate script
                var scripts = scripter.Script(objectsToScript.ToArray());

                // Write to file
                ctx.Status($"Writing to {outputPath}...");
                
                await using var writer = new StreamWriter(outputPath, false, Encoding.UTF8);
                
                // Write header
                await writer.WriteLineAsync($"-- SQL Server Database Dump");
                await writer.WriteLineAsync($"-- Database: {databaseName}");
                await writer.WriteLineAsync($"-- Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
                await writer.WriteLineAsync($"-- Provider: {Name}");
                await writer.WriteLineAsync();

                foreach (var script in scripts)
                {
                    await writer.WriteLineAsync(script);
                    await writer.WriteLineAsync("GO");
                    await writer.WriteLineAsync();
                }

                // Dump data if requested
                if (options.IncludeData)
                {
                    ctx.Status("Dumping table data...");
                    await DumpDataAsync(database, writer, ct);
                }

                serverConnection.Disconnect();
            });

        AnsiConsole.MarkupLine($"[green]✓[/] Database dumped successfully to: {outputPath}");
    }

    public async Task ExecuteAsync(string connectionString, string scriptPath, bool useTransaction, bool continueOnError, CancellationToken ct)
    {
        if (!File.Exists(scriptPath))
        {
            throw new FileNotFoundException($"Script file not found: {scriptPath}");
        }

        var script = await File.ReadAllTextAsync(scriptPath, ct);
        var batches = SqlBatchSplitter.Split(script).ToList();

        AnsiConsole.MarkupLine($"[yellow]Executing {batches.Count} batch(es)...[/]");

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);

        SqlTransaction? transaction = null;
        if (useTransaction)
        {
            transaction = connection.BeginTransaction();
            AnsiConsole.MarkupLine("[yellow]Transaction started[/]");
        }

        var successCount = 0;
        var failureCount = 0;

        try
        {
            for (int i = 0; i < batches.Count; i++)
            {
                var batch = batches[i].Trim();
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }

                try
                {
                    await using var command = new SqlCommand(batch, connection, transaction)
                    {
                        CommandTimeout = 300 // 5 minutes
                    };

                    await command.ExecuteNonQueryAsync(ct);
                    successCount++;

                    if ((i + 1) % 10 == 0 || i == batches.Count - 1)
                    {
                        AnsiConsole.MarkupLine($"[dim]Executed {i + 1}/{batches.Count} batches[/]");
                    }
                }
                catch (Exception ex)
                {
                    failureCount++;
                    AnsiConsole.MarkupLine($"[red]✗ Batch {i + 1} failed: {ex.Message}[/]");

                    if (!continueOnError)
                    {
                        throw new InvalidOperationException($"Batch {i + 1} failed. Use --continue-on-error to skip failures.", ex);
                    }
                }
            }

            if (useTransaction)
            {
                transaction?.Commit();
                AnsiConsole.MarkupLine("[green]Transaction committed[/]");
            }

            AnsiConsole.MarkupLine($"[green]✓[/] Execution completed. Success: {successCount}, Failures: {failureCount}");
        }
        catch
        {
            if (useTransaction)
            {
                transaction?.Rollback();
                AnsiConsole.MarkupLine("[red]Transaction rolled back[/]");
            }
            throw;
        }
        finally
        {
            transaction?.Dispose();
        }
    }

    public async Task<bool> TestConnectionAsync(string connectionString, CancellationToken ct)
    {
        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void ConfigureScriptingOptions(ScriptingOptions options, DumpOptions dumpOptions)
    {
        options.ScriptSchema = true;
        options.ScriptData = false; // We'll handle data separately
        options.IncludeHeaders = true;
        options.ToFileOnly = false;
        options.ScriptBatchTerminator = false; // We add GO manually
        options.WithDependencies = false; // We script all objects
        options.DriAll = dumpOptions.IncludeForeignKeys;
        options.Indexes = dumpOptions.IncludeIndexes;
        options.ClusteredIndexes = dumpOptions.IncludeIndexes;
        options.NonClusteredIndexes = dumpOptions.IncludeIndexes;
        options.Triggers = dumpOptions.IncludeProgrammability;
        options.SchemaQualify = true;
        options.SchemaQualifyForeignKeysReferences = true;
        options.ScriptDrops = false;
        options.IncludeIfNotExists = false;
        options.Encoding = Encoding.UTF8;
    }

    private static async Task DumpDataAsync(Database database, StreamWriter writer, CancellationToken ct)
    {
        await writer.WriteLineAsync("-- Data Section");
        await writer.WriteLineAsync();

        foreach (Microsoft.SqlServer.Management.Smo.Table table in database.Tables)
        {
            if (table.IsSystemObject)
            {
                continue;
            }

            var rowCount = table.RowCount;
            if (rowCount == 0)
            {
                continue;
            }

            await writer.WriteLineAsync($"-- Data for {table.Schema}.{table.Name}");

            // Use IDENTITY_INSERT if table has identity columns
            var hasIdentity = table.Columns.Cast<Microsoft.SqlServer.Management.Smo.Column>().Any(c => c.Identity);
            if (hasIdentity)
            {
                await writer.WriteLineAsync($"SET IDENTITY_INSERT [{table.Schema}].[{table.Name}] ON;");
            }

            // Generate INSERT statements
            var scripter = new Scripter(table.Parent.Parent);
            scripter.Options.ScriptData = true;
            scripter.Options.ScriptSchema = false;
            scripter.Options.Encoding = Encoding.UTF8;

            var dataScripts = scripter.EnumScript(new[] { table.Urn });
            foreach (var script in dataScripts)
            {
                await writer.WriteLineAsync(script);
            }

            if (hasIdentity)
            {
                await writer.WriteLineAsync($"SET IDENTITY_INSERT [{table.Schema}].[{table.Name}] OFF;");
            }

            await writer.WriteLineAsync("GO");
            await writer.WriteLineAsync();
        }
    }
}

