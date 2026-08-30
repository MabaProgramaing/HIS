using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ProcedureTemplateConfiguration : IEntityTypeConfiguration<ProcedureTemplate>
{
    public void Configure(EntityTypeBuilder<ProcedureTemplate> builder)
    {
        builder.ToTable("ProcedureTemplates", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.ProcedureCode).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(256).IsRequired();
        builder.Property(t => t.ArabicName).HasMaxLength(256);
        builder.Property(t => t.IsActive).IsRequired();
        builder.Property(t => t.Notes).HasMaxLength(1024);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.DepartmentWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(t => t.Versions)
            .WithOne()
            .HasForeignKey(v => v.ProcedureTemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Versions)
            .HasField("_versions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // One template per procedure code per department: two would make "the protocol for this
        // procedure here" ambiguous.
        builder.HasIndex(t => new { t.ProcedureCode, t.DepartmentWarehouseId }).IsUnique();
        builder.HasIndex(t => t.IsActive);
    }
}

public sealed class ProcedureTemplateVersionConfiguration : IEntityTypeConfiguration<ProcedureTemplateVersion>
{
    public void Configure(EntityTypeBuilder<ProcedureTemplateVersion> builder)
    {
        builder.ToTable("ProcedureTemplateVersions", "inventory");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.ProcedureTemplateId).IsRequired();
        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.EffectiveDate).IsRequired();
        builder.Property(v => v.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(v => v.ChangeSummary).HasMaxLength(1024);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasMany(v => v.Lines)
            .WithOne()
            .HasForeignKey(l => l.ProcedureTemplateVersionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(v => v.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(v => new { v.ProcedureTemplateId, v.VersionNumber }).IsUnique();
    }
}

public sealed class ProcedureBomLineConfiguration : IEntityTypeConfiguration<ProcedureBomLine>
{
    public void Configure(EntityTypeBuilder<ProcedureBomLine> builder)
    {
        builder.ToTable("ProcedureBomLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ProcedureTemplateVersionId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.StandardQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UomId).IsRequired();
        builder.Property(l => l.IsMandatory).IsRequired();
        builder.Property(l => l.SubstitutePolicy).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(l => l.MinimumQuantity).HasPrecision(18, 4);
        builder.Property(l => l.MaximumQuantity).HasPrecision(18, 4);
        builder.Property(l => l.Note).HasMaxLength(512);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(l => l.UomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LogicalKit>().WithMany().HasForeignKey(l => l.LogicalKitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.ProcedureTemplateVersionId);
    }
}

public sealed class LogicalKitConfiguration : IEntityTypeConfiguration<LogicalKit>
{
    public void Configure(EntityTypeBuilder<LogicalKit> builder)
    {
        builder.ToTable("LogicalKits", "inventory");

        builder.HasKey(k => k.Id);

        builder.Property(k => k.Code).HasMaxLength(32).IsRequired();
        builder.Property(k => k.Name).HasMaxLength(256).IsRequired();
        builder.Property(k => k.ArabicName).HasMaxLength(256);
        builder.Property(k => k.IsActive).IsRequired();
        builder.Property(k => k.Notes).HasMaxLength(1024);

        builder.Property(k => k.CreatedAt).IsRequired();
        builder.Property(k => k.RowVersion).IsConcurrencyToken();

        builder.HasMany(k => k.Components)
            .WithOne()
            .HasForeignKey(c => c.LogicalKitId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(k => k.Components)
            .HasField("_components")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(k => k.Code).IsUnique();
    }
}

public sealed class KitComponentConfiguration : IEntityTypeConfiguration<KitComponent>
{
    public void Configure(EntityTypeBuilder<KitComponent> builder)
    {
        builder.ToTable("KitComponents", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.LogicalKitId).IsRequired();
        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.UomId).IsRequired();
        builder.Property(c => c.IsMandatory).IsRequired();
        builder.Property(c => c.Note).HasMaxLength(512);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(c => c.UomId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.LogicalKitId);
    }
}
