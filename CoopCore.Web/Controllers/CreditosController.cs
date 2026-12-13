using System.Security.Claims;
using CoopCore.Web.Models;
using CoopCore.Web.Repositories;
using CoopCore.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;

namespace CoopCore.Web.Controllers;

[Authorize]
public class CreditosController : Controller
{
    private const string RolesSolicitud = "Administrador,AsesorCreditos";
    private const string RolAprobacion = "Administrador";
    private const string RolesDesembolso = "Administrador,Cajero";

    private readonly CreditoRepository _creditos;
    private readonly AsociadoRepository _asociados;
    private readonly CuentaRepository _cuentas;
    private readonly UsuarioRepository _usuarios;

    public CreditosController(CreditoRepository creditos, AsociadoRepository asociados,
                              CuentaRepository cuentas, UsuarioRepository usuarios)
    {
        _creditos = creditos;
        _asociados = asociados;
        _cuentas = cuentas;
        _usuarios = usuarios;
    }

    // ---------- Listado y detalle ----------
    public async Task<IActionResult> Index(string? estado)
    {
        ViewData["Estado"] = estado;
        return View(await _creditos.ListarAsync(estado));
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var credito = await _creditos.ObtenerPorIdAsync(id);
        if (credito is null) return NotFound();

        if (credito.Estado == "DESEMBOLSADO")
            ViewBag.Cuotas = await _creditos.ObtenerCuotasAsync(id);
        else
            ViewBag.PlanProyectado = CalculadoraCredito.GenerarPlan(
                credito.MontoSolicitado, credito.TasaInteres, credito.PlazoMeses, DateTime.Today);

        if (credito.Estado == "APROBADO")
        {
            var cuentas = (await _cuentas.ListarPorAsociadoAsync(credito.AsociadoId))
                          .Where(c => c.Estado == "ACTIVA")
                          .Select(c => new { c.CuentaId, Texto = $"{c.NumeroCuenta} — {c.TipoCuenta} (saldo Q{c.Saldo:N2})" });
            ViewBag.Cuentas = new SelectList(cuentas, "CuentaId", "Texto");
        }

        return View(credito);
    }

    // ---------- Solicitud ----------
    [Authorize(Roles = RolesSolicitud)]
    public async Task<IActionResult> Solicitar(int asociadoId)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(asociadoId);
        if (asociado is null) return NotFound();

        if (asociado.Estado != "ACTIVO")
        {
            TempData["Error"] = "Solo los asociados activos pueden solicitar créditos.";
            return RedirectToAction("Detalle", "Asociados", new { id = asociadoId });
        }

        await CargarTiposAsync();
        return View(new SolicitudCreditoViewModel
        {
            AsociadoId = asociadoId,
            Asociado = asociado.NombreCompleto,
            IngresoMensual = asociado.IngresoMensual
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesSolicitud)]
    public async Task<IActionResult> Solicitar(SolicitudCreditoViewModel model)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(model.AsociadoId);
        if (asociado is null) return NotFound();

        model.Asociado = asociado.NombreCompleto;
        model.IngresoMensual = asociado.IngresoMensual;

        if (asociado.Estado != "ACTIVO")
            ModelState.AddModelError(string.Empty, "Solo los asociados activos pueden solicitar créditos.");
        if (asociado.IngresoMensual <= 0)
            ModelState.AddModelError(string.Empty, "Registre el ingreso mensual del asociado antes de solicitar un crédito.");
        if (await _creditos.TieneCreditoEnTramiteAsync(model.AsociadoId))
            ModelState.AddModelError(string.Empty, "El asociado ya tiene un crédito en trámite (solicitado o aprobado sin desembolsar).");

        TipoCredito? tipo = model.TipoCreditoId is int tipoId ? await _creditos.ObtenerTipoAsync(tipoId) : null;
        if (model.TipoCreditoId is not null && tipo is null)
            ModelState.AddModelError(nameof(model.TipoCreditoId), "Tipo de crédito no válido.");

