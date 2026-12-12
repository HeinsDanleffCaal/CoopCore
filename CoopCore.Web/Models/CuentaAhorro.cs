using System.ComponentModel.DataAnnotations;

namespace CoopCore.Web.Models;

public class CuentaAhorro
{
    public int CuentaId { get; set; }
    public string NumeroCuenta { get; set; } = "";
    public int AsociadoId { get; set; }
    public string Asociado { get; set; } = "";
    public string CodigoAsociado { get; set; } = "";
    public string TipoCuenta { get; set; } = "";
    public decimal TasaInteres { get; set; }
    public decimal Saldo { get; set; }
    public string Estado { get; set; } = "";
    public DateTime FechaApertura { get; set; }
}

public class MovimientoCuenta
{
    public long MovimientoId { get; set; }
    public string Tipo { get; set; } = "";
    public decimal Monto { get; set; }
    public decimal SaldoAnterior { get; set; }
    public decimal SaldoNuevo { get; set; }
    public string Usuario { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string? Descripcion { get; set; }
}

public class TipoCuenta
{
    public int TipoCuentaId { get; set; }
    public string Nombre { get; set; } = "";
    public decimal TasaInteres { get; set; }
    public decimal MontoMinimo { get; set; }
    public string Descripcion => $"{Nombre} — {TasaInteres:0.##}% anual (mínimo Q{MontoMinimo:N2})";
}

public class AperturaCuentaViewModel
{
    public int AsociadoId { get; set; }
    public string? Asociado { get; set; }

    [Required(ErrorMessage = "Seleccione el tipo de cuenta.")]
    [Display(Name = "Tipo de cuenta")]
    public int? TipoCuentaId { get; set; }

    [Range(typeof(decimal), "0.01", "1000000", ErrorMessage = "Ingrese un monto entre Q0.01 y Q1,000,000.")]
    [Display(Name = "Depósito inicial (Q)")]
    public decimal DepositoInicial { get; set; }
}

public class MovimientoViewModel
{
    public int CuentaId { get; set; }

    [Required]
    public string Tipo { get; set; } = "DEPOSITO";

    [Range(typeof(decimal), "0.01", "1000000", ErrorMessage = "Ingrese un monto entre Q0.01 y Q1,000,000.")]
    public decimal Monto { get; set; }

    [StringLength(200)]
    public string? Descripcion { get; set; }
}