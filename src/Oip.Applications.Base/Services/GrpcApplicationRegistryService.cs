using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Oip.Applications.Base.Grpc;
using Oip.Base.Exceptions;
using Oip.Base.Security.Objects;

namespace Oip.Applications.Base.Services;

/// <summary>
/// gRPC application registry service.
/// </summary>
public class GrpcApplicationRegistryService(LocalApplicationRegistryService registryService)
    : Base.Grpc.GrpcApplicationRegistryService.GrpcApplicationRegistryServiceBase
{
    // The endpoint requires ServiceAccountPolicy. Internal callers without a user retain full access.
    private static SubjectSet ResolveCaller(RegistryCaller? caller) => caller is null
        ? new SubjectSet([], null, true, true)
        : new SubjectSet(caller.SubjectKeys, null, true, caller.IsAdmin);

    public override async Task<ApplicationRegistryItemResponse> RegisterApplication(
        RegisterApplicationRequest request,
        ServerCallContext context)
    {
        var result = await registryService.RegisterApplicationAsync(
            request.Application.ToDto(),
            context.CancellationToken);
        return new ApplicationRegistryItemResponse { Application = result.ToGrpc() };
    }

    public override async Task<ApplicationRegistryItemsResponse> GetApplicationRegistryItems(
        GetApplicationRegistryItemsRequest request,
        ServerCallContext context)
    {
        var caller = ResolveCaller(request.Caller);
        var applications = request.IncludeDisabled && caller.IsAdmin
            ? await registryService.GetAllApplicationRegistryItemsAsync(context.CancellationToken)
            : await registryService.GetEnabledAsync(caller, context.CancellationToken);
        var response = new ApplicationRegistryItemsResponse();
        response.Applications.AddRange(applications.Select(x => x.ToGrpc()));
        return response;
    }

    public override async Task<ApplicationRegistryItemResponse> GetApplicationRegistryItemByCode(
        GetApplicationRegistryItemByCodeRequest request,
        ServerCallContext context)
    {
        try
        {
            var result = await registryService.GetByCodeAsync(request.Code, ResolveCaller(request.Caller),
                context.CancellationToken);
            return new ApplicationRegistryItemResponse { Application = result.ToGrpc() };
        }
        catch (ApiException ex) when (ex.StatusCode == 404)
        {
            throw new RpcException(new Status(StatusCode.NotFound, ex.Message));
        }
    }

    public override async Task<ApplicationRegistryItemResponse> CreateApplicationRegistryItem(
        CreateApplicationRegistryItemRequest request,
        ServerCallContext context)
    {
        var result = await registryService.CreateApplicationRegistryItemAsync(
            request.Application.ToDto(),
            context.CancellationToken);
        return new ApplicationRegistryItemResponse { Application = result.ToGrpc() };
    }

    public override async Task<ApplicationRegistryItemResponse> UpdateApplicationRegistryItem(
        UpdateApplicationRegistryItemRequest request,
        ServerCallContext context)
    {
        var result = await registryService.UpdateApplicationRegistryItemAsync(
            request.Code,
            request.Application.ToDto(),
            context.CancellationToken);
        return new ApplicationRegistryItemResponse { Application = result.ToGrpc() };
    }

    public override async Task<Empty> DeleteApplicationRegistryItem(
        DeleteApplicationRegistryItemRequest request,
        ServerCallContext context)
    {
        await registryService.DeleteApplicationRegistryItemAsync(request.Code, context.CancellationToken);
        return new Empty();
    }
}
