using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps the fixed-membership group aggregate and its backing player collection to the relational model.
/// </summary>
internal sealed class GroupConfiguration : IEntityTypeConfiguration<Group> {
    public void Configure(EntityTypeBuilder<Group> builder) {
        builder.ToTable("Groups");

        builder.HasKey(group => group.Id);
        // SQLite uses the same case-insensitive name comparison for uniqueness as the application.
        builder.Property(entity => entity.Name).HasMaxLength(EntityName.MaximumLength).UseCollation("BGT_NAME");
        builder.HasIndex(entity => entity.Name).IsUnique();
    }
}
