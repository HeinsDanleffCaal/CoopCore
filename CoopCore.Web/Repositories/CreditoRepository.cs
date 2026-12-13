using System.Data;
using Dapper;
using CoopCore.Web.Data;
using CoopCore.Web.Models;
using CoopCore.Web.Services;

namespace CoopCore.Web.Repositories;

public class CreditoRepository
{
    private readonly DbConnectionFactory _db;

    public CreditoRepository(DbConnectionFactory db) => _db = db;

    // ---------- Tipos de crédito ----------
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

    // ---------- Consultas ----------
    private const string SelectCredito = @"
        SELECT cr.CreditoId, cr.NumeroCredito, cr.AsociadoId,
               a.Nombres + ' ' + a.Apellidos AS Asociado, a.CodigoAsociado, a.IngresoMensual,
               cr.TipoCreditoId, t.Nombre AS TipoCredito,
               cr.MontoSolicitado, cr.PlazoMeses, cr.TasaInteres, cr.CuotaMensual, cr.SaldoCapital,
               cr.Estado, cr.Destino, cr.AsesorId, us.NombreCompleto AS Asesor,
               cr.FechaSolicitud, cr.FechaDesembolso,
               cr.AprobadoPorId, ua.NombreCompleto AS AprobadoPor, cr.FechaResolucion, cr.ComentarioResolucion,
               cr.CuentaDesembolsoId, c.NumeroCuenta AS CuentaDesembolso
        FROM Credito cr
        JOIN Asociado a     ON a.AsociadoId = cr.AsociadoId
        JOIN TipoCredito t  ON t.TipoCreditoId = cr.TipoCreditoId
        JOIN Usuario us     ON us.UsuarioId = cr.AsesorId
        LEFT JOIN Usuario ua      ON ua.UsuarioId = cr.AprobadoPorId
        LEFT JOIN CuentaAhorro c  ON c.CuentaId = cr.CuentaDesembolsoId";

    public async Task<IEnumerable<Credito>> ListarAsync(string? estado)
    {
        estado = string.IsNullOrWhiteSpace(estado) ? null : estado;
        using var cn = _db.Create();
        return await cn.QueryAsync<Credito>(
            SelectCredito + " WHERE @estado IS NULL OR cr.Estado = @estado ORDER BY cr.FechaSolicitud DESC;",
            new { estado });
    }

