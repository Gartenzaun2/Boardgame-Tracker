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
        builder.HasKey(tfmSession => tfmSession.GameSessionId);
        builder.Property(tfmSession => tfmSession.PlanId).HasConversion(PlanIdConverter);
        builder.Property(tfmSession => tfmSession.Revision).IsConcurrencyToken();
        builder.HasIndex(tfmSession => tfmSession.PlanId);

        builder.HasOne(tfmSession => tfmSession.GameSession).WithOne().HasForeignKey<TerraformingMarsGameSession>(tfmSession => tfmSession.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(tfmSession => tfmSession.Plan).WithMany().HasForeignKey(tfmSession => tfmSession.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGameSessionPlayer> builder) {
        builder.ToTable("TerraformingMarsGameSessionPlayers");
        builder.HasKey(tfmSessionPlayer => new { tfmSessionPlayer.GameSessionId, tfmSessionPlayer.PlayerId });
        builder.Property(tfmSessionPlayer => tfmSessionPlayer.CorporationId).HasConversion(CorporationIdConverter);
        builder.HasIndex(tfmSessionPlayer => tfmSessionPlayer.CorporationId);

        builder.Navigation(tfmSessionPlayer => tfmSessionPlayer.SessionPlayer).AutoInclude();
        builder.HasOne(tfmSessionPlayer => tfmSessionPlayer.SessionPlayer).WithOne()
            .HasForeignKey<TerraformingMarsGameSessionPlayer>(tfmSessionPlayer => new { tfmSessionPlayer.GameSessionId, tfmSessionPlayer.PlayerId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TerraformingMarsGameSession>().WithMany(tfmSession => tfmSession.Players).HasForeignKey(tfmSessionPlayer => tfmSessionPlayer.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(tfmSessionPlayer => tfmSessionPlayer.Corporation).AutoInclude();
        builder.HasOne(tfmSessionPlayer => tfmSessionPlayer.Corporation).WithMany().HasForeignKey(tfmSessionPlayer => tfmSessionPlayer.CorporationId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TerraformingMarsGeneration> builder) {
        builder.ToTable("TerraformingMarsGenerations", table => table.HasCheckConstraint("CK_Generation", "Number > 0 AND Duration >= 0"));
        builder.HasKey(segment => new { segment.GameSessionId, segment.Number });
        builder.Property(segment => segment.Duration).HasConversion<long>();
        builder.HasOne<TerraformingMarsGameSession>().WithMany(tfmSession => tfmSession.Generations).HasForeignKey(segment => segment.GameSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
