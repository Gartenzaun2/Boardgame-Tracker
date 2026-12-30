using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps persisted game session participants, ordering constraints and player references to the relational model.
/// </summary>
internal sealed class GameSessionPlayerConfiguration : IEntityTypeConfiguration<GameSessionPlayer> {
    public void Configure(EntityTypeBuilder<GameSessionPlayer> builder) {
        builder.ToTable(
            "GameSessionPlayers",
            table => {
                table.HasCheckConstraint("CK_GameSessionPlayers_Color", "Color BETWEEN 1 AND 12");
                table.HasCheckConstraint("CK_GameSessionPlayers_Order_Positive", "\"Order\" IS NULL OR \"Order\" > 0");
                table.HasCheckConstraint("CK_GameSessionPlayers_Placement_Positive", "Placement IS NULL OR Placement > 0");
            });

        builder.HasKey(gameSessionPlayer => new { gameSessionPlayer.GameSessionId, gameSessionPlayer.PlayerId });
        builder.Navigation(gameSessionPlayer => gameSessionPlayer.Player).AutoInclude();
        builder.Property(gameSessionPlayer => gameSessionPlayer.Order).IsRequired(false);

        builder.HasOne<GameSession>()
            .WithMany(gameSession => gameSession.Players)
            .HasForeignKey(gameSessionPlayer => gameSessionPlayer.GameSessionId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(gameSessionPlayer => gameSessionPlayer.Player)
            .WithMany()
            .HasForeignKey(gameSessionPlayer => gameSessionPlayer.PlayerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(sessionPlayer => new { sessionPlayer.GameSessionId, sessionPlayer.Color }).IsUnique();
        builder.HasIndex(gameSessionPlayer => new { gameSessionPlayer.GameSessionId, gameSessionPlayer.Order }).IsUnique();
    }
}
