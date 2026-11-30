using System.Text.Json;
using System.Text.RegularExpressions;

namespace OfflineReShade.Core;

// Recompiles effects after their source was edited and reports the compiler's verdict, so an agent
// that changed FX code sees an error with its file and line at once instead of a failed export later.
public sealed partial class AutomationEngine
{
    private const int MaxDiagnosticsPerEffect = 50, MaxDiagnosticChars = 400;
    // ReShade FX and D3D compiler messages: "path(line, column): error X3000: text" (column optional).
    private static readonly Regex DiagnosticLine = new(@"^(?<file>.+?)\((?<line>\d+)(?:\s*,\s*(?<column>\d+)(?:-\d+)?)?\)\s*:\s*(?<severity>error|warning)\b[^:]*:\s*(?<message>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private async Task<JsonElement> ReloadEffectsAsync(JsonElement args, CancellationToken token)
    {
        if (_current().ColorPath.Length == 0) throw new InvalidOperationException("Open an image before reloading effects.");
        var requested = Text(args, "effectName")?.Trim();
        if (string.IsNullOrEmpty(requested)) requested = null;
        if (requested != null && (Path.GetFileName(requested) != requested || !requested.EndsWith(".fx", StringComparison.OrdinalIgnoreCase) && !requested.EndsWith(".addonfx", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Pass an effect file name such as \"MyEffect.fx\", not a path.");

        var status = await ReadEffectStatusAsync(token);
        var effectName = requested;
        if (requested != null && status is { } loaded)
        {
            // The runtime matches the exact file name; accept any casing from the caller.
            effectName = loaded.Select(effect => effect.Name).FirstOrDefault(name => string.Equals(name, requested, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"No loaded effect file is named {requested}. A newly added .fx file needs a full reload: omit effectName.");
        }

        var before = await _history.SynchronizeAsync(token);
        // The host keeps edits in its working preset and reads values back from it while reloading;
        // this fork's preset save also keeps techniques of effects that currently fail to compile.
        await _call("save_preset", null, token);
        await _call("reload_effects", effectName == null ? new { } : new { effectName }, token);
        await RuntimeOperations.WaitForFramesAsync(_call, 4, token, 600);
        var after = await _history.SynchronizeAsync(token);
        var kept = after.SameAs(before);

        status = await ReadEffectStatusAsync(token);
        var effects = status == null ? Array.Empty<object>() : status
            .Where(effect => effectName == null ? effect.Status is "warnings" or "errors" : string.Equals(effect.Name, effectName, StringComparison.Ordinal))
            .Select(effect => effect.Describe(_current().EffectDir)).ToArray();
        return Json(new
        {
            reloaded = effectName ?? "all effects",
            compileStatusAvailable = status != null,
            summary = status == null ? null : new
            {
                ok = status.Count(effect => effect.Status == "ok"),
                warnings = status.Count(effect => effect.Status == "warnings"),
                errors = status.Count(effect => effect.Status == "errors"),
                skipped = status.Count(effect => effect.Status == "skipped")
            },
            // A full reload lists only effects with warnings or errors; a single-effect reload always lists that effect.
            effects,
            parameters = kept ? "unchanged" : "changed",
            undoHistory = kept ? "kept" : "restarted, because the reload changed the effects' parameters or techniques",
            note = effects.Length != 0 && status!.Any(effect => effect.Status == "errors" && (effectName == null || effect.Name == effectName))
                ? "Fix the reported errors and reload again. A broken effect's techniques stay requested in the preset and return once it compiles."
                : null
        });
    }

    private async Task<List<EffectCompileStatus>?> ReadEffectStatusAsync(CancellationToken token)
    {
        JsonElement result;
        try { result = await _call("get_effect_status", null, token); }
        // Older hosts lack the method, and an older ReShade DLL lacks the export; reload still works without a report.
        catch (InvalidOperationException error) when (error.Message == "Unknown method." || error.Message.Contains("cannot report effect compile status", StringComparison.Ordinal))
        { return null; }
        if (!result.TryGetProperty("effects", out var effects) || effects.ValueKind != JsonValueKind.Array) return null;
        return effects.EnumerateArray().Select(EffectCompileStatus.Read).ToList();
    }

    private sealed record EffectCompileStatus(string Path, bool Compiled, bool Created, bool Skipped, string Messages)
    {
        public string Name => System.IO.Path.GetFileName(Path);
        public string Status => Skipped ? "skipped" : !Compiled || !Created ? "errors" : Messages.Contains("warning", StringComparison.OrdinalIgnoreCase) ? "warnings" : "ok";

        public static EffectCompileStatus Read(JsonElement effect) => new(effect.GetProperty("file").GetString() ?? "", effect.GetProperty("compiled").GetBoolean(),
            effect.GetProperty("created").GetBoolean(), effect.GetProperty("skipped").GetBoolean(), effect.GetProperty("messages").GetString() ?? "");

        public object Describe(string effectDirectory)
        {
            var diagnostics = new List<object>();
            var other = new List<string>();
            var total = 0;
            foreach (var raw in Messages.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                total++;
                if (diagnostics.Count + other.Count >= MaxDiagnosticsPerEffect) continue;
                var match = DiagnosticLine.Match(line);
                if (!match.Success) { other.Add(Clip(line)); continue; }
                var location = Relative(match.Groups["file"].Value, effectDirectory) + ":" + match.Groups["line"].Value;
                if (match.Groups["column"].Success) location += ":" + match.Groups["column"].Value;
                diagnostics.Add(new { severity = match.Groups["severity"].Value.ToLowerInvariant(), location, message = Clip(match.Groups["message"].Value) });
            }
            return new
            {
                file = Relative(Path, effectDirectory),
                status = Status,
                diagnostics,
                otherMessages = other,
                omitted = Math.Max(0, total - diagnostics.Count - other.Count)
            };
        }

        private static string Clip(string text) => text.Length <= MaxDiagnosticChars ? text : text[..MaxDiagnosticChars] + "…";

        // Same form as effect-source citations: relative to the effects folder when inside it.
        private static string Relative(string file, string effectDirectory)
        {
            try
            {
                if (effectDirectory.Length != 0 && System.IO.Path.IsPathFullyQualified(file))
                {
                    var relative = System.IO.Path.GetRelativePath(effectDirectory, file);
                    if (!relative.StartsWith("..", StringComparison.Ordinal) && !System.IO.Path.IsPathRooted(relative)) return relative.Replace('\\', '/');
                }
            }
            catch (ArgumentException) { }
            return System.IO.Path.GetFileName(file);
        }
    }
}
