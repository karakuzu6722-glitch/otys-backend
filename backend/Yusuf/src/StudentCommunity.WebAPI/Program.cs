using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentCommunity.Business;
using StudentCommunity.DataAccess;
using StudentCommunity.WebAPI.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDataAccess(builder.Configuration);
builder.Services.AddBusiness(builder.Configuration);
builder.Services.AddApiControllersWithErrorHandling();
builder.Services.AddApiSecurity(builder.Configuration); // [ADIM-2]
builder.Services.AddOpenApi();

foreach (var hostedServiceType in typeof(Program).Assembly.GetTypes()
    .Where(t => t.IsClass && !t.IsAbstract && typeof(IHostedService).IsAssignableFrom(t)))
{
    builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IHostedService), hostedServiceType));
}

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseApiSecurity(); // [ADIM-2]
app.MapControllers();

await DbInitializer.InitializeAsync(app.Services);

app.Run();

public partial class Program { }
