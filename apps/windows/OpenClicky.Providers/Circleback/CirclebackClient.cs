using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenClicky.Providers.Circleback;

/// <summary>Read-only API. Custom injected handlers are trusted infrastructure, not a security
/// boundary. They must not redirect, forward credentials, or make independent requests.</summary>
public sealed class CirclebackClient : IDisposable
{
    private static readonly Uri Origin = new("https://circleback.ai");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { MaxDepth = 32 };
    private readonly Func<CancellationToken, ValueTask<string?>> tokenAccessor;
    private readonly HttpClient http;
    private readonly int maxBytes;
    private readonly TimeSpan operationTimeout;

    public CirclebackClient(Func<CancellationToken, ValueTask<string?>> tokenAccessor,
        HttpMessageHandler? handler = null, int maxResponseBytes = 4194304, TimeSpan? operationTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(tokenAccessor);
        if (maxResponseBytes is < 1 or > 16777216)
            throw new ArgumentOutOfRangeException(nameof(maxResponseBytes));
        var timeout = operationTimeout ?? TimeSpan.FromSeconds(60);
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(10))
            throw new ArgumentOutOfRangeException(nameof(operationTimeout));
        if (handler is HttpClientHandler { AllowAutoRedirect: true } ||
            handler is SocketsHttpHandler { AllowAutoRedirect: true })
            throw new ArgumentException("Redirects must be disabled.", nameof(handler));
        this.tokenAccessor = tokenAccessor;
        this.operationTimeout = timeout;
        maxBytes = maxResponseBytes;
        http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, MaxResponseHeadersLength = 32
        }, true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public Task<CirclebackMeetingPage> ListMeetingsAsync(Uri? nextPage = null, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async ct =>
        {
            var endpoint = nextPage ?? new Uri(Origin, "/api/meetings");
            ValidatePage(endpoint);
            var response = await ReadAsync<List<CirclebackMeeting>>(endpoint, ct);
            if (response.Value.Count > 10000) throw Error(CirclebackErrorKind.MalformedResponse);
            foreach (var meeting in response.Value) ValidateMeeting(meeting);
            return new CirclebackMeetingPage(response.Value.AsReadOnly(), response.Next, new(endpoint, response.At));
        }, cancellationToken);

    public Task<CirclebackMeetingResult> GetMeetingAsync(string meetingId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async ct =>
        {
            var endpoint = MeetingEndpoint(meetingId, false);
            var response = await ReadAsync<CirclebackMeeting>(endpoint, ct);
            ValidateMeeting(response.Value);
            if (response.Value.Id != meetingId) throw Error(CirclebackErrorKind.MalformedResponse);
            return new CirclebackMeetingResult(response.Value, new(endpoint, response.At));
        }, cancellationToken);

    public Task<CirclebackTranscriptResult> GetTranscriptAsync(string meetingId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async ct =>
        {
            var endpoint = MeetingEndpoint(meetingId, true);
            var response = await ReadAsync<List<CirclebackSegment>>(endpoint, ct);
            if (response.Value.Count > 10000 || response.Value.Any(x => x is null || x.Speaker is null ||
                x.Text is null || !double.IsFinite(x.Timestamp) || x.Timestamp < 0))
                throw Error(CirclebackErrorKind.MalformedResponse);
            return new CirclebackTranscriptResult(meetingId, response.Value.AsReadOnly(), new(endpoint, response.At));
        }, cancellationToken);

    private async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken caller)
    {
        caller.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(caller);
        deadline.CancelAfter(operationTimeout);
        try
        {
            var result = await operation(deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException) when (caller.IsCancellationRequested)
        {
            throw new OperationCanceledException(caller);
        }
        catch (OperationCanceledException)
        {
            throw Error(deadline.IsCancellationRequested ? CirclebackErrorKind.TimedOut : CirclebackErrorKind.Unavailable);
        }
        catch (HttpRequestException) { throw Error(CirclebackErrorKind.Unavailable); }
        catch (IOException) { throw Error(CirclebackErrorKind.Unavailable); }
    }

    private static bool IsMeetingId(string? id) => !string.IsNullOrEmpty(id) && id.Length <= 256 &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    private static Uri MeetingEndpoint(string id, bool transcript)
    {
        if (!IsMeetingId(id)) throw new ArgumentException("Invalid meeting ID.", nameof(id));
        return new Uri(Origin, "/api/meeting/" + id + (transcript ? "/transcript" : ""));
    }

    private static void ValidatePage(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme != "https" || uri.IdnHost != "circleback.ai" || uri.Port != 443 ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || uri.AbsolutePath != "/api/meetings" ||
            uri.OriginalString.Length > 8192)
            throw Error(CirclebackErrorKind.UnsafeEndpoint);
    }

    private static bool ValidPerson(CirclebackPerson? person) => person is not null &&
        person.ProfileId is > 0 && !string.IsNullOrWhiteSpace(person.Name);

    private static void ValidateMeeting(CirclebackMeeting meeting)
    {
        if (meeting is null || !IsMeetingId(meeting.Id) || string.IsNullOrWhiteSpace(meeting.Name) ||
            meeting.Duration is double d && (!double.IsFinite(d) || d < 0) ||
            meeting.ActionItems?.Count > 10000 || meeting.Attendees?.Count > 10000 || meeting.Tags?.Count > 10000 ||
            meeting.Tags?.Any(t => t is null || t.Id <= 0 || string.IsNullOrWhiteSpace(t.Name)) == true ||
            meeting.Attendees?.Any(p => !ValidPerson(p)) == true ||
            meeting.ActionItems?.Any(a => a is null || a.Id <= 0 || string.IsNullOrWhiteSpace(a.Title) ||
                a.Assignee is not null && !ValidPerson(a.Assignee)) == true)
            throw Error(CirclebackErrorKind.MalformedResponse);
    }

    private async Task<(T Value, Uri? Next, DateTimeOffset At)> ReadAsync<T>(Uri endpoint, CancellationToken ct) where T : class
    {
        string? token;
        try { token = await tokenAccessor(ct).AsTask().WaitAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { throw Error(CirclebackErrorKind.Unavailable); }
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(token) || token.Length > 8192 || token.Any(c => c < 33 || c > 126))
            throw Error(CirclebackErrorKind.Revoked);
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new("application/json"));
        using var response = await AwaitResponseAsync(http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct), ct);
        int status = (int)response.StatusCode;
        if (status is >= 300 and < 400)
            throw new CirclebackException(CirclebackErrorKind.UnsafeEndpoint, response.StatusCode);
        if (!response.IsSuccessStatusCode)
        {
            TimeSpan? retry = response.Headers.RetryAfter?.Delta;
            if (retry is null && response.Headers.RetryAfter?.Date is DateTimeOffset date)
                retry = date > DateTimeOffset.UtcNow ? date - DateTimeOffset.UtcNow : TimeSpan.Zero;
            throw new CirclebackException(status is 401 or 403 ? CirclebackErrorKind.Revoked :
                status == 429 ? CirclebackErrorKind.RateLimited : status >= 500 ? CirclebackErrorKind.Unavailable :
                CirclebackErrorKind.RequestFailed, response.StatusCode, status == 429 ? retry : null);
        }
        if (response.Content.Headers.ContentLength > maxBytes) throw Error(CirclebackErrorKind.ResponseTooLarge);
        using var stream = await response.Content.ReadAsStreamAsync(ct).WaitAsync(ct);
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[Math.Min(8192, maxBytes + 1)];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, maxBytes - (int)buffer.Length + 1)), ct).AsTask().WaitAsync(ct)) > 0)
        {
            if (buffer.Length + read > maxBytes) throw Error(CirclebackErrorKind.ResponseTooLarge);
            buffer.Write(chunk, 0, read);
        }
        ct.ThrowIfCancellationRequested();
        T value;
        try
        {
            value = JsonSerializer.Deserialize<T>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), JsonOptions)
                ?? throw Error(CirclebackErrorKind.MalformedResponse);
        }
        catch (JsonException) { throw Error(CirclebackErrorKind.MalformedResponse); }
        var next = endpoint.AbsolutePath == "/api/meetings" && response.Headers.TryGetValues("Link", out var links)
            ? ParseNext(endpoint, string.Join(",", links)) : null;
        ct.ThrowIfCancellationRequested();
        return (value, next, DateTimeOffset.UtcNow);
    }

    private static async Task<HttpResponseMessage> AwaitResponseAsync(Task<HttpResponseMessage> send, CancellationToken ct)
    {
        try { return await send.WaitAsync(ct); }
        catch
        {
            _ = send.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); else _ = t.Exception; },
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            throw;
        }
    }

    private static Uri? ParseNext(Uri endpoint, string header)
    {
        if (header.Length > 8192) throw Error(CirclebackErrorKind.UnsafeEndpoint);
        int position = 0;
        Uri? next = null;
        void Whitespace() { while (position < header.Length && header[position] is ' ' or '\t') position++; }
        string Token()
        {
            int start = position;
            while (position < header.Length && IsToken(header[position])) position++;
            if (start == position) throw Error(CirclebackErrorKind.UnsafeEndpoint);
            return header[start..position];
        }
        while (position < header.Length)
        {
            Whitespace();
            if (position >= header.Length || header[position++] != '<') throw Error(CirclebackErrorKind.UnsafeEndpoint);
            int start = position;
            while (position < header.Length && header[position] != '>') position++;
            if (position == header.Length) throw Error(CirclebackErrorKind.UnsafeEndpoint);
            string target = header[start..position++];
            bool isNext = false, hasRel = false;
            Whitespace();
            while (position < header.Length && header[position] == ';')
            {
                position++;
                Whitespace();
                string name = Token();
                Whitespace();
                string value = "";
                if (position < header.Length && header[position] == '=')
                {
                    position++;
                    Whitespace();
                    if (position < header.Length && header[position] == '"')
                    {
                        position++;
                        var text = new StringBuilder();
                        while (position < header.Length && header[position] != '"')
                        {
                            char c = header[position++];
                            if (c == '\\')
                            {
                                if (position == header.Length) throw Error(CirclebackErrorKind.UnsafeEndpoint);
                                c = header[position++];
                            }
                            if (char.IsControl(c) && c != '\t') throw Error(CirclebackErrorKind.UnsafeEndpoint);
                            text.Append(c);
                        }
                        if (position == header.Length) throw Error(CirclebackErrorKind.UnsafeEndpoint);
                        position++;
                        value = text.ToString();
                    }
                    else value = Token();
                }
                if (name.Equals("rel", StringComparison.OrdinalIgnoreCase))
                {
                    if (hasRel || value.Length == 0) throw Error(CirclebackErrorKind.UnsafeEndpoint);
                    hasRel = true;
                    isNext = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("next", StringComparer.OrdinalIgnoreCase);
                }
                Whitespace();
            }
            if (isNext)
            {
                if (next is not null || !Uri.TryCreate(endpoint, target, out var resolved))
                    throw Error(CirclebackErrorKind.UnsafeEndpoint);
                ValidatePage(resolved);
                next = resolved;
            }
            if (position == header.Length) break;
            if (header[position++] != ',' || position == header.Length) throw Error(CirclebackErrorKind.UnsafeEndpoint);
        }
        return next;
    }

    private static bool IsToken(char c) => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_\u0060|~".Contains(c);
    private static CirclebackException Error(CirclebackErrorKind kind) => new(kind);
    public void Dispose() => http.Dispose();
}
