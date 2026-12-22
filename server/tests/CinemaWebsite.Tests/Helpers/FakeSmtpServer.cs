using System.Net;
using System.Net.Sockets;
using System.Text;
using CinemaWebsite.Api.Services.Email;
using MimeKit;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Минимальный SMTP-сервер для тестов: слушает свободный локальный порт,
/// принимает письма по протоколу SMTP без шифрования и сохраняет их.
/// Проверяется настоящий диалог MailKit с сервером (EHLO, AUTH, MAIL, RCPT,
/// DATA), но без выхода в интернет и без учётных данных Gmail.
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private const string Crlf = "\r\n";

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _acceptLoop;
    private readonly List<Task> _clients = new();
    private readonly List<MimeMessage> _messages = new();
    private readonly List<(string UserName, string Password)> _authentications = new();
    private readonly object _sync = new();

    private FakeSmtpServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();

        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _acceptLoop = AcceptClientsAsync();
    }

    public int Port { get; }

    public bool RejectQuit { get; set; }

    private volatile bool _rejectAuthentication;

    // Имитирует неверный пароль приложения: сервер отклоняет вход.
    public bool RejectAuthentication
    {
        get => _rejectAuthentication;
        set => _rejectAuthentication = value;
    }

    public IReadOnlyList<MimeMessage> Messages
    {
        get
        {
            lock (_sync)
            {
                return _messages.ToList();
            }
        }
    }

    public IReadOnlyList<(string UserName, string Password)> Authentications
    {
        get
        {
            lock (_sync)
            {
                return _authentications.ToList();
            }
        }
    }

    public static FakeSmtpServer Start()
    {
        return new FakeSmtpServer();
    }

    // Настройки, как в приложении: те же поля приходят из переменных окружения.
    // Значения демонстрационные.
    public SmtpOptions CreateOptions()
    {
        return new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = Port,
            UserName = "cinema.tests@gmail.com",
            Password = "demo-app-password",
            FromAddress = "cinema.tests@gmail.com",
            Security = "None"
        };
    }

    private async Task AcceptClientsAsync()
    {
        try
        {
            while (!_stopping.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stopping.Token);

                lock (_sync)
                {
                    _clients.Add(HandleClientAsync(client));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Сервер останавливается.
        }
        catch (SocketException)
        {
            // Сокет закрыт при остановке.
        }
        catch (ObjectDisposedException)
        {
            // То же самое.
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using var _ = client;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);

        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        try
        {
            var stream = client.GetStream();

            await WriteResponseAsync(stream, "220 localhost FakeSMTP ready", timeout.Token);

            while (true)
            {
                var line = await ReadLineAsync(stream, timeout.Token);

                if (line == null)
                {
                    return;
                }

                var command = line.ToUpperInvariant();

                if (command.StartsWith("EHLO") || command.StartsWith("HELO"))
                {
                    await WriteResponseAsync(
                        stream,
                        "250-localhost" + Crlf +
                        "250-AUTH PLAIN LOGIN" + Crlf +
                        "250 OK",
                        timeout.Token);
                }
                else if (command.StartsWith("AUTH"))
                {
                    if (!await HandleAuthAsync(stream, line, timeout.Token))
                    {
                        return;
                    }
                }
                else if (command.StartsWith("DATA"))
                {
                    await WriteResponseAsync(
                        stream,
                        "354 End data with <CR><LF>.<CR><LF>",
                        timeout.Token);

                    var raw = await ReadMessageAsync(stream, timeout.Token);

                    if (raw == null)
                    {
                        return;
                    }

                    var buffer = new MemoryStream();

                    foreach (var messageLine in raw)
                    {
                        buffer.Write(messageLine);
                        buffer.Write(Encoding.UTF8.GetBytes(Crlf));
                    }

                    buffer.Position = 0;

                    var message = MimeMessage.Load(buffer);

                    lock (_sync)
                    {
                        _messages.Add(message);
                    }

                    await WriteResponseAsync(stream, "250 OK: queued", timeout.Token);
                }
                else if (command.StartsWith("QUIT"))
                {
                    await WriteResponseAsync(stream, RejectQuit ? "500 QUIT failed" : "221 Bye", timeout.Token);

                    return;
                }
                else if (command.StartsWith("STARTTLS"))
                {
                    await WriteResponseAsync(
                        stream,
                        "454 TLS not available due to temporary reason",
                        timeout.Token);
                }
                else
                {
                    // MAIL FROM, RCPT TO, RSET, NOOP.
                    await WriteResponseAsync(stream, "250 OK", timeout.Token);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Клиент отключился или сервер остановлен.
        }
        catch (IOException)
        {
            // Клиент закрыл соединение.
        }
        catch (SocketException)
        {
            // То же самое.
        }
    }

    // Возвращает false, если соединение нужно закрыть.
    private async Task<bool> HandleAuthAsync(
        NetworkStream stream,
        string commandLine,
        CancellationToken cancellationToken)
    {
        var parts = commandLine.Split(' ');

        if (_rejectAuthentication)
        {
            // Неверный пароль: сервер отвечает отказом на вход.
            await WriteResponseAsync(
                stream,
                "535 5.7.8 Username and Password not accepted",
                cancellationToken);

            return false;
        }

        string userName;
        string password;

        if (parts[1].Equals("LOGIN", StringComparison.OrdinalIgnoreCase))
        {
            // LOGIN: сервер запрашивает имя и пароль по отдельности.
            if (parts.Length == 3)
            {
                userName = DecodeBase64(parts[2]);
            }
            else
            {
                await WriteResponseAsync(stream, "334 VXNlcm5hbWU6", cancellationToken);

                var userLine = await ReadLineAsync(stream, cancellationToken);

                if (userLine == null)
                {
                    return false;
                }

                userName = DecodeBase64(userLine);
            }

            await WriteResponseAsync(stream, "334 UGFzc3dvcmQ6", cancellationToken);

            var passwordLine = await ReadLineAsync(stream, cancellationToken);

            if (passwordLine == null)
            {
                return false;
            }

            password = DecodeBase64(passwordLine);
        }
        else
        {
            // PLAIN: ответ одним или двумя шагами — base64(«\0имя\0пароль»).
            string response;

            if (parts.Length >= 3)
            {
                response = parts[2] == "=" ? string.Empty : parts[2];
            }
            else
            {
                await WriteResponseAsync(stream, "334 ", cancellationToken);

                var responseLine = await ReadLineAsync(stream, cancellationToken);

                if (responseLine == null)
                {
                    return false;
                }

                response = responseLine;
            }

            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(response))
                .Split('\0');

            userName = decoded.Length > 1 ? decoded[1] : string.Empty;
            password = decoded.Length > 2 ? decoded[2] : string.Empty;
        }

        lock (_sync)
        {
            _authentications.Add((userName, password));
        }

        await WriteResponseAsync(
            stream,
            "235 2.7.0 Authentication successful",
            cancellationToken);

        return true;
    }

    // Читает текст письма до строки с одной точкой.
    private static async Task<byte[][]?> ReadMessageAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var lines = new List<byte[]>();

        while (true)
        {
            var line = await ReadRawLineAsync(stream, cancellationToken);

            if (line == null)
            {
                return null;
            }

            var text = Encoding.UTF8.GetString(line);

            if (text == ".")
            {
                return lines.ToArray();
            }

            // Точка в начале строки при передаче удваивается.
            lines.Add(text.StartsWith("..") ? line.Skip(1).ToArray() : line);
        }
    }

    private static async Task<string?> ReadLineAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var line = await ReadRawLineAsync(stream, cancellationToken);

        return line == null ? null : Encoding.UTF8.GetString(line);
    }

    // Читает строку до LF; завершающий CR отбрасывается.
    private static async Task<byte[]?> ReadRawLineAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var bytes = new List<byte>(128);
        var one = new byte[1];

        while (true)
        {
            var read = await stream.ReadAsync(one, cancellationToken);

            if (read == 0)
            {
                return null;
            }

            if (one[0] == (byte)'\n')
            {
                if (bytes.Count > 0 && bytes[^1] == (byte)'\r')
                {
                    bytes.RemoveAt(bytes.Count - 1);
                }

                return bytes.ToArray();
            }

            bytes.Add(one[0]);
        }
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        string text,
        CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(text + Crlf);

        await stream.WriteAsync(bytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static string DecodeBase64(string value)
    {
        return Encoding.UTF8.GetString(Convert.FromBase64String(value));
    }

    public async ValueTask DisposeAsync()
    {
        _stopping.Cancel();
        _listener.Stop();

        Task[] clients;

        lock (_sync)
        {
            clients = _clients.ToArray();
        }

        await Task.WhenAll(
            Task.WhenAny(_acceptLoop, Task.Delay(TimeSpan.FromSeconds(5))),
            Task.WhenAny(Task.WhenAll(clients), Task.Delay(TimeSpan.FromSeconds(5))));

        _stopping.Dispose();
    }
}
