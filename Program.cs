using System.CommandLine;
using Spectre.Console;
using Sqlmig.Core.Abstractions;
using Sqlmig.Core.Models;
using Sqlmig.Providers;

namespace Sqlmig;

class Program
{
    static async Task<int> Main(string[] args)
    {
        var rootCommand = new RootCommand("SQL Server Migration CLI - Dump, execute, and migrate SQL Server databases");

        // Add commands
        rootCommand.AddCommand(CreateDumpCommand());
        rootCommand.AddCommand(CreateExecCommand());
        rootCommand.AddCommand(CreateMigrateCommand());
        rootCommand.AddCommand(CreateProvidersCommand());

        return await rootCommand.InvokeAsync(args);
    }

    private static Command CreateDumpCommand()
    {
        var command = new Command("dump", "Create a SQL script from a database");

        var providerOption = new Option<string>(
            "--provider",
            getDefaultValue: () => "mssql",
            description: "Database provider (mssql)");

        var connectionOption = new Option<string>(
            "--connection",
            description: "Database connection string")
        { IsRequired = true };

        var databaseOption = new Option<string?>(
            "--database",
            description: "Database name (optional if in connection string)");

        var outputOption = new Option<string>(
            "--output",
            description: "Output SQL file path")
        { IsRequired = true };

        var includeDataOption = new Option<bool>(
            "--include-data",
            getDefaultValue: () => false,
            description: "Include table data in dump");

        command.AddOption(providerOption);
        command.AddOption(connectionOption);
        command.AddOption(databaseOption);
        command.AddOption(outputOption);
        command.AddOption(includeDataOption);

        command.SetHandler(async (provider, connection, database, output, includeData) =>
        {
            try
            {
                AnsiConsole.Write(new Rule("[yellow]Database Dump[/]").LeftJustified());

                var dbProvider = ProviderFactory.GetProvider(provider);

                // Test connection first
                AnsiConsole.MarkupLine("[dim]Testing connection...[/]");
                if (!await dbProvider.TestConnectionAsync(connection, CancellationToken.None))
                {
                    AnsiConsole.MarkupLine("[red]✗ Connection failed[/]");
                    Environment.Exit(1);
                }

                AnsiConsole.MarkupLine("[green]✓ Connection successful[/]");

                var options = new DumpOptions
                {
                    Database = database,
                    IncludeData = includeData
                };

                await dbProvider.DumpAsync(connection, options, output, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AnsiConsole.WriteException(ex);
                Environment.Exit(1);
            }
        }, providerOption, connectionOption, databaseOption, outputOption, includeDataOption);

        return command;
    }

    private static Command CreateExecCommand()
    {
        var command = new Command("exec", "Execute a SQL script file against a database");

        var providerOption = new Option<string>(
            "--provider",
            getDefaultValue: () => "mssql",
            description: "Database provider (mssql)");

        var connectionOption = new Option<string>(
            "--connection",
            description: "Database connection string")
        { IsRequired = true };

        var fileOption = new Option<string>(
            "--file",
            description: "SQL script file to execute")
        { IsRequired = true };

        var transactionOption = new Option<bool>(
            "--transaction",
            getDefaultValue: () => false,
            description: "Wrap execution in a transaction");

        var continueOnErrorOption = new Option<bool>(
            "--continue-on-error",
            getDefaultValue: () => false,
            description: "Continue executing batches on error");

        command.AddOption(providerOption);
        command.AddOption(connectionOption);
        command.AddOption(fileOption);
        command.AddOption(transactionOption);
        command.AddOption(continueOnErrorOption);

        command.SetHandler(async (provider, connection, file, transaction, continueOnError) =>
        {
            try
            {
                AnsiConsole.Write(new Rule("[yellow]Execute SQL Script[/]").LeftJustified());

                if (!File.Exists(file))
                {
                    AnsiConsole.MarkupLine($"[red]✗ File not found: {file}[/]");
                    Environment.Exit(1);
                }

                var dbProvider = ProviderFactory.GetProvider(provider);

                // Test connection first
                AnsiConsole.MarkupLine("[dim]Testing connection...[/]");
                if (!await dbProvider.TestConnectionAsync(connection, CancellationToken.None))
                {
                    AnsiConsole.MarkupLine("[red]✗ Connection failed[/]");
                    Environment.Exit(1);
                }

                AnsiConsole.MarkupLine("[green]✓ Connection successful[/]");

                await dbProvider.ExecuteAsync(connection, file, transaction, continueOnError, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AnsiConsole.WriteException(ex);
                Environment.Exit(1);
            }
        }, providerOption, connectionOption, fileOption, transactionOption, continueOnErrorOption);

        return command;
    }

    private static Command CreateMigrateCommand()
    {
        var command = new Command("migrate", "Dump from source database and execute on target database");

        var fromConnectionOption = new Option<string>(
            "--from-connection",
            description: "Source database connection string")
        { IsRequired = true };

        var toConnectionOption = new Option<string>(
            "--to-connection",
            description: "Target database connection string")
        { IsRequired = true };

        var databaseOption = new Option<string>(
            "--database",
            description: "Database name")
        { IsRequired = true };

        var includeDataOption = new Option<bool>(
            "--include-data",
            getDefaultValue: () => false,
            description: "Include table data in migration");

        var tempDirOption = new Option<string?>(
            "--temp-dir",
            description: "Temporary directory for SQL script (default: system temp)");

        command.AddOption(fromConnectionOption);
        command.AddOption(toConnectionOption);
        command.AddOption(databaseOption);
        command.AddOption(includeDataOption);
        command.AddOption(tempDirOption);

        command.SetHandler(async (fromConnection, toConnection, database, includeData, tempDir) =>
        {
            try
            {
                AnsiConsole.Write(new Rule("[yellow]Database Migration[/]").LeftJustified());

                var provider = ProviderFactory.GetProvider("mssql");

                // Test connections
                AnsiConsole.MarkupLine("[dim]Testing source connection...[/]");
                if (!await provider.TestConnectionAsync(fromConnection, CancellationToken.None))
                {
                    AnsiConsole.MarkupLine("[red]✗ Source connection failed[/]");
                    Environment.Exit(1);
                }
                AnsiConsole.MarkupLine("[green]✓ Source connection successful[/]");

                AnsiConsole.MarkupLine("[dim]Testing target connection...[/]");
                if (!await provider.TestConnectionAsync(toConnection, CancellationToken.None))
                {
                    AnsiConsole.MarkupLine("[red]✗ Target connection failed[/]");
                    Environment.Exit(1);
                }
                AnsiConsole.MarkupLine("[green]✓ Target connection successful[/]");

                // Prepare temp file
                var tempPath = string.IsNullOrWhiteSpace(tempDir)
                    ? Path.GetTempPath()
                    : tempDir;

                var scriptFile = Path.Combine(tempPath, $"{database}_{DateTime.Now:yyyyMMddHHmmss}.sql");

                try
                {
                    // Dump from source
                    AnsiConsole.Write(new Rule("[cyan]Step 1: Dump from source[/]").LeftJustified());
                    var dumpOptions = new DumpOptions
                    {
                        Database = database,
                        IncludeData = includeData
                    };

                    await provider.DumpAsync(fromConnection, dumpOptions, scriptFile, CancellationToken.None);

                    // Execute on target
                    AnsiConsole.Write(new Rule("[cyan]Step 2: Execute on target[/]").LeftJustified());
                    await provider.ExecuteAsync(toConnection, scriptFile, useTransaction: false, continueOnError: false, CancellationToken.None);

                    AnsiConsole.Write(new Rule("[green]Migration Complete[/]").LeftJustified());
                    AnsiConsole.MarkupLine($"[green]✓[/] Database '{database}' migrated successfully!");
                }
                finally
                {
                    // Clean up temp file
                    if (File.Exists(scriptFile))
                    {
                        try
                        {
                            File.Delete(scriptFile);
                            AnsiConsole.MarkupLine($"[dim]Temporary file deleted: {scriptFile}[/]");
                        }
                        catch
                        {
                            AnsiConsole.MarkupLine($"[yellow]! Could not delete temporary file: {scriptFile}[/]");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AnsiConsole.WriteException(ex);
                Environment.Exit(1);
            }
        }, fromConnectionOption, toConnectionOption, databaseOption, includeDataOption, tempDirOption);

        return command;
    }

    private static Command CreateProvidersCommand()
    {
        var command = new Command("providers", "List available database providers");

        command.SetHandler(() =>
        {
            AnsiConsole.Write(new Rule("[yellow]Available Database Providers[/]").LeftJustified());

            var table = new Table();
            table.AddColumn("Provider");
            table.AddColumn("Description");

            table.AddRow("mssql", "Microsoft SQL Server (via SMO)");
            table.AddRow("sqlserver", "Alias for mssql");

            AnsiConsole.Write(table);

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine("[dim]Use --provider <name> with dump, exec, or migrate commands[/]");
        });

        return command;
    }
}

