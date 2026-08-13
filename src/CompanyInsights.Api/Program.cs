using CompanyInsights.Api.Configuration;
using CompanyInsights.Api.Endpoints;
using CompanyInsights.Api.ErrorHandling;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddIntegrationOptions(builder.Configuration);
builder.Services.AddIntegrationClients(builder.Configuration);
builder.Services.AddApplicationServices();

// ProblemDetails is the single response shape for every failure the API returns; registering it
// here also lets the built-in exception and status-code middleware emit it without extra wiring.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UpstreamExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

// Gives the bodyless results the endpoints return — a 404 from Results.NotFound — the same
// ProblemDetails shape as the failures the exception handler writes, so a caller parses one format
// whatever went wrong.
app.UseStatusCodePages();

app.MapOpenApi();
app.MapCompanyEndpoints();

app.Run();

/// <summary>
/// Hosts the API's top-level statements.
/// </summary>
/// <remarks>
/// Declared explicitly so the implicitly generated entry-point class is public, which is what
/// <c>WebApplicationFactory&lt;Program&gt;</c> needs to boot the real host in the endpoint tests.
/// </remarks>
public partial class Program;
