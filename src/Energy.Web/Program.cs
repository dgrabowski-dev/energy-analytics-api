using System.Text.Json.Serialization;
using Energy.Data.Persistence;
using Energy.Web;
using Energy.Web.Api;
using Energy.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEnergyReports(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<EnergyDbContext>();
builder.Services.AddRazorComponents();

// A model fitted to flat data can produce NaN for CV(RMSE); write it as "NaN" instead of failing the response.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapEnergyApi();
app.MapRazorComponents<App>();

app.Run();

/// <summary>Visible to WebApplicationFactory in the integration tests.</summary>
public partial class Program;
