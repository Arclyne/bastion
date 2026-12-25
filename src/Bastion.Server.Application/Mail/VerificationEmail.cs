namespace Bastion.Server.Application.Mail;

public sealed class VerificationEmail
{
    public required string Recipient { get; init; }

    public required string Nickname { get; init; }

    public required string Code { get; init; }

    public required string Language { get; init; }

    public required VerificationEmailKind Kind { get; init; }
}
