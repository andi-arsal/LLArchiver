/*
 * Created by SharpDevelop.
 * User: andi_arsal
 * Date: 08/01/2026
 * Time: 13.53
 * 
 * To change this template use Tools | Options | Coding | Edit Standard Headers.
 */
using System;
using System.Windows.Forms;
using LLArchiver.Archives;

namespace LLArchiver
{
	/// <summary>
	/// Class with program entry point.
	/// </summary>
	internal sealed class Program
	{
		/// <summary>
		/// Program entry point.
		/// </summary>
		[STAThread]
		private static void Main(string[] args)
		{
			EmbeddedAssemblies.Install();   // DLL pendukung dimuat dari dalam .exe
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			if (args.Length >= 2 && RunShellVerb(args[0], args[1])) return;
			Application.Run(new SplashContext(args));
		}

		/// <summary>Perintah menu klik kanan Explorer: /add, /extracthere, /extractto (tanpa jendela utama).</summary>
		private static bool RunShellVerb(string verb, string path)
		{
			if (string.Equals(verb, "/add", StringComparison.OrdinalIgnoreCase)) { AddFromShell(path); return true; }
			bool here = string.Equals(verb, "/extracthere", StringComparison.OrdinalIgnoreCase);
			bool to = string.Equals(verb, "/extractto", StringComparison.OrdinalIgnoreCase);
			if (!here && !to) return false;
			if (!System.IO.File.Exists(path)) return true;

			IArchiveProvider prov = ArchiveUi.OpenProvider(null, path);
			if (prov == null) return true;
			using (prov)
			{
				string dir = System.IO.Path.GetDirectoryName(path);
				string name = System.IO.Path.GetFileNameWithoutExtension(path);
				string dest = dir;
				OverwriteMode mode = OverwriteMode.Rename;
				bool open = false;
				if (to)
				{
					using (ExtractDialog dlg = new ExtractDialog(System.IO.Path.Combine(dir, name), false))
					{
						if (dlg.ShowDialog() != DialogResult.OK) return true;
						dest = dlg.DestPath; mode = dlg.Mode; open = dlg.OpenAfter;
					}
				}
				System.Collections.Generic.List<ArchiveEntry> all = new System.Collections.Generic.List<ArchiveEntry>(prov.Entries);
				if (ArchiveUi.ExtractToDisk(null, prov, all, dest, mode, "") && open)
				{
					try { System.Diagnostics.Process.Start("explorer.exe", "\"" + dest + "\""); } catch (Exception) { }
				}
			}
			return true;
		}

		private static void AddFromShell(string path)
		{
			System.Collections.Generic.List<string> paths = ShellAddQueue.Collect(path);
			if (paths == null || paths.Count == 0) return;   // sudah digabung oleh proses lain
			string dir = System.IO.Path.GetDirectoryName(paths[0].TrimEnd('\\', '/'));
			if (string.IsNullOrEmpty(dir))
				dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			ArchiveUi.CreateArchive(null, paths, dir);
		}

	}
}
