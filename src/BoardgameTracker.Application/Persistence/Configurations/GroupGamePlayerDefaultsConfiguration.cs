using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

internal sealed class GroupGamePlayerDefaultsConfiguration : IEntityTypeConfiguration<GroupGamePlayerDefaults> {
    public void Configure(EntityTypeBuilder<GroupGamePlayerDefaults> builder) {
        builder.ToTable("GroupGamePlayerDefaults", table => {
            table.HasCheckConstraint("CK_GroupGamePlayerDefaults_Color", "Color BETWEEN 1 AND 12");
            table.HasCheckConstraint("CK_GroupGamePlayerDefaults_Order", "\"Order\" > 0");
            table.HasCheckConstraint("CK_GroupGamePlayerDefaults_Value", "\"Order\" IS NOT NULL OR Color IS NOT NULL");
        });
        builder.HasKey(row => new { row.GroupId, row.GameId, row.PlayerId });
        builder.HasOne<GroupPlayer>().WithMany().HasForeignKey(row => new { row.GroupId, row.PlayerId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<GroupGame>().WithMany().HasForeignKey(row => new { row.GroupId, row.GameId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(row => new { row.GroupId, row.GameId, row.Color }).IsUnique();
        builder.HasIndex(row => new { row.GroupId, row.GameId, row.Order }).IsUnique();
    }
}
