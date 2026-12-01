using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>Owner of schema "audit" (creates and migrates audit_entries) and writer of <c>IAuditLog</c> events.</summary>
public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = AuditEntryConfiguration.Schema;

    public DbSet<AuditEntry> Entries => Set<AuditEntry>();

    protected override string Schema => SchemaName;
}
