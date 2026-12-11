
BEGIN;

-- Тестовое расписание: 3 сеанса в день, 5 дней.
-- Расписание начинается с завтрашнего дня.
-- Если будущие активные сеансы уже существуют,
-- повторное заполнение не выполняется.

DO $$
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

    WITH schedule(day_offset, start_at, movie_title, base_price) AS (
        VALUES
            (0, TIME '10:00', 'Годзилла: Минус ноль', 15.00),
            (0, TIME '14:00', 'Голодные игры: Рассвет жатвы', 15.00),
            (0, TIME '18:00', 'Рокки — это я', 12.00),

            (1, TIME '10:00', 'Увидеть всё', 12.00),
            (1, TIME '14:00', 'Эбенезер', 12.00),
            (1, TIME '18:00', 'Годзилла: Минус ноль', 15.00),

            (2, TIME '10:00', 'Голодные игры: Рассвет жатвы', 15.00),
            (2, TIME '14:00', 'Рокки — это я', 12.00),
            (2, TIME '18:00', 'Увидеть всё', 12.00),

            (3, TIME '10:00', 'Эбенезер', 12.00),
            (3, TIME '14:00', 'Годзилла: Минус ноль', 15.00),
            (3, TIME '18:00', 'Голодные игры: Рассвет жатвы', 15.00),

            (4, TIME '10:00', 'Рокки — это я', 12.00),
            (4, TIME '14:00', 'Увидеть всё', 12.00),
            (4, TIME '18:00', 'Эбенезер', 12.00)
    ),
    sessions_to_insert AS (
        SELECT
            m.id AS movie_id,
            h.id AS hall_id,
            CURRENT_DATE + 1 + s.day_offset + s.start_at AS start_time,
            CURRENT_DATE + 1 + s.day_offset + s.start_at
                + make_interval(mins => m.duration_min) AS end_time,
            s.base_price
        FROM schedule s
        JOIN public.movies m
            ON m.title = s.movie_title
        JOIN public.halls h
            ON h.name = 'Зал 1'
        JOIN public.cinemas c
            ON c.id = h.cinema_id
           AND c.name = 'SoCinema'
    )
    INSERT INTO public.sessions (
        movie_id,
        hall_id,
        start_time,
        end_time,
        base_price,
        status
    )
    SELECT
        s.movie_id,
        s.hall_id,
        s.start_time,
        s.end_time,
        s.base_price,
        'active'
    FROM sessions_to_insert s;

END $$;

COMMIT;
