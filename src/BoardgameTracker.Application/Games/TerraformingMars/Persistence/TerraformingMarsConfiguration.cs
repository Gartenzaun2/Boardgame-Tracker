using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BoardgameTracker.Application.Games.TerraformingMars.Persistence;

/// <summary>Maps composition children and restricts material deletion independently of session cascades.</summary>
internal sealed class TerraformingMarsConfiguration : IEntityTypeConfiguration<TerraformingMarsGameSession>,
    IEntityTypeConfiguration<TerraformingMarsGameSessionPlayer>, IEntityTypeConfiguration<TerraformingMarsPlan>,
    IEntityTypeConfiguration<TerraformingMarsCorporation>,
    IEntityTypeConfiguration<TerraformingMarsGeneration> {
    // Each PK and its nullable FK share a converter. EF passes null through without constructing
    // a default struct and translates key comparisons using the same TEXT representation.
    private static readonly ValueConverter<TerraformingMarsPlanId, string> PlanIdConverter = new(id => id.Value, value => new(value));
    private static readonly ValueConverter<TerraformingMarsCorporationId, string> CorporationIdConverter = new(id => id.Value, value => new(value));

    public void Configure(EntityTypeBuilder<TerraformingMarsPlan> builder) {
        builder.ToTable("TerraformingMarsPlans");
        builder.HasKey(plan => plan.Id);
        builder.Property(plan => plan.Id).HasConversion(PlanIdConverter).ValueGeneratedNever();
        builder.Property(plan => plan.UserName).HasMaxLength(TerraformingMarsMaterialRules.MaxNameLength);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsCorporation> builder) {
        builder.ToTable("TerraformingMarsCorporations");
        builder.HasKey(corporation => corporation.Id);
        builder.Property(corporation => corporation.Id).HasConversion(CorporationIdConverter).ValueGeneratedNever();
        builder.Property(corporation => corporation.UserName).HasMaxLength(TerraformingMarsMaterialRules.MaxNameLength);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGameSession> builder) {
        builder.ToTable("TerraformingMarsGameSessions");
        builder.HasKey(detail => detail.GameSessionId);
        builder.Property(detail => detail.PlanId).HasConversion(PlanIdConverter);
        builder.Property(detail => detail.Revision).IsConcurrencyToken();
        builder.HasIndex(detail => detail.PlanId);

        builder.HasOne(detail => detail.Session).WithOne().HasForeignKey<TerraformingMarsGameSession>(detail => detail.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(detail => detail.Plan).WithMany().HasForeignKey(detail => detail.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGameSessionPlayer> builder) {
        builder.ToTable("TerraformingMarsGameSessionPlayers");
        builder.HasKey(player => new { player.GameSessionId, player.PlayerId });
        builder.Property(player => player.CorporationId).HasConversion(CorporationIdConverter);
        builder.HasIndex(player => player.CorporationId);

        builder.Navigation(player => player.SessionPlayer).AutoInclude();
        builder.HasOne(player => player.SessionPlayer).WithOne()
            .HasForeignKey<TerraformingMarsGameSessionPlayer>(player => new { player.GameSessionId, player.PlayerId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TerraformingMarsGameSession>().WithMany(detail => detail.Players).HasForeignKey(player => player.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(player => player.Corporation).AutoInclude();
        builder.HasOne(player => player.Corporation).WithMany().HasForeignKey(player => player.CorporationId)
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
