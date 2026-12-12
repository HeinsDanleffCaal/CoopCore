using System.Security.Claims;
using CoopCore.Web.Models;
using CoopCore.Web.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;

namespace CoopCore.Web.Controllers;

[Authorize]
public class CuentasController : Controller
{
    private const string RolesCaja = "Administrador,Cajero";

    private readonly CuentaRepository _cuentas;
    private readonly AsociadoRepository _asociados;
    private readonly UsuarioRepository _usuarios;

    public CuentasController(CuentaRepository cuentas, AsociadoRepository asociados, UsuarioRepository usuarios)
    {
        _cuentas = cuentas;
        _asociados = asociados;
        _usuarios = usuarios;
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var cuenta = await _cuentas.ObtenerPorIdAsync(id);
        if (cuenta is null) return NotFound();

        ViewBag.Movimientos = await _cuentas.ObtenerMovimientosAsync(id);
        return View(cuenta);
    }

    [Authorize(Roles = RolesCaja)]
    public async Task<IActionResult> Abrir(int asociadoId)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(asociadoId);
        if (asociado is null) return NotFound();

        if (asociado.Estado != "ACTIVO")
        {
            TempData["Error"] = "Solo se pueden abrir cuentas a asociados activos.";
            return RedirectToAction("Detalle", "Asociados", new { id = asociadoId });
        }

        await CargarTiposAsync();
        return View(new AperturaCuentaViewModel { AsociadoId = asociadoId, Asociado = asociado.NombreCompleto });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesCaja)]
    public async Task<IActionResult> Abrir(AperturaCuentaViewModel model)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(model.AsociadoId);
        if (asociado is null) return NotFound();

        if (asociado.Estado != "ACTIVO")
            ModelState.AddModelError(string.Empty, "Solo se pueden abrir cuentas a asociados activos.");

        // Regla de negocio: el depósito inicial debe cubrir el mínimo del tipo de cuenta
        if (model.TipoCuentaId is int tipoId)
        {
            var tipo = await _cuentas.ObtenerTipoAsync(tipoId);
            if (tipo is null)
                ModelState.AddModelError(nameof(model.TipoCuentaId), "Tipo de cuenta no válido.");
            else if (model.DepositoInicial < tipo.MontoMinimo)
                ModelState.AddModelError(nameof(model.DepositoInicial),
                    $"El depósito inicial mínimo para {tipo.Nombre} es Q{tipo.MontoMinimo:N2}.");
        }

        if (!ModelState.IsValid)
        {
            model.Asociado = asociado.NombreCompleto;
            await CargarTiposAsync();
            return View(model);
        }

        var cuentaId = await _cuentas.AbrirCuentaAsync(
            model.AsociadoId, model.TipoCuentaId!.Value, model.DepositoInicial, UsuarioActualId());

        await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), "CUENTA_ABIERTA",
            $"CuentaId {cuentaId}, AsociadoId {model.AsociadoId}");

        TempData["Ok"] = "Cuenta abierta correctamente.";
        return RedirectToAction(nameof(Detalle), new { id = cuentaId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesCaja)]
    public async Task<IActionResult> Movimiento(MovimientoViewModel model)
    {
        if (model.Tipo is not ("DEPOSITO" or "RETIRO"))
            ModelState.AddModelError(nameof(model.Tipo), "Operación no válida.");

        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ",
                ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Detalle), new { id = model.CuentaId });
        }

        try
        {
            var saldo = await _cuentas.RegistrarMovimientoAsync(
                model.CuentaId, model.Tipo, model.Monto, UsuarioActualId(), model.Descripcion);

            var operacion = model.Tipo == "DEPOSITO" ? "Depósito" : "Retiro";
            TempData["Ok"] = $"{operacion} de Q{model.Monto:N2} registrado. Nuevo saldo: Q{saldo:N2}.";
        }
        catch (SqlException ex) when (ex.Number >= 50001 && ex.Number <= 50005)
        {
            // Errores de negocio lanzados por sp_RegistrarMovimiento (saldo insuficiente, cuenta inactiva...)
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Detalle), new { id = model.CuentaId });
    }

    private int UsuarioActualId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task CargarTiposAsync()
        => ViewBag.Tipos = new SelectList(await _cuentas.ObtenerTiposAsync(), "TipoCuentaId", "Descripcion");
}