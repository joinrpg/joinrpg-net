using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace JoinRpg.Common.Telegram;

internal static class TelegramTelemetry
{
    internal const string MeterName = "JoinRpg.Common.Telegram";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Histogram<double> SendDuration = Meter.CreateHistogram<double>("telegram.send_duration_ms", "ms");
    private static readonly Counter<int> SendErrors = Meter.CreateCounter<int>("telegram.send_errors");

    internal static void RecordDuration(Stopwatch stopwatch)
        => SendDuration.Record(stopwatch.Elapsed.TotalMilliseconds);

    internal static void RecordError(TelegramErrorKind kind)
        => SendErrors.Add(1, new KeyValuePair<string, object?>("error_kind", kind.ToString()));
}
