using Dapper;
using CoopCore.Web.Data;
using CoopCore.Web.Models;

namespace CoopCore.Web.Repositories;

public class UsuarioRepository
{
    private readonly DbConnectionFactory _db;

    public UsuarioRepository(DbConnectionFactory db) => _db = db;

    public async Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario)
    {
        const string sql = @"
            SELECT u.UsuarioId, u.NombreUsuario, u.NombreCompleto, u.PasswordHash,
                   r.Nombre AS Rol, u.AgenciaId, a.Nombre AS Agencia, u.Activo
            FROM Usuario u
            JOIN Rol r     ON r.RolId = u.RolId
            JOIN Agencia a ON a.AgenciaId = u.AgenciaId
            WHERE u.NombreUsuario = @nombreUsuario;";

        using var cn = _db.Create();
        return await cn.QuerySingleOrDefaultAsync<Usuario>(sql, new { nombreUsuario });
    }

    // Solo para desarrollo: da una contraseña inicial a los usuarios creados por el script
    public async Task AsignarPasswordInicialAsync(string passwordTemporal)
    {
        using var cn = _db.Create();
        var ids = await cn.QueryAsync<int>(
            "SELECT UsuarioId FROM Usuario WHERE PasswordHash = 'PENDIENTE_HASH';");

        foreach (var id in ids)
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(passwordTemporal);
            await cn.ExecuteAsync(
                "UPDATE Usuario SET PasswordHash = @hash WHERE UsuarioId = @id;", new { hash, id });
        }
    }

    public async Task RegistrarBitacoraAsync(int? usuarioId, string accion, string? detalle)
    {
        using var cn = _db.Create();
        await cn.ExecuteAsync(
            "INSERT INTO Bitacora (UsuarioId, Accion, Detalle) VALUES (@usuarioId, @accion, @detalle);",
            new { usuarioId, accion, detalle });
    }
}