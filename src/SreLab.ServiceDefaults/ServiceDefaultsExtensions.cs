using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SreLab.ServiceDefaults.Chaos;
using SreLab.ServiceDefaults.Telemetry;

namespace SreLab.ServiceDefaults;

public static class ServiceDefaultsExtensions
{
    public const string LivenessTag = "live";
    public const string ReadinessTag = "ready";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddOptions<ChaosOptions>()
            .Bind(builder.Configuration.GetSection(ChaosOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<ChaosOptions>>(
            new ChaosOptionsValidator(builder.Environment.EnvironmentName));
        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<ChaosInjector>();

        builder.AddSreLabTelemetry();

        builder.Services.AddHealthChecks()
            .AddCheck("process", () => HealthCheckResult.Healthy(), [LivenessTag])
            .AddCheck<ChaosReadinessCheck>("chaos-readiness", tags: [ReadinessTag]);

        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(LivenessTag)
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadinessTag)
        });

        return app;
    }
}
