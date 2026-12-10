using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.Languages;

/// <inheritdoc/>
public sealed class PreferredLanguageService : IPreferredLanguageService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PreferredLanguageService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;

    public PreferredLanguageService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
    }

    /// <inheritdoc/>
    public void ChangePreferredLanguage(SessionAttempt attempt, string languageCode)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(languageCode);

        ConnectedPlayer player = _sessionVerifier.Verify(attempt.SessionToken, attempt.OccurredAt);
        if (!AccountPolicy.IsSupportedLanguage(languageCode))
        {
            throw new UnsupportedLanguageException(languageCode);
        }

        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(player.AccountId);
        Account account = foundAccount.GetValue();
        account.ChangePreferredLanguage(languageCode);
        _unitOfWork.SaveChanges();
        _logger.Info($"The player changed the preferred language. AccountId={account.AccountId}; LanguageCode={languageCode}");
    }
}
