namespace FleetManagement.Api.Alerts;

public static class BusinessHoursEvaluator
{
    /// <summary>Returns true when time is outside the configured work week segment.</summary>
    public static bool IsOutside(DateTime utcNow, BusinessHoursRuleParameters p)
    {
        var days = p.WorkDays is { Length: > 0 } ? p.WorkDays : new[] { 1, 2, 3, 4, 5 };
        var dow = (int)utcNow.DayOfWeek;
        if (Array.IndexOf(days, dow) < 0)
            return true;

        if (!TimeSpan.TryParse(p.WorkStart, out var start))
            start = TimeSpan.FromHours(6);
        if (!TimeSpan.TryParse(p.WorkEnd, out var end))
            end = TimeSpan.FromHours(22);

        var tod = utcNow.TimeOfDay;
        if (start <= end)
            return tod < start || tod > end;

        // Window crosses midnight (e.g. 22:00–06:00)
        return tod < start && tod > end;
    }
}
