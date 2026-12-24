using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using AutoMapper;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Transactions;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.BLL.Services.Bookings;

public partial class BookingService : IBookingService
{
    private const string ActiveTicketStatus = "active";
    private const string RefundedTicketStatus = "refunded";
    private const string PaidBookingStatus = "paid";
    private const string CancelledBookingStatus = "cancelled";

    private readonly CinemaWebsiteDatabaseContext _context;
    private readonly IMapper _mapper;
    private readonly IValidator<BookingCreateRequest> _validator;
    private readonly ITicketEmailQueue _ticketEmailQueue;
    private readonly TicketOptions _ticketOptions;
    private readonly TimeProvider _timeProvider;

    public BookingService(
        CinemaWebsiteDatabaseContext context,
        IMapper mapper,
        IValidator<BookingCreateRequest> validator,
        ITicketEmailQueue ticketEmailQueue,
        TicketOptions ticketOptions,
        TimeProvider? timeProvider = null)
    {
        _context = context;
        _mapper = mapper;
        _validator = validator;
        _ticketEmailQueue = ticketEmailQueue;
        _ticketOptions = ticketOptions;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<SessionSeatsResponse> GetSessionSeatsAsync(
        long sessionId,
        CancellationToken cancellationToken = default,
        long? userId = null)
    {
        var session = await _context.Sessions
            .AsNoTracking()
            .Include(x => x.Movie)
            .Include(x => x.Hall)
                .ThenInclude(x => x.Cinema)
            .FirstOrDefaultAsync(
                x => x.Id == sessionId,
                cancellationToken);

        if (session == null)
        {
            throw new KeyNotFoundException("Сеанс не найден.");
        }

        var seats = await _context.Seats
            .AsNoTracking()
            .Include(x => x.SeatType)
            .Where(x => x.HallId == session.HallId)
            .OrderBy(x => x.RowNumber)
            .ThenBy(x => x.SeatNumber)
            .ToListAsync(cancellationToken);

        var now = ServerNow;
        var occupied = await _context.Tickets.AsNoTracking().Include(x => x.Booking)
            .Where(x => x.Booking.SessionId == sessionId).Where(SeatHoldRules.OccupiesSeat(now)).ToListAsync(cancellationToken);
        var ownHold = userId.HasValue ? await _context.Bookings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SessionId == sessionId && x.UserId == userId && x.Status == "pending" && x.ExpiresAt > now, cancellationToken) : null;
        var response = _mapper.Map<SessionSeatsResponse>(session);
        response.ServerNow = new DateTimeOffset(now, AppClock.CinemaUtcOffset);
        response.HoldBookingId = ownHold?.Id;
        response.HoldExpiresAt = ownHold?.ExpiresAt is { } expires ? new DateTimeOffset(expires, AppClock.CinemaUtcOffset) : null;
        response.Seats = seats
            .Select(seat =>
            {
                var seatResponse = _mapper.Map<SeatResponse>(seat);
                seatResponse.Price = TicketPrice.Calculate(
                    session.BasePrice,
                    seat.SeatType.PriceCoefficient);
                var ticket = occupied.FirstOrDefault(x => x.SeatId == seat.Id);
                seatResponse.State = ticket == null ? "free" : ticket.Booking.Status == "paid" ? "sold" : ticket.Booking.UserId == userId ? "selected" : "held";
                seatResponse.IsTaken = seatResponse.State is "sold" or "held";
                return seatResponse;
            })
            .ToList();

        return response;
    }

