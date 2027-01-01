using System.Net.Mail;
using Grpc.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Oip.Base.Services;
using Oip.Notifications.Base;
using Oip.Notifications.Base.Channels;
using Oip.Notifications.Base.Data.Contexts;
using Oip.Notifications.Base.Data.Entities;
using Oip.Notifications.Base.Extensions;
using Oip.Notifications.Base.Services;
using DeliveryState = Oip.Notifications.Base.Data.Enums.DeliveryStatus;

namespace Oip.Test;

[TestFixture]
public class SmtpDeliveryTests
{
    private ServiceProvider _provider;
    private IServiceScope _scope;
    private NotificationsDbContext _db;
    private NotificationService _service;
    private LocalNotificationServiceClient _client;
    private IHostedService _worker;
    private TestChannel _smtp;

    [SetUp]
    public async Task SetUp()
    {
        var database = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSignalR();
        services.AddSingleton<IConfiguration>(Configuration());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<NotificationsDbContext>(o => o.UseInMemoryDatabase(database));
        services.AddLocalServices(null);
        _provider = services.BuildServiceProvider(validateScopes: true);
        _scope = _provider.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        _worker = _provider.GetRequiredService<IHostedService>();

        var channels = _provider.GetRequiredService<ChannelService>();
        _smtp = new TestChannel(Configuration());
        channels.Channels.Clear();
        channels.Channels.Add(_smtp);
        var users = new Dictionary<int, UserCacheDto> { [1] = new(1, "id", "user@example.invalid", null) };
        _service = new NotificationService(
            NullLogger<NotificationService>.Instance, channels, new(_db), new(_db), new(_db), new(_db),
            new(_db), new(_db), new(_db), Mock.Of<IUserCacheRepository>(x => x.Users == users));
        _client = new LocalNotificationServiceClient(_service);

        _db.NotificationTemplates.Add(new NotificationTemplateEntity
        {
            NotificationType = new NotificationTypeEntity { Name = "test", Scope = "test" },
            SubjectTemplate = "Subject",
            MessageTemplate = "Hello {UserId}",
            NotificationTemplateUsers = [new() { UserId = 1 }],
            NotificationTemplateChannels =
            [
                new() { NotificationChannel = new NotificationChannelEntity { Name = _smtp.Name, Code = _smtp.Code } }
            ]
        });
        await _db.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _worker.StopAsync(CancellationToken.None);
        _scope.Dispose();
        await _provider.DisposeAsync();
    }

    [Test]
    public async Task OnlySuccessfulAttemptSetsBothSentTimestamps()
    {
        _smtp.Send = (attempt, _) => attempt == 1
            ? throw new SmtpException(SmtpStatusCode.ServiceNotAvailable)
            : Task.CompletedTask;
        await QueueAsync();
        var pending = await ReadDeliveryAsync();
        Assert.That(pending.Status, Is.EqualTo(DeliveryState.Pending));
        Assert.That(pending.SentAt, Is.Null);
        Assert.That(pending.NotificationUser.SentAt, Is.Null);

        await _worker.StartAsync(CancellationToken.None);
        var sent = await WaitForResultAsync();
        Assert.That(sent.Status, Is.EqualTo(DeliveryState.Sent));
        Assert.That(sent.SentAt, Is.Not.Null);
        Assert.That(sent.NotificationUser.SentAt, Is.EqualTo(sent.SentAt));
        Assert.That(sent.RetryCount, Is.EqualTo(1));
        Assert.That(sent.ErrorMessage, Is.Null);
        Assert.That(_smtp.Attempts, Is.EqualTo(2));
    }

    [TestCase(SmtpStatusCode.ServiceNotAvailable, 3)]
    [TestCase(SmtpStatusCode.GeneralFailure, 3)]
    [TestCase(SmtpStatusCode.MailboxUnavailable, 1)]
    public async Task FailureIsRecordedAndNextMessageStillRuns(SmtpStatusCode status, int expectedAttempts)
    {
        _smtp.Send = (_, _) => throw new SmtpException(status);
        await _worker.StartAsync(CancellationToken.None);
        await QueueAsync();
        var failed = await WaitForResultAsync();
        Assert.That(failed.Status, Is.EqualTo(DeliveryState.Failed));
        Assert.That(failed.ErrorMessage, Is.EqualTo(status.ToString()));
        Assert.That(failed.SentAt, Is.Null);
        Assert.That(failed.NotificationUser.SentAt, Is.Null);
        Assert.That(failed.RetryCount, Is.EqualTo(expectedAttempts - 1));
        Assert.That(_smtp.Attempts, Is.EqualTo(expectedAttempts));

        _smtp.Send = (_, _) => Task.CompletedTask;
        await QueueAsync();
        Assert.That((await WaitForResultAsync()).Status, Is.EqualTo(DeliveryState.Sent));
        Assert.That(_smtp.Attempts, Is.EqualTo(expectedAttempts + 1));
    }

