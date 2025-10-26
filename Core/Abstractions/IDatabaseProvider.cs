using Sqlmig.Core.Models;

namespace Sqlmig.Core.Abstractions;

/// <summary>
/// Contract for database provider implementations.
/// </summary>
public interface IDatabaseProvider
{
    /// <summary>
    /// Dumps database schema and optionally data to a SQL script file.
    /// </summary>
    Task DumpAsync(string connectionString, DumpOptions options, string outputPath, CancellationToken ct);

    /// <summary>
    /// Executes a SQL script file against a database.
    /// </summary>
    Task ExecuteAsync(string connectionString, string scriptPath, bool useTransaction, bool continueOnError, CancellationToken ct);

    /// <summary>
    /// Tests if a connection can be established.
    /// </summary>
    Task<bool> TestConnectionAsync(string connectionString, CancellationToken ct);

    /// <summary>
    /// Provider name (e.g., "mssql").
    /// </summary>
    string Name { get; }
}

