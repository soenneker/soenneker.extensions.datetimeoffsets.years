using System;
using System.Diagnostics.Contracts;
using System.Runtime.CompilerServices;

namespace Soenneker.Extensions.DateTimeOffsets.Years;

/// <summary>
/// Extension methods for <see cref="DateTimeOffset"/> that operate on year boundaries.
/// </summary>
/// <remarks>
/// <para>
/// The “non-TZ” methods (e.g., <see cref="ToStartOfYear(DateTimeOffset)"/>) preserve the input offset and do not perform any time-zone conversion.
/// </para>
/// <para>
/// The “TZ” methods (e.g., <see cref="ToStartOfTzYear(DateTimeOffset, TimeZoneInfo)"/>) treat the input as an instant in time,
/// compute the year boundary using the calendar rules of the provided <see cref="TimeZoneInfo"/>, and return the boundary as a UTC instant
/// (<see cref="DateTimeOffset.Offset"/> = <see cref="TimeSpan.Zero"/>).
/// </para>
/// <para>
/// End-of-* methods are defined as “one tick before the start of the next boundary” (tick = 100ns).
/// </para>
/// </remarks>
public static class DateTimeOffsetsYearsExtension
{
    private const long _oneTick = 1;

    /// <summary>
    /// Returns the start of the year containing <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>
    /// A <see cref="DateTimeOffset"/> representing 00:00:00.0000000 on January 1 of the same year (same offset).
    /// </returns>
    /// <remarks>
    /// No time-zone conversion is performed; the offset is preserved.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfYear(this DateTimeOffset dateTimeOffset) =>
        new DateTimeOffset(dateTimeOffset.Year, 1, 1, 0, 0, 0, dateTimeOffset.Offset);

    /// <summary>
    /// Returns the end of the year containing <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>
    /// A <see cref="DateTimeOffset"/> representing the last tick of the same year (same offset).
    /// </returns>
    /// <remarks>
    /// Defined as one tick before the start of the next year.
    /// No time-zone conversion is performed; the offset is preserved.
    /// If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfYear(this DateTimeOffset dateTimeOffset)
    {
        DateTimeOffset start = dateTimeOffset.ToStartOfYear();
        DateTimeOffset nextStart = ShiftYearStart(start, 1, DateTimeOffset.MaxValue);
        return SafeAddTicksPreserveOffset(nextStart, -_oneTick, DateTimeOffset.MaxValue);
    }

    /// <summary>
    /// Returns the start of the next year relative to <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>A <see cref="DateTimeOffset"/> representing the start of the next year (same offset).</returns>
    /// <remarks>
    /// No time-zone conversion is performed; the offset is preserved.
    /// If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfNextYear(this DateTimeOffset dateTimeOffset)
    {
        DateTimeOffset start = dateTimeOffset.ToStartOfYear();
        return ShiftYearStart(start, 1, DateTimeOffset.MaxValue);
    }

    /// <summary>
    /// Returns the start of the previous year relative to <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>A <see cref="DateTimeOffset"/> representing the start of the previous year (same offset).</returns>
    /// <remarks>
    /// No time-zone conversion is performed; the offset is preserved.
    /// If the computation would underflow, <see cref="DateTimeOffset.MinValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfPreviousYear(this DateTimeOffset dateTimeOffset)
    {
        DateTimeOffset start = dateTimeOffset.ToStartOfYear();
        return ShiftYearStart(start, -1, DateTimeOffset.MinValue);
    }

    /// <summary>
    /// Returns the end of the previous year relative to <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>A <see cref="DateTimeOffset"/> representing the last tick of the previous year (same offset).</returns>
    /// <remarks>
    /// Defined as one tick before the start of the current year.
    /// No time-zone conversion is performed; the offset is preserved.
    /// If the computation would underflow, <see cref="DateTimeOffset.MinValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfPreviousYear(this DateTimeOffset dateTimeOffset)
    {
        DateTimeOffset start = dateTimeOffset.ToStartOfYear();
        return SafeAddTicksPreserveOffset(start, -_oneTick, DateTimeOffset.MinValue);
    }

