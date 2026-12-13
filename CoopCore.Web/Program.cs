using CoopCore.Web.Data;
using CoopCore.Web.Repositories;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<AsociadoRepository>();
builder.Services.AddScoped<CuentaRepository>();
builder.Services.AddScoped<CreditoRepository>();

// Acceso a datos
builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddScoped<UsuarioRepository>();

// Autenticación con cookie
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccesoDenegado";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // la sesión expira por inactividad
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// Solo en desarrollo: contraseña inicial "Coop2026!" para los usuarios de prueba
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var repo = scope.ServiceProvider.GetRequiredService<UsuarioRepository>();
    await repo.AsignarPasswordInicialAsync("Coop2026!");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();   // primero: ¿quién eres?
app.UseAuthorization();    // después: ¿qué puedes hacer?

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();