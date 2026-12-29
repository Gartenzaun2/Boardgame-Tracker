using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps the GameSession aggregate root, lifecycle fields and owned player relationship to the relational model.
/// </summary>
internal sealed class GameSessionConfiguration : IEntityTypeConfiguration<GameSession> {
    public void Configure(EntityTypeBuilder<GameSession> builder) {
        builder.ToTable("GameSessions");
        builder.HasKey(gameSession => gameSession.Id);
        builder.Navigation(gameSession => gameSession.Group).AutoInclude();
        builder.Navigation(gameSession => gameSession.Game).AutoInclude();
        builder.Property(gameSession => gameSession.Status).HasConversion<int>().IsRequired();
        builder.Property(gameSession => gameSession.StartedAt).IsRequired();
        builder.Property(gameSession => gameSession.ModifiedAt).IsRequired();
        builder.Property(gameSession => gameSession.AdministrationDuration).HasConversion<long>();
        builder.Property(gameSession => gameSession.PausedDuration).HasConversion<long>().HasDefaultValue(TimeSpan.Zero);

        builder.Navigation(gameSession => gameSession.Players)
            .AutoInclude();

        builder.HasOne(gameSession => gameSession.Game)
            .WithMany()
            .HasForeignKey(gameSession => gameSession.GameId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(gameSession => gameSession.Group)
            .WithMany()
            .HasForeignKey(gameSession => gameSession.GroupId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
