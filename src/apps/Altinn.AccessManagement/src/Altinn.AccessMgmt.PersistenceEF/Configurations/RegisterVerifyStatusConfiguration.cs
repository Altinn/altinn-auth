using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Altinn.AccessMgmt.PersistenceEF.Configurations;

public class RegisterVerifyStatusConfiguration : IEntityTypeConfiguration<RegisterVerifyStatus>
{
    public void Configure(EntityTypeBuilder<RegisterVerifyStatus> builder)
    {
        builder.ToDefaultTable();

        builder.HasKey(p => p.EntityId);
        builder.Property(p => p.OrgNo).IsRequired();
        builder.Property(p => p.CheckedAt).IsRequired();
        builder.Property(p => p.ManuallyVerified).HasDefaultValue(false);

        builder.HasIndex(p => p.OrgNo);
    }
}
