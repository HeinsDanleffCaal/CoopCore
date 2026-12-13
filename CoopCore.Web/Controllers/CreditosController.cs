using CoopCore.Web.Models;
using CoopCore.Web.Repositories;
using CoopCore.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoopCore.Web.Controllers;

[Authorize]
public class CreditosController : Controller
{
    private readonly CreditoRepository _creditos;

    public CreditosController(CreditoRepository creditos) => _creditos = creditos;

    [HttpGet]
    public async Task<IActionResult> Simulador()
    {
        await CargarTiposAsync();
        return View(new SimuladorViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Simulador(SimuladorViewModel model)
    {
        TipoCredito? tipo = model.TipoCreditoId is int id ? await _creditos.ObtenerTipoAsync(id) : null;

        if (model.TipoCreditoId is not null && tipo is null)
            ModelState.AddModelError(nameof(model.TipoCreditoId), "Tipo de crédito no válido.");

        // Reglas del producto: monto y plazo máximos según el tipo de crédito
        if (tipo is not null)
        {
            if (model.Monto > tipo.MontoMaximo)
                ModelState.AddModelError(nameof(model.Monto),
                    $"El monto máximo para {tipo.Nombre} es Q{tipo.MontoMaximo:N2}.");
            if (model.PlazoMeses > tipo.PlazoMaxMeses)
                ModelState.AddModelError(nameof(model.PlazoMeses),
                    $"El plazo máximo para {tipo.Nombre} es {tipo.PlazoMaxMeses} meses.");
        }

        if (ModelState.IsValid && tipo is not null)
        {
            model.TasaAnual = tipo.TasaInteres;
            model.Plan = CalculadoraCredito.GenerarPlan(model.Monto, tipo.TasaInteres, model.PlazoMeses, DateTime.Today);
            model.CuotaMensual = model.Plan[0].Cuota;
        }

        await CargarTiposAsync();
        return View(model);
    }

    private async Task CargarTiposAsync()
        => ViewBag.Tipos = new SelectList(await _creditos.ObtenerTiposAsync(), "TipoCreditoId", "Descripcion");
}