    public async Task<BookingResponse> PurchaseAsync(
        long userId,
        BookingCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        await using var transaction = await _context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        // Блокировка строки сеанса: покупки и возвраты по одному сеансу
        // выполняются по очереди, поэтому одно место нельзя продать дважды
        // параллельными запросами. Данные сеанса читаются заново после блокировки.
        var session = await LockSessionAsync(request.SessionId, cancellationToken);

        if (session == null)
        {
            throw new KeyNotFoundException("Сеанс не найден.");
        }

        var blockReason = BookingRules.GetPurchaseBlockReason(
            session,
            AppClock.Now);

        if (blockReason != null)
        {
            throw new InvalidOperationException(blockReason);
        }

        var seatIds = request.SeatIds.Distinct().ToList();

        var seats = await _context.Seats
            .AsNoTracking()
            .Include(x => x.SeatType)
            .Where(x => seatIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        if (seats.Count != seatIds.Count ||
            seats.Any(x => x.HallId != session.HallId))
        {
            throw new InvalidOperationException(
                "Одно или несколько выбранных мест не найдены в зале. Обновите схему зала.");
        }

        Booking? heldBooking = null;
        if (request.HoldBookingId.HasValue)
        {
            heldBooking = await _context.Bookings.Include(x => x.Tickets).FirstOrDefaultAsync(x => x.Id == request.HoldBookingId, cancellationToken)
                ?? throw new InvalidOperationException("Удержание не найдено.");
            SeatHoldRules.CheckPurchase(heldBooking, userId, session.Id, seatIds, ServerNow);
        }
        var takenSeatIds = await GetTakenSeatIdsAsync(
            session.Id,
            seatIds,
            cancellationToken,
            heldBooking?.Id);

        if (takenSeatIds.Count > 0)
        {
            throw new InvalidOperationException(
                "Одно или несколько выбранных мест уже заняты. Обновите схему зала.");
        }

        var tickets = heldBooking != null ? heldBooking.Tickets.Where(x => x.Status == "active").ToList() : seats
            .OrderBy(x => x.RowNumber)
            .ThenBy(x => x.SeatNumber)
            .Select(seat => new Ticket
            {
                SeatId = seat.Id,
                Status = ActiveTicketStatus,
                // Код проверки попадает в QR-код билета.
                VerificationCode = TicketVerification.NewCode(),
                Price = TicketPrice.Calculate(
                    session.BasePrice,
                    seat.SeatType.PriceCoefficient)
            })
            .ToList();

        var totalAmount = tickets.Sum(x => x.Price);

        // Блокировка строки пользователя: проверка и списание средств
        // выполняются атомарно относительно других операций с балансом.
        var user = await LockUserAsync(userId, cancellationToken);

        if (user == null)
        {
            throw new KeyNotFoundException("Пользователь не найден.");
        }

        if (user.Balance < totalAmount)
        {
            throw new InvalidOperationException(
                $"Недостаточно средств. На балансе {FormatMoney(user.Balance)}, " +
                $"к оплате {FormatMoney(totalAmount)}.");
        }

        var now = ServerNow;
        if (heldBooking != null) SeatHoldRules.CheckPurchase(heldBooking, userId, session.Id, seatIds, now);
        var finalBlockReason = BookingRules.GetPurchaseBlockReason(session, now);
        if (finalBlockReason != null) throw new InvalidOperationException(finalBlockReason);
        foreach (var ticket in tickets) ticket.VerificationCode ??= TicketVerification.NewCode();

        var booking = heldBooking ?? new Booking
        {
            UserId = user.Id,
            SessionId = session.Id,
            Status = PaidBookingStatus,
            CreatedAt = now,
            Tickets = tickets
        };

        if (heldBooking != null) _context.Tickets.RemoveRange(heldBooking.Tickets.Where(x => x.Status != "active").ToList());
        booking.Status = PaidBookingStatus;
        booking.ExpiresAt = null;
        if (heldBooking == null) _context.Bookings.Add(booking);

        // Для бесплатного сеанса финансовая операция не создаётся:
        // сумма в transactions должна быть положительной.
        if (totalAmount > 0)
        {
            _context.Transactions.Add(new Transaction
            {
                UserId = user.Id,
                Type = "purchase",
                Amount = totalAmount,
                CreatedAt = now,
                Booking = booking
            });
        }

        // Списание с повторной проверкой в самом UPDATE:
        // баланс не может стать отрицательным.
        var updatedRows = await _context.Users
            .Where(x => x.Id == user.Id && x.Balance >= totalAmount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Balance,
                    x => x.Balance - totalAmount),
                cancellationToken);

        if (updatedRows == 0)
        {
            throw new InvalidOperationException("Недостаточно средств на балансе.");
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var response = await BuildBookingResponseAsync(
            booking.Id,
            user.Balance - totalAmount,
            cancellationToken);

        // Письмо с билетами ставится в очередь уже после сохранения покупки.
        response.EmailStatus = EnqueueTicketEmail(booking.Id);

        return response;
    }

    private string EnqueueTicketEmail(long bookingId)
    {
        try
        {
            return _ticketEmailQueue.Enqueue(bookingId) switch
            {
                TicketEmailStatus.Queued => BookingResponse.EmailQueued,
                TicketEmailStatus.NotConfigured => BookingResponse.EmailNotConfigured,
                _ => BookingResponse.EmailFailed
            };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Сбой постановки письма в очередь не отменяет покупку.
            return BookingResponse.EmailFailed;
        }
    }

    public async Task<IReadOnlyList<TicketResponse>> GetMyTicketsAsync(
        long userId,
        CancellationToken cancellationToken = default)
    {
        return await GetTicketResponsesAsync(
            x => x.Booking.UserId == userId,
            cancellationToken);
    }

    public async Task<TicketResponse?> GetTicketAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default)
    {
        // Чтение без отслеживания: ответ всегда отражает состояние базы.
        var ticket = await LoadTicketReadOnlyAsync(ticketId, cancellationToken);

        // Пользователь видит только собственные билеты.
        if (ticket == null ||
            (ticket.Booking.UserId != userId && !allowAnyUser))
        {
            return null;
        }

        return _mapper.Map<TicketResponse>(ticket);
    }

