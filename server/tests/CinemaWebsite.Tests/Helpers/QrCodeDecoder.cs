using System.Text;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Читает текст из QR-кода по изображению — независимо от библиотеки,
/// которая этот код создала. Так тесты проверяют настоящее содержимое
/// кода (ссылку проверки билета), а не только размер файла.
/// Без исправления ошибок и только для версий 1–9: их создаёт приложение.
/// </summary>
public static class QrCodeDecoder
{
    private const string Alphanumeric = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    // Уровень коррекции M: для версий 1–9 — число блоков и размер блока
    // данных в каждой группе (стандарт QR-кодов).
    private static readonly (int Count, int Data)[][] DataBlocks =
    {
        Array.Empty<(int Count, int Data)>(),
        new[] { (1, 16) },
        new[] { (1, 28) },
        new[] { (1, 44) },
        new[] { (2, 32) },
        new[] { (2, 43) },
        new[] { (4, 27) },
        new[] { (4, 31) },
        new[] { (2, 38), (2, 39) },
        new[] { (3, 36), (2, 37) }
    };

    // Все тексты, которые читаются из кода при каждой из восьми масок.
    // Правильная маска даёт исходный текст, остальные — бессмыслицу
    // или ничего.
    public static IReadOnlyList<string> DecodeAll(byte[] png)
    {
        var image = PngImage.Parse(png);
        var matrix = ReadMatrix(image);

        var size = matrix.GetLength(0);
        var version = (size - 17) / 4;

        if (version < 1 || version > DataBlocks.Length - 1)
        {
            return Array.Empty<string>();
        }

        var functionModules = BuildFunctionModuleMask(size, version);
        var dataModules = ReadDataModules(matrix, functionModules);
        var results = new List<string>();

        for (var mask = 0; mask < 8; mask++)
        {
            var bits = dataModules
                .Select(module => module.IsDark != IsMasked(mask, module.X, module.Y))
                .ToArray();

            var text = ParseSegments(ToCodewords(bits), version, DataBlocks[version]);

            if (text != null)
            {
                results.Add(text);
            }
        }

        return results;
    }

    // Сетка модулей находится по верхнему левому указателю: ширина его
    // верхней строки равна семи модулям.
    private static bool[,] ReadMatrix(PngImage image)
    {
        var top = -1;
        var left = -1;

        for (var y = 0; y < image.Height && top < 0; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                if (image.IsDark(x, y))
                {
                    top = y;
                    left = x;

                    break;
                }
            }
        }

        if (top < 0)
        {
            throw new InvalidDataException("В изображении нет тёмных пикселей.");
        }

        var runLength = 0;

        while (left + runLength < image.Width && image.IsDark(left + runLength, top))
        {
            runLength++;
        }

        if (runLength % 7 != 0)
        {
            throw new InvalidDataException("Не удалось определить размер модуля QR-кода.");
        }

        var scale = runLength / 7;
        var border = left / scale;
        var size = image.Width / scale - border * 2;

