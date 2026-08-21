using System.Security.Cryptography;
using System.Text;
using Microsoft.Net.Http.Headers;

namespace SlideControl.Web;

/// <summary>
/// A minimal, dependency-free HTTP Basic auth gate for the whole app. This isn't
/// meant to replace real auth for an internet-facing deployment — it's here because
/// this app can move physical curtains and a NAS is sometimes reachable beyond just
/// its owner, so a lightweight "did you type the password" gate is better than
/// nothing. Only active when both WEBUI_USERNAME and WEBUI_PASSWORD are set.
/// </summary>
public static class BasicAuthMiddlewareExtensions
{
    public static IApplicationBuilder UseBasicAuthIfConfigured(this IApplicationBuilder app, string? username, string? password)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            return app;
        }

        var expectedUser = Encoding.UTF8.GetBytes(username);
        var expectedPass = Encoding.UTF8.GetBytes(password);

        return app.Use(async (context, next) =>
        {
            var header = context.Request.Headers.Authorization.ToString();

            if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(header["Basic ".Length..]));
                    var separatorIndex = decoded.IndexOf(':');

                    if (separatorIndex >= 0)
                    {
                        var providedUser = Encoding.UTF8.GetBytes(decoded[..separatorIndex]);
                        var providedPass = Encoding.UTF8.GetBytes(decoded[(separatorIndex + 1)..]);

                        // Fixed-time comparisons so response timing can't be used to guess
                        // the credentials byte-by-byte.
                        if (FixedTimeEquals(providedUser, expectedUser) && FixedTimeEquals(providedPass, expectedPass))
                        {
                            await next(context).ConfigureAwait(false);
                            return;
                        }
                    }
                }
                catch (FormatException)
                {
                    // Malformed header - fall through to challenge below.
                }
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.Append(HeaderNames.WWWAuthenticate, "Basic realm=\"SlideControl\"");
        });
    }

    private static bool FixedTimeEquals(byte[] a, byte[] b) =>
        a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
}
