using System.Collections.Generic;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Instrumentation.Http;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace SreLab.ServiceDefaults.Telemetry;

public static class TelemetryExtensions
{
    public const string AzureMonitorConnectionStringVariable = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    public const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";
    public const string ServiceNameVariable = "OTEL_SERVICE_NAME";

    public static TBuilder AddSreLabTelemetry<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        var configuration = builder.Configuration;
        var serviceName = configuration[ServiceNameVariable] ?? builder.Environment.ApplicationName;
        var serviceVersion = typeof(TelemetryExtensions).Assembly.GetName().Version?.ToString() ?? "0.0.0";

        var openTelemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: serviceName,
                    serviceVersion: serviceVersion,
                    serviceInstanceId: System.Environment.MachineName)
                .AddAttributes([
                    new KeyValuePair<string, object>("deployment.environment.name", builder.Environment.EnvironmentName)
                ]))
            .WithTracing(tracing => tracing
                .AddSource(SreLabTelemetry.SourceName)
                .SetSampler(new AlwaysOnSampler())
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(SreLabTelemetry.SourceName)
                .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http")
                .AddRuntimeInstrumentation());

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeScopes = true;
            logging.IncludeFormattedMessage = true;
            logging.ParseStateValues = true;
        });

        if (!string.IsNullOrWhiteSpace(configuration[OtlpEndpointVariable]))
        {
            // Local runs send OTLP to the Aspire dashboard. Only enabled when the endpoint is set,
            // so the exporter never falls back to its localhost default.
            openTelemetry.UseOtlpExporter();
        }

        if (!string.IsNullOrWhiteSpace(configuration[AzureMonitorConnectionStringVariable]))
        {
            // Apps export directly to Azure Monitor (ADR-0001). The connection string comes from the environment.
            openTelemetry.WithTracing(tracing => tracing.AddAzureMonitorTraceExporter(ConfigureAzureMonitor));
            openTelemetry.WithMetrics(metrics => metrics.AddAzureMonitorMetricExporter(ConfigureAzureMonitor));
            builder.Logging.AddOpenTelemetry(logging => logging.AddAzureMonitorLogExporter(ConfigureAzureMonitor));
        }

        return builder;
    }

    private static void ConfigureAzureMonitor(AzureMonitorExporterOptions options)
    {
        options.Credential = new DefaultAzureCredential();
    }
}