    /// <summary>
    /// Returns the end of the next year relative to <paramref name="dateTimeOffset"/>.
    /// </summary>
    /// <param name="dateTimeOffset">The value to adjust.</param>
    /// <returns>A <see cref="DateTimeOffset"/> representing the last tick of the next year (same offset).</returns>
    /// <remarks>
    /// Defined as one tick before the start of the year after next.
    /// No time-zone conversion is performed; the offset is preserved.
    /// If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfNextYear(this DateTimeOffset dateTimeOffset)
    {
        DateTimeOffset start = dateTimeOffset.ToStartOfYear();
        DateTimeOffset afterNextStart = ShiftYearStart(start, 2, DateTimeOffset.MaxValue);
        return SafeAddTicksPreserveOffset(afterNextStart, -_oneTick, DateTimeOffset.MaxValue);
    }

    /// <summary>
    /// Computes the start of the year in <paramref name="tz"/> that contains the instant <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">
    /// The instant to locate within <paramref name="tz"/>'s calendar.
    /// The value is normalized via <see cref="DateTimeOffset.ToUniversalTime()"/>; it does not need to already be UTC.
    /// </param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>
    /// A UTC <see cref="DateTimeOffset"/> (offset = 00:00) representing 00:00 on January 1 in <paramref name="tz"/> for the located local year.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="tz"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The boundary is formed as a local wall time (<c>00:00</c> on Jan 1) and mapped to UTC using <paramref name="tz"/>'s rules.
    /// <para>
    /// For custom/edge time zones where the local boundary is invalid (gap) or ambiguous (overlap),
    /// this method:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Advances to the first valid local minute if the boundary is invalid.</description></item>
    /// <item><description>Chooses the earlier occurrence if the boundary is ambiguous.</description></item>
    /// </list>
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
        => ToStartOfTzYearAtOffset(utcInstant, tz, 0);

    /// <summary>
    /// Computes the end of the year in <paramref name="tz"/> that contains <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">The instant to locate; normalized to UTC and treated as an instant.</param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>A UTC <see cref="DateTimeOffset"/> representing the last tick of that local year in <paramref name="tz"/>.</returns>
    /// <remarks>
    /// Defined as one tick before the start of the next local year in <paramref name="tz"/>.
    /// If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
    {
        DateTimeOffset next = ToStartOfTzYearAtOffset(utcInstant, tz, 1);
        return SafeAddTicksPreserveOffset(next, -_oneTick, DateTimeOffset.MaxValue);
    }

    /// <summary>
    /// Computes the start of the previous year in <paramref name="tz"/> relative to <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">The instant to locate; normalized to UTC and treated as an instant.</param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>A UTC <see cref="DateTimeOffset"/> representing the start of the previous local year in <paramref name="tz"/>.</returns>
    /// <remarks>If the computation would underflow, <see cref="DateTimeOffset.MinValue"/> is returned.</remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfPreviousTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
        => ToStartOfTzYearAtOffset(utcInstant, tz, -1);

    /// <summary>
    /// Computes the end of the previous year in <paramref name="tz"/> relative to <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">The instant to locate; normalized to UTC and treated as an instant.</param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>A UTC <see cref="DateTimeOffset"/> representing the last tick of the previous local year in <paramref name="tz"/>.</returns>
    /// <remarks>
    /// Defined as one tick before the start of the current local year in <paramref name="tz"/>.
    /// If the computation would underflow, <see cref="DateTimeOffset.MinValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfPreviousTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
    {
        DateTimeOffset start = utcInstant.ToStartOfTzYear(tz);
        return SafeAddTicksPreserveOffset(start, -_oneTick, DateTimeOffset.MinValue);
    }

    /// <summary>
    /// Computes the start of the next year in <paramref name="tz"/> relative to <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">The instant to locate; normalized to UTC and treated as an instant.</param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>A UTC <see cref="DateTimeOffset"/> representing the start of the next local year in <paramref name="tz"/>.</returns>
    /// <remarks>If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.</remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToStartOfNextTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
        => ToStartOfTzYearAtOffset(utcInstant, tz, 1);

