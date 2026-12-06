using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace LLArchiver.App
{
	public class App : Application
	{
		/// <summary>Arsip yang diberikan lewat baris perintah / asosiasi file (diisi oleh proyek desktop).</summary>
		public static string StartupFile;

		public override void Initialize()
		{
			AvaloniaXamlLoader.Load(this);
		}

		public override void OnFrameworkInitializationCompleted()
		{
			if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
				desktop.MainWindow = new MainWindow();
			else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
				single.MainView = new MainView();
			base.OnFrameworkInitializationCompleted();
		}
	}
}
