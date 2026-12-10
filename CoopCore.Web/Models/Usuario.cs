namespace CoopCore.Web.Models;

public class Usuario
{
    public int UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Rol { get; set; } = "";
    public int AgenciaId { get; set; }
    public string Agencia { get; set; } = "";
    public bool Activo { get; set; }
}