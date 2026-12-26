using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps reusable player/guest records and activity state to the relational model.
/// </summary>
internal sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.ToTable("Players");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).UseCollation("BGT_NAME");
        builder.HasIndex(x => x.Name).IsUnique();

        builder.Property(x => x.Name)
            .HasMaxLength(EntityName.MaximumLength)
            .IsRequired();

        builder.Property(x => x.IsGuest)
            .IsRequired();

        builder.Property(x => x.IsArchived)
            .IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}
