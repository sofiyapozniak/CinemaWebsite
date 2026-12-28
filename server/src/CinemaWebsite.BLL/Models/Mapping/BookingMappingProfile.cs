using AutoMapper;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Transactions;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class BookingMappingProfile : Profile
{
    public BookingMappingProfile()
    {
        CreateMap<Session, SessionSeatsResponse>()
            .ForMember(x => x.ServerNow, o => o.Ignore())
            .ForMember(x => x.HoldExpiresAt, o => o.Ignore())
            .ForMember(x => x.HoldBookingId, o => o.Ignore())
            .ForMember(destination => destination.SessionId,
                options => options.MapFrom(source => source.Id))
            .ForMember(destination => destination.CinemaName,
                options => options.MapFrom(source => source.Hall.Cinema.Name))
            .ForMember(destination => destination.HallName,
                options => options.MapFrom(source => source.Hall.Name))
            .ForMember(destination => destination.IsBookable,
                options => options.MapFrom(source =>
                    BookingRules.GetPurchaseBlockReason(source, AppClock.Now) == null))
            .ForMember(destination => destination.UnavailableReason,
                options => options.MapFrom(source =>
                    BookingRules.GetPurchaseBlockReason(source, AppClock.Now)))
            .ForMember(destination => destination.Seats,
                options => options.Ignore());

        // Цена зависит от сеанса, поэтому заполняется в BookingService.
        CreateMap<Seat, SeatResponse>()
            .ForMember(x => x.State, o => o.Ignore())
            .ForMember(destination => destination.SeatTypeName,
                options => options.MapFrom(source => source.SeatType.Name))
            .ForMember(destination => destination.PriceCoefficient,
                options => options.MapFrom(source => source.SeatType.PriceCoefficient))
            .ForMember(destination => destination.Price,
                options => options.Ignore())
            .ForMember(destination => destination.IsTaken,
                options => options.Ignore());

        CreateMap<Ticket, TicketResponse>()
            .ForMember(destination => destination.Number,
                options => options.MapFrom(source =>
                    BookingRules.GetTicketNumber(source.Id)))
            .ForMember(destination => destination.SessionId,
                options => options.MapFrom(source => source.Booking.Session.Id))
            .ForMember(destination => destination.MovieTitle,
                options => options.MapFrom(source => source.Booking.Session.Movie.Title))
            .ForMember(destination => destination.PosterUrl,
                options => options.MapFrom(source => source.Booking.Session.Movie.MediaPosterUrl))
            .ForMember(destination => destination.StartTime,
                options => options.MapFrom(source => source.Booking.Session.StartTime))
            .ForMember(destination => destination.CinemaName,
                options => options.MapFrom(source => source.Booking.Session.Hall.Cinema.Name))
            .ForMember(destination => destination.CinemaAddress,
                options => options.MapFrom(source => source.Booking.Session.Hall.Cinema.Address))
            .ForMember(destination => destination.HallName,
                options => options.MapFrom(source => source.Booking.Session.Hall.Name))
            .ForMember(destination => destination.RowNumber,
                options => options.MapFrom(source => source.Seat.RowNumber))
            .ForMember(destination => destination.SeatNumber,
                options => options.MapFrom(source => source.Seat.SeatNumber))
            .ForMember(destination => destination.SeatTypeName,
                options => options.MapFrom(source => source.Seat.SeatType.Name))
            .ForMember(destination => destination.CanRefund,
                options => options.MapFrom(source =>
                    BookingRules.GetRefundBlockReason(
                        source.Status == "active",
                        source.Booking.Session,
                        AppClock.Now) == null))
            .ForMember(destination => destination.RefundBlockReason,
                options => options.MapFrom(source =>
                    BookingRules.GetRefundBlockReason(
                        source.Status == "active",
                        source.Booking.Session,
                        AppClock.Now)))
            .ForMember(destination => destination.EmailSentAt,
                options => options.MapFrom(source =>
                    source.Booking.TicketEmailSentAt));

        CreateMap<Transaction, TransactionResponse>()
            .ForMember(destination => destination.IsIncome,
                options => options.MapFrom(source =>
                    source.Type == "top_up" || source.Type == "refund"))
            .ForMember(destination => destination.Description,
                options => options.MapFrom(source => TransactionText.Describe(source)));
    }
}
