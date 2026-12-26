using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps persisted gameSession participants, ordering constraints and player references to the relational model.
/// </summary>
internal sealed class GameSessionPlayerConfiguration : IEntityTypeConfiguration<GameSessionPlayer>
{
    public void Configure(EntityTypeBuilder<GameSessionPlayer> builder)
    {
        builder.ToTable(
            "GameSessionPlayers",
            table =>
            {
                table.HasCheckConstraint("CK_GameSessionPlayers_Order_Positive", "\"Order\" IS NULL OR \"Order\" > 0");
                table.HasCheckConstraint("CK_GameSessionPlayers_Placement_Positive", "Placement IS NULL OR Placement > 0");
            });

        builder.HasKey(x => new { x.GameSessionId, x.PlayerId });
        builder.Navigation(x => x.ColorSnapshot).AutoInclude();
        builder.Navigation(x => x.Player).AutoInclude();
        builder.Property(x => x.Order).IsRequired(false);

        builder.HasOne<GameSession>()
            .WithMany(x => x.Players)
            .HasForeignKey(x => x.GameSessionId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Player)
            .WithMany()
            .HasForeignKey(x => x.PlayerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.GameSessionId, x.Order }).IsUnique();
    }
}
