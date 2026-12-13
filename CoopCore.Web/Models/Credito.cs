using System.ComponentModel.DataAnnotations;
using CoopCore.Web.Services;

namespace CoopCore.Web.Models;

public class TipoCredito
{
    public int TipoCreditoId { get; set; }
    public string Nombre { get; set; } = "";
    public decimal TasaInteres { get; set; }
    public int PlazoMaxMeses { get; set; }
    public decimal MontoMaximo { get; set; }
    public string Descripcion =>
        $"{Nombre} — {TasaInteres:0.##}% anual (hasta Q{MontoMaximo:N0}, {PlazoMaxMeses} meses)";
}

public class SimuladorViewModel
{
    [Required(ErrorMessage = "Seleccione el tipo de crédito.")]
    [Display(Name = "Tipo de crédito")]
    public int? TipoCreditoId { get; set; }

    [Range(typeof(decimal), "500", "1000000", ErrorMessage = "El monto debe estar entre Q500 y Q1,000,000.")]
    [Display(Name = "Monto (Q)")]
    public decimal Monto { get; set; } = 10000;

    [Range(1, 240, ErrorMessage = "El plazo debe estar entre 1 y 240 meses.")]
    [Display(Name = "Plazo (meses)")]
    public int PlazoMeses { get; set; } = 12;

    [Range(typeof(decimal), "0", "10000000", ErrorMessage = "Ingrese un ingreso válido.")]
    [Display(Name = "Ingreso mensual del asociado (Q, opcional)")]
    public decimal? IngresoMensual { get; set; }

    // Resultados del cálculo
    public decimal TasaAnual { get; set; }
    public decimal CuotaMensual { get; set; }
    public List<CuotaPlan> Plan { get; set; } = new();
    public decimal TotalIntereses => Plan.Sum(p => p.Interes);
    public decimal TotalPagar => Plan.Sum(p => p.Cuota);

    // Capacidad de pago: qué porcentaje del ingreso se va en la cuota
    public decimal? RelacionCuotaIngreso =>
        IngresoMensual > 0 ? Math.Round(CuotaMensual / IngresoMensual.Value * 100, 1) : null;
}

public static class ReglasCredito
{
    public const decimal RelacionCuotaIngresoMaxima = 40m;   // % máximo del ingreso que puede ir a la cuota
}

public class Credito
{
    public int CreditoId { get; set; }
    public string NumeroCredito { get; set; } = "";
    public int AsociadoId { get; set; }
    public string Asociado { get; set; } = "";
    public string CodigoAsociado { get; set; } = "";
    public decimal IngresoMensual { get; set; }
    public int TipoCreditoId { get; set; }
    public string TipoCredito { get; set; } = "";
    public decimal MontoSolicitado { get; set; }
    public int PlazoMeses { get; set; }
    public decimal TasaInteres { get; set; }
    public decimal? CuotaMensual { get; set; }
    public decimal SaldoCapital { get; set; }
    public string Estado { get; set; } = "";
    public string? Destino { get; set; }
    public int AsesorId { get; set; }
    public string Asesor { get; set; } = "";
    public DateTime FechaSolicitud { get; set; }
    public DateTime? FechaDesembolso { get; set; }
    public int? AprobadoPorId { get; set; }
    public string? AprobadoPor { get; set; }
    public DateTime? FechaResolucion { get; set; }
    public string? ComentarioResolucion { get; set; }
    public int? CuentaDesembolsoId { get; set; }
    public string? CuentaDesembolso { get; set; }

    public decimal? RelacionCuotaIngreso =>
        IngresoMensual > 0 && CuotaMensual is decimal c ? Math.Round(c / IngresoMensual * 100, 1) : null;

    public string ColorEstado => Estado switch
    {
        "SOLICITADO" => "bg-warning text-dark",
        "APROBADO" => "bg-info text-dark",
        "RECHAZADO" => "bg-danger",
        "DESEMBOLSADO" => "bg-success",
        _ => "bg-secondary"
    };
}

public class CuotaCredito
{
    public int CuotaId { get; set; }
    public int NumeroCuota { get; set; }
    public DateTime FechaVencimiento { get; set; }
    public decimal Capital { get; set; }
    public decimal Interes { get; set; }
    public decimal TotalCuota { get; set; }
    public decimal SaldoDespues { get; set; }
    public bool Pagada { get; set; }
    public DateTime? FechaPago { get; set; }
}

public class SolicitudCreditoViewModel
{
    public int AsociadoId { get; set; }
    public string? Asociado { get; set; }
    public decimal IngresoMensual { get; set; }
    public decimal CuotaMaxima =>
        Math.Round(IngresoMensual * ReglasCredito.RelacionCuotaIngresoMaxima / 100, 2);

    [Required(ErrorMessage = "Seleccione el tipo de crédito.")]
    [Display(Name = "Tipo de crédito")]
    public int? TipoCreditoId { get; set; }

    [Range(typeof(decimal), "500", "1000000", ErrorMessage = "El monto debe estar entre Q500 y Q1,000,000.")]
    [Display(Name = "Monto solicitado (Q)")]
    public decimal Monto { get; set; }

    [Range(1, 240, ErrorMessage = "El plazo debe estar entre 1 y 240 meses.")]
    [Display(Name = "Plazo (meses)")]
    public int PlazoMeses { get; set; } = 12;

    [Required(ErrorMessage = "Indique el destino del crédito.")]
    [StringLength(200)]
    [Display(Name = "Destino del crédito")]
    public string? Destino { get; set; }
}