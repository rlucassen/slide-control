using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace SlideControl.Core.Http;

/// <summary>
/// Hand-rolled RFC 7616 HTTP Digest auth for talking to Slide devices.
///
/// We don't rely on <c>SocketsHttpHandler.Credentials</c> here: it works, but
/// embedded-device digest implementations are frequently a little off-spec, and a
/// small, unit-testable handler is easier to reason about and patch than debugging
/// the framework's built-in negotiation against a Slide's firmware. It deliberately
/// does a fresh challenge/response round trip on every request rather than caching
/// and incrementing a nonce count across calls — twice the requests, but no
/// state to get out of sync with the device.
///
/// Credentials are per-request (every Slide device has its own device code), so
/// this handler is stateless and safe to register once and share across every call
/// through <see cref="Microsoft.Extensions.DependencyInjection.IHttpClientFactory"/>
/// — callers attach the username/password for a given request via
/// <see cref="CredentialsKey"/> in <see cref="HttpRequestMessage.Options"/>.
/// </summary>
public sealed class DigestAuthHandler : DelegatingHandler
{
    /// <summary>Key used to stash (username, password) on an outgoing request's Options.</summary>
    public static readonly HttpRequestOptionsKey<(string Username, string Password)> CredentialsKey = new("SlideDigestCredentials");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(CredentialsKey, out var credentials))
        {
            // No credentials attached - e.g. NetworkScanner probing a host it doesn't
            // have a device code for yet. Send as-is and let the caller inspect the
            // (likely 401) response itself; there's nothing to authenticate with.
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var (bodyBytes, contentType) = await BufferContentAsync(request, cancellationToken).ConfigureAwait(false);

        var challengeResponse = await base.SendAsync(Clone(request, bodyBytes, contentType), cancellationToken).ConfigureAwait(false);

        if (challengeResponse.StatusCode != HttpStatusCode.Unauthorized)
        {
            return challengeResponse;
        }

        var challenge = challengeResponse.Headers.WwwAuthenticate
            .FirstOrDefault(h => string.Equals(h.Scheme, "Digest", StringComparison.OrdinalIgnoreCase));

        if (challenge?.Parameter is null)
        {
            // Not actually a digest challenge (or missing parameters) - hand back
            // the 401 as-is, there's nothing more we can do with it.
            return challengeResponse;
        }

        var digestParams = ParseChallenge(challenge.Parameter);
        challengeResponse.Dispose();

        var authorizationValue = BuildAuthorizationHeaderValue(
            method: request.Method.Method,
            uri: request.RequestUri!,
            challenge: digestParams,
            username: credentials.Username,
            password: credentials.Password);

        var retryRequest = Clone(request, bodyBytes, contentType);
        retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Digest", authorizationValue);

        return await base.SendAsync(retryRequest, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(byte[]? Body, string? ContentType)> BufferContentAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is null)
        {
            return (null, null);
        }

        var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var contentType = request.Content.Headers.ContentType?.ToString();
        return (bytes, contentType);
    }

    private static HttpRequestMessage Clone(HttpRequestMessage original, byte[]? bodyBytes, string? contentType)
    {
        var clone = new HttpRequestMessage(original.Method, original.RequestUri) { Version = original.Version };

        foreach (var header in original.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (bodyBytes is not null)
        {
            var content = new ByteArrayContent(bodyBytes);
            if (contentType is not null)
            {
                content.Headers.TryAddWithoutValidation("Content-Type", contentType);
            }

            clone.Content = content;
        }

        return clone;
    }

    /// <summary>Parses a `key="value", key2=value2` challenge parameter string.</summary>
    internal static Dictionary<string, string> ParseChallenge(string parameter)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var span = parameter.AsSpan();
        var position = 0;

        while (position < span.Length)
        {
            while (position < span.Length && (span[position] == ',' || span[position] == ' '))
            {
                position++;
            }

            var keyStart = position;
            while (position < span.Length && span[position] != '=')
            {
                position++;
            }

            if (position >= span.Length)
            {
                break;
            }

            var key = span[keyStart..position].Trim().ToString();
            position++; // skip '='

            string value;
            if (position < span.Length && span[position] == '"')
            {
                position++; // skip opening quote
                var valueStart = position;
                while (position < span.Length && span[position] != '"')
                {
                    position++;
                }

                value = span[valueStart..position].ToString();
                position++; // skip closing quote
            }
            else
            {
                var valueStart = position;
                while (position < span.Length && span[position] != ',')
                {
                    position++;
                }

                value = span[valueStart..position].Trim().ToString();
            }

            if (key.Length > 0)
            {
                result[key] = value;
            }
        }

        return result;
    }

    internal static string BuildAuthorizationHeaderValue(
        string method, Uri uri, IReadOnlyDictionary<string, string> challenge, string username, string password, string? cnonceOverride = null)
    {
        if (!challenge.TryGetValue("realm", out var realm) || !challenge.TryGetValue("nonce", out var nonce))
        {
            throw new InvalidOperationException("Digest challenge is missing 'realm' or 'nonce'.");
        }

        challenge.TryGetValue("qop", out var qopOptions);
        challenge.TryGetValue("opaque", out var opaque);
        challenge.TryGetValue("algorithm", out var algorithm);

        var digestUri = uri.PathAndQuery;
        var usesSess = algorithm is not null && algorithm.Contains("sess", StringComparison.OrdinalIgnoreCase);
        var qop = SelectQop(qopOptions);

        var cnonce = cnonceOverride ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        const string nc = "00000001";

        var ha1 = Md5Hex($"{username}:{realm}:{password}");
        if (usesSess)
        {
            ha1 = Md5Hex($"{ha1}:{nonce}:{cnonce}");
        }

        var ha2 = Md5Hex($"{method}:{digestUri}");

        var response = qop is null
            ? Md5Hex($"{ha1}:{nonce}:{ha2}")
            : Md5Hex($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");

        var builder = new StringBuilder()
            .Append($"username=\"{username}\", ")
            .Append($"realm=\"{realm}\", ")
            .Append($"nonce=\"{nonce}\", ")
            .Append($"uri=\"{digestUri}\", ")
            .Append($"response=\"{response}\"");

        if (opaque is not null)
        {
            builder.Append($", opaque=\"{opaque}\"");
        }

        if (algorithm is not null)
        {
            builder.Append($", algorithm={algorithm}");
        }

        if (qop is not null)
        {
            builder.Append($", qop={qop}, nc={nc}, cnonce=\"{cnonce}\"");
        }

        return builder.ToString();
    }

    /// <summary>The server can offer several qop options space-separated; we only support "auth".</summary>
    private static string? SelectQop(string? qopOptions)
    {
        if (string.IsNullOrEmpty(qopOptions))
        {
            return null;
        }

        var options = qopOptions.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return options.Contains("auth", StringComparer.OrdinalIgnoreCase) ? "auth" : null;
    }

    private static string Md5Hex(string input)
    {
#pragma warning disable CA5351 // MD5 is required by the Digest auth spec (RFC 7616), not used for anything security-sensitive beyond that protocol.
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(input));
#pragma warning restore CA5351
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
