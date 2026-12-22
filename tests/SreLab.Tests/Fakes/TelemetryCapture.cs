using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace SreLab.Tests.Fakes;

/// <summary>Captures SreLab metrics and spans in memory for assertions.</summary>
public sealed class TelemetryCapture : IDisposable
{
    private readonly List<Metric> _metrics = [];
    private readonly List<Activity> _spans = [];
    private readonly MeterProvider _meterProvider;
    private readonly TracerProvider _tracerProvider;

    public TelemetryCapture()
    {
        _meterProvider = Sdk.CreateMeterProviderBuilder()
            .AddMeter(SreLab.ServiceDefaults.Telemetry.SreLabTelemetry.SourceName)
            .AddInMemoryExporter(_metrics)
            .Build();
        _tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource(SreLab.ServiceDefaults.Telemetry.SreLabTelemetry.SourceName)
            .AddInMemoryExporter(_spans)
            .Build();
    }

    /// <summary>Sum of a counter's points whose <paramref name="tagKey"/> equals <paramref name="tagValue"/>.</summary>
    public long CounterSum(string metricName, string tagKey, string tagValue)
    {
        long sum = 0;
        foreach (var point in MatchingPoints(metricName, tagKey, tagValue))
        {
            sum += point.GetSumLong();
        }

        return sum;
    }

    /// <summary>Number of recorded measurements in a histogram whose <paramref name="tagKey"/> equals <paramref name="tagValue"/>.</summary>
    public long HistogramCount(string metricName, string tagKey, string tagValue)
    {
        long count = 0;
        foreach (var point in MatchingPoints(metricName, tagKey, tagValue))
        {
            count += point.GetHistogramCount();
        }

        return count;
    }

    public IReadOnlyList<Activity> Spans(string name)
    {
        _tracerProvider.ForceFlush();
        return _spans.Where(span => span.DisplayName == name).ToList();
    }

    public void Dispose()
    {
        _meterProvider.Dispose();
        _tracerProvider.Dispose();
    }

    private List<MetricPoint> MatchingPoints(string metricName, string tagKey, string tagValue)
    {
        _metrics.Clear();
        _meterProvider.ForceFlush();

        var points = new List<MetricPoint>();
        foreach (var metric in _metrics)
        {
            if (metric.Name != metricName)
            {
                continue;
            }

            foreach (var point in metric.GetMetricPoints())
            {
                if (HasTag(point, tagKey, tagValue))
                {
                    points.Add(point);
                }
            }
        }

        return points;
    }

    private static bool HasTag(MetricPoint point, string key, string value)
    {
        foreach (var tag in point.Tags)
        {
            if (tag.Key == key && Equals(tag.Value, value))
            {
                return true;
            }
        }

        return false;
    }
}
