using System;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Registrations;

public sealed record RegistrationGenerators
{
    public RegistrationGenerators(
        IPasswordHasher passwordHasher,
        IVerificationCodeGenerator verificationCodeGenerator,
        IFriendCodeGenerator friendCodeGenerator)
    {
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(verificationCodeGenerator);
        ArgumentNullException.ThrowIfNull(friendCodeGenerator);

        PasswordHasher = passwordHasher;
        VerificationCodeGenerator = verificationCodeGenerator;
        FriendCodeGenerator = friendCodeGenerator;
    }

    public IPasswordHasher PasswordHasher { get; }

    public IVerificationCodeGenerator VerificationCodeGenerator { get; }

    public IFriendCodeGenerator FriendCodeGenerator { get; }
}
