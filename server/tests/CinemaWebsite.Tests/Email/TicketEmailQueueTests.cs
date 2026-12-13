using System.Collections.Concurrent;
using CinemaWebsite.Api.Services.Email;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CinemaWebsite.Tests.Email;

public class TicketEmailQueueTests
{
    // Отправка писем с заданным числом сбоев перед успехом.
    private sealed class ScriptedEmailService : ITicketEmailService
    {
        private readonly int _failuresBeforeSuccess;

        public ScriptedEmailService(int failuresBeforeSuccess, bool isSent = true)
        {
            _failuresBeforeSuccess = failuresBeforeSuccess;
            IsSent = isSent;
        }

        public bool IsSent { get; }

        public ConcurrentQueue<long> Attempts { get; } = new();

        public TaskCompletionSource Done { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int SuccessAtAttempt { get; set; } = int.MaxValue;

        public Task<bool> SendBookingTicketsAsync(
            long bookingId,
            CancellationToken cancellationToken = default)
        {
            Attempts.Enqueue(bookingId);

            if (Attempts.Count >= SuccessAtAttempt)
            {
                Done.TrySetResult();
            }

            if (Attempts.Count <= _failuresBeforeSuccess)
            {
                throw new InvalidOperationException("Почтовый сервер недоступен.");
            }

            return Task.FromResult(IsSent);
        }
    }

    private static TicketEmailQueue CreateQueue(
        ITicketEmailService emailService,
        RecordingTicketMailer mailer)
    {
        var services = new ServiceCollection();

        services.AddScoped<ITicketEmailService>(_ => emailService);

        return new TicketEmailQueue(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            mailer,
            NullLogger<TicketEmailQueue>.Instance,
            TimeSpan.Zero,
            TimeSpan.Zero);
    }

    [Fact]
    public void Enqueue_ShouldReturnNotConfigured_WhenMailIsNotConfigured()
    {
        var queue = CreateQueue(
            new ScriptedEmailService(0),
            new RecordingTicketMailer { IsConfigured = false });

        Assert.False(queue.IsConfigured);
        Assert.Equal(TicketEmailStatus.NotConfigured, queue.Enqueue(1));
    }

    [Fact]
    public async Task Queue_ShouldSendLetter_WhenBookingIsEnqueued()
    {
        var emailService = new ScriptedEmailService(0) { SuccessAtAttempt = 1 };
        var queue = CreateQueue(emailService, new RecordingTicketMailer());

        await queue.StartAsync(CancellationToken.None);

        try
        {
            Assert.Equal(TicketEmailStatus.Queued, queue.Enqueue(42));

            await emailService.Done.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(new long[] { 42 }, emailService.Attempts.ToArray());
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    // Временный сбой сервера не теряет письмо: отправка повторяется.
    [Fact]
    public async Task Queue_ShouldRetry_AfterTemporaryFailure()
    {
        var emailService = new ScriptedEmailService(2) { SuccessAtAttempt = 3 };
        var queue = CreateQueue(emailService, new RecordingTicketMailer());

        await queue.StartAsync(CancellationToken.None);

        try
        {
            queue.Enqueue(7);

            await emailService.Done.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(3, emailService.Attempts.Count);
            Assert.All(emailService.Attempts, bookingId => Assert.Equal(7, bookingId));
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    // Три неудачи подряд: письмо не отправляется, очередь продолжает работу
    // и не падает.
    [Fact]
    public async Task Queue_ShouldGiveUpAfterThreeAttempts_AndKeepWorking()
    {
        var failingService = new ScriptedEmailService(int.MaxValue);
        var queue = CreateQueue(failingService, new RecordingTicketMailer());

        await queue.StartAsync(CancellationToken.None);

        try
        {
            queue.Enqueue(5);

            // Ждём, пока закончатся все три попытки по первому письму.
            await WaitUntilAsync(() => failingService.Attempts.Count >= 3);

            // Очередь жива: следующее задание обрабатывается.
            queue.Enqueue(6);

            await WaitUntilAsync(() => failingService.Attempts.Count >= 6);

            Assert.Equal(6, failingService.Attempts.Count);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    // Если отправлять нечего (билеты возвращены), отметка об отправке не ставится.
    [Fact]
    public async Task Queue_ShouldCompleteJob_WhenThereIsNothingToSend()
    {
        var emailService = new ScriptedEmailService(0, isSent: false) { SuccessAtAttempt = 1 };
        var queue = CreateQueue(emailService, new RecordingTicketMailer());

        await queue.StartAsync(CancellationToken.None);

        try
        {
            queue.Enqueue(9);

            await emailService.Done.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Single(emailService.Attempts);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не выполнено за отведённое время.");
            }

            await Task.Delay(20);
        }
    }
}
