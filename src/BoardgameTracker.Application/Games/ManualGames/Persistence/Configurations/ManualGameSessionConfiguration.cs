using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Games.ManualGames.Persistence.Configurations;

internal sealed class ManualGameSessionConfiguration : IEntityTypeConfiguration<ManualGameSession> {
    public void Configure(EntityTypeBuilder<ManualGameSession> builder) {
        builder.ToTable("ManualGameSessions");
        builder.HasKey(manualSession => manualSession.GameSessionId);
        builder.HasOne(manualSession => manualSession.GameSession).WithOne().HasForeignKey<ManualGameSession>(manualSession => manualSession.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.ComplexProperty(manualSession => manualSession.ScoringRulesSnapshot, snapshot => {
            snapshot.IsRequired();
        });
    }
}
