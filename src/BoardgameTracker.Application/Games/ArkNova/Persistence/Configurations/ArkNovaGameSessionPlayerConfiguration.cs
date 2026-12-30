using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ArkNova.Persistence.Configurations;

/// <summary>
/// Maps the Ark Nova per-GameSession zoo-plan and score snapshot to the relational model.
/// </summary>
internal sealed class ArkNovaGameSessionPlayerConfiguration : IEntityTypeConfiguration<ArkNovaGameSessionPlayer> {
    public void Configure(EntityTypeBuilder<ArkNovaGameSessionPlayer> builder) {
        builder.ToTable(
            "ArkNovaGameSessionPlayers",
            table => {
                table.HasCheckConstraint(
                    "CK_ArkNovaGameSessionPlayers_SelectedZooPlan_Range",
                    "SelectedZooPlanNumber >= 1 AND SelectedZooPlanNumber <= 17");
                table.HasCheckConstraint(
                    "CK_ArkNovaGameSessionPlayers_Attractiveness_Range",
                    "Attractiveness IS NULL OR (Attractiveness >= 0 AND Attractiveness <= 113)");
                table.HasCheckConstraint(
                    "CK_ArkNovaGameSessionPlayers_Conservation_Range",
                    "Conservation IS NULL OR (Conservation >= 0 AND Conservation <= 41)");
                table.HasCheckConstraint(
                    "CK_ArkNovaGameSessionPlayers_Reputation_Range",
                    "Reputation IS NULL OR (Reputation >= 1 AND Reputation <= 15)");
            });

        builder.HasKey(anSessionPlayer => new { anSessionPlayer.GameSessionId, anSessionPlayer.PlayerId });
        builder.Property(anSessionPlayer => anSessionPlayer.SelectedZooPlanNumber).IsRequired();

        builder.Navigation(anSessionPlayer => anSessionPlayer.SessionPlayer).AutoInclude();
        builder.HasOne(anSessionPlayer => anSessionPlayer.SessionPlayer).WithOne()
            .HasForeignKey<ArkNovaGameSessionPlayer>(anSessionPlayer => new { anSessionPlayer.GameSessionId, anSessionPlayer.PlayerId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ArkNovaZooPlan>()
            .WithMany()
            .HasForeignKey(anSessionPlayer => anSessionPlayer.SelectedZooPlanNumber)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
