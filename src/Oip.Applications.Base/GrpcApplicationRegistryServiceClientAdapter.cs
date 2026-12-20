using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Oip.Applications.Base.Contracts;
using Oip.Applications.Base.Grpc;
using Oip.Base.Exceptions;
using Oip.Base.Security.Objects;

namespace Oip.Applications.Base;

/// <summary>
/// Remote application registry implementation backed by gRPC.
/// </summary>
public class GrpcApplicationRegistryServiceClientAdapter(
    GrpcApplicationRegistryService.GrpcApplicationRegistryServiceClient client,
    IHttpContextAccessor httpContext,
    ISubjectResolver subjects)
    : IApplicationRegistryService
{
    private RegistryCaller? CurrentCaller()
    {
        if (httpContext.HttpContext is null)
            return null;

        var caller = subjects.Resolve();
        return new RegistryCaller { SubjectKeys = { caller.Keys }, IsAdmin = caller.IsAdmin };
    }

    public async Task<ApplicationRegistryItemDto> RegisterApplicationAsync(
        ApplicationRegistryItemDto application,
        CancellationToken cancellationToken = default)
    {
        var response = await client.RegisterApplicationAsync(new RegisterApplicationRequest
        {
            Application = application.ToGrpc()
        }, cancellationToken: cancellationToken);
        return response.Application.ToDto();
    }

    public async Task<IReadOnlyList<ApplicationRegistryItemDto>> GetApplicationRegistryItemsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await client.GetApplicationRegistryItemsAsync(
            new GetApplicationRegistryItemsRequest { Caller = CurrentCaller() },
            cancellationToken: cancellationToken);
        return response.Applications.Select(x => x.ToDto()).ToList();
    }

    public async Task<IReadOnlyList<ApplicationRegistryItemDto>> GetAllApplicationRegistryItemsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await client.GetApplicationRegistryItemsAsync(
            new GetApplicationRegistryItemsRequest { IncludeDisabled = true, Caller = CurrentCaller() },
            cancellationToken: cancellationToken);
        return response.Applications.Select(x => x.ToDto()).ToList();
    }

    public async Task<ApplicationRegistryItemDto> GetApplicationRegistryItemByCodeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.GetApplicationRegistryItemByCodeAsync(
                new GetApplicationRegistryItemByCodeRequest { Code = code, Caller = CurrentCaller() },
                cancellationToken: cancellationToken);
            return response.Application.ToDto();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            throw new ApiException("Application registry item not found", ex.Status.Detail, StatusCodes.Status404NotFound);
        }
    }

    public async Task<ApplicationRegistryItemDto> CreateApplicationRegistryItemAsync(
        ApplicationRegistryItemDto application,
        CancellationToken cancellationToken = default)
    {
        var response = await client.CreateApplicationRegistryItemAsync(new CreateApplicationRegistryItemRequest
        {
            Application = application.ToGrpc()
        }, cancellationToken: cancellationToken);
        return response.Application.ToDto();
    }

    public async Task<ApplicationRegistryItemDto> UpdateApplicationRegistryItemAsync(
        string code,
        ApplicationRegistryItemDto application,
        CancellationToken cancellationToken = default)
    {
        var response = await client.UpdateApplicationRegistryItemAsync(new UpdateApplicationRegistryItemRequest
        {
            Code = code,
            Application = application.ToGrpc()
        }, cancellationToken: cancellationToken);
        return response.Application.ToDto();
    }

    public async Task DeleteApplicationRegistryItemAsync(string code, CancellationToken cancellationToken = default)
    {
        await client.DeleteApplicationRegistryItemAsync(
            new DeleteApplicationRegistryItemRequest { Code = code },
            cancellationToken: cancellationToken);
    }
}
