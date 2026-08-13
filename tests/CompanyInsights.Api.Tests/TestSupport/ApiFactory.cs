using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CompanyInsights.Api.Tests.TestSupport;

/// <summary>
/// Boots the real application with the in-memory integration fakes registered.
/// </summary>
/// <remarks>
/// The fake switch is set through <c>UseSetting</c> rather than app configuration because it is
/// read once, while services are being registered, which happens before any
/// <c>ConfigureAppConfiguration</c> delegate runs. Host configuration is the only layer in place
/// early enough to change it. It is set explicitly rather than relying on the test host defaulting
/// to the Development environment, so these tests do not silently change meaning if that default
/// does.
/// </remarks>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Integrations:UseFakes", "true");
}
