using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Games.ManualGames.Persistence.Configurations;

internal sealed class ManualGameConfiguration : IEntityTypeConfiguration<ManualGame> {
    public void Configure(EntityTypeBuilder<ManualGame> builder) {
        builder.ToTable("ManualGames", table => {
            table.HasCheckConstraint("CK_ManualGames_Modes", "ResultMode IN (0, 1, 2, 3) AND PointsMode IN (0, 1, 2) AND PointsResultMode IN (0, 1, 2)");
            table.HasCheckConstraint("CK_ManualGames_Shared", "PointsMode <> 2 OR ResultMode = 1");
            table.HasCheckConstraint("CK_ManualGames_NegativePoints", "NOT AllowNegativePoints OR PointsMode <> 0");
            table.HasCheckConstraint("CK_ManualGames_Ties", "NOT AllowTies OR ResultMode IN (2, 3)");
            table.HasCheckConstraint("CK_ManualGames_Automatic", "PointsResultMode = 0 OR (PointsMode = 1 AND ResultMode IN (2, 3))");
        });
        builder.Ignore(game => game.AllowedColors);
        builder.Property(game => game.AllowedColorMask).HasDefaultValue(4095);
        builder.HasKey(game => game.GameId);
        builder.Navigation(manualGame => manualGame.Game).AutoInclude();
        builder.HasOne(manualGame => manualGame.Game).WithOne().HasForeignKey<ManualGame>(game => game.GameId).OnDelete(DeleteBehavior.Cascade);
    }
}

// The manual module owns its name uniqueness rule; integrated names may coincide.
internal sealed class ManualGameNameConfiguration : IEntityTypeConfiguration<Game> {
    public void Configure(EntityTypeBuilder<Game> builder) {
        builder.Property(game => game.Name).UseCollation("BGT_NAME");
        builder.HasIndex(game => game.Name).HasDatabaseName("IX_Games_ManualName").IsUnique()
            .HasFilter("\"Key\" LIKE 'manual:%'");
    }
}
