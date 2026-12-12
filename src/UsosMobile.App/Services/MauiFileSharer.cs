using System.Text;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Storage;
using UsosMobile.Presentation.Sharing;

namespace UsosMobile.App.Services;

// Plik w katalogu cache aplikacji (system może go usunąć) i systemowe „Udostępnij” (MAUI Share).
public sealed class MauiFileSharer : IFileSharer
{
	private readonly IShare _share;
	private readonly IFileSystem _fileSystem;

	public MauiFileSharer(IShare share, IFileSystem fileSystem)
	{
		ArgumentNullException.ThrowIfNull(share);
		ArgumentNullException.ThrowIfNull(fileSystem);
		_share = share;
		_fileSystem = fileSystem;
	}

	public async Task ShareAsync(string fileName, string content, string contentType, string title)
	{
		var path = Path.Combine(_fileSystem.CacheDirectory, fileName);

		// UTF-8 bez BOM – tak oczekują kalendarze.
		await File.WriteAllTextAsync(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		await _share.RequestAsync(new ShareFileRequest
		{
			Title = title,
			File = new ShareFile(path, contentType),
		});
	}
}