    public async Task<TicketResponse> RefundAsync(
        long userId,
        long ticketId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        var ticketSession = await _context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId)
            .Select(x => new
            {
                x.Booking.UserId,
                x.Booking.SessionId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (ticketSession == null || ticketSession.UserId != userId)
        {
            throw new KeyNotFoundException("Билет не найден.");
        }

        // Тот же порядок блокировок, что и при покупке: сначала сеанс,
        // затем пользователь — так операции не ждут друг друга.
        var session = await LockSessionAsync(
            ticketSession.SessionId,
            cancellationToken);

        if (session == null)
        {
            throw new KeyNotFoundException("Сеанс не найден.");
        }

        await LockUserAsync(userId, cancellationToken);

        var ticket = await LoadTicketAsync(ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new KeyNotFoundException("Билет не найден.");
        }

        // Правило возврата применяется к свежезаблокированному сеансу.
        var blockReason = BookingRules.GetRefundBlockReason(
            ticket.Status == ActiveTicketStatus,
            session,
            AppClock.Now);

        if (blockReason != null)
        {
            throw new InvalidOperationException(blockReason);
        }

        var refundAmount = ticket.Price;

        ticket.Status = RefundedTicketStatus;

        // Если действующих билетов в бронировании не осталось, оно закрывается.
        var hasActiveTickets = await _context.Tickets.AnyAsync(
            x => x.BookingId == ticket.BookingId &&
                 x.Id != ticket.Id &&
                 x.Status == ActiveTicketStatus,
            cancellationToken);

        if (!hasActiveTickets)
        {
            ticket.Booking.Status = CancelledBookingStatus;
        }

        if (refundAmount > 0)
        {
            _context.Transactions.Add(new Transaction
            {
                UserId = userId,
                BookingId = ticket.BookingId,
                Type = "refund",
                Amount = refundAmount,
                CreatedAt = AppClock.Now
            });
        }

        await _context.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Balance,
                    x => x.Balance + refundAmount),
                cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var responses = await GetTicketResponsesAsync(
            x => x.Id == ticketId,
            cancellationToken);

        return responses[0];
    }

    public async Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(
        long userId,
        CancellationToken cancellationToken = default)
    {
        var transactions = await _context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Include(x => x.Booking!)
                .ThenInclude(x => x!.Session)
                .ThenInclude(x => x!.Movie)
            .Include(x => x.Booking!)
                .ThenInclude(x => x!.Tickets)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);

