using System.Security.Claims;
using System.Text.Json;
using CinemaWebsite.Api.Controllers.Tickets;
using CinemaWebsite.Api.Services.Email;
using CinemaWebsite.BLL;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Auth;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.BLL.Services.Users;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;

namespace CinemaWebsite.Tests.Integration;

/// <summary>
/// Электронный билет на настоящей базе: код проверки, публичная проверка,
/// данные для PDF и отправка на почту через настоящий SMTP-диалог
/// (локальный сервер вместо Gmail).
/// </summary>
public sealed class TicketDocumentsIntegrationTests : PostgresTestBase
{
    private const string ActiveStatus = "active";

    public TicketDocumentsIntegrationTests(PostgresFixture fixture)
        : base(fixture)
    {
    }

    private async Task<string> GetStoredCodeAsync(long ticketId)
    {
        await using var context = CreateContext();

        return await context.Tickets
            .AsNoTracking()
            .Where(x => x.Id == ticketId)
            .Select(x => x.VerificationCode!)
            .SingleAsync();
    }

    private async Task<string> RegisterUserAsync(IAuthService auth)
    {
        var email = $"{Guid.NewGuid():N}@gmail.com";

        var response = await auth.RegisterAsync(new RegisterRequest
        {
            FirstName = "Анна",
            LastName = "Тестова",
            Email = email,
            Password = "Cinema-Test-2026!"
        });

        Assert.NotEmpty(response.AccessToken);

        return email;
    }

