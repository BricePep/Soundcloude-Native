using System.IO;

namespace SoundCloudClient;

public static class StringExtensions
{
	public static string ReplaceInvalidFileNameChars(this string name, char replacement = '_')
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		return string.Join(replacement, name.Split(invalid));
	}
}
