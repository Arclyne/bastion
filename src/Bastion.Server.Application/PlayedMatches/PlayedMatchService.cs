using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.PlayedMatches;

/// <inheritdoc/>
public sealed class PlayedMatchService : IPlayedMatchService
{
    public const int PageSize = 10;

    private const int MinimumPageCount = 1;
    private const int NoValues = 0;
    private const int PageRoundingOffset = PageSize - MinimumPageCount;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;

    public PlayedMatchService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
    }

    /// <inheritdoc/>
    public PlayedMatchPage ListPlayedMatches(string sessionToken, PlayedMatchSelection selection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(selection);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        IReadOnlyList<GameMode> gameModes = _unitOfWork.GameModes.ListGameModes();
        IEnumerable<byte> chosenGameModeIds = gameModes
            .Where(gameMode => selection.GameModes.Contains(gameMode.Code))
            .Select(gameMode => gameMode.GameModeId);
        List<byte> gameModeIds = [.. chosenGameModeIds];
        if (selection.GameModes.Count > NoValues && gameModeIds.Count == NoValues)
        {
            return new PlayedMatchPage([], selection.PageIndex, MinimumPageCount);
        }

        var filter = new PlayedMatchFilter(player.AccountId, gameModeIds, selection.EndReasons);
        int finishedCount = _unitOfWork.PlayedMatches.CountFinished(filter);
        int skippedCount = selection.PageIndex * PageSize;
        IReadOnlyList<PlayedMatch> playedMatches = _unitOfWork.PlayedMatches.ListFinishedPage(
            filter,
            skippedCount,
            PageSize);
        IEnumerable<PlayedMatchEntry> entries = playedMatches
            .Select(playedMatch => ToEntry(playedMatch, gameModes));
        int pageCount = CountPages(finishedCount);
        return new PlayedMatchPage([.. entries], selection.PageIndex, pageCount);
    }

    private static PlayedMatchEntry ToEntry(PlayedMatch playedMatch, IReadOnlyList<GameMode> gameModes)
    {
        GameMode gameMode = gameModes.First(candidate => candidate.GameModeId == playedMatch.Match.GameModeId);
        return new PlayedMatchEntry(playedMatch, gameMode.Code);
    }

    private static int CountPages(int finishedCount)
    {
        int neededPageCount = (finishedCount + PageRoundingOffset) / PageSize;
        return Math.Max(neededPageCount, MinimumPageCount);
    }
}
