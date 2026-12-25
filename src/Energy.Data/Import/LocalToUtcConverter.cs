namespace Energy.Data.Import;

/// <summary>
/// Converts a time-ordered series of local wall-clock timestamps to UTC across daylight-saving changes.
/// In spring, the skipped local hour does not exist, so it is dropped. In autumn, a local hour happens
/// twice: the first occurrence takes the summer offset and the second the winter offset.
/// </summary>
public sealed class LocalToUtcConverter(TimeZoneInfo zone)
{
    private DateTime lastUtc = DateTime.MinValue;

    public bool TryConvert(DateTime local, out DateTime utc)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        utc = default;

        if (zone.IsInvalidTime(local))
        {
            return false;
        }

        if (zone.IsAmbiguousTime(local))
        {
            var offsets = zone.GetAmbiguousTimeOffsets(local).OrderByDescending(o => o).ToArray();
            utc = DateTime.SpecifyKind(local - offsets[0], DateTimeKind.Utc);
            if (utc <= lastUtc)
            {
                utc = DateTime.SpecifyKind(local - offsets[^1], DateTimeKind.Utc);
            }
        }
        else
        {
            utc = TimeZoneInfo.ConvertTimeToUtc(local, zone);
        }

        if (utc <= lastUtc)
        {
            return false; // a repeated or out-of-order row
        }

        lastUtc = utc;
        return true;
    }
}
