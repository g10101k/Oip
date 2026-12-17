using Microsoft.EntityFrameworkCore;
using Oip.Base.Controllers;
using Oip.Base.Data.Constants;
using Oip.Base.Data.Contexts;
using Oip.Base.Data.Dtos;
using Oip.Base.Data.Entities;

namespace Oip.Test;

public class LinkModuleTests
{
    [Test]
    public async Task Link_CanBeCreatedEditedAndCopiedWithoutAnInternalRoute()
    {
        using var env = new ModuleRepositoryTests.ModuleAclEnvironment();
        var (context, repository) = (env.Context, env.Repository);
        var (folder, module) = await Seed(context);

        await repository.AddModuleInstance(new AddModuleInstanceDto(module.ModuleId, "Docs", null,
            folder.ModuleInstanceId, null, "  https://example.com/docs?q=1#intro  "));
        var link = await context.ModuleInstances.SingleAsync(x => x.ModuleId == module.ModuleId);
        Assert.That(link.Url, Is.EqualTo("https://example.com/docs?q=1#intro"));
        Assert.That(link.Target, Is.EqualTo("_blank"));
        Assert.That(await repository.HasInstanceRight(link.ModuleInstanceId, [SecurityConstants.AdminRole],
            SecurityConstants.Read), Is.True);
        Assert.That(await repository.HasInstanceRight(link.ModuleInstanceId, ["guest"], SecurityConstants.Read), Is.False);
        await repository.UpdateInstanceSecurity(folder.ModuleInstanceId,
            [new ModuleSecurityDto { Role = "reader", Right = SecurityConstants.Read }]);

        await repository.EditModuleInstance(new EditModuleInstanceDto(link.ModuleInstanceId, "Updated", null,
            folder.ModuleInstanceId, ["reader"], module.ModuleId, "https://example.org/updated"));
        var copyId = await repository.CopyModuleInstance(link.ModuleInstanceId);
        var copy = await context.ModuleInstances.SingleAsync(x => x.ModuleInstanceId == copyId);
        Assert.That(copy.Url, Is.EqualTo("https://example.org/updated"));
        Assert.That(copy.Target, Is.EqualTo("_blank"));

        Assert.That((await repository.GetSecurityByInstanceId(copyId)).Any(right =>
            right.Role == "reader" && right.Right == SecurityConstants.Read), Is.True);
        var menu = (await repository.GetModuleForMenuAll(["reader"])).Single();
        Assert.That(menu.Items, Has.Count.EqualTo(2));
        Assert.That(menu.Items.All(x => x.RouterLink == null && x.Target == "_blank"), Is.True);
        Assert.That((await repository.GetModules()).Single(x => x.Key == module.ModuleId).IsLink, Is.True);
        Assert.That(new LinkModuleController(repository).Icon, Is.EqualTo("pi pi-external-link"));
        Assert.ThrowsAsync<InvalidOperationException>(() => repository.SetStartModule("user", link.ModuleInstanceId));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("/relative")]
    [TestCase("javascript:alert(1)")]
    [TestCase("data:text/html,test")]
    [TestCase("file:///tmp/test")]
    [TestCase("ftp://example.com")]
    public async Task Link_RejectsInvalidUrlsOnCreateAndEdit(string url)
    {
        using var env = new ModuleRepositoryTests.ModuleAclEnvironment();
        var (context, repository) = (env.Context, env.Repository);
        var (folder, module) = await Seed(context);

        Assert.ThrowsAsync<InvalidOperationException>(() => repository.AddModuleInstance(
            new AddModuleInstanceDto(module.ModuleId, "Invalid", null, folder.ModuleInstanceId, null, url)));
        Assert.That(await context.ModuleInstances.CountAsync(), Is.EqualTo(1));

        await repository.AddModuleInstance(new AddModuleInstanceDto(module.ModuleId, "Valid", null,
            folder.ModuleInstanceId, null, "https://example.com"));
        var link = await context.ModuleInstances.SingleAsync(x => x.ModuleId == module.ModuleId);
        Assert.ThrowsAsync<InvalidOperationException>(() => repository.EditModuleInstance(
            new EditModuleInstanceDto(link.ModuleInstanceId, "Invalid", null, folder.ModuleInstanceId, null, module.ModuleId, url)));
        Assert.That(link.Url, Is.EqualTo("https://example.com"));
        Assert.That(link.Label, Is.EqualTo("Valid"));
    }

    private static async Task<(ModuleInstanceEntity, ModuleEntity)> Seed(OipModuleContext context)
    {
        var folder = new ModuleInstanceEntity
        {
            Module = new ModuleEntity { Name = ModuleConstants.FolderModuleName }, Label = "Root"
        };
        // Even stale route metadata must not make a link navigate inside the SPA.
        var module = new ModuleEntity { Name = ModuleConstants.LinkModuleName, RouterLink = "/link-module" };
        context.ModuleInstances.Add(folder);
        context.Modules.Add(module);
        await context.SaveChangesAsync();
        return (folder, module);
    }
}
