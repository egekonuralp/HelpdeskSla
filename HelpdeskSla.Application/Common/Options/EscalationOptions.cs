using System.ComponentModel.DataAnnotations;

namespace HelpdeskSla.Application.Common.Options;

public sealed class EscalationOptions
{
    public const string SectionName = "Escalation";

    public bool Enabled { get; set; } = true;

    [Range(5, 3600)]
    public int IntervalSeconds { get; set; } = 60;

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 100;

    [Range(1, 20)]
    public int MaxNotificationAttempts { get; set; } = 5;
}