using Microsoft.Maui.Storage;
using UsosMobile.Core.Auth;

namespace UsosMobile.App.Services;

// Zaszyfrowany magazyn na MAUI SecureStorage (na Androidzie: EncryptedSharedPreferences, klucz w Android Keystore).
// Tylko przekazuje tekst – format sesji i obsługa uszkodzonych danych są w Core (SecretTokenStore).
// Plik SecureStorage jest wykluczony z kopii zapasowej (Platforms/Android/Resources/xml/*_rules.xml).
public sealed class MauiSecretStore : ISecretStore
{
	private readonly ISecureStorage _secureStorage;

	public MauiSecretStore(ISecureStorage secureStorage)
	{
		ArgumentNullException.ThrowIfNull(secureStorage);
		_secureStorage = secureStorage;
	}

	public Task<string?> GetAsync(string key) => _secureStorage.GetAsync(key);

	public Task SetAsync(string key, string value) => _secureStorage.SetAsync(key, value);

	public void Remove(string key) => _secureStorage.Remove(key);
}