        decimal cuota = 0;
        if (tipo is not null && ModelState.IsValid)
        {
            if (model.Monto > tipo.MontoMaximo)
                ModelState.AddModelError(nameof(model.Monto), $"El monto máximo para {tipo.Nombre} es Q{tipo.MontoMaximo:N2}.");
            if (model.PlazoMeses > tipo.PlazoMaxMeses)
                ModelState.AddModelError(nameof(model.PlazoMeses), $"El plazo máximo para {tipo.Nombre} es {tipo.PlazoMaxMeses} meses.");

            if (ModelState.IsValid)
            {
                // Capacidad de pago: la cuota no puede pasar del 40% del ingreso
                cuota = CalculadoraCredito.CalcularCuota(model.Monto, tipo.TasaInteres, model.PlazoMeses);
                var relacion = cuota / asociado.IngresoMensual * 100;
                if (relacion > ReglasCredito.RelacionCuotaIngresoMaxima)
                    ModelState.AddModelError(string.Empty,
                        $"La cuota estimada (Q{cuota:N2}) representa el {relacion:0.0}% del ingreso del asociado. " +
                        $"El máximo permitido es {ReglasCredito.RelacionCuotaIngresoMaxima:0}%: reduzca el monto o amplíe el plazo.");
            }
        }

        if (!ModelState.IsValid)
        {
            await CargarTiposAsync();
            return View(model);
        }

        var id = await _creditos.CrearSolicitudAsync(model.AsociadoId, tipo!.TipoCreditoId, model.Monto,
            model.PlazoMeses, tipo.TasaInteres, cuota, model.Destino!.Trim(), UsuarioActualId());

        await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), "CREDITO_SOLICITADO",
            $"CreditoId {id}, monto Q{model.Monto:N2}");

        TempData["Ok"] = "Solicitud registrada. Queda pendiente de aprobación.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- Aprobación / rechazo ----------
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolAprobacion)]
    public Task<IActionResult> Aprobar(int id, string? comentario)
        => ResolverSolicitudAsync(id, "APROBADO", comentario);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolAprobacion)]
    public async Task<IActionResult> Rechazar(int id, string? comentario)
    {
        if (string.IsNullOrWhiteSpace(comentario))
        {
            TempData["Error"] = "Indique el motivo del rechazo.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return await ResolverSolicitudAsync(id, "RECHAZADO", comentario);
    }

    private async Task<IActionResult> ResolverSolicitudAsync(int id, string nuevoEstado, string? comentario)
    {
        var credito = await _creditos.ObtenerPorIdAsync(id);
        if (credito is null) return NotFound();

        // Segregación de funciones: quien registra la solicitud no puede resolverla
        if (credito.AsesorId == UsuarioActualId())
        {
            TempData["Error"] = "No puede resolver una solicitud que usted mismo registró (segregación de funciones).";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        comentario = comentario?.Trim();
        if (comentario?.Length > 300) comentario = comentario[..300];

        if (!await _creditos.ResolverAsync(id, nuevoEstado, UsuarioActualId(), comentario))
        {
            TempData["Error"] = "La solicitud ya había sido resuelta.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), $"CREDITO_{nuevoEstado}", $"CreditoId {id}");
        TempData["Ok"] = nuevoEstado == "APROBADO" ? "Crédito aprobado. Ya puede desembolsarse." : "Solicitud rechazada.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- Desembolso ----------
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesDesembolso)]
    public async Task<IActionResult> Desembolsar(int id, int cuentaId)
    {
        try
        {
            await _creditos.DesembolsarAsync(id, cuentaId, UsuarioActualId());
            await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), "CREDITO_DESEMBOLSADO",
                $"CreditoId {id}, CuentaId {cuentaId}");
            TempData["Ok"] = "Crédito desembolsado: el monto se acreditó en la cuenta y se generó el plan de pagos.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (SqlException ex) when (ex.Number >= 50001 && ex.Number <= 50005)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- Simulador (Paso 5A) ----------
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

        if (tipo is not null)
        {
            if (model.Monto > tipo.MontoMaximo)
                ModelState.AddModelError(nameof(model.Monto), $"El monto máximo para {tipo.Nombre} es Q{tipo.MontoMaximo:N2}.");
            if (model.PlazoMeses > tipo.PlazoMaxMeses)
                ModelState.AddModelError(nameof(model.PlazoMeses), $"El plazo máximo para {tipo.Nombre} es {tipo.PlazoMaxMeses} meses.");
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

    // ---------- Auxiliares ----------
    private int UsuarioActualId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task CargarTiposAsync()
        => ViewBag.Tipos = new SelectList(await _creditos.ObtenerTiposAsync(), "TipoCreditoId", "Descripcion");
}