    /// <summary>
    /// Computes the end of the next year in <paramref name="tz"/> relative to <paramref name="utcInstant"/>,
    /// returning the boundary as a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="utcInstant">The instant to locate; normalized to UTC and treated as an instant.</param>
    /// <param name="tz">The time zone whose local calendar rules determine year boundaries.</param>
    /// <returns>A UTC <see cref="DateTimeOffset"/> representing the last tick of the next local year in <paramref name="tz"/>.</returns>
    /// <remarks>
    /// Defined as one tick before the start of the year after next in <paramref name="tz"/>.
    /// If the computation would overflow, <see cref="DateTimeOffset.MaxValue"/> is returned.
    /// </remarks>
    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToEndOfNextTzYear(this DateTimeOffset utcInstant, TimeZoneInfo tz)
    {
        DateTimeOffset afterNext = ToStartOfTzYearAtOffset(utcInstant, tz, 2);
        return SafeAddTicksPreserveOffset(afterNext, -_oneTick, DateTimeOffset.MaxValue);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTimeOffset ToStartOfTzYearAtOffset(DateTimeOffset utcInstant, TimeZoneInfo tz, int yearOffset)
    {
        if (tz is null)
            throw new ArgumentNullException(nameof(tz));

        bool utc = ReferenceEquals(tz, TimeZoneInfo.Utc);
        DateTime local = utc ? utcInstant.UtcDateTime : TimeZoneInfo.ConvertTimeFromUtc(utcInstant.UtcDateTime, tz);
        int targetYear = local.Year + yearOffset;

        if (targetYear < 1)
            return DateTimeOffset.MinValue;

        if (targetYear > 9999)
            return DateTimeOffset.MaxValue;

        var localStart = new DateTime(targetYear, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        if (utc)
            return new DateTimeOffset(localStart, TimeSpan.Zero);

        DateTime utcStart = ConvertLocalBoundaryToUtc(localStart, tz);
        return new DateTimeOffset(utcStart, TimeSpan.Zero);
    }

    /// <summary>
    /// Shifts a January 1 midnight boundary, returning the fallback if the target is outside the representable range.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTimeOffset ShiftYearStart(DateTimeOffset value, int years, DateTimeOffset fallback)
    {
        int year = value.Year + years;
        // Local midnight on January 1 of year 1 can precede the UTC epoch.
        if (year is < 1 or > 9999 || (year == 1 && value.Offset > TimeSpan.Zero))
            return fallback;

        return new DateTimeOffset(year, 1, 1, 0, 0, 0, value.Offset);
    }

    /// <summary>
    /// Adds ticks while preserving the original offset, using a fast bounds check to avoid exceptions in the common case.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTimeOffset SafeAddTicksPreserveOffset(DateTimeOffset value, long ticks, DateTimeOffset fallback)
    {
        // Fast-path under/overflow checks using UTC ticks (range is defined by UTC representability).
        long utcTicks = value.UtcTicks;
        long minUtc = DateTimeOffset.MinValue.UtcTicks;
        long maxUtc = DateTimeOffset.MaxValue.UtcTicks;

        if (ticks < 0)
        {
            long delta = -ticks;
            if ((ulong)(utcTicks - minUtc) < (ulong)delta)
                return fallback;
        }
        else if (ticks > 0)
        {
            if ((ulong)(maxUtc - utcTicks) < (ulong)ticks)
                return fallback;
        }

        // Preserve offset: construct from local ticks + original offset.
        // This stays exception-free after the UTC bounds checks above.
        return new DateTimeOffset(value.Ticks + ticks, value.Offset);
    }

    /// <summary>
    /// Converts a local (unspecified-kind) wall-time boundary to UTC for <paramref name="tz"/>, handling invalid/ambiguous times.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTime ConvertLocalBoundaryToUtc(DateTime localBoundary, TimeZoneInfo tz)
    {
        if (ReferenceEquals(_lastBoundary.Zone, tz) && _lastBoundary.Local == localBoundary)
            return _lastBoundary.Utc;

        DateTime resolved = ResolveUncached(localBoundary, tz);
        _lastBoundary = (tz, localBoundary, resolved);
        return resolved;
    }

    // Only the most recent successful conversion is retained on each thread.
    [System.ThreadStatic]
    private static (TimeZoneInfo? Zone, DateTime Local, DateTime Utc) _lastBoundary;

    private static DateTime ResolveUncached(DateTime localBoundary, TimeZoneInfo tz)
    {
        // Extremely rare for a year boundary, but possible for custom zones:
        // If invalid (gap), move forward to first valid minute.
        while (tz.IsInvalidTime(localBoundary))
            localBoundary = localBoundary.AddMinutes(1);

        if (!tz.IsAmbiguousTime(localBoundary))
            return TimeZoneInfo.ConvertTimeToUtc(localBoundary, tz);

        // The larger offset selects the earlier occurrence. Clamp at the first representable UTC tick.
        TimeSpan[] offsets = tz.GetAmbiguousTimeOffsets(localBoundary);
        long ticks = localBoundary.Ticks - Math.Max(offsets[0].Ticks, offsets[1].Ticks);
        return new DateTime(Math.Max(0L, ticks), DateTimeKind.Utc);
    }
}
