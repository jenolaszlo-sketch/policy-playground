using System.Text;
using System.Text.Json;

namespace PolicySharp.Playground.Core;

/// <summary>
/// FEAS02 experimental playground input guard. This is deliberately minimal and is NOT
/// comprehensive denial-of-service protection: it rejects oversized text and syntactically
/// deep inputs (bracket nesting in policy/schema text, JSON nesting in JSON inputs) BEFORE
/// any native call, because the upstream Cedar engine recurses without a depth limit and a
/// wasm tab (5 MiB stack) dies around ~500 nested parens (see logs/cedar-browser-deep-*.log).
/// It does not protect against all expensive inputs (e.g. wide-but-shallow expressions,
/// large entity graphs, or resource exhaustion via many requests).
/// </summary>
public static class PlaygroundInputGuard
{
    /// <summary>Max UTF-8 bytes for any single text input (policy, schema, context, entities).</summary>
    public const int DefaultMaxTextBytes = 256 * 1024;

    /// <summary>Max bracket nesting depth in policy/schema text. 64 is far below the observed
    /// wasm crash threshold (~500 on a 5 MiB stack) and above any realistic playground policy.</summary>
    public const int DefaultMaxNestingDepth = 64;

    /// <summary>Max JSON nesting depth for JSON inputs (stricter than the library's own 256).</summary>
    public const int JsonMaxDepth = 64;

    public sealed record Rejection(string What, string Reason, int Bytes, int Depth);

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Size + iterative (non-recursive) nesting scan of policy/schema text. Skips string
    /// literals and // and /* */ comments so brackets inside them do not count.</summary>
    public static Rejection? CheckText(string? text, string what,
        int maxBytes = DefaultMaxTextBytes, int maxDepth = DefaultMaxNestingDepth)
    {
        if (text is null) return null;
        int bytes;
        try { bytes = StrictUtf8.GetByteCount(text); }
        catch (EncoderFallbackException) { return new(what, "input is not valid UTF-8-encodable text (unpaired surrogate)", -1, -1); }
        if (bytes > maxBytes)
            return new(what, $"input is {bytes} bytes, exceeds the {maxBytes}-byte limit", bytes, -1);

        int depth = 0, max = 0;
        bool inString = false, escape = false, lineComment = false, blockComment = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (lineComment)
            {
                if (c == '\n') lineComment = false;
                continue;
            }
            if (blockComment)
            {
                if (c == '*' && i + 1 < text.Length && text[i + 1] == '/') { blockComment = false; i++; }
                continue;
            }
            if (inString)
            {
                if (escape) escape = false;
                else if (c == '\\') escape = true;
                else if (c == '"') inString = false;
                continue;
            }
            switch (c)
            {
                case '"': inString = true; break;
                case '/':
                    if (i + 1 < text.Length && text[i + 1] == '/') { lineComment = true; i++; }
                    else if (i + 1 < text.Length && text[i + 1] == '*') { blockComment = true; i++; }
                    break;
                case '(' or '[' or '{':
                    depth++;
                    if (depth > max) max = depth;
                    if (depth > maxDepth)
                        return new(what, $"bracket nesting depth {depth} exceeds the limit of {maxDepth}", bytes, depth);
                    break;
                case ')' or ']' or '}':
                    depth--;
                    if (depth < 0) return new(what, "unbalanced closing bracket", bytes, max);
                    break;
            }
        }
        if (inString) return new(what, "unterminated string literal", bytes, max);
        if (blockComment) return new(what, "unterminated block comment", bytes, max);
        if (depth != 0) return new(what, $"{depth} unclosed bracket(s)", bytes, max);
        return null;
    }

    /// <summary>Size + JSON shape/depth check via System.Text.Json with a reduced MaxDepth.</summary>
    public static Rejection? CheckJson(string? json, string what,
        int maxBytes = DefaultMaxTextBytes, int maxDepth = JsonMaxDepth)
    {
        if (json is null) return null;
        int bytes;
        try { bytes = StrictUtf8.GetByteCount(json); }
        catch (EncoderFallbackException) { return new(what, "input is not valid UTF-8-encodable text (unpaired surrogate)", -1, -1); }
        if (bytes > maxBytes)
            return new(what, $"input is {bytes} bytes, exceeds the {maxBytes}-byte limit", bytes, -1);
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = maxDepth });
            return null;
        }
        catch (JsonException ex)
        {
            return new(what, $"rejected by the managed JSON depth/shape check before any native call: {ex.Message}", bytes, -1);
        }
    }
}
