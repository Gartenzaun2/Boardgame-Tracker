using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoardgameTracker.Application.Games.ArkNova.Persistence.Configurations;

/// <summary>
/// Maps the fixed Ark Nova zoo-plan numbers used for referential integrity.
/// </summary>
internal sealed class ArkNovaZooPlanConfiguration
    : IEntityTypeConfiguration<ArkNovaZooPlan> {
    public void Configure(EntityTypeBuilder<ArkNovaZooPlan> builder) {
        builder.ToTable("ArkNovaZooPlans");
        builder.HasKey(zooPlan => zooPlan.Number);
        builder.Property(zooPlan => zooPlan.Number).ValueGeneratedNever();
    }
}
