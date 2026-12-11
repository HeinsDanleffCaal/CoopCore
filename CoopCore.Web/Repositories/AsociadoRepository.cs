using Dapper;
using CoopCore.Web.Data;
using CoopCore.Web.Models;

namespace CoopCore.Web.Repositories;

public class AsociadoRepository
{
    private readonly DbConnectionFactory _db;

    public AsociadoRepository(DbConnectionFactory db) => _db = db;

    public async Task<IEnumerable<Asociado>> BuscarAsync(string? texto)
    {
        texto = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        const string sql = @"
            SELECT TOP 50 a.AsociadoId, a.CodigoAsociado, a.DPI, a.Nombres, a.Apellidos,
                   a.Telefono, a.Estado, a.AgenciaId, ag.Nombre AS Agencia, a.FechaAfiliacion
            FROM Asociado a
            JOIN Agencia ag ON ag.AgenciaId = a.AgenciaId
            WHERE @texto IS NULL
               OR a.DPI LIKE @texto + '%'
               OR a.CodigoAsociado = @texto
               OR (a.Nombres + ' ' + a.Apellidos) LIKE '%' + @texto + '%'
            ORDER BY a.Apellidos, a.Nombres;";

        using var cn = _db.Create();
        return await cn.QueryAsync<Asociado>(sql, new { texto });
    }

    public async Task<Asociado?> ObtenerPorIdAsync(int id)
    {
        const string sql = @"
            SELECT a.*, ag.Nombre AS Agencia
            FROM Asociado a
            JOIN Agencia ag ON ag.AgenciaId = a.AgenciaId
            WHERE a.AsociadoId = @id;";

        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<Asociado>(sql, new { id });
    }

    public async Task<bool> ExisteDpiAsync(string dpi, int excluirId)
    {
        using var cn = _db.Create();
        var total = await cn.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Asociado WHERE DPI = @dpi AND AsociadoId <> @excluirId;",
            new { dpi, excluirId });
        return total > 0;
    }

    public async Task<int> CrearAsync(Asociado a)
    {
        const string sql = @"
            INSERT INTO Asociado (DPI, Nombres, Apellidos, FechaNacimiento, Telefono,
                                  Direccion, IngresoMensual, AgenciaId)
            OUTPUT INSERTED.AsociadoId
            VALUES (@DPI, @Nombres, @Apellidos, @FechaNacimiento, @Telefono,
                    @Direccion, @IngresoMensual, @AgenciaId);";

        using var cn = _db.Create();
        return await cn.ExecuteScalarAsync<int>(sql, a);
    }

    public async Task ActualizarAsync(Asociado a)
    {
        const string sql = @"
            UPDATE Asociado
            SET DPI = @DPI, Nombres = @Nombres, Apellidos = @Apellidos,
                FechaNacimiento = @FechaNacimiento, Telefono = @Telefono,
                Direccion = @Direccion, IngresoMensual = @IngresoMensual,
                AgenciaId = @AgenciaId, Estado = @Estado
            WHERE AsociadoId = @AsociadoId;";

        using var cn = _db.Create();
        await cn.ExecuteAsync(sql, a);
    }

    public async Task<IEnumerable<Agencia>> ObtenerAgenciasAsync()
    {
        using var cn = _db.Create();
        return await cn.QueryAsync<Agencia>(
            "SELECT AgenciaId, Nombre FROM Agencia WHERE Activa = 1 ORDER BY Nombre;");
    }
}