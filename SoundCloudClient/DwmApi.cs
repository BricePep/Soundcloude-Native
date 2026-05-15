using System;
using System.Runtime.InteropServices;

namespace SoundCloudClient;

internal static class DwmApi
{
	private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
	private const int DWMWA_MICA_EFFECT = 1029;
	private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

	public static bool EnableMica(nint hwnd, bool darkMode = true)
	{
		if (hwnd == IntPtr.Zero)
			return false;
		int dark = darkMode ? 1 : 0;
		DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
		int backdrop = 2;
		if (DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, 4) == 0)
			return true;
		int mica = 1;
		return DwmSetWindowAttribute(hwnd, DWMWA_MICA_EFFECT, ref mica, 4) == 0;
	}
}
