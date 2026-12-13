using Dapper;
using CoopCore.Web.Data;
using CoopCore.Web.Models;

namespace CoopCore.Web.Repositories;

public class CreditoRepository
{
    private readonly DbConnectionFactory _db;

    public CreditoRepository(DbConnectionFactory db) => _db = db;

    public async Task<IEnumerable<TipoCredito>> ObtenerTiposAsync()
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<TipoCredito>(
            "SELECT TipoCreditoId, Nombre, TasaInteres, PlazoMaxMeses, MontoMaximo FROM TipoCredito ORDER BY Nombre;");
    }

    public async Task<TipoCredito?> ObtenerTipoAsync(int id)
    {
        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<TipoCredito>(
            "SELECT TipoCreditoId, Nombre, TasaInteres, PlazoMaxMeses, MontoMaximo FROM TipoCredito WHERE TipoCreditoId = @id;",
            new { id });
    }
}