        return _mapper.Map<List<TransactionResponse>>(transactions);
    }

    public async Task<string?> GetVerificationUrlAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId && x.Booking.Status == "paid" && x.Status == ActiveTicketStatus)
            .Select(x => new { x.Booking.UserId, x.VerificationCode })
            .FirstOrDefaultAsync(cancellationToken);

        if (ticket == null || (ticket.UserId != userId && !allowAnyUser))
        {
            return null;
        }

        return BuildVerificationUrl(
            ticketId,
            await EnsureVerificationCodeAsync(ticketId, ticket.VerificationCode, cancellationToken));
    }

    public async Task<TicketDocumentData?> GetTicketDocumentAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default)
    {
        var ticket = await GetTicketAsync(ticketId, userId, allowAnyUser, cancellationToken);

        if (ticket == null || ticket.Status != ActiveTicketStatus)
        {
            return null;
        }

        var code = await EnsureVerificationCodeAsync(ticketId, null, cancellationToken);

        return new TicketDocumentData(
            ticket,
            BuildVerificationUrl(ticketId, code),
            code);
    }

    public async Task<IReadOnlyList<TicketDocumentData>> GetBookingDocumentsAsync(
        long bookingId,
        CancellationToken cancellationToken = default)
    {
        var tickets = await GetTicketResponsesAsync(
            x => x.BookingId == bookingId,
            cancellationToken);

        var storedCodes = await _context.Tickets
            .AsNoTracking()
            .Where(x => x.BookingId == bookingId)
            .ToDictionaryAsync(
                x => x.Id,
                x => x.VerificationCode,
                cancellationToken);

        var documents = new List<TicketDocumentData>(tickets.Count);

        foreach (var ticket in tickets)
        {
            var code = await EnsureVerificationCodeAsync(
                ticket.Id,
                storedCodes.GetValueOrDefault(ticket.Id),
                cancellationToken);

            documents.Add(new TicketDocumentData(
                ticket,
                BuildVerificationUrl(ticket.Id, code),
                code));
        }

        return documents;
    }

    public async Task<string?> GetBookingRecipientAsync(
        long bookingId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .AsNoTracking()
            .Where(x => x.Id == bookingId)
            .Select(x => x.User.Email)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TicketVerificationResponse?> VerifyTicketAsync(
        string? ticketNumber,
        string? code,
        CancellationToken cancellationToken = default)
    {
        if (!TicketVerification.TryParseNumber(ticketNumber, out var ticketId))
        {
            return null;
        }

        var ticket = await LoadTicketReadOnlyAsync(ticketId, cancellationToken);

        // Номер билета последовательный, поэтому одного номера мало:
        // нужен и код из QR-кода.
        if (ticket == null ||
            !TicketVerification.CodeMatches(ticket.VerificationCode, code))
        {
            return null;
        }

        var session = ticket.Booking.Session;
        var now = AppClock.Now;

        var (isValid, message) = ticket.Status != ActiveTicketStatus
            ? (false, "Билет возвращён — недействителен.")
            : session.Status == "cancelled"
                ? (false, "Сеанс отменён. Билет недействителен.")
                : now >= session.StartTime.AddMinutes(session.Movie.DurationMin)
                    ? (false, "Сеанс уже прошёл. Билет недействителен.")
                    : (true, "Билет действителен.");

        return new TicketVerificationResponse
        {
            Valid = isValid,
            Message = message,
            Number = BookingRules.GetTicketNumber(ticket.Id),
            MovieTitle = session.Movie.Title,
            StartTime = session.StartTime,
            CinemaName = session.Hall.Cinema.Name,
            CinemaAddress = session.Hall.Cinema.Address,
            HallName = session.Hall.Name,
            RowNumber = ticket.Seat.RowNumber,
            SeatNumber = ticket.Seat.SeatNumber,
            SeatTypeName = ticket.Seat.SeatType.Name
        };
    }

    public async Task<TicketEmailStatus> RequestTicketEmailAsync(
        long userId,
        long ticketId,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId && (x.Booking.Status == "paid" || x.Booking.Status == "cancelled"))
            .Select(x => new { x.Booking.UserId, x.BookingId })
            .FirstOrDefaultAsync(cancellationToken);

        // Повторно отправить билет может только его владелец.
        if (ticket == null || ticket.UserId != userId)
        {
            throw new KeyNotFoundException("Билет не найден.");
        }

        return _ticketEmailQueue.Enqueue(ticket.BookingId) switch
        {
            TicketEmailStatus.Queued => TicketEmailStatus.Queued,
            TicketEmailStatus.NotConfigured => TicketEmailStatus.NotConfigured,
            _ => TicketEmailStatus.Failed
        };
    }

    public async Task MarkBookingTicketsEmailedAsync(
        long bookingId,
        DateTime sentAt,
        CancellationToken cancellationToken = default)
    {
        // PostgreSQL хранит время с точностью до микросекунды: время
        // округляется заранее, чтобы ответ API совпадал с сохранённым.
        var storedAt = new DateTime(
            sentAt.Ticks - sentAt.Ticks % TimeSpan.TicksPerMicrosecond,
            sentAt.Kind);

        await _context.Bookings
            .Where(x => x.Id == bookingId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.TicketEmailSentAt,
                    storedAt),
                cancellationToken);
    }

    private string BuildVerificationUrl(long ticketId, string code)
    {
        return TicketVerification.BuildUrl(
            _ticketOptions.VerificationBaseUrl,
            BookingRules.GetTicketNumber(ticketId),
            code);
    }

    // Код проверки создаётся при покупке. Билеты, купленные до появления
    // кодов, получают код при первом обращении — все билеты одной покупки
    // можно открыть в PDF и проверить.
    private async Task<string> EnsureVerificationCodeAsync(
        long ticketId,
        string? knownCode,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(knownCode))
        {
            return knownCode;
        }

        var storedCode = await _context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId)
            .Select(x => x.VerificationCode)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(storedCode))
        {
            return storedCode;
        }

        var code = TicketVerification.NewCode();

        // Условие в UPDATE защищает от перезаписи кода параллельным запросом.
        var updatedRows = await _context.Tickets
            .Where(x => x.Id == ticketId &&
                        (x.VerificationCode == null || x.VerificationCode == string.Empty))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.VerificationCode, code),
                cancellationToken);

        if (updatedRows > 0)
        {
            return code;
        }

        // Параллельный запрос успел создать код первым.
        return await _context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId)
            .Select(x => x.VerificationCode)
            .FirstOrDefaultAsync(cancellationToken) ?? code;
    }

    private Task<List<long>> GetTakenSeatIdsAsync(long sessionId, List<long>? seatIds,
        CancellationToken cancellationToken, long? ownBookingId = null)
    {
        var query = _context.Tickets.AsNoTracking().Where(SeatHoldRules.OccupiesSeat(ServerNow))
            .Where(x => x.Booking.SessionId == sessionId);
        if (ownBookingId.HasValue) query = query.Where(x => x.BookingId != ownBookingId.Value);
        if (seatIds != null) query = query.Where(x => seatIds.Contains(x.SeatId));
        return query.Select(x => x.SeatId).ToListAsync(cancellationToken);
    }

    // Блокирует строку сеанса и возвращает его актуальные данные.
    private async Task<Session?> LockSessionAsync(
        long sessionId,
        CancellationToken cancellationToken)
    {
        var sessions = await _context.Sessions
            .FromSqlInterpolated(
                $"SELECT * FROM sessions WHERE id = {sessionId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return sessions.FirstOrDefault();
    }

    private async Task<User?> LockUserAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        var users = await _context.Users
            .FromSqlInterpolated(
                $"SELECT * FROM users WHERE id = {userId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return users.FirstOrDefault();
    }

    // Загружает билет для изменения (возврат): экземпляр отслеживается
    // контекстом и сохраняется через SaveChanges.
    private Task<Ticket?> LoadTicketAsync(
        long ticketId,
        CancellationToken cancellationToken)
    {
        return WithTicketDetails(_context.Tickets)
            .FirstOrDefaultAsync(
                x => x.Id == ticketId,
                cancellationToken);
    }

    // Тот же набор данных для чтения, но без отслеживания.
    private Task<Ticket?> LoadTicketReadOnlyAsync(
        long ticketId,
        CancellationToken cancellationToken)
    {
        return WithTicketDetails(_context.Tickets.AsNoTracking())
            .FirstOrDefaultAsync(
                x => x.Id == ticketId,
                cancellationToken);
    }

    private static IQueryable<Ticket> WithTicketDetails(IQueryable<Ticket> tickets)
    {
        return tickets
            .Where(x => x.Booking.Status == "paid" || x.Booking.Status == "cancelled")
            .Include(x => x.Seat)
                .ThenInclude(x => x.SeatType)
            .Include(x => x.Booking)
                .ThenInclude(x => x.Session)
                .ThenInclude(x => x.Movie)
            .Include(x => x.Booking)
                .ThenInclude(x => x.Session)
                .ThenInclude(x => x.Hall)
                .ThenInclude(x => x.Cinema);
    }

    private async Task<List<TicketResponse>> GetTicketResponsesAsync(
        Expression<Func<Ticket, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var tickets = await _context.Tickets
            .AsNoTracking()
            .Where(predicate)
            .Where(x => x.Booking.Status == "paid" || x.Booking.Status == "cancelled")
            .Include(x => x.Seat)
                .ThenInclude(x => x.SeatType)
            .Include(x => x.Booking)
                .ThenInclude(x => x.Session)
                .ThenInclude(x => x.Movie)
            .Include(x => x.Booking)
                .ThenInclude(x => x.Session)
                .ThenInclude(x => x.Hall)
                .ThenInclude(x => x.Cinema)
            .OrderByDescending(x => x.Booking.Session.StartTime)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        return _mapper.Map<List<TicketResponse>>(tickets);
    }

    private async Task<BookingResponse> BuildBookingResponseAsync(
        long bookingId,
        decimal balance,
        CancellationToken cancellationToken)
    {
        var tickets = await GetTicketResponsesAsync(
            x => x.BookingId == bookingId,
            cancellationToken);

        var first = tickets[0];

        return new BookingResponse
        {
            BookingId = bookingId,
            SessionId = first.SessionId,
            MovieTitle = first.MovieTitle,
            StartTime = first.StartTime,
            CinemaName = first.CinemaName,
            HallName = first.HallName,
            TotalAmount = tickets.Sum(x => x.Price),
            Balance = balance,
            Tickets = tickets
        };
    }

    private static string FormatMoney(decimal amount)
    {
        return $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} BYN";
    }
}
