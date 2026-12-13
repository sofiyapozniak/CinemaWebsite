using System.IO.Compression;
using System.Text;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Читает пиксели из PNG без внешних библиотек: нужно, чтобы проверить
/// содержимое QR-кода по настоящему изображению, а не по байтам файла.
/// Поддерживаются форматы, в которых сохраняются QR-коды и тестовые
/// изображения: глубина 1, 2, 4 или 8 бит, без чересстрочной развёртки.
/// </summary>
public sealed class PngImage
{
    private static readonly byte[] Signature =
        { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private readonly int _bitDepth;
    private readonly int _colorType;
    private readonly int _bitsPerPixel;
    private readonly byte[] _palette;
    private readonly byte[] _rows;

    private PngImage(
        int width,
        int height,
        int bitDepth,
        int colorType,
        byte[] palette,
        byte[] rows)
    {
        Width = width;
        Height = height;
        _bitDepth = bitDepth;
        _colorType = colorType;
        _palette = palette;
        _rows = rows;

        var channels = colorType switch
        {
            0 => 1,
            2 => 3,
            3 => 1,
            4 => 2,
            6 => 4,
            _ => throw new NotSupportedException("Тип цвета PNG не поддерживается.")
        };

        _bitsPerPixel = channels * bitDepth;
    }

    public int Width { get; }

    public int Height { get; }

    public static PngImage Parse(byte[] png)
    {
        if (!png.AsSpan(0, 8).SequenceEqual(Signature))
        {
            throw new InvalidDataException("Это не PNG-файл.");
        }

        var width = 0;
        var height = 0;
        var bitDepth = 0;
        var colorType = 0;
        var palette = Array.Empty<byte>();
        var compressed = new MemoryStream();

        var position = 8;

        while (position + 12 <= png.Length)
        {
            var length = ReadInt32(png, position);
            var type = Encoding.ASCII.GetString(png, position + 4, 4);
            var dataStart = position + 8;

            switch (type)
            {
                case "IHDR":
                    width = ReadInt32(png, dataStart);
                    height = ReadInt32(png, dataStart + 4);
                    bitDepth = png[dataStart + 8];
                    colorType = png[dataStart + 9];

                    if (png[dataStart + 12] != 0)
                    {
                        throw new NotSupportedException("Чересстрочный PNG не поддерживается.");
                    }

                    break;

                case "PLTE":
                    palette = png.AsSpan(dataStart, length).ToArray();
                    break;

                case "IDAT":
                    compressed.Write(png, dataStart, length);
                    break;
            }

            position = dataStart + length + 4;
        }

        compressed.Position = 0;

        using var decompressed = new MemoryStream();

        using (var zlib = new ZLibStream(compressed, CompressionMode.Decompress))
        {
            zlib.CopyTo(decompressed);
        }

        var raw = decompressed.ToArray();
        var channels = colorType switch
        {
            0 or 3 => 1,
            2 => 3,
            4 => 2,
            6 => 4,
            _ => throw new NotSupportedException("Тип цвета PNG не поддерживается.")
        };

        var bitsPerPixel = channels * bitDepth;
        var stride = (width * bitsPerPixel + 7) / 8;
        var filterBytes = Math.Max(1, bitsPerPixel / 8);
        var rows = new byte[stride * height];

        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var currentOffset = y * stride;

            for (var index = 0; index < stride; index++)
            {
                var rawByte = raw[y * (stride + 1) + 1 + index];
                var left = index >= filterBytes ? rows[currentOffset + index - filterBytes] : (byte)0;
                var up = y > 0 ? rows[currentOffset - stride + index] : (byte)0;
                var upLeft = y > 0 && index >= filterBytes
                    ? rows[currentOffset - stride + index - filterBytes]
                    : (byte)0;

                rows[currentOffset + index] = filter switch
                {
                    0 => rawByte,
                    1 => (byte)(rawByte + left),
                    2 => (byte)(rawByte + up),
                    3 => (byte)(rawByte + ((left + up) / 2)),
                    4 => (byte)(rawByte + Paeth(left, up, upLeft)),
                    _ => throw new InvalidDataException("Неизвестный фильтр PNG.")
                };
            }
        }

        return new PngImage(width, height, bitDepth, colorType, palette, rows);
    }

    // Тёмный ли пиксель: так QR-код проверяется независимо от палитры.
    public bool IsDark(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        var stride = (Width * _bitsPerPixel + 7) / 8;
        var rowOffset = y * stride;

        if (_colorType == 3)
        {
            var index = ReadSample(rowOffset, x);

            if ((index + 1) * 3 > _palette.Length)
            {
                throw new InvalidDataException("Индекс вне палитры PNG.");
            }

            return Brightness(
                _palette[index * 3],
                _palette[index * 3 + 1],
                _palette[index * 3 + 2]) < 128;
        }

        var samplesPerPixel = _bitsPerPixel / _bitDepth;

        var first = ReadSample(rowOffset, x * samplesPerPixel);

        return _colorType switch
        {
            0 => first < (1 << _bitDepth) / 2,
            2 => Brightness(
                first,
                ReadSample(rowOffset, x * samplesPerPixel + 1),
                ReadSample(rowOffset, x * samplesPerPixel + 2)) < 128,
            4 => first < (1 << _bitDepth) / 2,
            6 => Brightness(
                first,
                ReadSample(rowOffset, x * samplesPerPixel + 1),
                ReadSample(rowOffset, x * samplesPerPixel + 2)) < 128,
            _ => throw new NotSupportedException("Тип цвета PNG не поддерживается.")
        };
    }

    private int ReadSample(int rowOffset, int sampleIndex)
    {
        if (_bitDepth == 8)
        {
            return _rows[rowOffset + sampleIndex];
        }

        var bitPosition = sampleIndex * _bitDepth;
        var byteIndex = rowOffset + bitPosition / 8;
        var shift = 8 - _bitDepth - bitPosition % 8;

        return (_rows[byteIndex] >> shift) & ((1 << _bitDepth) - 1);
    }

    private static int Brightness(int red, int green, int blue)
    {
        return (red + green + blue) / 3;
    }

    private static int Paeth(byte left, byte up, byte upLeft)
    {
        var estimate = left + up - upLeft;
        var distanceLeft = Math.Abs(estimate - left);
        var distanceUp = Math.Abs(estimate - up);
        var distanceUpLeft = Math.Abs(estimate - upLeft);

        if (distanceLeft <= distanceUp && distanceLeft <= distanceUpLeft)
        {
            return left;
        }

        return distanceUp <= distanceUpLeft ? up : upLeft;
    }

    private static int ReadInt32(byte[] bytes, int offset)
    {
        return (bytes[offset] << 24) | (bytes[offset + 1] << 16) |
               (bytes[offset + 2] << 8) | bytes[offset + 3];
    }
}
