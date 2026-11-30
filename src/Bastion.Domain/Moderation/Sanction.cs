using System;
using System.Globalization;

namespace Bastion.Domain.Moderation;

public class Sanction
{
    private const string StrikeReasonFormat = "Strike {0}";

    public Sanction(int accountId, SanctionScope scope, DateTime? endsAt)
    {
        AccountId = accountId;
        Scope = scope;
        EndsAt = endsAt;
        Reason = string.Empty;
    }

    private Sanction()
    {
        Reason = string.Empty;
    }

    public int SanctionId { get; private set; }

    public int AccountId { get; private set; }

    public SanctionScope Scope { get; private set; }

    public string Reason { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime? EndsAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    public static Sanction ForStrike(int accountId, int strikeNumber, DateTime startedAt)
    {
        SanctionScope scope = StrikePolicy.GetScope(strikeNumber);
        DateTime wholeSecondStart = TruncateToWholeSeconds(startedAt);
        DateTime? endsAt = StrikePolicy.IsPermanent(strikeNumber)
            ? null
            : wholeSecondStart + StrikePolicy.GetDuration(strikeNumber);
        return new Sanction(accountId, scope, endsAt)
        {
            Reason = string.Format(CultureInfo.InvariantCulture, StrikeReasonFormat, strikeNumber),
            StartedAt = wholeSecondStart,
        };
    }

    public bool IsPermanent()
    {
        return EndsAt is null;
    }

    public bool IsInEffectAt(DateTime now)
    {
        if (RevokedAt is not null)
        {
            return false;
        }

        if (IsPermanent())
        {
            return true;
        }

        return EndsAt > now;
    }

    private static DateTime TruncateToWholeSeconds(DateTime moment)
    {
        long extraTicks = moment.Ticks % TimeSpan.TicksPerSecond;
        long wholeSecondTicks = moment.Ticks - extraTicks;
        return new DateTime(wholeSecondTicks, moment.Kind);
    }
}
