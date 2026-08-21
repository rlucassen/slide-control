using System.Text.Json.Nodes;

namespace SlideControl.Core.Http;

/// <summary>
/// Redacts known-secret fields out of the raw JSON <c>POST /rpc/Config.Get</c>
/// returns (see <see cref="ISlideClient.GetFullConfigAsync"/>), before it's ever
/// shown in the UI. <c>Config.Get</c> is a generic Mongoose-framework dump of the
/// device's entire persisted config — genuinely useful for diagnostics, but it also
/// contains plaintext Wi-Fi/MQTT passwords and the device's HomeKit pairing
/// verifier/salt, none of which this app has any other reason to display. (The
/// Wi-Fi panel, for comparison, never shows a stored password back either — there
/// the device simply doesn't return it; here it does, so this redacts it instead.)
/// </summary>
public static class SlideConfigRedactor
{
    private const string RedactedPlaceholder = "«redacted by SlideControl»";

    /// <summary>
    /// Field names (case-insensitive, matched anywhere in the tree regardless of
    /// nesting) whose values get replaced. Deliberately an explicit allowlist
    /// rather than a broad heuristic, so it's obvious from reading this list what
    /// gets hidden and why — extend it if a firmware update adds a new secret field
    /// under a different name.
    /// </summary>
    private static readonly HashSet<string> SensitiveKeyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "pass",                 // wifi.{ap,sta,sta1,sta2}.pass, mqtt.pass, mqtt1.pass
        "verifier",             // hap.verifier - HomeKit SRP pairing verifier
        "salt",                 // hap.salt - HomeKit SRP pairing salt
        "mfi_token",            // hap.mfi_token - Apple MFi auth token
        "extra_http_headers",   // update.extra_http_headers - carries an OTA auth token
    };

    /// <summary>Walks <paramref name="node"/> in place, blanking any sensitive leaf values found.</summary>
    public static void RedactInPlace(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(kvp => kvp.Key).ToList())
                {
                    var child = obj[key];
                    if (SensitiveKeyNames.Contains(key) && child is JsonValue)
                    {
                        obj[key] = RedactedPlaceholder;
                    }
                    else
                    {
                        RedactInPlace(child);
                    }
                }

                break;

            case JsonArray array:
                foreach (var item in array)
                {
                    RedactInPlace(item);
                }

                break;
        }
    }
}
