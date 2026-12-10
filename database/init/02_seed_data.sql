
-- Начальные данные для базы данных CinemaWebsite

BEGIN;

-- =========================================
-- 1. Роли пользователей
-- =========================================

INSERT INTO public.roles (name)
VALUES
    ('user'),
    ('admin');


-- =========================================
-- 2. Типы мест
-- =========================================

INSERT INTO public.seat_types (name, price_coefficient)
VALUES
    ('Стандарт', 1.00),
    ('Комфорт', 1.20),
    ('VIP', 1.50);


-- =========================================
-- 3. Жанры фильмов
-- =========================================

INSERT INTO public.genres (name)
VALUES
    ('Комедия'),
    ('Драма'),
    ('Ужасы'),
    ('Фантастика'),
    ('Боевик'),
    ('Мультфильм'),
    ('Триллер'),
    ('Мелодрама'),
    ('Документальный'),
    ('Биография'),
    ('Фэнтези');


-- =========================================
-- 4. Кинотеатр SoCinema
-- =========================================

WITH new_cinema AS (
    INSERT INTO public.cinemas (
        name,
        address,
        phone,
        email,
        working_hours
    )
    VALUES (
        'SoCinema',
        'г. Гродно, пр-т Янки Купалы, 87',
        NULL,
        NULL,
        '10:00-23:00'
    )
    RETURNING id
)
INSERT INTO public.halls (cinema_id, name)
SELECT id, 'Зал 1'
FROM new_cinema;


-- =========================================
-- 5. Места в зале
-- Демонстрационная планировка:
-- 5 рядов по 10 мест
-- 1-3 ряды — Стандарт
-- 4 ряд — Комфорт
-- 5 ряд — VIP
-- =========================================

INSERT INTO public.seats (
    hall_id,
    seat_type_id,
    row_number,
    seat_number,
    pos_x,
    pos_y
)
SELECT
    h.id,
    st.id,
    r.row_num,
    s.seat_num,
    s.seat_num,
    r.row_num
FROM public.halls h
JOIN public.cinemas c ON c.id = h.cinema_id
CROSS JOIN generate_series(1, 5) AS r(row_num)
CROSS JOIN generate_series(1, 10) AS s(seat_num)
JOIN public.seat_types st
    ON st.name = CASE
        WHEN r.row_num <= 3 THEN 'Стандарт'
        WHEN r.row_num = 4 THEN 'Комфорт'
        ELSE 'VIP'
    END
WHERE c.name = 'SoCinema'
  AND h.name = 'Зал 1';


-- =========================================
-- 6. Фильмы
-- Период проката: 01.12.2026 - 31.12.2026
-- =========================================

INSERT INTO public.movies (
    title,
    description,
    duration_min,
    age_rating,
    release_year,
    poster_url,
    original_title,
    country,
    director,
    actors,
    trailer_url,
    rental_start,
    rental_end
)
VALUES

(
    'Годзилла: Минус ноль',
    'После разрушительных событий Япония пытается восстановиться, но появляется новая угроза — Годзилла.',
    135,
    'R',
    2026,
    '/posters/godzilla.jpg',
    'Godzilla Minus Zero',
    'Япония',
    'Такаси Ямадзаки',
    'Рюносукэ Камики, Минaми Хамабэ, Хидэтака Ёсиока',
    NULL,
    CURRENT_DATE,
    CURRENT_DATE + 30
),

(
    'Голодные игры: Рассвет жатвы',
    'История Хеймитча Абернати и событий Второй квартальной бойни, происходящих за 24 года до первых Голодных игр.',
    158,
    'PG-13',
    2026,
    '/posters/hunger-games.jpg',
    'The Hunger Games: Sunrise on the Reaping',
    'США',
    'Фрэнсис Лоуренс',
    'Джозеф Зада, Маккенна Грейс, Джесси Племонс, Рэйф Файнс, Эль Фаннинг',
    NULL,
    CURRENT_DATE,
    CURRENT_DATE + 30
),

(
    'Рокки — это я',
    'История актёра, который верил в себя и стремился не только написать историю Рокки, но и самому сыграть легендарного боксёра.',
    128,
    'PG-13',
    2026,
    '/posters/i-play-rocky.jpg',
    'I Play Rocky',
    'США',
    'Питер Фаррелли',
    'Стивен Джеймс, Энтони Ипполито, Анна-София Робб',
    NULL,
    CURRENT_DATE,
    CURRENT_DATE + 30
),

(
    'Увидеть всё',
    'Документальный фильм о жизни Элизабет Холмс и её отношениях, снятый Натаном Филдером и Лэнсом Оппенгеймом.',
    174,
    'R',
    2026,
    '/posters/you-can-see-everything.jpg',
    'You Can See Everything',
    'США',
    'Натан Филдер, Лэнс Оппенгейм',
    'Элизабет Холмс, Натан Филдер, Лэнс Оппенгейм',
    NULL,
    CURRENT_DATE,
    CURRENT_DATE + 30
),

(
    'Эбенезер',
    'Эбенезер Скрудж сталкивается с тремя духами Рождества, которые дают ему последний шанс изменить свою жизнь.',
    115,
    'PG-13',
    2026,
    '/posters/ebenezer.jpg',
    'Ebenezer',
    'США',
    'Тай Уэст',
    'Джонни Депп, Руперт Гринт, Андреа Райзборо, Сэм Клафлин, Дейзи Ридли',
    NULL,
    CURRENT_DATE,
    CURRENT_DATE + 30
);


-- =========================================
-- 7. Связи фильмов с жанрами
-- =========================================

INSERT INTO public.movie_genres (movie_id, genre_id)
SELECT m.id, g.id
FROM (
    VALUES
        ('Годзилла: Минус ноль', 'Фантастика'),
        ('Годзилла: Минус ноль', 'Боевик'),

        ('Голодные игры: Рассвет жатвы', 'Боевик'),
        ('Голодные игры: Рассвет жатвы', 'Фантастика'),
        ('Голодные игры: Рассвет жатвы', 'Драма'),

        ('Рокки — это я', 'Драма'),
        ('Рокки — это я', 'Биография'),

        ('Увидеть всё', 'Документальный'),

        ('Эбенезер', 'Фэнтези'),
        ('Эбенезер', 'Комедия'),
        ('Эбенезер', 'Драма')
) AS movie_genre(movie_title, genre_name)
JOIN public.movies m ON m.title = movie_genre.movie_title
JOIN public.genres g ON g.name = movie_genre.genre_name;



-- =========================================
-- 8. Тестовое расписание сеансов
-- 3 сеанса в день в течение 5 дней.
-- Каждый фильм показывается 3 раза.
-- =========================================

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
    h.id,
    CURRENT_DATE + schedule.day_offset + schedule.start_at,
    CURRENT_DATE + schedule.day_offset + schedule.start_at
        + make_interval(mins => m.duration_min),
    schedule.base_price,
    'active'
FROM (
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
) AS schedule(day_offset, start_at, movie_title, base_price)
JOIN public.movies m
    ON m.title = schedule.movie_title
JOIN public.halls h
    ON h.name = 'Зал 1'
JOIN public.cinemas c
    ON c.id = h.cinema_id
   AND c.name = 'SoCinema';

COMMIT;
