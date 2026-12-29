using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Games;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps supported-game reference data and its stable unique key to the relational model.
/// </summary>
internal sealed class GameConfiguration : IEntityTypeConfiguration<Game> {
    public void Configure(EntityTypeBuilder<Game> builder) {
        builder.ToTable("Games", table => {
            table.HasCheckConstraint("CK_Games_Key", $"length(trim(\"Key\")) BETWEEN 1 AND {Game.MaximumKeyLength} AND \"Key\" = trim(\"Key\")");
            table.HasCheckConstraint("CK_Games_Name", $"length(trim(\"Name\")) BETWEEN 1 AND {EntityName.MaximumLength} AND \"Name\" COLLATE BINARY = trim(\"Name\")");
            table.HasCheckConstraint("CK_Games_BadgeText", "length(trim(\"BadgeText\")) > 0 AND \"BadgeText\" = trim(\"BadgeText\")");
            table.HasCheckConstraint("CK_Games_PlayerLimits", "\"MinPlayers\" >= 1 AND \"MaxPlayers\" >= \"MinPlayers\"");
        });
        builder.HasKey(game => game.Id);
        builder.Property(game => game.Key).HasMaxLength(Game.MaximumKeyLength).IsRequired();
        builder.HasIndex(game => game.Key).IsUnique();
        builder.Property(game => game.Name).HasMaxLength(EntityName.MaximumLength).IsRequired();
        builder.Property(game => game.BadgeText).IsRequired();
        builder.Property(game => game.MinPlayers).IsRequired();
        builder.Property(game => game.MaxPlayers).IsRequired();
        builder.Property(game => game.Key).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
    }
}
