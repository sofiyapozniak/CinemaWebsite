
BEGIN;

-- Тестовое расписание: 3 сеанса в день (10:00, 14:00, 18:00), 14 дней.
-- Расписание начинается с завтрашнего дня.
-- Если будущие активные сеансы уже существуют,
-- повторное заполнение не выполняется.
-- Скрипты инициализации PostgreSQL выполняются только на пустом томе,
-- поэтому на уже существующих базах расписание дополняет API при запуске
-- (CinemaWebsite.BLL.Services.Sessions.ScheduleService) по тем же правилам.

DO $$
DECLARE
    day_count integer := 14;
    start_times constant TIME[] := ARRAY[TIME '10:00', TIME '14:00', TIME '18:00'];
    slot_count integer := array_length(start_times, 1);
    hall_id_value bigint;
    movie_ids bigint[];
    movie_count integer;
    session_date date;
    session_start timestamp;
    day_offset integer;
    slot_index integer;
    movie_index integer;
BEGIN
    IF EXISTS (
        SELECT 1
        FROM public.sessions
        WHERE status = 'active'
          AND start_time >= CURRENT_DATE
    ) THEN
        RAISE NOTICE 'Будущие активные сеансы уже существуют. Заполнение пропущено.';
        RETURN;
    END IF;

    SELECT h.id
    INTO hall_id_value
    FROM public.halls h
    JOIN public.cinemas c ON c.id = h.cinema_id
    WHERE c.name = 'SoCinema'
      AND h.name = 'Зал 1'
    LIMIT 1;

    IF hall_id_value IS NULL THEN
        RAISE NOTICE 'Зал не найден. Заполнение расписания пропущено.';
        RETURN;
    END IF;

    SELECT array_agg(m.id ORDER BY m.id)
    INTO movie_ids
    FROM public.movies m;

    IF movie_ids IS NULL THEN
        RAISE NOTICE 'Фильмы не найдены. Заполнение расписания пропущено.';
        RETURN;
    END IF;

    movie_count := array_length(movie_ids, 1);

    FOR day_offset IN 0 .. day_count - 1 LOOP
        session_date := CURRENT_DATE + 1 + day_offset;

        FOR slot_index IN 0 .. slot_count - 1 LOOP
            -- Фильмы чередуются по слотам, чтобы каждый день показывали разные.
            movie_index := (day_offset * slot_count + slot_index) % movie_count + 1;
            session_start := session_date::timestamp + start_times[slot_index + 1];

            -- Вечерний сеанс (18:00) дороже остальных.
            -- Если фильм вне периода проката, берётся первый фильм в прокате.
            INSERT INTO public.sessions (
                movie_id,
                hall_id,
                start_time,
                end_time,
                base_price,
                status
            )
            SELECT
                m.id,
                hall_id_value,
                session_start,
                session_start + make_interval(mins => m.duration_min),
                CASE WHEN slot_index = slot_count - 1 THEN 15.00 ELSE 12.00 END,
                'active'
            FROM LATERAL (
                SELECT m2.id, m2.duration_min
                FROM public.movies m2
                WHERE session_date BETWEEN m2.rental_start AND m2.rental_end
                ORDER BY (m2.id = movie_ids[movie_index]) DESC, m2.id
                LIMIT 1
            ) m
            WHERE NOT EXISTS (
                SELECT 1
                FROM public.sessions s
                WHERE s.hall_id = hall_id_value
                  AND s.status = 'active'
                  AND tsrange(s.start_time, s.end_time, '[)') && tsrange(
                        session_start,
                        session_start + make_interval(mins => m.duration_min),
                        '[)')
            );
        END LOOP;
    END LOOP;
END $$;

COMMIT;
