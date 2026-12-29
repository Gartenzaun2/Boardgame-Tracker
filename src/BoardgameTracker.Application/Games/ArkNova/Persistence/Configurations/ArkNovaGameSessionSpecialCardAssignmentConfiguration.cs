using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ArkNova.Persistence.Configurations;

internal sealed class ArkNovaGameSessionSpecialCardAssignmentConfiguration
    : IEntityTypeConfiguration<ArkNovaGameSessionSpecialCardAssignment> {
    public void Configure(EntityTypeBuilder<ArkNovaGameSessionSpecialCardAssignment> builder) {
        builder.ToTable("ArkNovaGameSessionSpecialCardAssignments");
        builder.HasKey(assignment => new { assignment.GameSessionId, assignment.PlayerId, assignment.SpecialCardId });
        builder.HasOne<ArkNovaSpecialCard>().WithMany().HasForeignKey(assignment => assignment.SpecialCardId)
            .IsRequired().OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GameSessionPlayer>()
            .WithMany()
            .HasForeignKey(assignment => new { assignment.GameSessionId, assignment.PlayerId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
