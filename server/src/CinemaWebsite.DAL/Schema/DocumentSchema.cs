namespace CinemaWebsite.DAL.Schema;

public static class DocumentSchema
{
    public const string Create = """
        CREATE TABLE IF NOT EXISTS public.documents (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            movie_id bigint NOT NULL REFERENCES public.movies(id) ON DELETE RESTRICT,
            bucket_name varchar(63) NOT NULL,
            object_key varchar(200) NOT NULL,
            document_type varchar(20) NOT NULL,
            original_file_name varchar(255) NOT NULL,
            content_type varchar(100) NOT NULL,
            size_bytes bigint NOT NULL,
            is_primary boolean NOT NULL DEFAULT false,
            created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CONSTRAINT documents_size_check CHECK (size_bytes > 0),
            CONSTRAINT documents_type_bucket_check CHECK (
                (document_type = 'poster' AND bucket_name = 'movie-posters') OR
                (document_type = 'still' AND bucket_name = 'movie-stills') OR
                (document_type = 'trailer' AND bucket_name = 'movie-trailers'))
        );
        CREATE UNIQUE INDEX IF NOT EXISTS documents_object_idx ON public.documents(bucket_name, object_key);
        CREATE INDEX IF NOT EXISTS documents_movie_type_idx ON public.documents(movie_id, document_type);
        CREATE UNIQUE INDEX IF NOT EXISTS documents_primary_idx ON public.documents(movie_id, document_type) WHERE is_primary;
        """;
}
