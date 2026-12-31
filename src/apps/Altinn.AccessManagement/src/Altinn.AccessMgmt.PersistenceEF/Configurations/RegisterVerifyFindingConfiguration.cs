using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Altinn.AccessMgmt.PersistenceEF.Configurations;

public class RegisterVerifyFindingConfiguration : IEntityTypeConfiguration<RegisterVerifyFinding>
{
    public void Configure(EntityTypeBuilder<RegisterVerifyFinding> builder)
    {
        builder.ToDefaultTable();

        builder.HasKey(p => p.Id);
        builder.Property(p => p.OrgNo).IsRequired();
        builder.Property(p => p.Type).IsRequired();
        builder.Property(p => p.Key).IsRequired();
        builder.Property(p => p.Details).IsRequired();
        builder.Property(p => p.RegisteredAt).IsRequired();

        builder.HasIndex(p => new { p.EntityId, p.Type, p.Key }).IsUnique();
        builder.HasIndex(p => p.OrgNo);
    }
}
