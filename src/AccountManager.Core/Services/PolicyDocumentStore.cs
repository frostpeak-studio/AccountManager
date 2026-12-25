using System.Text.Json;
using System.Text.Json.Serialization;
using AccountManager.Contracts;

namespace AccountManager.Core.Services;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(PolicyDocsDto))]
internal sealed partial class PrettyPolicyJsonContext : JsonSerializerContext;

public sealed class PolicyDocumentStore
{
    private readonly string _policyPath;
    private readonly object _sync = new();
    private PolicyDocsDto _current;

    public PolicyDocumentStore(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _policyPath = Path.Combine(dataDir, "policy-docs.json");
        _current = LoadOrCreateDefault();
    }

    public PolicyDocsDto GetCurrent()
    {
        lock (_sync)
        {
            return new PolicyDocsDto(new Dictionary<string, string>(_current.Languages, StringComparer.OrdinalIgnoreCase));
        }
    }

    public string ResolveMarkdown(string? language)
    {
        lock (_sync)
        {
            return PolicyDefaults.ResolveEffectiveMarkdown(_current, language);
        }
    }

    public (bool Success, PolicyDocsDto Docs, string? ErrorMessage) Save(PolicyDocsDto? raw)
    {
        if (!PolicyDefaults.TryValidateAndNormalize(raw, out var normalized, out var err) || normalized is null)
        {
            return (false, GetCurrent(), err ?? LocalizationService.T("PolicyErrEnglishRequired"));
        }

        lock (_sync)
        {
            WriteFileAtomic(normalized);
            _current = normalized;
            return (true, GetCurrent(), null);
        }
    }

    private PolicyDocsDto LoadOrCreateDefault()
    {
        if (!File.Exists(_policyPath))
        {
            var defaults = PolicyDefaults.CreateDefault();
            WriteFileAtomic(defaults);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(_policyPath);
            var raw = JsonSerializer.Deserialize(json, PrettyPolicyJsonContext.Default.PolicyDocsDto);
            if (PolicyDefaults.TryValidateAndNormalize(raw, out var normalized, out _) && normalized is null == false)
            {
                return normalized;
            }
        }
        catch
        {

        }

        var fallback = PolicyDefaults.CreateDefault();
        WriteFileAtomic(fallback);
        return fallback;
    }

    private void WriteFileAtomic(PolicyDocsDto docs)
    {
        var tmp = _policyPath + ".tmp";
        var json = JsonSerializer.Serialize(docs, PrettyPolicyJsonContext.Default.PolicyDocsDto);
        File.WriteAllText(tmp, json);
        File.Move(tmp, _policyPath, overwrite: true);
    }
}
