using System.Globalization;
using System.Text.Json;
using Soc.Business.DTOs;

namespace Soc.Business.Services;

// US-05: reads a fixed set of OCSF fields from the normalized payload. Normalization itself is US-02.
// Only fields that are present are returned; nothing is filled in.
public static class OcsfFields
{
    internal const int MaxValueLength = 512;

    /// <summary>Dotted OCSF paths shown on the detail page, in display order.</summary>
    public static readonly IReadOnlyList<string> Allowed =
    [
        "class_name",
        "category_name",
        "activity_name",
        "severity",
        "time",
        "src_endpoint.ip",
        "src_endpoint.hostname",
        "dst_endpoint.ip",
        "dst_endpoint.hostname",
        "device.hostname",
        "actor.user.name",
        "metadata.product.name",
        "metadata.product.vendor_name"
    ];

    public const string SourceIpPath = "src_endpoint.ip";

    /// <summary>Null when there is no normalized payload or it is not a JSON object.</summary>
    public static IReadOnlyList<AlertDetailField>? Extract(string? normalizedPayload)
    {
        if (string.IsNullOrWhiteSpace(normalizedPayload))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(normalizedPayload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var fields = new List<AlertDetailField>();
            foreach (var path in Allowed)
            {
                if (Find(document.RootElement, path) is { } value)
                {
                    fields.Add(new AlertDetailField(path, value));
                }
            }
            return fields;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Find(JsonElement element, string path)
    {
        foreach (var part in path.Split('.'))
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out element))
            {
                return null;
            }
        }

        var text = element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => bool.TrueString.ToLower(CultureInfo.InvariantCulture),
            JsonValueKind.False => bool.FalseString.ToLower(CultureInfo.InvariantCulture),
            _ => null
        };

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Length > MaxValueLength ? text[..MaxValueLength] : text;
    }
}
