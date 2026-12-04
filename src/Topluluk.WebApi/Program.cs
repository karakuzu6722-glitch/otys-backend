using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Topluluk.Business;
using Topluluk.Business.Abstractions;
using Topluluk.DataAccess;
using Topluluk.WebApi.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(o => o.Filters.Add<TemporaryAppExceptionFilter>()); // GEÇİCİ filtre (Ahmet Yusuf)

// GEÇİCİ — ortak DbContext ve bağlantı Elif & Ahmet'te.
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// GEÇİCİ — kimlik doğrulama Abidin'de (Identity + giriş ucu). API için yönlendirme yerine 401/403 döner;
// ön yüz 401'de giriş ekranına yönlendirir.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpContextAccessor();
builder.Services.TryAddScoped<ICurrentUser, TemporaryHttpCurrentUser>();
builder.Services.AddMembershipModule();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program; // WebApplicationFactory (testler) için
