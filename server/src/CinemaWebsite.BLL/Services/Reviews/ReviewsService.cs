using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CinemaWebsite.BLL.Services.Reviews;

public sealed record ReviewResponse(long Id, string Author, int Rating, string Text, DateTime CreatedAt, DateTime UpdatedAt);
public sealed record ReviewsResponse(List<ReviewResponse> Items, int Total, double? AverageRating, int Page, ReviewResponse? MyReview, bool CanReview);

public sealed class ReviewsService(CinemaWebsiteDatabaseContext db, TimeProvider clock)
{
    private static ReviewResponse Response(Review review) => new(review.Id, review.User.FirstName + " " + review.User.LastName,
        review.Rating, review.Text, review.CreatedAt, review.UpdatedAt);

    public async Task<ReviewsResponse> GetAsync(long movieId, long? userId, int page, CancellationToken token)
    {
        if (!await db.Movies.AnyAsync(x => x.Id == movieId, token)) throw new KeyNotFoundException("Фильм не найден.");
        page = Math.Clamp(page, 1, 100000);
        var query = db.Reviews.AsNoTracking().Where(x => x.MovieId == movieId);
        var count = await query.CountAsync(token);
        var average = await query.Select(x => (double?)x.Rating).AverageAsync(token);
        var reviews = await query.Include(x => x.User).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 10).Take(10).ToListAsync(token);
        var mine = userId.HasValue ? await query.Include(x => x.User).FirstOrDefaultAsync(x => x.UserId == userId, token) : null;
        var eligible = userId.HasValue && await db.Tickets.AnyAsync(ReviewRules.EligibleTicket(userId.Value, movieId, AppClock.FromUtc(clock.GetUtcNow().UtcDateTime)), token);
        return new(reviews.Select(Response).ToList(), count, average, page, mine == null ? null : Response(mine), eligible);
    }

    public async Task WriteAsync(long movieId, long userId, ReviewRequest request, bool editing, CancellationToken token)
    {
        await new ReviewRequestValidator().ValidateAndThrowAsync(request, token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // The user lock also serializes concurrent submissions and ticket refunds.
        await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {userId} FOR UPDATE").AsNoTracking().ToListAsync(token);
        if (!await db.Movies.AnyAsync(x => x.Id == movieId, token)) throw new KeyNotFoundException("Фильм не найден.");
        var now = clock.GetUtcNow().UtcDateTime;
        var eligible = await db.Tickets.AnyAsync(ReviewRules.EligibleTicket(userId, movieId, AppClock.FromUtc(now)), token);
        var review = await db.Reviews.FirstOrDefaultAsync(x => x.UserId == userId && x.MovieId == movieId, token);
        ReviewRules.CheckWrite(eligible, review, userId, editing);
        if (review == null)
        {
            review = new Review { UserId = userId, MovieId = movieId, CreatedAt = now };
            db.Reviews.Add(review);
        }
        review.Rating = request.Rating;
        review.Text = request.Text.Trim();
        review.UpdatedAt = now;
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: "23505", ConstraintName: "reviews_user_movie_idx" })
        { throw new InvalidOperationException("Вы уже оставили отзыв. Используйте редактирование."); }
        await transaction.CommitAsync(token);
    }
}
