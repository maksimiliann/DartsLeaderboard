using DartsLeaderboard.Domain.Matches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DartsLeaderboard.Infrastructure.Persistence.Configurations;

public sealed class ThrowDartConfiguration : IEntityTypeConfiguration<ThrowDart>
{
    public void Configure(EntityTypeBuilder<ThrowDart> builder)
    {
        builder.ToTable("throw_darts");
        builder.HasKey(dart => dart.Id);
        builder.Property(dart => dart.Id).HasColumnName("id");
        builder.Property(dart => dart.ThrowId).HasColumnName("throw_id");
        builder.Property(dart => dart.Ordinal).HasColumnName("ordinal");
        builder.Property(dart => dart.Sector).HasColumnName("sector");
        builder.Property(dart => dart.Ring).HasColumnName("ring").HasConversion<int>();

        builder.HasIndex(dart => new { dart.ThrowId, dart.Ordinal })
            .IsUnique()
            .HasDatabaseName("ix_throw_darts_throw_ordinal");
    }
}
