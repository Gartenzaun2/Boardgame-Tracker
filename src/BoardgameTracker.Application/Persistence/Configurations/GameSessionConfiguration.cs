using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Persistence.Configurations;

/// <summary>
/// Maps the GameSession aggregate root, lifecycle fields and owned player relationship to the relational model.
/// </summary>
internal sealed class GameSessionConfiguration : IEntityTypeConfiguration<GameSession>
{
    public void Configure(EntityTypeBuilder<GameSession> builder)
    {
        builder.ToTable("GameSessions");
        builder.HasKey(x => x.Id);
        builder.Navigation(x => x.Group).AutoInclude();
        builder.Navigation(x => x.Game).AutoInclude();
        builder.Property(x => x.Status).HasConversion<int>().IsRequired();
        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.ModifiedAt).IsRequired();
        builder.Property(x => x.AdministrationDuration).HasConversion<long>();
        builder.Property(x => x.PausedDuration).HasConversion<long>().HasDefaultValue(TimeSpan.Zero);

        builder.Navigation(x => x.Players)
            .AutoInclude();

        builder.HasOne(x => x.Game)
            .WithMany()
            .HasForeignKey(x => x.GameId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