    public async Task<IEnumerable<Credito>> ListarPorAsociadoAsync(int asociadoId)
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<Credito>(
            SelectCredito + " WHERE cr.AsociadoId = @asociadoId ORDER BY cr.FechaSolicitud DESC;",
            new { asociadoId });
    }

    public async Task<Credito?> ObtenerPorIdAsync(int id)
    {
        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<Credito>(SelectCredito + " WHERE cr.CreditoId = @id;", new { id });
    }

    public async Task<IEnumerable<CuotaCredito>> ObtenerCuotasAsync(int creditoId)
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<CuotaCredito>(@"
            SELECT CuotaId, NumeroCuota, FechaVencimiento, Capital, Interes, TotalCuota,
                   SaldoDespues, Pagada, FechaPago
            FROM CuotaCredito WHERE CreditoId = @creditoId ORDER BY NumeroCuota;", new { creditoId });
    }

    public async Task<bool> TieneCreditoEnTramiteAsync(int asociadoId)
    {
        using var cn = _db.Create();
        var total = await cn.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Credito WHERE AsociadoId = @asociadoId AND Estado IN ('SOLICITADO','APROBADO');",
            new { asociadoId });
        return total > 0;
    }

    // ---------- Operaciones ----------
    public async Task<int> CrearSolicitudAsync(int asociadoId, int tipoCreditoId, decimal monto, int plazoMeses,
                                               decimal tasaInteres, decimal cuotaMensual, string destino, int asesorId)
    {
        using var cn = _db.Create();
        return await cn.ExecuteScalarAsync<int>(@"
            INSERT INTO Credito (AsociadoId, TipoCreditoId, MontoSolicitado, PlazoMeses, TasaInteres,
                                 CuotaMensual, Destino, AsesorId)
            OUTPUT INSERTED.CreditoId
            VALUES (@asociadoId, @tipoCreditoId, @monto, @plazoMeses, @tasaInteres,
                    @cuotaMensual, @destino, @asesorId);",
            new { asociadoId, tipoCreditoId, monto, plazoMeses, tasaInteres, cuotaMensual, destino, asesorId });
    }

    // Solo cambia el estado si sigue en SOLICITADO: si dos personas resuelven a la vez, solo una lo logra
    public async Task<bool> ResolverAsync(int creditoId, string nuevoEstado, int usuarioId, string? comentario)
    {
        using var cn = _db.Create();
        var filas = await cn.ExecuteAsync(@"
            UPDATE Credito
            SET Estado = @nuevoEstado, AprobadoPorId = @usuarioId,
                FechaResolucion = SYSDATETIME(), ComentarioResolucion = @comentario
            WHERE CreditoId = @creditoId AND Estado = 'SOLICITADO';",
            new { creditoId, nuevoEstado, usuarioId, comentario });
        return filas == 1;
    }

    // Desembolso en UNA transacción: plan de cuotas + cambio de estado + depósito en la cuenta
    public async Task DesembolsarAsync(int creditoId, int cuentaId, int usuarioId)
    {
        using var cn = _db.Create();
        cn.Open();
        using var tx = cn.BeginTransaction();

        // UPDLOCK: bloquea el crédito para que no se pueda desembolsar dos veces al mismo tiempo
        var credito = await cn.QuerySingleOrDefaultAsync<Credito>(@"
            SELECT CreditoId, NumeroCredito, AsociadoId, MontoSolicitado, PlazoMeses, TasaInteres, Estado
            FROM Credito WITH (UPDLOCK, ROWLOCK)
            WHERE CreditoId = @creditoId;", new { creditoId }, tx);

        if (credito is null || credito.Estado != "APROBADO")
            throw new InvalidOperationException("El crédito no está aprobado o ya fue desembolsado.");

        var cuentaValida = await cn.ExecuteScalarAsync<int>(@"
            SELECT COUNT(1) FROM CuentaAhorro
            WHERE CuentaId = @cuentaId AND AsociadoId = @AsociadoId AND Estado = 'ACTIVA';",
            new { cuentaId, credito.AsociadoId }, tx);

        if (cuentaValida == 0)
            throw new InvalidOperationException("La cuenta seleccionada no es válida para este asociado.");

        var hoy = DateTime.Today;
        var plan = CalculadoraCredito.GenerarPlan(credito.MontoSolicitado, credito.TasaInteres, credito.PlazoMeses, hoy);

        await cn.ExecuteAsync(@"
            INSERT INTO CuotaCredito (CreditoId, NumeroCuota, FechaVencimiento, Capital, Interes, SaldoDespues)
            VALUES (@CreditoId, @Numero, @FechaVencimiento, @Capital, @Interes, @Saldo);",
            plan.Select(p => new { CreditoId = creditoId, p.Numero, p.FechaVencimiento, p.Capital, p.Interes, p.Saldo }),
            tx);

        await cn.ExecuteAsync(@"
            UPDATE Credito
            SET Estado = 'DESEMBOLSADO', FechaDesembolso = @hoy, SaldoCapital = MontoSolicitado,
                CuotaMensual = @cuota, CuentaDesembolsoId = @cuentaId
            WHERE CreditoId = @creditoId;",
            new { hoy, cuota = plan[0].Cuota, cuentaId, creditoId }, tx);

        await cn.ExecuteAsync("sp_RegistrarMovimiento",
            new
            {
                CuentaId = cuentaId,
                Tipo = "DEPOSITO",
                Monto = credito.MontoSolicitado,
                UsuarioId = usuarioId,
                Descripcion = $"Desembolso crédito {credito.NumeroCredito}"
            },
            tx, commandType: CommandType.StoredProcedure);

        tx.Commit();
    }
}