using System.Data;
using Microsoft.Data.SqlClient;

namespace CoopCore.Web.Data;

public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("CoopCore")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'CoopCore'.");
    }

    public IDbConnection Create() => new SqlConnection(_connectionString);
}