using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Registrations;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRegistrationClient : IRegistrationClient
{
    public FakeRegistrationClient()
    {
        RequestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RequestRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public int RegisterCount { get; private set; }

    public AccountRegistration? LastRegistration { get; private set; }

    public Exception? RegistrationFailure { get; set; }

    public VerificationCodeDelivery RegistrationDelivery { get; set; }

    public bool HoldsRequests { get; set; }

    public TaskCompletionSource RequestStarted { get; }

    public TaskCompletionSource RequestRelease { get; }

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
        HoldRequest();
        ThrowFailure(RegistrationFailure);
        return RegistrationDelivery;
    }

    public NicknameCheck CheckNickname(string nickname)
    {
        CheckNicknameCount++;
        LastCheckedNickname = nickname;
        HoldRequest();
        ThrowFailure(NicknameCheckFailure);
        return NicknameCheck;
    }

    public void VerifyEmail(string identifier, string code)
    {
        VerifyEmailCount++;
        LastVerificationIdentifier = identifier;
        LastEnteredCode = code;
        HoldRequest();
        ThrowFailure(VerificationFailure);
    }

    public VerificationCodeDelivery ResendVerificationCode(string identifier)
    {
        ResendVerificationCodeCount++;
        LastResentIdentifier = identifier;
        HoldRequest();
        ThrowFailure(ResendFailure);
        return ResendDelivery;
    }

    private void HoldRequest()
    {
        if (!HoldsRequests)
        {
            return;
        }

        RequestStarted.TrySetResult();
        RequestRelease.Task.Wait();
    }

    private static void ThrowFailure(Exception? failure)
    {
        if (failure is not null)
        {
            throw failure;
        }
    }
}
