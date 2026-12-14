using CinemaWebsite.BLL.Services.Bookings;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Очередь писем для тестов: запоминает номера бронирований и позволяет
/// дождаться постановки в очередь или сымитировать сбой очереди.
/// </summary>
public sealed class RecordingTicketEmailQueue : ITicketEmailQueue
{
    private readonly object _sync = new();
    private readonly List<long> _bookingIds = new();
    private TaskCompletionSource<long> _next = NewCompletionSource();

    public bool IsConfigured { get; set; } = true;

    // Если задано, Enqueue завершается с этой ошибкой.
    public Exception? EnqueueError { get; set; }

    public IReadOnlyList<long> BookingIds
    {
        get
        {
            lock (_sync)
            {
                return _bookingIds.ToList();
            }
        }
    }

    public TicketEmailStatus Enqueue(long bookingId)
    {
        // Так же, как в настоящей очереди: при незаданной почте задание
        // не попадает в очередь.
        if (!IsConfigured)
        {
            return TicketEmailStatus.NotConfigured;
        }

        lock (_sync)
        {
            _bookingIds.Add(bookingId);
            _next.TrySetResult(bookingId);
        }

        if (EnqueueError != null)
        {
            throw EnqueueError;
        }

        return TicketEmailStatus.Queued;
    }

    public Task<long> WaitNextEnqueueAsync(CancellationToken cancellationToken = default)
    {
        TaskCompletionSource<long> current;

        lock (_sync)
        {
            current = _next;
            _next = NewCompletionSource();
        }

        return current.Task.WaitAsync(cancellationToken);
    }

    private static TaskCompletionSource<long> NewCompletionSource()
    {
        return new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
