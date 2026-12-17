using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oip.Base.Data.Repositories;

namespace Oip.Base.Controllers;

/// <summary>
/// Declares the menu module that opens an external link in a new tab.
/// Its URL is configured through the menu item editor.
/// </summary>
[ApiController]
[Authorize, Route("api/link-module")]
[ApiExplorerSettings(GroupName = "base")]
public class LinkModuleController(ModuleRepository moduleRepository)
    : BaseModuleController<LinkModuleSettings>(moduleRepository)
{
    /// <inheritdoc />
    public override string? Icon => "pi pi-external-link";
}

/// <summary>
/// Link modules use the menu instance URL instead of module content settings.
/// </summary>
public class LinkModuleSettings;
