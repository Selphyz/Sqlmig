# SQL Server Migration CLI (sqlmig)

A command-line tool for dumping, executing, and migrating SQL Server databases with an extensible provider-based architecture.

## Features

- **Dump** database schema and data to SQL script files
- **Execute** SQL scripts against databases with batch support
- **Migrate** databases from source to target in one command
- **Provider-based** architecture for future extensibility
- **Batch processing** with GO statement support
- **Transaction support** for safe execution
- **Progress feedback** with Spectre.Console

## Installation

### Build from Source

```bash
cd Sqlmig
dotnet build
dotnet run -- <command> [options]
```

### Publish as Executable

```bash
dotnet publish -c Release -r win-x64 --self-contained
```

The executable will be in `bin/Release/net8.0/win-x64/publish/`

## Commands

### `dump` - Create SQL Script from Database

Exports database schema and optionally data to a SQL file.

**Syntax:**
```bash
sqlmig dump --connection <connectionString> --output <file.sql> [options]
```

**Options:**
- `--provider <name>` - Database provider (default: mssql)
- `--connection <string>` - Connection string (required)
- `--database <name>` - Database name (optional if in connection string)
- `--output <path>` - Output SQL file path (required)
- `--include-data` - Include table data (default: false)

**Example:**
```bash
sqlmig dump --provider mssql ^
  --connection "Server=localhost;Database=AdventureWorks;User Id=sa;Password=YourPassword;TrustServerCertificate=True" ^
  --output AdventureWorks.sql ^
  --include-data
```

### `exec` - Execute SQL Script

Executes a SQL script file against a database with batch splitting.

**Syntax:**
```bash
sqlmig exec --connection <connectionString> --file <script.sql> [options]
```

**Options:**
- `--provider <name>` - Database provider (default: mssql)
- `--connection <string>` - Connection string (required)
- `--file <path>` - SQL script file to execute (required)
- `--transaction` - Wrap entire execution in a transaction (default: false)
- `--continue-on-error` - Continue executing batches on error (default: false)

**Example:**
```bash
sqlmig exec --provider mssql ^
  --connection "Server=localhost;Database=TargetDB;Trusted_Connection=True;TrustServerCertificate=True" ^
  --file AdventureWorks.sql ^
  --transaction
```

### `migrate` - Dump and Execute in One Step

Migrates a database from source to target by dumping and executing.

**Syntax:**
```bash
sqlmig migrate --from-connection <source> --to-connection <target> --database <name> [options]
```

**Options:**
- `--from-connection <string>` - Source database connection string (required)
- `--to-connection <string>` - Target database connection string (required)
- `--database <name>` - Database name (required)
- `--include-data` - Include table data (default: false)
- `--temp-dir <path>` - Temporary directory for SQL script (default: system temp)

**Example:**
```bash
sqlmig migrate ^
  --from-connection "Server=SourceServer;Database=MyDB;User Id=sa;Password=Pass1;TrustServerCertificate=True" ^
  --to-connection "Server=TargetServer;Database=MyDB;User Id=sa;Password=Pass2;TrustServerCertificate=True" ^
  --database MyDB ^
  --include-data
```

### `providers` - List Available Providers

Displays all available database providers.

**Syntax:**
```bash
sqlmig providers
```

## Connection String Examples

### Windows Authentication
```
Server=localhost;Database=MyDB;Trusted_Connection=True;TrustServerCertificate=True
```

### SQL Server Authentication
```
Server=localhost;Database=MyDB;User Id=sa;Password=YourPassword;TrustServerCertificate=True
```

### Named Instance
```
Server=localhost\SQLEXPRESS;Database=MyDB;Trusted_Connection=True;TrustServerCertificate=True
```

### Remote Server with Port
```
Server=192.168.1.100,1433;Database=MyDB;User Id=sa;Password=YourPassword;TrustServerCertificate=True
```

## Architecture

### Provider Pattern

The tool uses an extensible provider pattern to support multiple database engines:

- `IDatabaseProvider` - Core interface for all providers
- `ProviderFactory` - Resolves providers by name
- `SqlServerProvider` - SQL Server implementation using SMO

### Batch Splitting

SQL scripts are split into batches using the `SqlBatchSplitter` class:
- Recognizes `GO` statements (including `GO n` for repeat execution)
- Handles multi-line comments and string literals
- Executes each batch separately

### Components

```
Core/
  Abstractions/
    IDatabaseProvider.cs       - Provider interface
  Models/
    DumpOptions.cs             - Configuration for dumps
  Execution/
    SqlBatchSplitter.cs        - GO statement parser

Providers/
  ProviderFactory.cs           - Provider resolution
  SqlServer/
    SqlServerProvider.cs       - SQL Server implementation

Program.cs                     - CLI entry point and commands
```

## Error Handling

- Connection validation before operations
- Detailed error messages with stack traces
- Non-zero exit codes on failure
- Optional continue-on-error for batch execution
- Transaction rollback on failure when using `--transaction`

## Future Enhancements

The provider architecture enables future support for:
- PostgreSQL
- MySQL/MariaDB
- Oracle
- SQLite
- Other database engines

## Requirements

- .NET 8.0
- SQL Server Management Objects (SMO)
- System.CommandLine
- Spectre.Console

## License

This project is provided as-is for database migration tasks.

