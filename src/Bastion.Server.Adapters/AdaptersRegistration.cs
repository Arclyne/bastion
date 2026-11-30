using System;
using System.Collections.Generic;
using System.IO;
using Bastion.Server.Adapters.Friends;
using Bastion.Server.Adapters.Mail;
using Bastion.Server.Adapters.Matchmaking;
using Bastion.Server.Adapters.Persistence;
using Bastion.Server.Adapters.Persistence.Repositories;
using Bastion.Server.Adapters.Profiles;
using Bastion.Server.Adapters.Rooms;
using Bastion.Server.Adapters.Security;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Adapters;

public static class AdaptersRegistration
{
    private static readonly IReadOnlyDictionary<MailDeliveryMode, Func<MailSettings, IVerificationEmailSender>>
        _senderFactoriesByDeliveryMode = new Dictionary<MailDeliveryMode, Func<MailSettings, IVerificationEmailSender>>
        {
            [MailDeliveryMode.Smtp] = CreateSmtpSender,
            [MailDeliveryMode.Folder] = CreateFolderSender,
        };

    public static IServiceCollection AddBastionAdapters(
        this IServiceCollection services,
        string connectionString,
        byte[] twoFactorKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(twoFactorKey);

        services.AddDbContextFactory<BastionDbContext>(options => options.UseSqlServer(connectionString, KeepDatabaseErrorsAsDbException));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IMatchRepository, MatchRepository>();
        services.AddSingleton<IRoomRepository, RoomRepository>();
        services.AddSingleton<IRoomCodeGenerator, RoomCodeGenerator>();
        services.AddSingleton<ITurnOrderShuffler, TurnOrderShuffler>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ISessionTokenGenerator, SessionTokenGenerator>();
        services.AddSingleton<IFriendCodeGenerator, FriendCodeGenerator>();
        var secretProtector = new AesGcmSecretProtector(twoFactorKey);
        var twoFactorProvider = new TotpTwoFactorProvider(secretProtector);
        services.AddSingleton<ITwoFactorProvider>(twoFactorProvider);
        return services;
    }

    public static IServiceCollection AddBastionVerificationCodes(
        this IServiceCollection services,
        byte[] verificationCodeKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(verificationCodeKey);

        var verificationCodeGenerator = new VerificationCodeGenerator(verificationCodeKey);
        services.AddSingleton<IVerificationCodeGenerator>(verificationCodeGenerator);
        return services;
    }

    public static IServiceCollection AddBastionMail(this IServiceCollection services, MailSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        Func<MailSettings, IVerificationEmailSender>? createSender = _senderFactoriesByDeliveryMode.GetValueOrDefault(
            settings.DeliveryMode);
        if (createSender is null)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.DeliveryMode,
                "The mail delivery mode is not supported.");
        }

        IVerificationEmailSender sender = createSender(settings);
        services.AddSingleton<IVerificationEmailSender>(sender);
        return services;
    }

    public static IServiceCollection AddBastionProfilePhotos(
        this IServiceCollection services,
        ProfilePhotoSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.FolderPath);

        string folderPath = Path.GetFullPath(settings.FolderPath, AppContext.BaseDirectory);
        var photoFolder = new ProfilePhotoFolder(folderPath);
        services.AddSingleton<IProfilePhotoFolder>(photoFolder);
        return services;
    }

    private static void KeepDatabaseErrorsAsDbException(SqlServerDbContextOptionsBuilder sqlServer)
    {
        sqlServer.ExecutionStrategy(dependencies => new NonRetryingExecutionStrategy(dependencies));
    }

    private static SmtpVerificationEmailSender CreateSmtpSender(MailSettings settings)
    {
        VerificationEmailComposer composer = CreateComposer(settings);
        return new SmtpVerificationEmailSender(settings, composer);
    }

    private static VerificationEmailComposer CreateComposer(MailSettings settings)
    {
        return new VerificationEmailComposer(settings.SenderName, settings.SenderAddress);
    }

    private static FolderVerificationEmailSender CreateFolderSender(MailSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.PickupFolderPath);

        VerificationEmailComposer composer = CreateComposer(settings);
        string pickupFolderPath = Path.GetFullPath(settings.PickupFolderPath, AppContext.BaseDirectory);
        return new FolderVerificationEmailSender(pickupFolderPath, composer);
    }
}