        var matrix = new bool[size, size];

        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                matrix[row, column] = image.IsDark(
                    left + column * scale + scale / 2,
                    top + row * scale + scale / 2);
            }
        }

        return matrix;
    }

    // Модули, которые не несут данных: указатели, разделители, временные
    // и выравнивающие шаблоны, служебные поля.
    private static bool[,] BuildFunctionModuleMask(int size, int version)
    {
        var mask = new bool[size, size];

        void Fill(int rowFrom, int columnFrom, int rowTo, int columnTo)
        {
            for (var row = rowFrom; row <= rowTo; row++)
            {
                for (var column = columnFrom; column <= columnTo; column++)
                {
                    mask[row, column] = true;
                }
            }
        }

        Fill(0, 0, 8, 8);
        Fill(0, size - 8, 8, size - 1);
        Fill(size - 8, 0, size - 1, 8);

        Fill(6, 0, 6, size - 1);
        Fill(0, 6, size - 1, 6);

        var centers = version == 1
            ? new[] { 6 }
            : version <= 6
                ? new[] { 6, size - 7 }
                : new[] { 6, size - 13, size - 7 };

        foreach (var rowCenter in centers)
        {
            foreach (var columnCenter in centers)
            {
                // Шаблоны, попадающие на указатели, в коде отсутствуют.
                var overlapsFinder =
                    (rowCenter == 6 && (columnCenter == 6 || columnCenter == size - 7)) ||
                    (rowCenter == size - 7 && columnCenter == 6);

                if (!overlapsFinder)
                {
                    Fill(rowCenter - 2, columnCenter - 2, rowCenter + 2, columnCenter + 2);
                }
            }
        }

        return mask;
    }

    // Данные читаются справа налево парами столбцов, зигзагом снизу вверх
    // и сверху вниз; столбец временного шаблона пропускается.
    private static List<(int X, int Y, bool IsDark)> ReadDataModules(
        bool[,] matrix,
        bool[,] functionModules)
    {
        var size = matrix.GetLength(0);
        var modules = new List<(int X, int Y, bool IsDark)>();
        var upward = true;

        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var step = 0; step < size; step++)
            {
                var row = upward ? size - 1 - step : step;

                for (var column = 0; column < 2; column++)
                {
                    var x = right - column;

                    if (!functionModules[row, x])
                    {
                        modules.Add((x, row, matrix[row, x]));
                    }
                }
            }

            upward = !upward;
        }

        return modules;
    }

    private static bool IsMasked(int mask, int x, int y)
    {
        return mask switch
        {
            0 => (x + y) % 2 == 0,
            1 => y % 2 == 0,
            2 => x % 3 == 0,
            3 => (x + y) % 3 == 0,
            4 => (y / 2 + x / 3) % 2 == 0,
            5 => (x * y) % 2 + (x * y) % 3 == 0,
            6 => ((x * y) % 2 + (x * y) % 3) % 2 == 0,
            _ => ((x + y) % 2 + (x * y) % 3) % 2 == 0
        };
    }

    private static byte[] ToCodewords(bool[] bits)
    {
        var codewords = new byte[bits.Length / 8];

        for (var index = 0; index < codewords.Length; index++)
        {
            var value = 0;

            for (var bit = 0; bit < 8; bit++)
            {
                value = (value << 1) | (bits[index * 8 + bit] ? 1 : 0);
            }

            codewords[index] = (byte)value;
        }

        return codewords;
    }

    // Кодовые слова данных чередуются по одному от каждого блока по кругу.
    private static byte[] Deinterleave(byte[] codewords, (int Count, int Data)[] groups)
    {
        var blocks = new List<List<byte>>();

        foreach (var group in groups)
        {
            for (var index = 0; index < group.Count; index++)
            {
                blocks.Add(new List<byte>(group.Data));
            }
        }

        var offset = 0;

        for (var index = 0; index < blocks.Max(block => block.Capacity); index++)
        {
            foreach (var block in blocks)
            {
                if (index < block.Capacity)
                {
                    block.Add(codewords[offset++]);
                }
            }
        }

        return blocks.SelectMany(block => block).ToArray();
    }

    private static string? ParseSegments(
        byte[] codewords,
        int version,
        (int Count, int Data)[] groups)
    {
        var data = Deinterleave(codewords, groups);
        var position = 0;

        int Read(int count)
        {
            if (position + count > data.Length * 8)
            {
                return -1;
            }

            var value = 0;

            for (var index = 0; index < count; index++)
            {
                var bit = (data[(position + index) / 8] >> (7 - (position + index) % 8)) & 1;

                value = (value << 1) | bit;
            }

            position += count;

            return value;
        }

        var text = new StringBuilder();
        var shortVersion = version < 10;

        while (data.Length * 8 - position >= 4)
        {
            var mode = Read(4);

            switch (mode)
            {
                case 0:
                    // Терминатор.
                    return text.ToString();

                case 1:
                {
                    // Цифровой режим: три цифры в 10 битах.
                    var count = Read(shortVersion ? 10 : 12);

                    if (count < 0)
                    {
                        return null;
                    }

                    while (count >= 3)
                    {
                        var value = Read(10);

                        if (value < 0 || value >= 1000)
                        {
                            return null;
                        }

                        text.Append(value.ToString("D3"));
                        count -= 3;
                    }

                    if (count == 2)
                    {
                        var value = Read(7);

                        if (value < 0 || value >= 100)
                        {
                            return null;
                        }

                        text.Append(value.ToString("D2"));
                    }
                    else if (count == 1)
                    {
                        var value = Read(4);

                        if (value < 0 || value >= 10)
                        {
                            return null;
                        }

                        text.Append(value);
                    }

                    break;
                }

                case 2:
                {
                    // Буквенно-цифровой режим: пара символов в 11 битах.
                    var count = Read(shortVersion ? 9 : 11);

                    if (count < 0)
                    {
                        return null;
                    }

                    while (count >= 2)
                    {
                        var value = Read(11);

                        if (value < 0 || value >= Alphanumeric.Length * Alphanumeric.Length)
                        {
                            return null;
                        }

                        text.Append(Alphanumeric[value / Alphanumeric.Length]);
                        text.Append(Alphanumeric[value % Alphanumeric.Length]);
                        count -= 2;
                    }

                    if (count == 1)
                    {
                        var value = Read(6);

                        if (value < 0 || value >= Alphanumeric.Length)
                        {
                            return null;
                        }

                        text.Append(Alphanumeric[value]);
                    }

                    break;
                }

                case 4:
                {
                    // Байтовый режим.
                    var count = Read(shortVersion ? 8 : 16);

                    if (count < 0)
                    {
                        return null;
                    }

                    var bytes = new byte[count];

                    for (var index = 0; index < count; index++)
                    {
                        var value = Read(8);

                        if (value < 0)
                        {
                            return null;
                        }

                        bytes[index] = (byte)value;
                    }

                    text.Append(Encoding.Latin1.GetString(bytes));

                    break;
                }

                default:
                    return null;
            }
        }

        return text.ToString();
    }
}
