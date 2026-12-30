using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace Meridian.Services;

/// <summary>What a widget gets from the internet, and how that is going. An agent wrote the address, so it only reads, only
/// from public sites over https, not more than a megabyte, and not often.</summary>
public sealed class WidgetSource
{
    private const int Largest = 1 << 20, MostInAnHour = 60;
    private static readonly HttpClient s_client = MakeClient();
    private readonly Formula _url;
    private readonly Dictionary<string, (object? Answer, DateTime At)> _answers = [];
    private readonly Queue<DateTime> _asked = [];
    private readonly TimeSpan _every;
    private string _wanted = "";
    private DateTime _wantedAt, _notBefore;

    public string Name { get; }

    public string Host { get; }

    public object? Answer { get; private set; }

    /// <summary>When the answer that is shown came.</summary>
    public DateTime? At { get; private set; }

    public bool IsBusy { get; private set; }

    public string? Problem { get; private set; }

    public WidgetSource(WidgetSourceFile file, Formula url)
    {
        Name = file.Name;
        _url = url;
        if (file.EveryMinutes is < 1 or > 1440)
        {
            throw new FileProblemException("\"everyMinutes\" goes from 1 to 1440.");
        }

        _every = TimeSpan.FromMinutes(file.EveryMinutes ?? 60);
        // The site is written out: only what comes after it can be filled in.
        int end = file.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? file.Url.IndexOfAny(['/', '?', '#'], 8) : -1;
        string site = end > 0 ? file.Url[..end] : file.Url;
        if (site.Contains('{') || site.Contains('@') || !Uri.TryCreate(site, UriKind.Absolute, out Uri? address) || address.Scheme != Uri.UriSchemeHttps || !address.IsDefaultPort)
        {
            throw new FileProblemException($"The source \"{file.Name}\" needs a \"url\" that starts with https:// and a site written out in full, such as \"https://api.frankfurter.dev/v1/latest?base={{from}}\".");
        }

        Host = address.Host;
    }

    /// <summary>The address as it is now, with what is filled in made safe for one; null while a part of it is empty.</summary>
    private string? Address(Widget widget)
    {
        bool isWhole = true;
        object? made = widget.Work(_url, name =>
        {
            object? value = widget.Read(name);
            isWhole &= value is not (null or "");
            return value is double number ? Uri.EscapeDataString(number.ToString(System.Globalization.CultureInfo.InvariantCulture)) : Uri.EscapeDataString(Formula.Show(value));
        });
        return isWhole && made is string { Length: < 2000 } address && Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Host == Host ? address : null;
    }

    /// <summary>Looks whether it is time to ask, on the app thread. Says whether something changed that is shown.</summary>
    public bool Tend(Widget widget, DateTime now, Action<Action> onUi)
    {
        if (Address(widget) is not { } address)
        {
            return false;
        }

        bool changed = false;
        if (address != _wanted)
        {
            (_wanted, _wantedAt, _notBefore, Problem) = (address, now, default, null);
            changed = true;
            if (_answers.TryGetValue(address, out (object? Answer, DateTime At) had))
            {
                (Answer, At) = (had.Answer, had.At);
            }
            else
            {
                // What was asked before isn't the answer to this.
                (Answer, At) = (null, null);
            }
        }

        // Not while somebody is still typing.
        bool isDue = At is not { } at || now - at >= _every;
        if (IsBusy || !isDue || now < _notBefore || (_answers.Count > 0 && now - _wantedAt < TimeSpan.FromMilliseconds(700)))
        {
            return changed;
        }

        while (_asked.TryPeek(out DateTime first) && now - first > TimeSpan.FromHours(1))
        {
            _asked.Dequeue();
        }

        if (_asked.Count >= MostInAnHour)
        {
            _notBefore = now.AddMinutes(1);
            Problem = $"This widget has asked {Host} {MostInAnHour} times in an hour, which is the most it may";
            return true;
        }

        _asked.Enqueue(now);
        IsBusy = true;
        _ = Ask();
        return true;

        async Task Ask()
        {
            object? answer = null;
            string? problem = null;
            try
            {
                answer = await Get(address).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                problem = Say(error);
            }

            onUi(() => Take(address, answer, problem));
        }
    }

