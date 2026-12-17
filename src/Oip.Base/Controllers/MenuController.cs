using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Oip.Base.Data.Constants;
using Oip.Base.Data.Dtos;
using Oip.Base.Data.Repositories;
using Oip.Base.Exceptions;
using Oip.Base.Data.Contexts;
using Oip.Base.Security.Objects;
using Oip.Base.Services;

namespace Oip.Base.Controllers;

/// <summary>
/// API controller for retrieving and managing application menus.
/// </summary>
[ApiController]
[Route("api/menu")]
[ApiExplorerSettings(GroupName = "base")]
public class MenuController(
    ModuleRepository moduleRepository,
    ClaimService claimService,
    ObjectAccessService<OipModuleContext> access) : ControllerBase
{
    /// <summary>
    /// Retrieves the menu available to the current authenticated user.
    /// </summary>
    /// <returns>A list of <see cref="ModuleInstanceDto"/> objects available to the user.</returns>
    [Authorize, HttpGet("get")]
    public async Task<IEnumerable<ModuleInstanceDto>> Get()
    {
        var menu = await moduleRepository.GetModuleForMenuAll(claimService.GetUserRoles(),
            claimService.GetUserSubject());
        return menu;
    }

    /// <summary>
    /// Sets the module instance the current user opens by default.
    /// </summary>
    /// <param name="id">The ID of the module instance.</param>
    [Authorize, HttpPost("set-start-module/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStartModule(int id)
    {
        var userSubject = claimService.GetUserSubject();
        if (string.IsNullOrWhiteSpace(userSubject))
        {
            return Unauthorized(new ApiExceptionResponse("Unauthorized", "Current user subject is not available.",
                StatusCodes.Status401Unauthorized));
        }

        // A module instance the user cannot read must never become their landing page.
        if (!await access.HasRightAsync(ModuleAccessControl.Instance(id), SecurityConstants.Read,
                ModuleAccessControl.SubjectsOf(User)))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiExceptionResponse("Forbidden", "Read right on the module instance is required.",
                    StatusCodes.Status403Forbidden));
        }

        try
        {
            await moduleRepository.SetStartModule(userSubject, id);
        }
        catch (KeyNotFoundException e)
        {
            return NotFound(new ApiExceptionResponse("Module instance not found", e.Message,
                StatusCodes.Status404NotFound));
        }
        catch (InvalidOperationException e)
        {
            return BadRequest(new ApiExceptionResponse("Invalid start module", e.Message,
                StatusCodes.Status400BadRequest));
        }

        return Ok();
    }

    /// <summary>
    /// Clears the start module instance of the current user.
    /// </summary>
    [Authorize, HttpDelete("delete-start-module")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteStartModule()
    {
        var userSubject = claimService.GetUserSubject();
        if (string.IsNullOrWhiteSpace(userSubject))
        {
            return Unauthorized(new ApiExceptionResponse("Unauthorized", "Current user subject is not available.",
                StatusCodes.Status401Unauthorized));
        }

        await moduleRepository.DeleteStartModule(userSubject);
        return Ok();
    }

    /// <summary>
    /// Retrieves the rights the current user has on the specified module instance.
    /// </summary>
    /// <param name="id">The ID of the module instance.</param>
    /// <returns>A list of right codes, see <see cref="SecurityConstants"/>.</returns>
    [Authorize, HttpGet("get-module-instance-rights")]
    [ProducesResponseType<List<string>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<List<string>> GetModuleInstanceRights(int id)
    {
        return (await access.GetEffectiveRightsAsync(ModuleAccessControl.Instance(id),
            ModuleAccessControl.SubjectsOf(User))).ToList();
    }

    /// <summary>
    /// Retrieves the admin-specific menu.
    /// </summary>
    /// <returns>A list of <see cref="ModuleInstanceDto"/> objects representing the admin menu.</returns>
    [HttpGet("get-admin-menu")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    public async Task<IEnumerable<ModuleInstanceDto>> GetAdminMenu()
    {
        return await moduleRepository.GetAdminMenu();
    }

    /// <summary>
    /// Retrieves all available modules in the system.
    /// </summary>
    /// <returns>A list of <see cref="ModuleKeyValueDto"/> representing available modules.</returns>
    [HttpGet("get-modules")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    public async Task<IEnumerable<ModuleKeyValueDto>> GetModules()
    {
        return await moduleRepository.GetModules();
    }

    /// <summary>
    /// Adds a new module instance to the system.
    /// </summary>
    /// <param name="addModuleInstanceDto">The data transfer object containing information about the new module instance.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [HttpPost("add-module-instance")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> AddModuleInstance(AddModuleInstanceDto addModuleInstanceDto)
    {
        if (addModuleInstanceDto.ModuleId <= 0)
        {
            throw new ApiException("Invalid menu item", "Menu item type is required.",
                StatusCodes.Status400BadRequest);
        }

        try
        {
            await moduleRepository.AddModuleInstance(addModuleInstanceDto);
        }
        catch (KeyNotFoundException e)
        {
            return NotFound(new ApiExceptionResponse("Not found", e.Message, StatusCodes.Status404NotFound));
        }
        catch (InvalidOperationException e)
        {
            return BadRequest(new ApiExceptionResponse("Invalid menu item", e.Message,
                StatusCodes.Status400BadRequest));
        }

        return Ok();
    }

    /// <summary>
    /// Edits an existing module instance.
    /// </summary>
    /// <param name="editModel">The data transfer object containing the updated module instance information.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [HttpPost("edit-module-instance")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status404NotFound)]
    public async Task EditModuleInstance(EditModuleInstanceDto editModel)
    {
        try
        {
            await moduleRepository.EditModuleInstance(editModel);
        }
        catch (KeyNotFoundException e)
        {
            throw new ApiException("Not found", e.Message, StatusCodes.Status404NotFound);
        }
        catch (InvalidOperationException e)
        {
            throw new ApiException("Invalid menu item", e.Message, StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Deletes a module instance by its identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the module instance to delete.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [HttpDelete("delete-module-instance")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status500InternalServerError)]
    public async Task DeleteModuleInstance(int id)
    {
        await moduleRepository.DeleteModuleInstance(id);
    }

    /// <summary>
    /// Copies a leaf module instance together with its settings and security rules.
    /// </summary>
    /// <param name="id">The identifier of the module instance to copy.</param>
    /// <returns>The identifier of the created module instance.</returns>
    [HttpPost("copy-module-instance/{id:int}")]
    [Authorize(Roles = SecurityConstants.AdminRole)]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CopyModuleInstance(int id)
    {
        try
        {
            return Ok(await moduleRepository.CopyModuleInstance(id));
        }
        catch (KeyNotFoundException e)
        {
            return NotFound(new ApiExceptionResponse("Module instance not found", e.Message,
                StatusCodes.Status404NotFound));
        }
        catch (InvalidOperationException e)
        {
            return BadRequest(new ApiExceptionResponse("Module instance cannot be copied", e.Message,
                StatusCodes.Status400BadRequest));
        }
    }

    /// <summary>
    /// Swaps the order positions of two modules in the menu structure.
    /// </summary>
    /// <param name="firstModuleId">The identifier of the first module to swap.</param>
    /// <param name="secondModuleId">The identifier of the second module to swap with.</param>
    /// <returns>A task that represents the asynchronous swap operation.</returns>
    [Authorize(Roles = SecurityConstants.AdminRole), HttpPost("change-order")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiExceptionResponse>(StatusCodes.Status500InternalServerError)]
    public async Task ChangeModuleOrder(int firstModuleId, int secondModuleId)
    {
        await moduleRepository.ChangeModuleOrder(firstModuleId, secondModuleId);
    }
}
