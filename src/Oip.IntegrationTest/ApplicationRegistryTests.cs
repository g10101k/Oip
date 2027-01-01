using DotNet.Testcontainers.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Oip.Applications.Base.Contracts;
using Oip.Applications.Base.Data.Contexts;
using Oip.Applications.Base.Data.Entities;
using Oip.Applications.Base.Extensions;
using Oip.Applications.Base.Services;
using Oip.Applications.Base.Settings;
using Oip.Base.Data.Constants;
using Oip.Base.Data.Dtos;
using Oip.Base.Data.Services;
using Oip.Base.Security.Objects;
using Oip.Base.Settings;
using Oip.Settings.Enums;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;

namespace Oip.IntegrationTest;

public enum Provider { Postgres, SqlServer }

[TestFixture(Provider.Postgres)]
[TestFixture(Provider.SqlServer)]
public class ApplicationRegistryTests(Provider provider)
{
    private IDatabaseContainer _database = null!;
    private ServiceProvider _services = null!;
    private AsyncServiceScope _scope;
    private ApplicationRegistryDbContext Context => _scope.ServiceProvider.GetRequiredService<ApplicationRegistryDbContext>();
    private LocalApplicationRegistryService Registry => _scope.ServiceProvider.GetRequiredService<LocalApplicationRegistryService>();
    private ObjectAccessService<ApplicationRegistryDbContext> Access =>
        _scope.ServiceProvider.GetRequiredService<ObjectAccessService<ApplicationRegistryDbContext>>();
    private Caller Subjects => _scope.ServiceProvider.GetRequiredService<Caller>();

    [OneTimeSetUp]
    public async Task StartDatabase()
    {
        _database = provider == Provider.Postgres
            ? new PostgreSqlBuilder("postgres:16.3").WithDatabase("registry").Build()
            : new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").WithDatabase("registry").Build();
        await _database.StartAsync();

        var xpoProvider = provider == Provider.Postgres ? XpoProvider.Postgres : XpoProvider.MSSqlServer;
        var settings = new AppSettings { ConnectionString = $"XpoProvider={xpoProvider};{_database.GetConnectionString()}" };
        var services = new ServiceCollection();
        services.AddSingleton<ISettings>(settings);
        services.AddScoped<Caller>();
        services.AddScoped<ISubjectResolver>(sp => sp.GetRequiredService<Caller>());
        services.AddApplicationsService(settings, AddingMode.Local);
        _services = services.BuildServiceProvider();
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationRegistryDbContext>();
        await context.Database.MigrateAsync();
        scope.ServiceProvider.GetRequiredService<AccessControlRegistry<ApplicationRegistryDbContext>>().Initialize();
    }

    [OneTimeTearDown]
    public async Task StopDatabase()
    {
        if (_services is not null)
            await _services.DisposeAsync();
        if (_database is not null)
            await _database.DisposeAsync();
    }

    [SetUp]
    public async Task BeginTransaction()
    {
        _scope = _services.CreateAsyncScope();
        await Context.Database.BeginTransactionAsync();
    }

    [TearDown]
    public async Task RollBack() => await _scope.DisposeAsync();

    [Test]
    public async Task MigrationHistoryMatchesProvider()
    {
        var applied = await Context.Database.GetAppliedMigrationsAsync();
        Assert.That(applied, Is.Not.Empty);
        Assert.That(applied, Has.All.EndsWith("_" + provider));
        Assert.That(await Context.Database.GetPendingMigrationsAsync(), Is.Empty);
    }

    [Test]
    public async Task GrantsSurviveRegistrationAndDenyOverridesRole()
    {
        var item = await Registry.RegisterApplicationAsync(Item("reports"));
        var reference = new ObjectRef(ApplicationRegistryDbContext.ApplicationObjectType, item.ApplicationRegistryItemId);
        await Access.SetAclAsync(reference, false, [new AclEntry("role:staff", [SecurityConstants.Read])]);
        Context.ChangeTracker.Clear();
        await Registry.RegisterApplicationAsync(Item("reports"));
        Subjects.AsAdmin = false;
        var visible = await Registry.GetApplicationRegistryItemByCodeAsync(" REPORTS ");
        Assert.That(visible.ApplicationRegistryItemId, Is.EqualTo(item.ApplicationRegistryItemId));

        Subjects.AsAdmin = true;
        await Access.SetAclAsync(reference, false, [
            new AclEntry("role:staff", [SecurityConstants.Read]),
            new AclEntry("user:alice", [], [SecurityConstants.Read])
        ]);
        Subjects.AsAdmin = false;
        Assert.That(await Registry.GetApplicationRegistryItemsAsync(), Is.Empty);
    }

    [Test]
    public async Task FilterAndPageCountOnlyReadableMatches()
    {
        foreach (var code in new[] { "report-a", "report-b", "report-private", "other" })
        {
            var item = await Registry.RegisterApplicationAsync(Item(code));
            if (code != "report-private")
                await Access.SetAclAsync(new ObjectRef(ApplicationRegistryDbContext.ApplicationObjectType,
                    item.ApplicationRegistryItemId), false, [new AclEntry("role:staff", [SecurityConstants.Read])]);
        }

        Subjects.AsAdmin = false;
        var query = Context.ApplicationRegistryItems.AsNoTracking().WhereAccessible(Access, SecurityConstants.Read);
        var page = await TableQueryProcessor.ExecuteAsync(query,
            new TableQueryRequest { GlobalFilter = "REPORT", SortField = "name", SortOrder = -1, First = 1, Rows = 1 },
            item => item.Code,
            new TableQueryOptions
            {
                FieldMappings = { ["name"] = nameof(ApplicationRegistryItemEntity.DisplayName) },
                GlobalFilterFields = { nameof(ApplicationRegistryItemEntity.Code) }
            });
        Assert.That(page.Total, Is.EqualTo(2));
        Assert.That(page.Data, Is.EqualTo(new[] { "report-a" }));
    }

    private static ApplicationRegistryItemDto Item(string code) => new()
    {
        Code = code,
        DisplayName = code,
        Enabled = true,
        BaseUrl = $"https://{code}.invalid",
        InternalBaseUrl = $"https://{code}.internal.invalid"
    };

    private sealed class Caller : ISubjectResolver
    {
        public bool AsAdmin { get; set; } = true;
        public SubjectSet Resolve() => new(["role:staff", "user:alice"], "alice", true, AsAdmin);
    }
}
