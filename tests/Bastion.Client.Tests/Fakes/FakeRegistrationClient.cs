using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Registrations;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRegistrationClient : IRegistrationClient
{
    public FakeRegistrationClient()
    {
        RegistrationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RegistrationRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public int RegisterCount { get; private set; }

    public AccountRegistration? LastRegistration { get; private set; }

    public Exception? RegistrationFailure { get; set; }

    public VerificationCodeDelivery RegistrationDelivery { get; set; }

    public bool HoldsRegistration { get; set; }

    public TaskCompletionSource RegistrationStarted { get; }

    public TaskCompletionSource RegistrationRelease { get; }

    public int CheckNicknameCount { get; private set; }

    public string? LastCheckedNickname { get; private set; }

    public Exception? NicknameCheckFailure { get; set; }

    public NicknameCheck NicknameCheck { get; set; } = new()
    {
        Availability = NicknameAvailability.Available,
        Suggestions = [],
    };

    public int VerifyEmailCount { get; private set; }

    public string? LastVerificationIdentifier { get; private set; }

    public string? LastEnteredCode { get; private set; }

    public Exception? VerificationFailure { get; set; }

    public int ResendVerificationCodeCount { get; private set; }

    public string? LastResentIdentifier { get; private set; }

    public Exception? ResendFailure { get; set; }

    public VerificationCodeDelivery ResendDelivery { get; set; }

    public VerificationCodeDelivery Register(AccountRegistration registration)
    {
        RegisterCount++;
        LastRegistration = registration;
        HoldRegistration();
        ThrowFailure(RegistrationFailure);
        return RegistrationDelivery;
    }

    public NicknameCheck CheckNickname(string nickname)
    {
        CheckNicknameCount++;
        LastCheckedNickname = nickname;
        ThrowFailure(NicknameCheckFailure);
        return NicknameCheck;
    }

    public void VerifyEmail(string identifier, string code)
    {
        VerifyEmailCount++;
        LastVerificationIdentifier = identifier;
        LastEnteredCode = code;
        ThrowFailure(VerificationFailure);
    }

    public VerificationCodeDelivery ResendVerificationCode(string identifier)
    {
        ResendVerificationCodeCount++;
        LastResentIdentifier = identifier;
        ThrowFailure(ResendFailure);
        return ResendDelivery;
    }

    private void HoldRegistration()
    {
        if (!HoldsRegistration)
        {
            return;
        }

        RegistrationStarted.SetResult();
        RegistrationRelease.Task.Wait();
    }

    private static void ThrowFailure(Exception? failure)
    {
        if (failure is not null)
        {
            throw failure;
        }
    }
}
