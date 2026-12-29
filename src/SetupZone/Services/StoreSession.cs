using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;

namespace SetupZone.Services;

public sealed class StoreSession
{
    public string Scope { get; }
    public bool IsTestStore { get; }

    public StoreSession(string connection, bool development)
    {
        var sql = new SqlConnectionStringBuilder(connection);
        // Use only the server and database names. Credentials never become part of the identifier.
        var store = $"{sql.DataSource}\n{sql.InitialCatalog}";
        Scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(store)))[..24];
        IsTestStore = development && sql.InitialCatalog.StartsWith("SetupZone", StringComparison.OrdinalIgnoreCase)
            && sql.InitialCatalog.Contains("Qa", StringComparison.OrdinalIgnoreCase);
    }
}
