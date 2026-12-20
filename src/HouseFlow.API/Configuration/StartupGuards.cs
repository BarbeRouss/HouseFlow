using HouseFlow.Application.Common;

namespace HouseFlow.API.Configuration;

/// <summary>
/// Rules that make a dangerous configuration fail closed at startup (security audit #531): the deployed
/// configuration already respects them (Terraform, <c>deploy/preview</c>), these guards keep a wrong variable or a
/// manual override from silently opening a hole.
/// </summary>
public static class StartupGuards
{
    /// <summary>
    /// <c>DEMO_MODE</c> seeds an administrator account whose password is a constant of the source code
    /// (<c>DemoDataSeeder</c>) and grants it the admin flag at registration (<c>AdminBootstrap</c>): in Production
    /// that would be a public back door (<c>demo_mode = false</c> in <c>prod.tfvars</c>).
    /// </summary>
    public static void EnsureDemoModeAllowed(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsProduction() && AdminBootstrap.IsDemoMode(configuration))
            throw new InvalidOperationException(
                "DEMO_MODE must not be enabled in Production: it seeds an administrator account with a known password.");
    }

    /// <summary>
    /// <c>CORS__ORIGINS=*</c> reflects any origin while allowing credentials (cookies): any site could then call
    /// the API as the signed-in user. No environment uses it (an explicit list everywhere), so it is only
    /// accepted in Development.
    /// </summary>
    public static void EnsureCorsOriginsAllowed(IReadOnlyCollection<string> origins, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() && origins.Contains("*"))
            throw new InvalidOperationException(
                "CORS__ORIGINS must list explicit origins outside Development: '*' allows every site to call the API with credentials.");
    }
}
