using System;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Chat;
using Bastion.Domain.Friends;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Moderation;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;
using Bastion.Domain.Sessions;
using Bastion.Domain.Statistics;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence;

public sealed class BastionDbContext : DbContext
{
    public BastionDbContext(DbContextOptions<BastionDbContext> options)
        : base(options)
    {
    }

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<AccessLog> AccessLogs => Set<AccessLog>();

    public DbSet<GameMode> GameModes => Set<GameMode>();

    public DbSet<Match> Matches => Set<Match>();

    public DbSet<Participation> Participations => Set<Participation>();

    public DbSet<ModeStatistic> ModeStatistics => Set<ModeStatistic>();

    public DbSet<Friendship> Friendships => Set<Friendship>();

    public DbSet<FriendRequest> FriendRequests => Set<FriendRequest>();

    public DbSet<Sanction> Sanctions => Set<Sanction>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<ModerationLogEntry> ModerationLogEntries => Set<ModerationLogEntry>();

    public DbSet<BannedWord> BannedWords => Set<BannedWord>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<Room> Rooms => Set<Room>();

    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();

    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();

    public DeletedRowCount RunDeleteProcedure(FormattableString command)
    {
        ArgumentNullException.ThrowIfNull(command);

        IQueryable<DeletedRowCount> results = Database.SqlQuery<DeletedRowCount>(command);
        DeletedRowCount deletedRowCount = results
            .AsEnumerable()
            .Single();
        return deletedRowCount;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BastionDbContext).Assembly);
    }
}
