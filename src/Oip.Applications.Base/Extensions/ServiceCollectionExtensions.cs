using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Oip.Applications.Base.Controllers;
using Oip.Applications.Base.Data.Contexts;
using Oip.Applications.Base.Data.Repositories;
using Oip.Applications.Base.Services;
using Oip.Applications.Base.StartupTasks;
using Oip.Base.Extensions;
using Oip.Base.Runtime;
using Oip.Base.Security.Objects;
using Oip.Base.Settings;
using Oip.Settings.Enums;
using GrpcApplicationRegistryService = Oip.Applications.Base.Grpc.GrpcApplicationRegistryService;

namespace Oip.Applications.Base.Extensions;

/// <summary>
/// Provides extension methods for configuring application registry services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the application registry services.
    /// </summary>
    public static IServiceCollection AddApplicationsService(this IServiceCollection services, ISettings settings,
        AddingMode? addingMode = null)
    {
        var mode = addingMode ?? settings.ServiceAddingMode;

        switch (mode)
        {
            case AddingMode.Local:
                services.AddApplicationsData(settings);
                services.AddLocalServices();
                break;
            case AddingMode.Service:
                services.AddApplicationsData(settings)
                    .AddLocalServices()
                    .AddBaseServiceControllers()
                    .AddController<ApplicationsController>()
                    .AddController<ApplicationAccessControlController>();
                services.AddGrpc();
                break;
            case AddingMode.Remote:
                services.AddHttpContextAccessor();
                services.TryAddScoped<ISubjectResolver, ClaimsSubjectResolver>();
                services.AddGrpcClient<GrpcApplicationRegistryService.GrpcApplicationRegistryServiceClient>(options =>
                {
                    options.Address = new Uri(settings.Services.ApplicationsService);
                }).AddServiceAccountAuthorization(settings);
                services.TryAddScoped<IApplicationRegistryService, GrpcApplicationRegistryServiceClientAdapter>();
                services.AddStartupTask<ApplicationSelfRegistrationStartupTask>();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return services;
    }

    /// <summary>
    /// Registers local application registry services.
    /// </summary>
    public static IServiceCollection AddLocalServices(this IServiceCollection services)
    {
        services.TryAddScoped<ApplicationRegistryRepository>();
        services.TryAddScoped<LocalApplicationRegistryService>();
        services.TryAddScoped<IApplicationRegistryService>(sp => sp.GetRequiredService<LocalApplicationRegistryService>());
        services.AddStartupTask<ApplicationAccessControlStartupTask>();
        services.AddStartupTask<ApplicationSelfRegistrationStartupTask>();

        return services;
    }

    /// <summary>
    /// Adds application registry data services.
    /// </summary>
    public static IServiceCollection AddApplicationsData(this IServiceCollection services, ISettings settings)
    {
        services.AddOipAccessControl<ApplicationRegistryDbContext>(ApplicationRegistryDbContext.ConfigureAccessControl);
        var connectionModel = settings.ConnectionString;
        switch (connectionModel.Provider)
        {
            case XpoProvider.Postgres:
                services.AddDbContext<ApplicationRegistryDbContext>((sp, option) =>
                {
                    option.UseOipAccessControl<ApplicationRegistryDbContext>(sp);
                    option.UseNpgsql(connectionModel.NormalizeConnectionString,
                        x =>
                        {
                            x.MigrationsHistoryTable(
                                ApplicationRegistryDbContext.MigrationHistoryTableName,
                                ApplicationRegistryDbContext.SchemaName);
                        });
                    option.EnableSensitiveDataLogging(connectionModel.SensitiveDataLogging);
                });
                break;
            case XpoProvider.MSSqlServer:
                services.AddDbContext<ApplicationRegistryDbContext>((sp, option) =>
                {
                    option.UseOipAccessControl<ApplicationRegistryDbContext>(sp);
                    option.UseSqlServer(connectionModel.NormalizeConnectionString,
                        x =>
                        {
                            x.MigrationsHistoryTable(
                                ApplicationRegistryDbContext.MigrationHistoryTableName,
                                ApplicationRegistryDbContext.SchemaName);
                        });
                    option.EnableSensitiveDataLogging(connectionModel.SensitiveDataLogging);
                });
                break;
            case XpoProvider.InMemoryDataStore:
                services.AddDbContext<ApplicationRegistryDbContext>((sp, option) =>
                {
                    option.UseOipAccessControl<ApplicationRegistryDbContext>(sp);
                    option.UseInMemoryDatabase("Oip.Applications");
                    option.EnableSensitiveDataLogging(connectionModel.SensitiveDataLogging);
                });
                break;
            case XpoProvider.SQLite:
                throw new InvalidOperationException("SQLite provider is not supported");
            default:
                throw new InvalidOperationException(
                    $"Invalid provider `{Enum.GetName(connectionModel.Provider)}` in connection string");
        }

        return services;
    }
}
