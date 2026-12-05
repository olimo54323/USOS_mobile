using UsosMobile.Core.Abstractions;

namespace UsosMobile.Core.Tests.Settings;

// Magazyn ustawień w pamięci – zastępuje MAUI Preferences w testach.
// Słownik jest publiczny, żeby test mógł wpisać "śmieci" i sprawdzić, co dokładnie zapisano.
internal sealed class InMemorySettingsStore : ISettingsStore
{
    public Dictionary<string, string> Values { get; } = new();

    public string? GetString(string key) => Values.TryGetValue(key, out var value) ? value : null;

    public void SetString(string key, string value) => Values[key] = value;
}
