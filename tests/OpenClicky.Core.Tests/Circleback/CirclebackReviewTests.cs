using System.Net;
using System.Text;
using OpenClicky.Providers.Circleback;
using Xunit;

namespace OpenClicky.Core.Tests.Circleback;

public sealed class CirclebackReviewTests
{
    private sealed class Handler(Func<CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(ct);
    }

    private static HttpResponseMessage Json(string body, string? link = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (link is not null) response.Headers.TryAddWithoutValidation("Link", link);
        return response;
    }

    private static CirclebackClient Client(string body = "[]", string? link = null) =>
        new(_ => ValueTask.FromResult<string?>("fixture"), new Handler(_ => Task.FromResult(Json(body, link))));

    [Fact]
    public async Task Accessor_failure_never_exposes_secret_diagnostics()
    {
        using var client = new CirclebackClient(_ => throw new InvalidOperationException("SECRET_SENTINEL", new Exception("SECRET_SENTINEL")));
        var error = await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync());
        Assert.DoesNotContain("SECRET_SENTINEL", error.ToString());
        Assert.Null(error.InnerException);
        Assert.Equal(CirclebackErrorKind.Unavailable, error.Kind);
    }

    [Theory]
    [InlineData("</api/meetings?cursor=x>; rel=\"next-page\"", null)]
    [InlineData("</api/meetings?cursor=x> \t; rel = \"prev next\"", "?cursor=x")]
    [InlineData("<https://circleback.ai/api/meetings?cursor=x>; rel=next", "?cursor=x")]
    [InlineData("<?cursor=x>; title=\"comma,semi;\"; rel=\"next prev\"", "?cursor=x")]
    [InlineData("<meetings?cursor=x>; rel=\"next\"", "?cursor=x")]
    public async Task Exact_next_relation_and_uri_resolution(string link, string? expected)
    {
        using var client = Client(link: link);
        Assert.Equal(expected, (await client.ListMeetingsAsync()).NextPage?.Query);
    }

    [Theory]
    [InlineData("</api/meetings?a>; rel=next, </api/meetings?b>; rel=next")]
    [InlineData("<https://foreign.example/api/meetings>; rel=next")]
    [InlineData("<https://[broken>; rel=next")]
    [InlineData("</api/meetings>; rel=\"next")]
    public async Task Unsafe_or_malformed_links_are_refused(string link)
    {
        using var client = Client(link: link);
        Assert.Equal(CirclebackErrorKind.UnsafeEndpoint, (await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync())).Kind);
    }

    [Theory]
    [InlineData("{\"id\":\"x/y\",\"name\":\"Meeting\"}")]
    [InlineData("{\"id\":\"m1\",\"name\":\"Meeting\",\"tags\":[null]}")]
    [InlineData("{\"id\":\"m1\",\"name\":\"Meeting\",\"tags\":[{\"id\":1}]}")]
    [InlineData("{\"id\":\"m1\",\"name\":\"Meeting\",\"attendees\":[null]}")]
    [InlineData("{\"id\":\"m1\",\"name\":\"Meeting\",\"attendees\":[{}]}")]
    [InlineData("{\"id\":\"m1\",\"name\":\"Meeting\",\"actionItems\":[{\"id\":1,\"title\":\"Task\",\"assignee\":{}}]}")]
    public async Task Nested_required_values_and_returned_ids_are_validated(string meeting)
    {
        using var client = Client("[" + meeting + "]");
        Assert.Equal(CirclebackErrorKind.MalformedResponse, (await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync())).Kind);
    }

    [Fact]
    public async Task Deadline_covers_uncooperative_accessor()
    {
        var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = new CirclebackClient(_ => new ValueTask<string?>(pending.Task), operationTimeout: TimeSpan.FromMilliseconds(40));
        try
        {
            var error = await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync().WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(CirclebackErrorKind.TimedOut, error.Kind);
        }
        finally { pending.TrySetResult("fixture"); }
    }

    [Fact]
    public async Task Deadline_covers_send()
    {
        using var client = new CirclebackClient(_ => ValueTask.FromResult<string?>("fixture"), new Handler(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Json("[]");
        }), operationTimeout: TimeSpan.FromMilliseconds(40));
        Assert.Equal(CirclebackErrorKind.TimedOut, (await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync())).Kind);
    }

    private sealed class StalledStream(Action? onRead = null, bool stall = true) : MemoryStream(Encoding.UTF8.GetBytes("[]"))
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            onRead?.Invoke();
            return stall ? new ValueTask<int>(Task.Delay(Timeout.Infinite, ct).ContinueWith<int>(t => { t.GetAwaiter().GetResult(); return 0; }, TaskScheduler.Default)) : base.ReadAsync(buffer, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Deadline_covers_stalled_body()
    {
        using var client = new CirclebackClient(_ => ValueTask.FromResult<string?>("fixture"), new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledStream()) })), operationTimeout: TimeSpan.FromMilliseconds(40));
        Assert.Equal(CirclebackErrorKind.TimedOut, (await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync())).Kind);
    }

    [Fact]
    public async Task Cancellation_on_last_body_read_cannot_return_success()
    {
        using var cts = new CancellationTokenSource();
        using var client = new CirclebackClient(_ => ValueTask.FromResult<string?>("fixture"), new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledStream(cts.Cancel, false)) })));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ListMeetingsAsync(cancellationToken: cts.Token));
    }

    [Fact]
    public async Task Caller_cancellation_bounds_uncooperative_accessor_and_preserves_token()
    {
        var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(40));
        using var client = new CirclebackClient(_ => new ValueTask<string?>(pending.Task));
        try
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ListMeetingsAsync(cancellationToken: cts.Token).WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(cts.Token, error.CancellationToken);
        }
        finally { pending.TrySetResult("fixture"); }
    }

    private sealed class IgnoringStream(Task<int> pending) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => new(pending);
    }

    [Fact]
    public async Task Deadline_bounds_stream_which_ignores_cancellation()
    {
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = new CirclebackClient(_ => ValueTask.FromResult<string?>("fixture"),
            new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new IgnoringStream(pending.Task))
            })), operationTimeout: TimeSpan.FromMilliseconds(40));
        try
        {
            var error = await Assert.ThrowsAsync<CirclebackException>(() => client.ListMeetingsAsync().WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(CirclebackErrorKind.TimedOut, error.Kind);
        }
        finally { pending.TrySetResult(0); }
    }

    [Fact]
    public async Task Valid_nested_records_are_preserved()
    {
        using var client = Client("""[{"id":"m1","name":"Meeting","attendees":[{"profileId":1,"name":"Jane"}],"tags":[{"id":2,"name":"Work"}],"actionItems":[{"id":3,"title":"Task","assignee":{"profileId":1,"name":"Jane"}}]}]""");
        var meeting = Assert.Single((await client.ListMeetingsAsync()).Meetings);
        Assert.Equal("Jane", Assert.Single(meeting.Attendees!).Name);
        Assert.Equal("Work", Assert.Single(meeting.Tags!).Name);
    }
}
