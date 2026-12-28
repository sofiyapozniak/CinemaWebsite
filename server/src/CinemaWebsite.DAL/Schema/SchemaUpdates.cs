using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.DAL.Schema;

/// <summary>
/// Идемпотентные изменения схемы для баз, созданных до появления
/// соответствующих столбцов. Скрипты инициализации PostgreSQL выполняются
/// только на пустом томе, поэтому дополнения схемы применяются при старте API.
/// Все изменения только добавляют объекты и безопасны для существующих данных:
/// новые столбцы допускают пустое значение, поэтому существующие строки
/// остаются нетронутыми.
/// </summary>
public static class SchemaUpdates
{
    // Статус билета: active — действующий, refunded — возвращён.
    private const string AddTicketStatus = """
        ALTER TABLE public.tickets
            ADD COLUMN IF NOT EXISTS status character varying(20) NOT NULL DEFAULT 'active';

        DO $schema_update$
        BEGIN
            IF NOT EXISTS (
                SELECT 1
                FROM pg_constraint
                WHERE conname = 'tickets_status_check'
                  AND conrelid = 'public.tickets'::regclass
            ) THEN
                ALTER TABLE public.tickets
                    ADD CONSTRAINT tickets_status_check
                    CHECK (status IN ('active', 'refunded'));
            END IF;
        END $schema_update$;
        """;

    // Фотография профиля пользователя.
    private const string AddUserAvatar = """
        ALTER TABLE public.users
            ADD COLUMN IF NOT EXISTS avatar_url character varying(255);
        """;

    // Случайный код проверки билета: попадает в QR-код, поэтому по одному
    // номеру билета (он последовательный) проверить или подобрать билет нельзя.
    private const string AddTicketVerificationCode = """
        ALTER TABLE public.tickets
            ADD COLUMN IF NOT EXISTS verification_code character varying(64);

        CREATE UNIQUE INDEX IF NOT EXISTS tickets_verification_code_idx
            ON public.tickets (verification_code)
            WHERE verification_code IS NOT NULL;
        """;

    // Когда билеты бронирования последний раз успешно отправлены на почту.
    private const string AddBookingEmailSentAt = """
        ALTER TABLE public.bookings
            ADD COLUMN IF NOT EXISTS ticket_email_sent_at timestamp without time zone;
        """;

    private static readonly string[] Scripts =
    {
        DocumentSchema.Create,
        ReviewSchema.Create,
        AddTicketStatus,
        AddUserAvatar,
        AddTicketVerificationCode,
        AddBookingEmailSentAt
    };

    public static async Task ApplyAsync(
        CinemaWebsiteDatabaseContext context,
        CancellationToken cancellationToken = default)
    {
        foreach (var script in Scripts)
        {
            await context.Database.ExecuteSqlRawAsync(script, cancellationToken);
        }
    }
}
