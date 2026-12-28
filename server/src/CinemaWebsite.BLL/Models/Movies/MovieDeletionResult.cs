namespace CinemaWebsite.BLL.Models.Movies;

public enum MovieDeletionResult
{
    Deleted,
    NotFound,
    HasDependencies
}
