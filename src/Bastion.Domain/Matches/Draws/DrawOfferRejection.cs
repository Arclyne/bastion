namespace Bastion.Domain.Matches.Draws;

public sealed record DrawOfferRejection(DrawOfferRejectionReason Reason, int MovesLeft);
