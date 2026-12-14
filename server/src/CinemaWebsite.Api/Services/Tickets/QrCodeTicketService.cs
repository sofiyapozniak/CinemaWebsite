using CinemaWebsite.BLL.Services.Bookings;
using Net.Codecrete.QrCodeGenerator;

namespace CinemaWebsite.Api.Services.Tickets;

/// <summary>
/// QR-код в PNG без внешних зависимостей от графической системы:
/// библиотека работает одинаково на Windows и в контейнере Linux.
/// </summary>
public class QrCodeTicketService : ITicketQrCodeService
{
    // Размер одного модуля в пикселях.
    private const int Scale = 10;

    // Белая рамка вокруг кода: по стандарту не меньше 4 модулей,
    // иначе камера может не распознать код рядом с тёмным фоном.
    private const int Border = 4;

    public byte[] CreatePng(string payload)
    {
        var qrCode = QrCode.EncodeText(payload, QrCode.Ecc.Medium);

        return qrCode.ToPngBitmap(Border, Scale);
    }
}
