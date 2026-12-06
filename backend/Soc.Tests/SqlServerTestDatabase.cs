using Microsoft.Data.SqlClient;

namespace Soc.Tests;

internal static class SqlServerTestDatabase
{
    internal const string ConnectionVariable = "SOC_SQL_TEST_CONNECTION";

    public static string CreateConnectionString() =>
        new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable)!)
        {
            InitialCatalog = $"SocMigrationTest_{Guid.NewGuid():N}",
            Pooling = false,
            AttachDBFilename = ""
        }.ConnectionString;
}

internal sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlServerTestDatabase.ConnectionVariable)))
        {
            Skip = $"Set {SqlServerTestDatabase.ConnectionVariable} to run against a SQL Server test instance.";
        }
    }
}
