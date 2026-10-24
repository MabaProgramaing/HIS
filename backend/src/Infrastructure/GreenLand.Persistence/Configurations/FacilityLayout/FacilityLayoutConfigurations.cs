using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.FacilityLayout;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.FacilityLayout;

// The physical building traced from the architect's plans: building, floors, labelled spaces.

public sealed class FacilityBuildingConfiguration : IEntityTypeConfiguration<FacilityBuilding>
{
    public void Configure(EntityTypeBuilder<FacilityBuilding> builder)
    {
        builder.ToTable("Buildings", "facility");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Source).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class FacilityFloorConfiguration : IEntityTypeConfiguration<FacilityFloor>
{
    public void Configure(EntityTypeBuilder<FacilityFloor> builder)
    {
        builder.ToTable("Floors", "facility");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(16);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ElevationM).HasPrecision(8, 2);
        builder.Property(x => x.HeightM).HasPrecision(6, 2);
        builder.Property(x => x.PlanFile).HasMaxLength(200);
        builder.Property(x => x.PlanOriginX).HasPrecision(9, 3);
        builder.Property(x => x.PlanOriginY).HasPrecision(9, 3);
        builder.Property(x => x.PlanWidthM).HasPrecision(9, 3);
        builder.Property(x => x.PlanHeightM).HasPrecision(9, 3);
        builder.Property(x => x.WallsJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<FacilityBuilding>().WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.BuildingId, x.Code }).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class FacilitySpaceConfiguration : IEntityTypeConfiguration<FacilitySpace>
{
    public void Configure(EntityTypeBuilder<FacilitySpace> builder)
    {
        builder.ToTable("Spaces", "facility");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.DrawingNumber).HasMaxLength(16);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.AreaM2).HasPrecision(9, 2);
        builder.Property(x => x.AnchorX).HasPrecision(9, 2);
        builder.Property(x => x.AnchorY).HasPrecision(9, 2);
        builder.Property(x => x.SourceNote).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<FacilityFloor>().WithMany().HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Room>().WithMany().HasForeignKey(x => x.EmrRoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.FloorId, x.Code }).IsUnique();
        builder.HasIndex(x => x.EmrRoomId).IsUnique().HasFilter("\"EmrRoomId\" IS NOT NULL");
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
