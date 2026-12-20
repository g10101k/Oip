using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Oip.Applications.Base.Contracts;
using Oip.Applications.Base.Data.Contexts;
using Oip.Applications.Base.Data.Entities;
using Oip.Applications.Base.Extensions;
using Oip.Applications.Base.Grpc;
using Oip.Applications.Base.Services;
using Oip.Applications.Base.StartupTasks;
using Oip.Base.Data.Constants;
using Oip.Base.Exceptions;
using Oip.Base.Security.Objects;
using Oip.Base.Settings;
using GrpcRegistry = Oip.Applications.Base.Services.GrpcApplicationRegistryService;

namespace Oip.Test;

[TestFixture]
public class LocalApplicationRegistryServiceTests
{
    private static readonly SubjectSet Admin = new([], null, true, true);
    private static readonly SubjectSet User = new([SubjectKeys.Everyone, "role:staff", "user:alice"], "alice", true, false);
    private SubjectSet _caller;
    private InMemoryDatabaseRoot _database;
    private ServiceProvider _provider;
    private IServiceScope _scope;
    private LocalApplicationRegistryService Registry => _scope.ServiceProvider.GetRequiredService<LocalApplicationRegistryService>();
    private ObjectAccessService<ApplicationRegistryDbContext> Access =>
        _scope.ServiceProvider.GetRequiredService<ObjectAccessService<ApplicationRegistryDbContext>>();

    [SetUp]
    public void SetUp()
    {
        _caller = Admin;
        _database = new InMemoryDatabaseRoot();
        var settings = new Mock<ISettings>();
        settings.Setup(x => x.Application).Returns(new ApplicationSettings { Code = "current" });
        var resolver = new Mock<ISubjectResolver>();
        resolver.Setup(x => x.Resolve()).Returns(() => _caller);
        var services = new ServiceCollection();
        services.AddSingleton(settings.Object);
        services.AddSingleton(resolver.Object);
        services.AddOipAccessControl<ApplicationRegistryDbContext>(ApplicationRegistryDbContext.ConfigureAccessControl);
        services.AddDbContext<ApplicationRegistryDbContext>((sp, builder) => builder
            .UseInMemoryDatabase("registry", _database).UseOipAccessControl<ApplicationRegistryDbContext>(sp));
        services.AddLocalServices();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    [TearDown]
    public void TearDown()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Test]
    public async Task AdminSeesAllInManagementAndOnlyEnabledInSwitcher()
    {
        await Registry.CreateApplicationRegistryItemAsync(Item("enabled"));
        await Registry.CreateApplicationRegistryItemAsync(Item("disabled", false));
        var enabled = await Registry.GetApplicationRegistryItemsAsync();
        var all = await Registry.GetAllApplicationRegistryItemsAsync();
        Assert.That(enabled.Select(x => x.Code), Is.EqualTo(new[] { "enabled" }));
        Assert.That(all.Select(x => x.Code), Is.EqualTo(new[] { "disabled", "enabled" }));
        Assert.That((await Registry.GetApplicationRegistryItemByCodeAsync("disabled")).Enabled, Is.False);
    }

    [TestCase("role:staff")]
    [TestCase("user:alice")]
    public async Task VisibilityRequiresReadAndEnabled(string subject)
    {
        var item = await Registry.CreateApplicationRegistryItemAsync(Item("app"));
        var disabled = await Registry.RegisterApplicationAsync(Item("disabled", false));
        _caller = User;
        await AssertHidden("app");
        _caller = Admin;
        await Access.SetAclAsync(Ref(item), false, [new AclEntry(subject, ["read"])]);
        await Access.SetAclAsync(Ref(disabled), false, [new AclEntry(subject, ["read"])]);
        _caller = User;
        Assert.That((await Registry.GetApplicationRegistryItemsAsync()).Single().Code, Is.EqualTo("app"));
        Assert.That((await Registry.GetApplicationRegistryItemByCodeAsync(" APP ")).ApplicationRegistryItemId,
            Is.EqualTo(item.ApplicationRegistryItemId));
        await AssertHidden("disabled");
        _caller = Admin;
        await Access.SetAclAsync(Ref(item), false, []);
        _caller = User;
        await AssertHidden("app");
    }

    [Test]
    public async Task DenyOverridesAllowAndUserCannotManageAcl()
    {
        var obj = Ref(await Registry.RegisterApplicationAsync(Item("app")));
        await Access.SetAclAsync(obj, false,
            [new AclEntry("role:staff", ["read"]), new AclEntry("user:alice", [], ["read"])]);
        _caller = User;
        await AssertHidden("app");
        Assert.That(Assert.ThrowsAsync<ApiException>(() => Access.GetAclAsync(obj)).StatusCode, Is.EqualTo(403));
        Assert.That(Assert.ThrowsAsync<ApiException>(() => Access.SetAclAsync(obj, false, [])).StatusCode, Is.EqualTo(403));
    }