    // 1. У каждого билета свой случайный код проверки.
    [PostgresFact]
    public async Task Purchase_ShouldCreateUniqueVerificationCode_ForEveryTicket()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var first = await GetTestSeatAsync(1, 1);
        var second = await GetTestSeatAsync(1, 2);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { first.Id, second.Id }
            });

        var codes = new List<string>();

        foreach (var ticket in booking.Tickets)
        {
            // Код проверки не входит в обычный ответ о билете: пользователь
            // получает его только в QR-коде и PDF своего билета.
            Assert.DoesNotContain(
                typeof(TicketResponse).GetProperties(),
                property => property.Name.Contains("Verification"));

            codes.Add(await GetStoredCodeAsync(ticket.Id));
        }

        Assert.Equal(2, codes.Count);
        Assert.Equal(2, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[0123456789ABCDEFGHJKMNPQRSTVWXYZ]{16}$", code));
    }

    // 2. Ссылка для QR-кода доступна только владельцу.
    [PostgresFact]
    public async Task GetVerificationUrlAsync_ShouldBeAvailableOnlyToOwner()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);

        var ticketId = booking.Tickets[0].Id;

        var url = await Bookings.GetVerificationUrlAsync(ticketId, owner.Id);

        Assert.NotNull(url);
        Assert.Contains("ticket=" + booking.Tickets[0].Number, url);
        Assert.Contains("code=" + await GetStoredCodeAsync(ticketId), url);
        Assert.StartsWith("http", url);

        // Чужой билет: ссылки нет.
        Assert.Null(await Bookings.GetVerificationUrlAsync(ticketId, stranger.Id));
        Assert.Null(await Bookings.GetVerificationUrlAsync(999999999, owner.Id));
    }

    // 3. Покупка сообщает статус письма; сбой почты не отменяет покупку.
    [PostgresTheory]
    [InlineData(true, false, BookingResponse.EmailQueued)]
    [InlineData(false, false, BookingResponse.EmailNotConfigured)]
    [InlineData(true, true, BookingResponse.EmailFailed)]
    public async Task Purchase_ShouldReportEmailStatus_AndAlwaysComplete(
        bool isMailConfigured,
        bool doesQueueFail,
        string expectedStatus)
    {
        var queue = new RecordingTicketEmailQueue
        {
            IsConfigured = isMailConfigured,
            EnqueueError = doesQueueFail
                ? new InvalidOperationException("Очередь недоступна.")
                : null
        };

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<ITicketEmailQueue>(queue));

        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var bookings = scope.ServiceProvider.GetRequiredService<IBookingService>();

        var booking = await bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        Assert.Equal(expectedStatus, booking.EmailStatus);
        Assert.Equal(90.00m, await GetBalanceAsync(user.Id));
        Assert.Single(await GetBookingsAsync(user.Id));
    }

    // 4. Покупка ставит письмо в очередь после сохранения.
    [PostgresFact]
    public async Task Purchase_ShouldEnqueueBookingForEmail()
    {
        var queue = new RecordingTicketEmailQueue();

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<ITicketEmailQueue>(queue));

        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var bookings = scope.ServiceProvider.GetRequiredService<IBookingService>();

        var booking = await bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        Assert.Equal(new long[] { booking.BookingId }, queue.BookingIds.ToArray());
    }

    // 5. Публичная проверка: действующий билет, неверный код, возвращённый билет.
    [PostgresFact]
    public async Task VerifyTicketAsync_ShouldCheckCodeAndStatus()
    {
        var user = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(user.Id);
        var ticket = booking.Tickets[0];

        var code = await GetStoredCodeAsync(ticket.Id);

        var result = await Bookings.VerifyTicketAsync(ticket.Number, code);

        Assert.NotNull(result);
        Assert.True(result.Valid);
        Assert.Equal("Билет действителен.", result.Message);
        Assert.Equal(ticket.Number, result.Number);
        Assert.Equal(ticket.MovieTitle, result.MovieTitle);
        Assert.Equal(ticket.StartTime, result.StartTime);
        Assert.Equal(ticket.CinemaName, result.CinemaName);
        Assert.Equal(ticket.HallName, result.HallName);
        Assert.Equal(ticket.RowNumber, result.RowNumber);
        Assert.Equal(ticket.SeatNumber, result.SeatNumber);
        Assert.Equal(ticket.SeatTypeName, result.SeatTypeName);

        // По одному номеру билета проверить нельзя.
        Assert.Null(await Bookings.VerifyTicketAsync(ticket.Number, null));
        Assert.Null(await Bookings.VerifyTicketAsync(ticket.Number, "0000000000000000"));

        // Код другого билета не подходит.
        var otherBooking = await PurchaseSingleTicketAsync(user.Id);
        var otherCode = await GetStoredCodeAsync(otherBooking.Tickets[0].Id);

        Assert.Null(await Bookings.VerifyTicketAsync(ticket.Number, otherCode));

        // Возвращённый билет — недействителен.
        await Bookings.RefundAsync(user.Id, ticket.Id);

        var refunded = await Bookings.VerifyTicketAsync(ticket.Number, code);

        Assert.NotNull(refunded);
        Assert.False(refunded.Valid);
        Assert.Contains("возвращён", refunded.Message);
    }

    // 6. Сеанс отменён или уже прошёл — билет недействителен.
    [PostgresTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VerifyTicketAsync_ShouldInvalidateTicket_WhenSessionIsCancelledOrOver(
        bool isCancelled)
    {
        var user = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(user.Id);
        var ticket = booking.Tickets[0];
        var code = await GetStoredCodeAsync(ticket.Id);

        await using (var context = CreateContext())
        {
            if (isCancelled)
            {
                await context.Sessions
                    .Where(x => x.Id == booking.SessionId)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(x => x.Status, "cancelled"));
            }
            else
            {
                var start = await NextPastStartAsync();

                await context.Sessions
                    .Where(x => x.Id == booking.SessionId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.StartTime, start)
                        .SetProperty(x => x.EndTime, start.AddHours(2)));
            }
        }

        var result = await Bookings.VerifyTicketAsync(ticket.Number, code);

        Assert.NotNull(result);
        Assert.False(result.Valid);
        Assert.Contains(
            isCancelled ? "Сеанс отменён" : "Сеанс уже прошёл",
            result.Message);
    }

    // 7. В ответе проверки нет личных данных владельца.
    [PostgresFact]
    public async Task VerifyTicketAsync_ShouldNotExposeOwnerPersonalData()
    {
        var email = $"{Guid.NewGuid():N}@gmail.com";
        long userId;

        await using (var context = CreateContext())
        {
            var role = await context.Roles.SingleAsync(x => x.Name == "user");

            var user = new User
            {
                RoleId = role.Id,
                FirstName = "Секретное",
                LastName = "Фамилия",
                Email = email,
                Phone = "+375291234567",
                PasswordHash = "integration-test",
                Balance = 100m,
                CreatedAt = DateTime.SpecifyKind(
                    DateTime.UnixEpoch,
                    DateTimeKind.Unspecified)
            };

            context.Users.Add(user);
            await context.SaveChangesAsync();

            userId = user.Id;
        }

        var booking = await PurchaseSingleTicketAsync(userId);
        var ticket = booking.Tickets[0];

        var result = await Bookings.VerifyTicketAsync(
            ticket.Number,
            await GetStoredCodeAsync(ticket.Id));

        Assert.NotNull(result);

        // Состав полей ответа фиксирован: только сведения о сеансе и месте.
        Assert.Equal(
            new[]
            {
                "Valid", "Message", "Number", "MovieTitle", "StartTime",
                "CinemaName", "CinemaAddress", "HallName", "RowNumber",
                "SeatNumber", "SeatTypeName"
            }.OrderBy(name => name, StringComparer.Ordinal),
            typeof(TicketVerificationResponse).GetProperties()
                .Select(property => property.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray());

        var json = JsonSerializer.Serialize(result);

        Assert.DoesNotContain(email, json);
        Assert.DoesNotContain("Секретное", json);
        Assert.DoesNotContain("+375", json);
    }

    // 8. Данные для PDF доступны владельцу и содержат ссылку с кодом.
    [PostgresFact]
    public async Task GetTicketDocumentAsync_ShouldReturnTicketWithVerificationData()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);
        var ticketId = booking.Tickets[0].Id;

        var document = await Bookings.GetTicketDocumentAsync(ticketId, owner.Id);

        Assert.NotNull(document);
        Assert.Equal(ticketId, document.Ticket.Id);
        Assert.Equal(await GetStoredCodeAsync(ticketId), document.VerificationCode);
        Assert.EndsWith(
            "ticket=" + booking.Tickets[0].Number + "&code=" + document.VerificationCode,
            document.VerificationUrl);

        Assert.Null(await Bookings.GetTicketDocumentAsync(ticketId, stranger.Id));
        Assert.NotNull(await Bookings.GetTicketDocumentAsync(
            ticketId,
            stranger.Id,
            allowAnyUser: true));

        // Все билеты покупки — одно письмо, один PDF.
        var documents = await Bookings.GetBookingDocumentsAsync(booking.BookingId);

        Assert.Equal(booking.Tickets.Count, documents.Count);
        Assert.Equal(owner.Email, await Bookings.GetBookingRecipientAsync(booking.BookingId));
    }

    // 9. Билеты, купленные до появления кодов, получают код при первом обращении.
    [PostgresFact]
    public async Task GetVerificationUrlAsync_ShouldCreateCode_ForLegacyTicketWithoutCode()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        long ticketId;

        await using (var context = CreateContext())
        {
            var booking = new Booking
            {
                UserId = user.Id,
                SessionId = session.Id,
                Status = "paid",
                CreatedAt = DateTime.SpecifyKind(
                    DateTime.UnixEpoch,
                    DateTimeKind.Unspecified),
                Tickets =
                {
                    new Ticket
                    {
                        SeatId = seat.Id,
                        Status = ActiveStatus,
                        Price = 10m,
                        VerificationCode = null
                    }
                }
            };

            context.Bookings.Add(booking);
            await context.SaveChangesAsync();

            ticketId = booking.Tickets.First().Id;
        }

        var url = await Bookings.GetVerificationUrlAsync(ticketId, user.Id);

        Assert.NotNull(url);

        // При повторном обращении код тот же — QR-код не меняется.
        var secondUrl = await Bookings.GetVerificationUrlAsync(ticketId, user.Id);

        Assert.Equal(url, secondUrl);

        var code = await GetStoredCodeAsync(ticketId);

        Assert.Equal(TicketVerification.CodeLength, code.Length);
        Assert.True((await Bookings.VerifyTicketAsync(
            BookingRules.GetTicketNumber(ticketId),
            code))!.Valid);
    }

    // 10. Повторная отправка доступна только владельцу.
    [PostgresFact]
    public async Task RequestTicketEmailAsync_ShouldEnqueueOnlyForOwner()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);
        var ticketId = booking.Tickets[0].Id;

        var status = await Bookings.RequestTicketEmailAsync(owner.Id, ticketId);

        Assert.Equal(TicketEmailStatus.Queued, status);
        Assert.Contains(booking.BookingId, Fixture.EmailQueue.BookingIds);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Bookings.RequestTicketEmailAsync(stranger.Id, ticketId));

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Bookings.RequestTicketEmailAsync(owner.Id, 999999999));
    }

    // 11. Отметка об отправке видна в списке билетов.
    [PostgresFact]
    public async Task MarkBookingTicketsEmailedAsync_ShouldSetSentTimeForAllTicketsOfBooking()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var first = await GetTestSeatAsync(1, 1);
        var second = await GetTestSeatAsync(1, 2);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { first.Id, second.Id } });

        Assert.All(booking.Tickets, ticket => Assert.Null(ticket.EmailSentAt));

        var sentAt = AppClock.Now;

        await Bookings.MarkBookingTicketsEmailedAsync(booking.BookingId, sentAt);

        var tickets = await Bookings.GetMyTicketsAsync(user.Id);

        Assert.Equal(2, tickets.Count);

        // Колонка ticket_email_sent_at — timestamp без зоны: PostgreSQL хранит
        // время с точностью до микросекунды, DateTime — до 100 нс. Проверено
        // прямым экспериментом с тестовой базой: Npgsql отбрасывает до 9
        // последних тиков при записи. Сравниваем с допуском в одну микросекунду.
        Assert.All(tickets, ticket =>
            Assert.True(
                Math.Abs((ticket.EmailSentAt!.Value - sentAt).Ticks)
                    < TimeSpan.TicksPerMicrosecond,
                $"Время отправки не совпало: {ticket.EmailSentAt:O} ≠ {sentAt:O}"));
    }

    // 12. Сквозной сценарий: регистрация → пополнение → покупка → письмо
    //     с PDF на настоящий SMTP-сервер → проверка → возврат → повторная
    //     отправка только действующих билетов.
    [PostgresFact]
    public async Task FullFlow_ShouldEmailTickets_AndInvalidateRefundedTicket()
    {
        await using var smtp = FakeSmtpServer.Start();

        using var scope = Fixture.CreateScope((services, _) =>
            services.AddSingleton<ITicketMailer>(new SmtpTicketMailer(smtp.CreateOptions())));

        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var profile = scope.ServiceProvider.GetRequiredService<IProfileService>();
        var bookings = scope.ServiceProvider.GetRequiredService<IBookingService>();
        var emailService = scope.ServiceProvider.GetRequiredService<ITicketEmailService>();

        var email = await RegisterUserAsync(auth);
        long userId;

        await using (var context = CreateContext())
        {
            userId = await context.Users
                .Where(x => x.Email == email)
                .Select(x => x.Id)
                .SingleAsync();
        }

        Assert.Equal(50.00m, await profile.TopUpBalanceAsync(
            userId,
            new BalanceTopUpRequest { Amount = 50m }));

        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var firstSeat = await GetTestSeatAsync(1, 1);
        var secondSeat = await GetTestSeatAsync(1, 2);

        var booking = await bookings.PurchaseAsync(
            userId,
            new BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { firstSeat.Id, secondSeat.Id }
            });

        // До покупки писем не было.
        Assert.Empty(smtp.Messages);

        Assert.True(await emailService.SendBookingTicketsAsync(booking.BookingId));

        var message = Assert.Single(smtp.Messages);

        Assert.Equal(email, message.To.Mailboxes.Single().Address);
        Assert.Contains(booking.Tickets[0].MovieTitle, message.Subject);

        var attachment = Assert.Single(message.Attachments.OfType<MimePart>());

        Assert.Equal($"tickets-{booking.BookingId}.pdf", attachment.FileName);

        var pdf = await ReadAttachmentAsync(attachment);

        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(pdf));

        foreach (var ticket in booking.Tickets)
        {
            Assert.Contains(ticket.Number, message.HtmlBody);
        }

        // Отправка отмечена только после успешной передачи письма.
        var tickets = await bookings.GetMyTicketsAsync(userId);

        Assert.All(tickets, ticket => Assert.NotNull(ticket.EmailSentAt));

        // Возврат одного билета: он недействителен, второй действует.
        var refundedTicket = booking.Tickets[0];
        var activeTicket = booking.Tickets[1];

        await bookings.RefundAsync(userId, refundedTicket.Id);

        var refunded = await bookings.VerifyTicketAsync(
            refundedTicket.Number,
            await GetStoredCodeAsync(refundedTicket.Id));

        var active = await bookings.VerifyTicketAsync(
            activeTicket.Number,
            await GetStoredCodeAsync(activeTicket.Id));

        Assert.False(refunded!.Valid);
        Assert.True(active!.Valid);

        // Повторная отправка: в письме только действующий билет.
        Assert.True(await emailService.SendBookingTicketsAsync(booking.BookingId));

        var secondMessage = smtp.Messages[1];

        Assert.Contains(activeTicket.Number, secondMessage.HtmlBody);
        Assert.DoesNotContain(refundedTicket.Number, secondMessage.HtmlBody);

        var secondPdf = await ReadAttachmentAsync(
            Assert.Single(secondMessage.Attachments.OfType<MimePart>()));

        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(secondPdf));
        Assert.NotEqual(pdf, secondPdf);
    }

    // 13. Сбой отправки не удаляет билеты и не ставит отметку об отправке.
    [PostgresFact]
    public async Task SendBookingTicketsAsync_ShouldNotChangeData_WhenMailServerFails()
    {
        await using var smtp = FakeSmtpServer.Start();

        smtp.RejectAuthentication = true;

        using var scope = Fixture.CreateScope((services, _) =>
            services.AddSingleton<ITicketMailer>(new SmtpTicketMailer(smtp.CreateOptions())));

        var user = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(user.Id);

        var emailService = scope.ServiceProvider.GetRequiredService<ITicketEmailService>();

        await Assert.ThrowsAnyAsync<Exception>(
            () => emailService.SendBookingTicketsAsync(booking.BookingId));

        var tickets = await Bookings.GetMyTicketsAsync(user.Id);

        Assert.Single(tickets);
        Assert.Null(tickets[0].EmailSentAt);
        Assert.Equal(ActiveStatus, tickets[0].Status);
    }

    // 14. Когда все билеты возвращены, письмо не отправляется.
    [PostgresFact]
    public async Task SendBookingTicketsAsync_ShouldSkip_WhenAllTicketsAreRefunded()
    {
        var mailer = new RecordingTicketMailer();

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<ITicketMailer>(mailer));

        var user = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(user.Id);

        await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        var isSent = await scope.ServiceProvider
            .GetRequiredService<ITicketEmailService>()
            .SendBookingTicketsAsync(booking.BookingId);

        Assert.False(isSent);
        Assert.Empty(mailer.Sent);
    }

    // 15. Контроллер: при неверном номере или коде ответ 200 с valid=false.
    [PostgresFact]
    public async Task VerifyEndpoint_ShouldReturnInvalidMessage_WhenTicketIsNotFound()
    {
        using var scope = Fixture.CreateScope();

        var controller = CreateController(scope.ServiceProvider, userId: 1);

        var result = await controller.Verify(
            "CW-000000999",
            "7Q4KCM9D2XHJP6ZR",
            CancellationToken.None);

        var json = JsonSerializer.SerializeToElement(
            Assert.IsType<OkObjectResult>(result).Value);

        Assert.False(json.GetProperty("valid").GetBoolean());
        Assert.Contains("не найден", json.GetProperty("message").GetString());
    }

    // 16. Контроллер повторной отправки: очередь, незаданная почта,
    //     возвращённый билет.
    [PostgresFact]
    public async Task SendEmailEndpoint_ShouldReturnStatusByQueueResult()
    {
        var owner = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);
        var ticketId = booking.Tickets[0].Id;

        var queue = new RecordingTicketEmailQueue();

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<ITicketEmailQueue>(queue));

        var controller = CreateController(scope.ServiceProvider, owner.Id);

        var accepted = Assert.IsType<AcceptedResult>(
            await controller.SendEmail(ticketId, CancellationToken.None));

        Assert.Equal(
            BookingResponse.EmailQueued,
            GetJson(accepted.Value).GetProperty("emailStatus").GetString());

        // Почта не настроена: понятный ответ 409, без ошибки сервера.
        queue.IsConfigured = false;

        var notConfigured = Assert.IsType<ConflictObjectResult>(
            await controller.SendEmail(ticketId, CancellationToken.None));

        Assert.Contains("не настроена", GetJson(notConfigured.Value).GetProperty("message").GetString());

        // Возвращённый билет не отправляется.
        queue.IsConfigured = true;

        await Bookings.RefundAsync(owner.Id, ticketId);

        var refunded = Assert.IsType<ConflictObjectResult>(
            await controller.SendEmail(ticketId, CancellationToken.None));

        Assert.Contains("возвращён", GetJson(refunded.Value).GetProperty("message").GetString());

        Assert.Equal(new long[] { booking.BookingId }, queue.BookingIds.ToArray());
    }

    // 17. Контроллер: владелец получает QR-код и PDF своего билета.
    [PostgresFact]
    public async Task TicketEndpoints_ShouldReturnQrCodeAndPdf_ForOwner()
    {
        var owner = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);
        var ticketId = booking.Tickets[0].Id;

        using var scope = Fixture.CreateScope();

        var controller = CreateController(scope.ServiceProvider, owner.Id);

        var qrCode = Assert.IsType<FileContentResult>(
            await controller.GetQrCode(ticketId, CancellationToken.None));

        Assert.Equal("image/png", qrCode.ContentType);

        // В изображении — ссылка проверки именно этого билета.
        var expectedUrl = $"ticket={booking.Tickets[0].Number}&code=" +
                          await GetStoredCodeAsync(ticketId);

        var decoded = QrCodeDecoder.DecodeAll(qrCode.FileContents);

        Assert.Contains(decoded, url => url.EndsWith(expectedUrl));

        var pdf = Assert.IsType<FileContentResult>(
            await controller.DownloadPdf(ticketId, CancellationToken.None));

        Assert.Equal("application/pdf", pdf.ContentType);
        Assert.Equal($"ticket-{booking.Tickets[0].Number}.pdf", pdf.FileDownloadName);
        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(pdf.FileContents));
    }

    // 18. Контроллер: чужой билет недоступен для ссылки, PDF и отправки.
    [PostgresFact]
    public async Task TicketEndpoints_ShouldHideAnotherUsersTicket()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var booking = await PurchaseSingleTicketAsync(owner.Id);
        var ticketId = booking.Tickets[0].Id;

        using var scope = Fixture.CreateScope();

        var controller = CreateController(scope.ServiceProvider, stranger.Id);

        Assert.IsType<NotFoundObjectResult>(
            await controller.GetQrCode(ticketId, CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(
            await controller.DownloadPdf(ticketId, CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(
            await controller.SendEmail(ticketId, CancellationToken.None));
    }

    private static JsonElement GetJson(object? value)
    {
        return JsonSerializer.SerializeToElement(value);
    }

    // Контроллер с пользователем из токена: идентификатор берётся из claims.
    private TicketsController CreateController(IServiceProvider provider, long userId)
    {
        var controller = new TicketsController(
            provider.GetRequiredService<IBookingService>(),
            provider.GetRequiredService<ITicketDocumentService>(),
            provider.GetRequiredService<ITicketQrCodeService>());

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) },
                    "Testing"))
            }
        };

        return controller;
    }

    private async Task<BookingResponse> PurchaseSingleTicketAsync(long userId)
    {
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        return await Bookings.PurchaseAsync(
            userId,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });
    }

    private static async Task<byte[]> ReadAttachmentAsync(MimePart attachment)
    {
        using var stream = new MemoryStream();

        await Assert.IsType<MimeContent>(attachment.Content).DecodeToAsync(stream);

        return stream.ToArray();
    }
}