    /// <summary>Asks at once and waits, for a picture of the widget.</summary>
    public async Task Fill(Widget widget)
    {
        if (Address(widget) is not { } address)
        {
            return;
        }

        _wanted = address;
        try
        {
            Take(address, await Get(address).ConfigureAwait(false), null);
        }
        catch (Exception error)
        {
            Take(address, null, Say(error));
        }
    }

    /// <summary>Asks again as soon as it may.</summary>
    public void Again()
    {
        _notBefore = default;
        if (At is { } at && DateTime.UtcNow - at > TimeSpan.FromSeconds(10))
        {
            _answers.Remove(_wanted);
            At = DateTime.UtcNow - _every;
        }
    }

    private void Take(string address, object? answer, string? problem)
    {
        IsBusy = false;
        if (problem == null)
        {
            if (_answers.Count >= 12)
            {
                _answers.Remove(_answers.MinBy(static one => one.Value.At).Key);
            }

            _answers[address] = (answer, DateTime.UtcNow);
        }

        if (address != _wanted)
        {
            return;
        }

        Problem = problem;
        if (problem == null)
        {
            (Answer, At) = (answer, DateTime.UtcNow);
        }
        else
        {
            _notBefore = DateTime.UtcNow.AddMinutes(2);
        }
    }

    private string Say(Exception error) => error switch
    {
        FileProblemException => error.Message,
        HttpRequestException { StatusCode: { } code } => $"{Host} answered with an error ({(int)code})",
        JsonException => $"{Host} answered with something that isn't JSON",
        OperationCanceledException => $"{Host} took too long to answer",
        HttpRequestException { InnerException: FileProblemException inner } => inner.Message,
        _ => $"{Host} couldn't be reached",
    };

    private static async Task<object?> Get(string address)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using HttpResponseMessage answer = await s_client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        using var held = new MemoryStream();
        Stream body = await answer.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
        await using (body.ConfigureAwait(false))
        {
            byte[] piece = new byte[16384];
            int read;
            while ((read = await body.ReadAsync(piece, limit.Token).ConfigureAwait(false)) > 0)
            {
                if (held.Length + read > Largest)
                {
                    throw new FileProblemException("The answer is larger than a megabyte, the most a widget may get");
                }

                held.Write(piece, 0, read);
            }
        }

        using JsonDocument json = JsonDocument.Parse(held.GetBuffer().AsMemory(0, (int)held.Length));
        return Formula.From(json.RootElement);
    }

    private static HttpClient MakeClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            UseCookies = false,
            UseProxy = false,
            MaxAutomaticRedirections = 3,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
            MaxConnectionsPerServer = 2,
            ConnectCallback = Connect,
        });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Meridian/1.1");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    // The address is looked at after its name is looked up, so no name can lead into the home or office network.
    private static async ValueTask<Stream> Connect(SocketsHttpConnectionContext context, CancellationToken cancel)
    {
        IPAddress[] found = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancel).ConfigureAwait(false);
        IPAddress[] open = [.. found.Where(IsPublic)];
        if (found.Length > 0 && open.Length == 0)
        {
            throw new FileProblemException($"{context.DnsEndPoint.Host} is on this computer or its own network; a widget may only ask public sites");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(open, context.DnsEndPoint.Port, cancel).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    internal static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        byte[] b = address.GetAddressBytes();
        return b.Length == 4
            ? !(b[0] is 0 or 10 or 127 or >= 224 || (b[0] == 100 && b[1] is >= 64 and < 128) || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] is >= 16 and < 32) || (b[0] == 192 && b[1] == 168) || (b[0] == 192 && b[1] == 0 && b[2] == 0) || (b[0] == 198 && b[1] is 18 or 19))
            // Only what is given out for the internet, 2000::/3, without the forms that hold an older address inside.
            : (b[0] & 0xE0) == 0x20 && !(b[0] == 0x20 && b[1] is 0x02) && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0);
    }
}
