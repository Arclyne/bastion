namespace Bastion.Domain.Matches;

public sealed record DrawOfferRejection(DrawOfferRejectionReason Reason, int MovesLeft);
