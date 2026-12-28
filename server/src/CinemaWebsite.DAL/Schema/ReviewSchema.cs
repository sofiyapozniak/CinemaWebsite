namespace CinemaWebsite.DAL.Schema;

public static class ReviewSchema
{
    public const string Create = """
        CREATE TABLE IF NOT EXISTS public.reviews (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            movie_id bigint NOT NULL REFERENCES public.movies(id) ON DELETE RESTRICT,
            user_id bigint NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
            rating integer NOT NULL CHECK (rating BETWEEN 1 AND 10),
            text varchar(3000) NOT NULL CHECK (length(btrim(text)) BETWEEN 1 AND 3000),
            created_at timestamp with time zone NOT NULL,
            updated_at timestamp with time zone NOT NULL,
            CONSTRAINT reviews_dates_check CHECK (updated_at >= created_at)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS reviews_user_movie_idx ON public.reviews(user_id, movie_id);
        CREATE INDEX IF NOT EXISTS reviews_movie_date_idx ON public.reviews(movie_id, created_at DESC, id DESC);
        CREATE INDEX IF NOT EXISTS reviews_created_at_idx ON public.reviews(created_at);
        """;
}
