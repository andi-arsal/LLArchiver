using System;
using Avalonia;
using LLArchiver.App;

namespace LLArchiver.Desktop
{
	internal static class Program
	{
		[STAThread]
		public static int Main(string[] args)
		{
			// arsip yang diberikan lewat baris perintah / "Buka dengan"
			foreach (string a in args)
				if (!a.StartsWith("-") && System.IO.File.Exists(a)) { LLArchiver.App.App.StartupFile = System.IO.Path.GetFullPath(a); break; }
			return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
		}

		public static AppBuilder BuildAvaloniaApp()
		{
			return AppBuilder.Configure<LLArchiver.App.App>().UsePlatformDetect().WithInterFont().LogToTrace();
		}
	}
}
