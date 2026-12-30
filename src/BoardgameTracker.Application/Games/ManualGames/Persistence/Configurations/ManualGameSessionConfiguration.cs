using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Games.ManualGames.Persistence.Configurations;

internal sealed class ManualGameSessionConfiguration : IEntityTypeConfiguration<ManualGameSession> {
    public void Configure(EntityTypeBuilder<ManualGameSession> builder) {
        builder.ToTable("ManualGameSessions");
        builder.HasKey(session => session.GameSessionId);
        builder.HasOne(gameSession => gameSession.Session).WithOne().HasForeignKey<ManualGameSession>(session => session.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.ComplexProperty(session => session.ScoringRulesSnapshot, snapshot => {
            snapshot.IsRequired();
        });
    }
}
