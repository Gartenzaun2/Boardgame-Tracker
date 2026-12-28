using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Games.TerraformingMars.Persistence;

/// <summary>Maps composition children and restricts material deletion independently of session cascades.</summary>
internal sealed class TerraformingMarsConfiguration : IEntityTypeConfiguration<TerraformingMarsGameSession>,
    IEntityTypeConfiguration<TerraformingMarsGameSessionPlayer>, IEntityTypeConfiguration<TerraformingMarsMaterial>,
    IEntityTypeConfiguration<TerraformingMarsGeneration> {
    public void Configure(EntityTypeBuilder<TerraformingMarsMaterial> builder) {
        builder.ToTable("TerraformingMarsMaterials");
        builder.HasKey(material => new { material.Kind, material.Id });
        builder.Property(material => material.UserName).HasMaxLength(TerraformingMarsMaterial.MaxNameLength);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGameSession> builder) {
        builder.ToTable("TerraformingMarsGameSessions", table => table.HasCheckConstraint("CK_PlanKind", "PlanKind = 0"));
        builder.HasKey(detail => detail.GameSessionId);
        builder.HasOne(detail => detail.Session).WithOne().HasForeignKey<TerraformingMarsGameSession>(detail => detail.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(detail => detail.Plan).WithMany().HasForeignKey(detail => new { detail.PlanKind, detail.PlanId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(detail => detail.Revision).IsConcurrencyToken();
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGameSessionPlayer> builder) {
        builder.ToTable("TerraformingMarsGameSessionPlayers", table => table.HasCheckConstraint("CK_CorporationKind", "CorporationKind = 1"));
        builder.HasKey(player => new { player.GameSessionId, player.PlayerId });
        builder.HasOne<GameSessionPlayer>().WithOne(player => player.TerraformingMars)
            .HasForeignKey<TerraformingMarsGameSessionPlayer>(player => new { player.GameSessionId, player.PlayerId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TerraformingMarsGameSession>().WithMany().HasForeignKey(player => player.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(player => player.Corporation).WithMany().HasForeignKey(player => new { player.CorporationKind, player.CorporationId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGeneration> builder) {
        builder.ToTable("TerraformingMarsGenerations", table => table.HasCheckConstraint("CK_Generation", "Number > 0 AND Duration >= 0"));
        builder.HasKey(segment => new { segment.GameSessionId, segment.Number });
        builder.Property(segment => segment.Duration).HasConversion<long>();
        builder.HasOne<TerraformingMarsGameSession>().WithMany(detail => detail.Generations).HasForeignKey(segment => segment.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
