using System.Text.Json;
using OfflineReShade.Core;

internal static class EffectReloadTests
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Fails<T>(Func<Task> action, string contains) where T : Exception
    {
        try { await action(); }
        catch (T error) when (error.Message.Contains(contains, StringComparison.Ordinal)) { return; }
        throw new Exception($"Expected {typeof(T).Name} mentioning '{contains}'.");
    }

    public static async Task RunAsync(string root)
    {
        var folder = Path.Combine(root, "effect-reload"); Directory.CreateDirectory(Path.Combine(folder, "Sub"));
        var image = Path.Combine(folder, "source.png"); await File.WriteAllTextAsync(image, "image");
        var a = Path.Combine(folder, "Sub", "A.fx"); var other = Path.Combine(folder, "B.fx");
        var input = new RenderInput(image, EffectDir: folder, OutputPath: Path.Combine(folder, "out.png"));
        var calls = new List<string>(); JsonElement? reloadArgs = null;
        ulong frame = 0; var gain = 1; var schemaChanges = false; var addUniformOnReload = false; var oldHost = false;
        string warning = $"{a}(12, 5): warning X3206: implicit truncation of vector type\nsome other compiler note\n", errors = "";
        object Effects() => new
        {
            loading = false,
            effects = new object[]
            {
                new { file = a, compiled = errors.Length == 0, created = errors.Length == 0, skipped = false, messages = errors.Length == 0 ? warning : errors },
                new { file = other, compiled = true, created = true, skipped = false, messages = "" }
            }
        };
        object State() => new
        {
            effectsEnabled = true, techniques = Array.Empty<object>(), preprocessorDefinitions = Array.Empty<object>(),
            uniforms = schemaChanges ? new object[] { new { id = "A.fx::Gain", type = "int", value = new[] { gain } }, new { id = "A.fx::Extra", type = "int", value = new[] { 0 } } }
                : new object[] { new { id = "A.fx::Gain", type = "int", value = new[] { gain } } }
        };
        Task<JsonElement> Call(string method, object? args, CancellationToken token)
        {
            calls.Add(method);
            return Task.FromResult(method switch
            {
                "get_runtime_info" => AutomationEngine.Json(new { loading = false, frameCount = ++frame, inputGeneration = 1, effectsEnabled = true }),
                "get_edit_state" => AutomationEngine.Json(State()),
                "get_effect_status" when oldHost => throw new InvalidOperationException("Unknown method."),
                "get_effect_status" => AutomationEngine.Json(Effects()),
                "reload_effects" => Reloaded(args),
                _ => AutomationEngine.Json(new { })
            });
        }
        // The edited source only changes the parameters once the runtime has reloaded it.
        JsonElement Reloaded(object? args) { reloadArgs = AutomationEngine.Json(args); schemaChanges |= addUniformOnReload; return AutomationEngine.Json(new { }); }
        var engine = new AutomationEngine(Call, (_, _) => Task.CompletedTask, () => input);
        Task<JsonElement> Reload(object args) => engine.ExecuteAsync("reload_effects", AutomationEngine.Json(args));

        var result = await Reload(new { effectName = "a.fx" });
        Check(reloadArgs!.Value.GetProperty("effectName").GetString() == "A.fx", "The runtime needs the exact file name; any casing should be accepted.");
        Check(calls.IndexOf("save_preset") >= 0 && calls.IndexOf("save_preset") < calls.IndexOf("reload_effects"), "The working preset must be saved before reloading.");
        var effect = result.GetProperty("effects")[0];
        Check(result.GetProperty("reloaded").GetString() == "A.fx" && effect.GetProperty("status").GetString() == "warnings" && effect.GetProperty("file").GetString() == "Sub/A.fx", "Single-effect report");
        var diagnostic = effect.GetProperty("diagnostics")[0];
        Check(diagnostic.GetProperty("location").GetString() == "Sub/A.fx:12:5" && diagnostic.GetProperty("severity").GetString() == "warning" && diagnostic.GetProperty("message").GetString() == "implicit truncation of vector type", "Diagnostic parsing");
        Check(effect.GetProperty("otherMessages")[0].GetString() == "some other compiler note", "Lines that are not diagnostics must be kept.");
        Check(result.GetProperty("parameters").GetString() == "unchanged" && result.GetProperty("undoHistory").GetString() == "kept" && result.GetProperty("note").ValueKind == JsonValueKind.Null, "Unchanged parameters keep history.");

        errors = $"{a}(3, 1): error X3000: syntax error: unexpected token 'this'\n";
        result = await Reload(new { effectName = "A.fx" });
        effect = result.GetProperty("effects")[0];
        Check(effect.GetProperty("status").GetString() == "errors" && effect.GetProperty("diagnostics")[0].GetProperty("location").GetString() == "Sub/A.fx:3:1"
            && result.GetProperty("summary").GetProperty("errors").GetInt32() == 1 && result.GetProperty("note").ValueKind == JsonValueKind.String, "Compile errors must be reported with a note.");
        errors = "";

        addUniformOnReload = true;
        result = await Reload(new { effectName = "A.fx" });
        Check(result.GetProperty("parameters").GetString() == "changed" && result.GetProperty("undoHistory").GetString()!.StartsWith("restarted", StringComparison.Ordinal), "A changed parameter schema restarts history.");

        result = await Reload(new { });
        Check(reloadArgs!.Value.EnumerateObject().All(p => p.Name != "effectName") && result.GetProperty("reloaded").GetString() == "all effects", "A full reload passes no effect name.");
        Check(result.GetProperty("effects").GetArrayLength() == 1 && result.GetProperty("summary").GetProperty("ok").GetInt32() == 1 && result.GetProperty("summary").GetProperty("warnings").GetInt32() == 1,
            "A full reload lists only effects with warnings or errors and counts the rest.");

        await Fails<ArgumentException>(() => Reload(new { effectName = "Missing.fx" }), "full reload");
        await Fails<ArgumentException>(() => Reload(new { effectName = "Sub/A.fx" }), "not a path");
        oldHost = true;
        result = await Reload(new { effectName = "A.fx" });
        Check(!result.GetProperty("compileStatusAvailable").GetBoolean() && result.GetProperty("effects").GetArrayLength() == 0 && reloadArgs!.Value.GetProperty("effectName").GetString() == "A.fx",
            "Hosts without compile status still reload.");
        input = input with { ColorPath = "" };
        await Fails<InvalidOperationException>(() => Reload(new { }), "Open an image");
        Console.WriteLine("PASS: reload_effects saves first, resolves file-name casing, reports compile diagnostics relative to the effects folder, tracks parameter changes, and handles full, unknown and older-host reloads");
    }
}