    [Test]
    public async Task GrpcReadsFiltersAndUpdatesDeliveryStatesWithoutShiftingEnumValues()
    {
        await QueueAsync();
        var id = (await ReadDeliveryAsync()).NotificationDeliveryId;
        var context = Mock.Of<ServerCallContext>();
        var pending = await _service.GetNotificationDelivery(
            new GetNotificationDeliveryRequest { NotificationDeliveryId = id }, context);
        Assert.That(pending.Delivery.Status, Is.EqualTo(DeliveryStatus.Pending));
        Assert.That(pending.Delivery.HasSentAt, Is.False);
        Assert.That(pending.Delivery.HasErrorMessage, Is.False);

        var update = new UpdateNotificationDeliveryStatusRequest { NotificationDeliveryId = id };
        var error = Assert.ThrowsAsync<RpcException>(() => _service.UpdateNotificationDeliveryStatus(update, context));
        Assert.That(error.StatusCode, Is.EqualTo(StatusCode.InvalidArgument));
        update.Status = DeliveryStatus.Failed;
        var result = await _service.UpdateNotificationDeliveryStatus(update, context);
        Assert.That(result.Delivery.Status, Is.EqualTo(DeliveryStatus.Failed));
        Assert.That((await ReadDeliveryAsync()).Status, Is.EqualTo(DeliveryState.Failed));
        var filtered = await _service.ListNotificationDeliveries(
            new ListNotificationDeliveriesRequest { StatusFilter = DeliveryStatus.Failed }, context);
        Assert.That(filtered.Deliveries.Single().Status, Is.EqualTo(DeliveryStatus.Failed));
    }

    [Test]
    public async Task DisabledChannelCannotReportSuccess()
    {
        _smtp.IsEnable = false;
        await QueueAsync();
        var delivery = await ReadDeliveryAsync();
        Assert.That(delivery.Status, Is.EqualTo(DeliveryState.Failed));
        Assert.That(delivery.NotificationUser.SentAt, Is.Null);
        Assert.That(_smtp.Attempts, Is.Zero);
    }

    [Test]
    public async Task ConcurrentProducersDoNotLoseOrDuplicateMessages()
    {
        const int count = 100;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _smtp.Send = (attempt, _) =>
        {
            if (attempt == count) completed.TrySetResult();
            return Task.CompletedTask;
        };
        await _worker.StartAsync(CancellationToken.None);
        Parallel.For(0, count, i => _smtp.ProcessNotify(new NotificationDto
        {
            User = new UserInfoDto { Email = "user@example.invalid" },
            Subject = i.ToString(),
            Message = "Body"
        }));
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await _worker.StopAsync(CancellationToken.None);
        Assert.That(_smtp.Subjects, Is.EquivalentTo(Enumerable.Range(0, count).Select(i => i.ToString())));
        Assert.That(_smtp.Queue, Is.Empty);
    }

    [Test]
    public async Task ShutdownCancelsInFlightSendWithoutMarkingItSent()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _smtp.Send = (_, token) =>
        {
            started.SetResult();
            return Task.Delay(Timeout.Infinite, token);
        };
        await _worker.StartAsync(CancellationToken.None);
        await QueueAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await _worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        var delivery = await ReadDeliveryAsync();
        Assert.That(delivery.NotificationUser.SentAt, Is.Null);
        Assert.That(_smtp.Attempts, Is.EqualTo(1));
    }

    private Task QueueAsync() =>
        _client.CreateNotificationAsync(new CreateNotificationRequest { NotificationType = "test", DataJson = "{}" });

    private Task<NotificationDeliveryEntity> ReadDeliveryAsync() =>
        _db.NotificationDeliveries.AsNoTracking().Include(x => x.NotificationUser)
            .OrderByDescending(x => x.NotificationDeliveryId).FirstAsync();

    private async Task<NotificationDeliveryEntity> WaitForResultAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var delivery = await ReadDeliveryAsync();
            if (delivery.Status is DeliveryState.Sent or DeliveryState.Failed)
                return delivery;
            await Task.Delay(10, timeout.Token);
        }
    }

    private static IConfiguration Configuration() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string>
        {
            ["SmtpSettings:MailFrom"] = "sender@example.invalid",
            ["SmtpSettings:SmtpHost"] = "smtp.example.invalid",
            ["SmtpSettings:RetryCount"] = "3",
            ["SmtpSettings:ProcessingIntervalMs"] = "0"
        }).Build();

    private sealed class TestChannel(IConfiguration configuration) : SmtpChannel(
        NullLogger<SmtpChannel>.Instance, new CryptService(new EphemeralDataProtectionProvider()), configuration)
    {
        public List<string> Subjects { get; } = [];
        public int Attempts => Subjects.Count;
        public Func<int, CancellationToken, Task> Send { get; set; } = (_, _) => Task.CompletedTask;

        protected override Task SendMailAsync(MailMessage mail, CancellationToken cancellationToken)
        {
            Subjects.Add(mail.Subject);
            return Send(Attempts, cancellationToken);
        }
    }
}
