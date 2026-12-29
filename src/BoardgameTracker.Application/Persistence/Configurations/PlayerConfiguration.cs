using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps reusable player/guest records and activity state to the relational model.
/// </summary>
internal sealed class PlayerConfiguration : IEntityTypeConfiguration<Player> {
    public void Configure(EntityTypeBuilder<Player> builder) {
        builder.ToTable("Players");

        builder.HasKey(player => player.Id);
        // SQLite uses the same case-insensitive name comparison for uniqueness as the application.
        builder.Property(entity => entity.Name).HasMaxLength(EntityName.MaximumLength).UseCollation("BGT_NAME");
        builder.HasIndex(entity => entity.Name).IsUnique();
    }
}
