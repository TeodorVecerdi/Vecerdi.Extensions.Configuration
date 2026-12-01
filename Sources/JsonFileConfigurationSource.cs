using Microsoft.Extensions.Configuration;

namespace Vecerdi.Extensions.Configuration.Sources;

/// <summary>A single JSON file at an absolute path. Keys come straight from the document.</summary>
public sealed class JsonFileConfigurationSource(string path, bool optional, bool reloadOnChange) : IConfigurationSource {
    public string Path { get; } = System.IO.Path.GetFullPath(path);
    public bool Optional { get; } = optional;
    public bool ReloadOnChange { get; } = reloadOnChange;

    /// <summary>How long the provider waits after the last file event before it reloads. A save arrives as a burst of events.</summary>
    public TimeSpan ReloadDelay { get; set; } = WatchingConfigurationProvider.DefaultReloadDelay;

    public IConfigurationProvider Build(IConfigurationBuilder builder) => new Provider(this);

    private sealed class Provider(JsonFileConfigurationSource source)
        : WatchingConfigurationProvider(System.IO.Path.GetDirectoryName(source.Path)!, System.IO.Path.GetFileName(source.Path), includeSubdirectories: false, source.ReloadOnChange, source.ReloadDelay) {
        protected override Dictionary<string, string?> LoadCore() {
            if (!File.Exists(source.Path)) {
                return source.Optional
                    ? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    : throw new FileNotFoundException($"Configuration file not found: {source.Path}", source.Path);
            }

            return JsonConfigurationParser.Parse(File.ReadAllText(source.Path));
        }

        public override string ToString() => $"JSON file '{source.Path}'";
    }
}
