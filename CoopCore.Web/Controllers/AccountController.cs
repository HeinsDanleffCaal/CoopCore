using System.Security.Claims;
using CoopCore.Web.Models;
using CoopCore.Web.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoopCore.Web.Controllers;

public class AccountController : Controller
{
    private readonly UsuarioRepository _usuarios;

    public AccountController(UsuarioRepository usuarios) => _usuarios = usuarios;

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
        => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var usuario = await _usuarios.ObtenerPorNombreUsuarioAsync(model.NombreUsuario);

        if (usuario is null || !usuario.Activo || !PasswordValida(model.Password, usuario.PasswordHash))
        {
            await _usuarios.RegistrarBitacoraAsync(usuario?.UsuarioId, "LOGIN_FALLIDO",
                $"Usuario: {model.NombreUsuario}");
            // Mensaje genérico: no revelamos si el usuario existe
            ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.UsuarioId.ToString()),
            new(ClaimTypes.Name, usuario.NombreUsuario),
            new(ClaimTypes.Role, usuario.Rol),
            new("NombreCompleto", usuario.NombreCompleto),
            new("AgenciaId", usuario.AgenciaId.ToString()),
            new("Agencia", usuario.Agencia)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        await _usuarios.RegistrarBitacoraAsync(usuario.UsuarioId, "LOGIN", null);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccesoDenegado() => View();

    private static bool PasswordValida(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch { return false; }   // hash vacío o con formato inválido
    }
}