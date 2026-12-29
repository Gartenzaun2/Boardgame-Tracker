using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps group membership, default ordering and uniqueness constraints to the relational model.
/// </summary>
internal sealed class GroupPlayerConfiguration : IEntityTypeConfiguration<GroupPlayer> {
    public void Configure(EntityTypeBuilder<GroupPlayer> builder) {
        builder.ToTable(
            "GroupPlayers",
            table => table.HasCheckConstraint(
                "CK_GroupPlayers_DefaultOrder_Positive",
                "DefaultOrder > 0"));

        builder.HasKey(groupPlayer => new { groupPlayer.GroupId, groupPlayer.PlayerId });
        builder.Navigation(groupPlayer => groupPlayer.Player).AutoInclude();
        builder.Property(groupPlayer => groupPlayer.DefaultOrder).IsRequired();

        builder.HasOne<Group>()
            .WithMany(group => group.Players)
            .HasForeignKey(groupPlayer => groupPlayer.GroupId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(groupPlayer => groupPlayer.Player)
            .WithMany()
            .HasForeignKey(groupPlayer => groupPlayer.PlayerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(groupPlayer => new { groupPlayer.GroupId, groupPlayer.DefaultOrder }).IsUnique();
    }
}
