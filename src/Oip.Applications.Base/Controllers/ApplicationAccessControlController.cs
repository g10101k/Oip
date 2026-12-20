using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oip.Base.Controllers;
using Oip.Base.Data.Constants;
using Oip.Base.Security.Objects;

namespace Oip.Applications.Base.Controllers;

/// <summary>
/// Administrator access to the application registry ACL editor.
/// </summary>
[Authorize(Roles = SecurityConstants.AdminRole)]
[Route("api/applications/access-control")]
[ApiExplorerSettings(IgnoreApi = true)]
public class ApplicationAccessControlController(IObjectAccessService access, ISubjectDirectory subjectDirectory)
    : BaseAccessControlController(access, subjectDirectory);
