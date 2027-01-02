using System;
using Bastion.Client.Screens.Matches.Scene;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Microsoft.Xna.Framework;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches.Scene;

public sealed class TestPawnGlide
{
    private const PawnSymbol OwnSymbol = PawnSymbol.Blue;
    private const PawnSymbol RivalSymbol = PawnSymbol.Red;

    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _half = PawnGlide.Duration / 2;
    private static readonly Vector3 _origin = Vector3.Zero;
    private static readonly Vector3 _destination = new(2f, 0f, 0f);
    private static readonly Vector3 _middle = new(1f, 0f, 0f);

    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly PawnGlide _pawnGlide;

    public TestPawnGlide()
    {
        _pawnGlide = new PawnGlide(_timeProvider);
    }

    [Fact]
    public void Locate_NewPawn_StandsOnItsSquare()
    {
        Assert.Equal(_destination, _pawnGlide.Locate(OwnSymbol, _destination));
    }

    [Fact]
    public void Locate_SquareJustChanged_StaysAtTheOrigin()
    {
        _pawnGlide.Locate(OwnSymbol, _origin);
        _timeProvider.Advance(PawnGlide.Duration);

        Assert.Equal(_origin, _pawnGlide.Locate(OwnSymbol, _destination));
    }

    [Fact]
    public void Locate_HalfOfTheGlide_IsInTheMiddle()
    {
        StartGlide();

        _timeProvider.Advance(_half);

        Assert.Equal(_middle, _pawnGlide.Locate(OwnSymbol, _destination));
    }

    [Fact]
    public void Locate_AfterTheGlide_StandsOnItsSquare()
    {
        StartGlide();

        _timeProvider.Advance(PawnGlide.Duration * 2);

        Assert.Equal(_destination, _pawnGlide.Locate(OwnSymbol, _destination));
    }

    [Fact]
    public void Locate_SquareChangesDuringTheGlide_ContinuesFromWhereItWas()
    {
        StartGlide();
        _timeProvider.Advance(_half);

        Assert.Equal(_middle, _pawnGlide.Locate(OwnSymbol, _origin));
    }

    [Fact]
    public void Locate_AnotherPawn_StandsOnItsSquare()
    {
        StartGlide();

        Assert.Equal(_middle, _pawnGlide.Locate(RivalSymbol, _middle));
    }

    [Fact]
    public void Reset_NewMatch_StandsOnItsSquare()
    {
        StartGlide();
        _pawnGlide.Reset();

        Assert.Equal(_middle, _pawnGlide.Locate(OwnSymbol, _middle));
    }

    private void StartGlide()
    {
        _pawnGlide.Locate(OwnSymbol, _origin);
        _pawnGlide.Locate(OwnSymbol, _destination);
    }
}
