using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Oip.Applications.Base.Data.Entities;
using Oip.Applications.Base.Data.EntityConfigurations;
using Oip.Base.Data.Constants;
using Oip.Base.Data.Contexts;
using Oip.Base.Data.Extensions;
using Oip.Base.Security.Objects;
using Oip.Base.Security.Objects.Data;

namespace Oip.Applications.Base.Data.Contexts;

/// <summary>
/// Database context for the application registry.
/// </summary>
public class ApplicationRegistryDbContext : DbContext, IAccessControlDbContext
{
    private readonly bool _designTime;

    public const string ApplicationObjectType = "oip.application";

    public DbSet<AclSetEntity> AclSets => Set<AclSetEntity>();
    public DbSet<AclSetEntryEntity> AclSetEntries => Set<AclSetEntryEntity>();
    public DbSet<AclSetEntryRightEntity> AclSetEntryRights => Set<AclSetEntryRightEntity>();
    public DbSet<AccessObjectEntity> AccessObjects => Set<AccessObjectEntity>();
    public DbSet<AccessObjectTypeEntity> AccessObjectTypes => Set<AccessObjectTypeEntity>();
    public DbSet<AccessRightEntity> AccessRights => Set<AccessRightEntity>();
    public DbSet<AccessObjectTypeRightEntity> AccessObjectTypeRights => Set<AccessObjectTypeRightEntity>();

    public static void ConfigureAccessControl(AccessControlOptions<ApplicationRegistryDbContext> options) =>
        options.Object<ApplicationRegistryItemEntity>(ApplicationObjectType, item => item
            .Id(e => e.ApplicationRegistryItemId)
            .AssignableRights(SecurityConstants.Read));

    /// <summary>
    /// Schema name for application registry entities.
    /// </summary>
    public const string SchemaName = "applications";

    /// <summary>
    /// Table name for tracking Entity Framework Core migrations.
    /// </summary>
    public const string MigrationHistoryTableName = "__EFMigrationHistory";

    /// <summary>
    /// Application registry items.
    /// </summary>
    public DbSet<ApplicationRegistryItemEntity> ApplicationRegistryItems => Set<ApplicationRegistryItemEntity>();

    public ApplicationRegistryDbContext(DbContextOptions<ApplicationRegistryDbContext> options, bool designTime = false) : base(options)
    {
        _designTime = designTime;
    }
    
    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .ReplaceService<IMigrationsAssembly,
                BaseContextMigrationAssembly<ApplicationRegistryDbContextSqlServer,
                    ApplicationRegistryDbContextPostgres>>();

        if (!optionsBuilder.IsConfigured)
            throw new InvalidOperationException("OnConfiguring error");
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ApplicationRegistryItemEntityConfiguration(Database));
        modelBuilder.ApplyOipAccessControl(Database, SchemaName);
        modelBuilder.ApplyXmlDocumentation(_designTime);
    }
}

/// <summary>
/// SQL Server application registry database context.
/// </summary>
public class ApplicationRegistryDbContextSqlServer(
    DbContextOptions<ApplicationRegistryDbContext> options,
    bool designTime = true)
    : ApplicationRegistryDbContext(options, designTime);

/// <summary>
/// PostgreSQL application registry database context.
/// </summary>
public class ApplicationRegistryDbContextPostgres(
    DbContextOptions<ApplicationRegistryDbContext> options,
    bool designTime = true)
    : ApplicationRegistryDbContext(options, designTime);