    [TestCase("edit")]
    [TestCase("delete")]
    [TestCase("manage-acl")]
    public async Task OnlyReadIsAssignable(string right)
    {
        var obj = Ref(await Registry.RegisterApplicationAsync(Item("app")));
        var acl = await Access.GetAclAsync(obj);
        Assert.That(acl.Rights.Select(r => r.Code), Is.EqualTo(new[] { SecurityConstants.Read }));
        Assert.That(Assert.ThrowsAsync<ApiException>(() =>
            Access.SetAclAsync(obj, false, [new AclEntry("role:staff", [right])])).StatusCode, Is.EqualTo(400));
        Assert.That(Assert.ThrowsAsync<ApiException>(() =>
            Access.SetAclAsync(obj, false, [new AclEntry("role:staff", [], [right])])).StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task ExistingApplicationsStartPrivateAndReRegistrationPreservesGrants()
    {
        var options = new DbContextOptionsBuilder<ApplicationRegistryDbContext>()
            .UseInMemoryDatabase("registry", _database).Options;
        await using (var legacy = new ApplicationRegistryDbContext(options))
        {
            legacy.ApplicationRegistryItems.Add(new ApplicationRegistryItemEntity { Code = "existing" });
            await legacy.SaveChangesAsync();
        }

        await _scope.ServiceProvider.GetRequiredService<ApplicationAccessControlStartupTask>().ExecuteAsync();
        _caller = User;
        await AssertHidden("existing");
        _caller = Admin;
        var item = await Registry.GetApplicationRegistryItemByCodeAsync("existing");
        await Access.SetAclAsync(Ref(item), false, [new AclEntry("user:alice", ["read"])]);
        _scope.Dispose();
        _scope = _provider.CreateScope();
        await _scope.ServiceProvider.GetRequiredService<ApplicationAccessControlStartupTask>().ExecuteAsync();
        var updated = await Registry.RegisterApplicationAsync(Item("existing"));
        Assert.That(updated.ApplicationRegistryItemId, Is.EqualTo(item.ApplicationRegistryItemId));
        _caller = User;
        Assert.That((await Registry.GetApplicationRegistryItemsAsync()).Single().Code, Is.EqualTo("existing"));
        _caller = Admin;
        await Registry.DeleteApplicationRegistryItemAsync("existing");
        Assert.That(Assert.ThrowsAsync<ApiException>(() => Access.GetAclAsync(Ref(item))).StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task GrpcDistinguishesServiceReadsFromDelegatedReads()
    {
        var obj = Ref(await Registry.RegisterApplicationAsync(Item("app")));
        var grpc = new GrpcRegistry(Registry);
        var context = Mock.Of<ServerCallContext>();
        var service = await grpc.GetApplicationRegistryItems(new GetApplicationRegistryItemsRequest(), context);
        Assert.That(service.Applications.Single().ApplicationRegistryItemId, Is.EqualTo(obj.Id));
        var caller = new RegistryCaller { SubjectKeys = { User.Keys } };
        var request = new GetApplicationRegistryItemsRequest { Caller = caller, IncludeDisabled = true };
        Assert.That((await grpc.GetApplicationRegistryItems(request, context)).Applications, Is.Empty);
        var error = Assert.ThrowsAsync<RpcException>(() => grpc.GetApplicationRegistryItemByCode(
            new GetApplicationRegistryItemByCodeRequest { Code = "app", Caller = caller }, context));
        Assert.That(error.StatusCode, Is.EqualTo(StatusCode.NotFound));
        await Access.SetAclAsync(obj, false, [new AclEntry("role:staff", ["read"])]);
        Assert.That((await grpc.GetApplicationRegistryItems(request, context)).Applications.Single().Code, Is.EqualTo("app"));
    }

    private async Task AssertHidden(string code)
    {
        Assert.That((await Registry.GetApplicationRegistryItemsAsync()).Select(x => x.Code), Does.Not.Contain(code));
        Assert.That(Assert.ThrowsAsync<ApiException>(() =>
            Registry.GetApplicationRegistryItemByCodeAsync(code)).StatusCode, Is.EqualTo(404));
    }

    private static ObjectRef Ref(ApplicationRegistryItemDto item) =>
        new(ApplicationRegistryDbContext.ApplicationObjectType, item.ApplicationRegistryItemId);

    private static ApplicationRegistryItemDto Item(string code, bool enabled = true) => new()
    {
        Code = code,
        DisplayName = code,
        BaseUrl = $"https://{code}.invalid",
        InternalBaseUrl = $"https://{code}.internal.invalid",
        Enabled = enabled
    };
}
