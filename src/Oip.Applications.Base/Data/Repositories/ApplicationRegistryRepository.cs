using Microsoft.EntityFrameworkCore;
using Oip.Applications.Base.Data.Contexts;
using Oip.Applications.Base.Data.Entities;
using Oip.Base.Data.Constants;
using Oip.Base.Data.Repositories;
using Oip.Base.Security.Objects;

namespace Oip.Applications.Base.Data.Repositories;

/// <summary>
/// Repository for application registry items.
/// </summary>
public class ApplicationRegistryRepository(ApplicationRegistryDbContext context,
    ObjectAccessService<ApplicationRegistryDbContext> access)
    : BaseRepository<ApplicationRegistryItemEntity, long>(context)
{
    internal IQueryable<ApplicationRegistryItemEntity> All() => DbSet.AsNoTracking();

    internal IQueryable<ApplicationRegistryItemEntity> Readable(SubjectSet subjects) =>
        access.WhereAccessible(DbSet.AsNoTracking(), SecurityConstants.Read, subjects);

    internal Task<ApplicationRegistryItemEntity?> GetReadableByCodeAsync(string code, SubjectSet subjects,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(code);
        return Readable(subjects).FirstOrDefaultAsync(
            x => (subjects.IsAdmin || x.Enabled) && x.Code.ToLower() == normalizedCode, cancellationToken);
    }

    /// <summary>
    /// Retrieves an application registry item by code.
    /// </summary>
    public Task<ApplicationRegistryItemEntity?> GetByCodeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = NormalizeCode(code);
        return DbSet.FirstOrDefaultAsync(
            x => x.Code.ToLower() == normalizedCode,
            cancellationToken);
    }

    /// <summary>
    /// Deletes an application registry item by code.
    /// </summary>
    public async Task DeleteByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var entity = await GetByCodeAsync(code, cancellationToken);
        if (entity is null)
            return;

        DbSet.Remove(entity);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Saves pending changes.
    /// </summary>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken);
    }

    private static string NormalizeCode(string code)
    {
        return code.Trim().ToLowerInvariant();
    }
}
