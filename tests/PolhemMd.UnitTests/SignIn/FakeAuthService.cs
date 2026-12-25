using System.Net;
using PolhemMd.Credentials;
using PolhemMd.GitHub;
using PolhemMd.SignIn;
using PolhemMd.UnitTests.Credentials;

namespace PolhemMd.UnitTests.SignIn;

/// <summary>The sign-in service and the provider's popup, as the web app sees them.</summary>
internal sealed class FakeAuthService(TimeProvider time)
{
    public MapStorage Storage { get; } = new();

    public bool Keeps { get; set; } = true;

    /// <summary>The popups opened.</summary>
    public List<Uri> Popups { get; } = [];

    /// <summary>The requests posted: the path and the body.</summary>
    public List<string> Posts { get; } = [];

    /// <summary>What the popup comes back with; by default, a sign-in that worked.</summary>
    public Func<Uri, CancellationToken, Task<Uri>> Popup { get; set; } = (address, _) => Task.FromResult(Back(address));

    /// <summary>What the service answers to the requests, in turn; the last one repeats.</summary>
    public Queue<Func<(HttpStatusCode Status, string Body)>> Answers { get; } = new();

    /// <summary>When set, the next request gets no answer until this is completed.</summary>
    public TaskCompletionSource<(HttpStatusCode Status, string Body)>? Held { get; set; }

    /// <summary>The address the service sends the popup back to for the sign-in started at <paramref name="address"/>.</summary>
    public static Uri Back(Uri address, string? error = null, string? picked = null)
    {
        var state = address.Query.TrimStart('?').Split('&').Single(p => p.StartsWith("state=", StringComparison.Ordinal));
        return new Uri($"https://app.test/callback.html?{state}{(error is null ? "" : "&error=" + error)}{(picked is null ? "" : "&picked_file_ids=" + Uri.EscapeDataString(picked))}");
    }

    public FakeAuthService Answer(HttpStatusCode status, string body = "{}")
    {
        Answers.Enqueue(() => (status, body));
        return this;
    }

    public FakeAuthService Token(string token, int minutes = 480) => Answer(
        HttpStatusCode.OK, $$"""{"access_token":"{{token}}","expires_at":{{time.GetUtcNow().AddMinutes(minutes).ToUnixTimeSeconds()}}}""");

    public FakeAuthService SignInNeeded() => Answer(HttpStatusCode.Unauthorized, """{"error":"sign_in_needed"}""");

    public FakeAuthService Unreachable()
    {
        Answers.Enqueue(() => throw new HttpRequestException("Failed to fetch"));
        return this;
    }

    public GitHubWebSession Session() => new(SignIn(WebSignInProvider.GitHub));

    public WebSignIn SignIn(WebSignInProvider provider) => new(
        provider,
        Storage,
        new Uri("https://auth.test/"),
        new Uri("https://app.test/callback.html"),
        (address, _, cancellationToken) =>
        {
            Popups.Add(address);
            return Popup(address, cancellationToken);
        },
        (address, body, whileMark) =>
        {
            if (whileMark is not null && Storage.Get(provider.MarkKey) != whileMark)
            {
                return Task.FromResult((HttpStatusCode.Conflict, string.Empty));
            }
            Posts.Add($"{address.AbsolutePath} {body}");
            if (Held is { } held)
            {
                Held = null;
                return held.Task;
            }
            var answer = Answers.Count > 1 ? Answers.Dequeue() : Answers.Peek();
            try
            {
                return Task.FromResult(answer());
            }
            catch (HttpRequestException ex)
            {
                return Task.FromException<(HttpStatusCode, string)>(ex);
            }
        },
        () => Keeps,
        time);
}
