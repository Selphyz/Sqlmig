namespace Sqlmig.Core.Models;

/// <summary>
/// Options for database dump operations.
/// </summary>
public class DumpOptions
{
    /// <summary>
    /// Database name to dump.
    /// </summary>
    public string? Database { get; set; }

    /// <summary>
    /// Include table data in addition to schema.
    /// </summary>
    public bool IncludeData { get; set; }

    /// <summary>
    /// Include indexes in the dump.
    /// </summary>
    public bool IncludeIndexes { get; set; } = true;

    /// <summary>
    /// Include foreign keys in the dump.
    /// </summary>
    public bool IncludeForeignKeys { get; set; } = true;

    /// <summary>
    /// Include stored procedures, functions, triggers, etc.
    /// </summary>
    public bool IncludeProgrammability { get; set; } = true;
}

