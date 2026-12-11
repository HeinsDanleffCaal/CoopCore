using System.ComponentModel.DataAnnotations;

namespace CoopCore.Web.Models;

public class Asociado
{
    public int AsociadoId { get; set; }

    [Display(Name = "Código")]
    public string? CodigoAsociado { get; set; }

    [Required(ErrorMessage = "El DPI es obligatorio.")]
    [RegularExpression(@"^\d{13}$", ErrorMessage = "El DPI debe tener exactamente 13 dígitos.")]
    [Display(Name = "DPI (CUI)")]
    public string DPI { get; set; } = "";

    [Required(ErrorMessage = "Ingrese los nombres.")]
    [StringLength(100)]
    public string Nombres { get; set; } = "";

    [Required(ErrorMessage = "Ingrese los apellidos.")]
    [StringLength(100)]
    public string Apellidos { get; set; } = "";

    [Required(ErrorMessage = "Ingrese la fecha de nacimiento.")]
    [DataType(DataType.Date)]
    [Display(Name = "Fecha de nacimiento")]
    public DateTime? FechaNacimiento { get; set; }

    [RegularExpression(@"^\d{8}$", ErrorMessage = "El teléfono debe tener 8 dígitos.")]
    [Display(Name = "Teléfono")]
    public string? Telefono { get; set; }

    [StringLength(200)]
    [Display(Name = "Dirección")]
    public string? Direccion { get; set; }

    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Ingrese un monto válido.")]
    [Display(Name = "Ingreso mensual (Q)")]
    public decimal IngresoMensual { get; set; }

    [Required(ErrorMessage = "Seleccione una agencia.")]
    [Display(Name = "Agencia")]
    public int? AgenciaId { get; set; }

    public string? Agencia { get; set; }          // nombre, solo para mostrar

    public string Estado { get; set; } = "ACTIVO";

    [Display(Name = "Fecha de afiliación")]
    public DateTime FechaAfiliacion { get; set; }

    public string NombreCompleto => $"{Nombres} {Apellidos}";
}

public class Agencia
{
    public int AgenciaId { get; set; }
    public string Nombre { get; set; } = "";
}