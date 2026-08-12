using CompanyInsights.Api.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddIntegrationOptions(builder.Configuration);
builder.Services.AddIntegrationClients(builder.Configuration);

// ProblemDetails is the single response shape for every failure the API returns; registering it
// here also lets the built-in exception and status-code middleware emit it without extra wiring.
builder.Services.AddProblemDetails();

var app = builder.Build();

app.MapOpenApi();

app.Run();

/// <summary>
/// Hosts the API's top-level statements.
/// </summary>
/// <remarks>
/// Declared explicitly so the implicitly generated entry-point class is public, which is what
/// <c>WebApplicationFactory&lt;Program&gt;</c> needs to boot the real host in the endpoint tests.
/// </remarks>
public partial class Program;
