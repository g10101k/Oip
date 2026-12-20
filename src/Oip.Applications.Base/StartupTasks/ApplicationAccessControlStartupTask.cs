using Microsoft.EntityFrameworkCore;
using Oip.Applications.Base.Data.Contexts;
using Oip.Base.Runtime;
using Oip.Base.Security.Objects;

namespace Oip.Applications.Base.StartupTasks;

/// <summary>
/// Registers pre-ACL applications after the object types and before self-registration.
/// </summary>
public sealed class ApplicationAccessControlStartupTask(
    ApplicationRegistryDbContext context,
    ObjectAccessService<ApplicationRegistryDbContext> access) : IStartupTask
{
    public int Order => 5;

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var items = await context.ApplicationRegistryItems.Where(item => item.AclSetId == 0)
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            var obj = new ObjectRef(ApplicationRegistryDbContext.ApplicationObjectType, item.ApplicationRegistryItemId);
            item.AclSetId = await access.RegisterAsync(obj, null, null, cancellationToken);
        }

        if (items.Count > 0)
            await context.SaveChangesAsync(cancellationToken);
    }
}
