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