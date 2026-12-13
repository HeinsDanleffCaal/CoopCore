using System.Security.Claims;
using CoopCore.Web.Models;
using CoopCore.Web.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoopCore.Web.Controllers;

[Authorize]   // todos los usuarios con sesión pueden consultar
public class AsociadosController : Controller
{
    private const string RolesRegistro = "Administrador,Cajero";

    private readonly AsociadoRepository _asociados;
    private readonly UsuarioRepository _usuarios;
    private readonly CuentaRepository _cuentas;
    private readonly CreditoRepository _creditos;

    public AsociadosController(AsociadoRepository asociados, UsuarioRepository usuarios, CuentaRepository cuentas, CreditoRepository creditos)
    {
        _asociados = asociados;
        _usuarios = usuarios;
        _cuentas = cuentas;
        _creditos = creditos;
    }

    public async Task<IActionResult> Index(string? buscar)
    {
        ViewData["Buscar"] = buscar;
        return View(await _asociados.BuscarAsync(buscar));
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(id);

        if (asociado is null) return NotFound();

        ViewBag.Cuentas = await _cuentas.ListarPorAsociadoAsync(id);
        ViewBag.Creditos = await _creditos.ListarPorAsociadoAsync(id);
        return View(asociado);
    }

    [Authorize(Roles = RolesRegistro)]
    public async Task<IActionResult> Crear()
    {
        await CargarAgenciasAsync();
        // Por defecto, la agencia del usuario que registra
        var agenciaId = int.Parse(User.FindFirstValue("AgenciaId")!);
        return View(new Asociado { AgenciaId = agenciaId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesRegistro)]
    public async Task<IActionResult> Crear(Asociado model)
    {
        await ValidarReglasAsync(model);
        if (!ModelState.IsValid)
        {
            await CargarAgenciasAsync();
            return View(model);
        }

        var id = await _asociados.CrearAsync(model);
        await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), "ASOCIADO_CREADO",
            $"AsociadoId {id}, DPI {model.DPI}");

        TempData["Ok"] = "Asociado registrado correctamente.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [Authorize(Roles = RolesRegistro)]
    public async Task<IActionResult> Editar(int id)
    {
        var asociado = await _asociados.ObtenerPorIdAsync(id);
        if (asociado is null) return NotFound();

        await CargarAgenciasAsync();
        return View(asociado);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RolesRegistro)]
    public async Task<IActionResult> Editar(int id, Asociado model)
    {
        if (id != model.AsociadoId) return BadRequest();

        await ValidarReglasAsync(model);
        if (!ModelState.IsValid)
        {
            await CargarAgenciasAsync();
            return View(model);
        }

        await _asociados.ActualizarAsync(model);
        await _usuarios.RegistrarBitacoraAsync(UsuarioActualId(), "ASOCIADO_EDITADO",
            $"AsociadoId {id}");

        TempData["Ok"] = "Datos actualizados correctamente.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- Reglas de negocio ----------
    private async Task ValidarReglasAsync(Asociado a)
    {
        if (a.DPI?.Length == 13 && a.DPI.All(char.IsDigit))
        {
            // CUI: 8 dígitos correlativos + 1 verificador + 2 departamento + 2 municipio
            int departamento = int.Parse(a.DPI.Substring(9, 2));
            if (departamento < 1 || departamento > 22)
                ModelState.AddModelError(nameof(a.DPI),
                    "El código de departamento del DPI (posiciones 10 y 11) debe estar entre 01 y 22.");
            else if (await _asociados.ExisteDpiAsync(a.DPI, a.AsociadoId))
                ModelState.AddModelError(nameof(a.DPI), "Ya existe un asociado con este DPI.");
        }

        if (a.FechaNacimiento is DateTime nacimiento && nacimiento.AddYears(18) > DateTime.Today)
            ModelState.AddModelError(nameof(a.FechaNacimiento), "El asociado debe ser mayor de edad.");

        if (a.Estado is not ("ACTIVO" or "INACTIVO"))
            ModelState.AddModelError(nameof(a.Estado), "Estado no válido.");
    }

    private int UsuarioActualId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task CargarAgenciasAsync()
        => ViewBag.Agencias = new SelectList(await _asociados.ObtenerAgenciasAsync(), "AgenciaId", "Nombre");
}