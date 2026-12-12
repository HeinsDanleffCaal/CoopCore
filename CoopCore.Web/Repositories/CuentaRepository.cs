using System.Data;
using Dapper;
using CoopCore.Web.Data;
using CoopCore.Web.Models;

namespace CoopCore.Web.Repositories;

public class CuentaRepository
{
    private readonly DbConnectionFactory _db;

    public CuentaRepository(DbConnectionFactory db) => _db = db;

    private const string SelectCuenta = @"
        SELECT c.CuentaId, c.NumeroCuenta, c.AsociadoId,
               a.Nombres + ' ' + a.Apellidos AS Asociado, a.CodigoAsociado,
               t.Nombre AS TipoCuenta, t.TasaInteres, c.Saldo, c.Estado, c.FechaApertura
        FROM CuentaAhorro c
        JOIN Asociado a   ON a.AsociadoId = c.AsociadoId
        JOIN TipoCuenta t ON t.TipoCuentaId = c.TipoCuentaId";

    public async Task<IEnumerable<CuentaAhorro>> ListarPorAsociadoAsync(int asociadoId)
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<CuentaAhorro>(
            SelectCuenta + " WHERE c.AsociadoId = @asociadoId ORDER BY c.FechaApertura;",
            new { asociadoId });
    }

    public async Task<CuentaAhorro?> ObtenerPorIdAsync(int id)
    {
        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<CuentaAhorro>(
            SelectCuenta + " WHERE c.CuentaId = @id;", new { id });
    }

    public async Task<IEnumerable<MovimientoCuenta>> ObtenerMovimientosAsync(int cuentaId)
    {
        const string sql = @"
            SELECT TOP 50 m.MovimientoId, m.Tipo, m.Monto, m.SaldoAnterior, m.SaldoNuevo,
                   u.NombreCompleto AS Usuario, m.Fecha, m.Descripcion
            FROM MovimientoCuenta m
            JOIN Usuario u ON u.UsuarioId = m.UsuarioId
            WHERE m.CuentaId = @cuentaId
            ORDER BY m.Fecha DESC, m.MovimientoId DESC;";

        using var cn = _db.Create();
        return await cn.QueryAsync<MovimientoCuenta>(sql, new { cuentaId });
    }

    public async Task<IEnumerable<TipoCuenta>> ObtenerTiposAsync()
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<TipoCuenta>(
            "SELECT TipoCuentaId, Nombre, TasaInteres, MontoMinimo FROM TipoCuenta ORDER BY TipoCuentaId;");
    }

    public async Task<TipoCuenta?> ObtenerTipoAsync(int id)
    {
        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<TipoCuenta>(
            "SELECT TipoCuentaId, Nombre, TasaInteres, MontoMinimo FROM TipoCuenta WHERE TipoCuentaId = @id;",
            new { id });
    }

    // Abre la cuenta y registra el depósito inicial en UNA sola transacción:
    // si el depósito falla, la cuenta tampoco se crea.
    public async Task<int> AbrirCuentaAsync(int asociadoId, int tipoCuentaId, decimal depositoInicial, int usuarioId)
    {
        using var cn = _db.Create();
        cn.Open();
        using var tx = cn.BeginTransaction();

        var cuentaId = await cn.ExecuteScalarAsync<int>(
            @"INSERT INTO CuentaAhorro (AsociadoId, TipoCuentaId)
              OUTPUT INSERTED.CuentaId
              VALUES (@asociadoId, @tipoCuentaId);",
            new { asociadoId, tipoCuentaId }, tx);

        await cn.ExecuteAsync("sp_RegistrarMovimiento",
            new
            {
                CuentaId = cuentaId,
                Tipo = "DEPOSITO",
                Monto = depositoInicial,
                UsuarioId = usuarioId,
                Descripcion = "Depósito de apertura"
            },
            tx, commandType: CommandType.StoredProcedure);

        tx.Commit();
        return cuentaId;
    }

    public async Task<decimal> RegistrarMovimientoAsync(int cuentaId, string tipo, decimal monto,
                                                        int usuarioId, string? descripcion)
    {
        using var cn = _db.Create();
        return await cn.ExecuteScalarAsync<decimal>("sp_RegistrarMovimiento",
            new
            {
                CuentaId = cuentaId,
                Tipo = tipo,
                Monto = monto,
                UsuarioId = usuarioId,
                Descripcion = descripcion
            },
            commandType: CommandType.StoredProcedure);
    }
}