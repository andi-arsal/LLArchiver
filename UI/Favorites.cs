using System;
using System.Collections.Generic;
using System.IO;

namespace LLArchiver
{
	/// <summary>Folder favorit pengguna (disimpan di %AppData%\LLArchiver\favorites.txt, satu path per baris).</summary>
	public static class Favorites
	{
		const int Max = 30;

		static string FilePath
		{
			get
			{
				string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver");
				return Path.Combine(dir, "favorites.txt");
			}
		}

		public static List<string> Load()
		{
			List<string> l = new List<string>();
			try
			{
				if (File.Exists(FilePath))
					foreach (string line in File.ReadAllLines(FilePath))
						if (line.Trim().Length > 0) l.Add(line.Trim());
			}
			catch (Exception) { }
			return l;
		}

		static void Save(List<string> l)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllLines(FilePath, l.ToArray());
			}
			catch (Exception) { }
		}

		static string Norm(string path)
		{
			try { return Path.GetFullPath(path); } catch (Exception) { return path; }
		}

		public static bool Contains(string path)
		{
			string full = Norm(path);
			foreach (string s in Load())
				if (string.Equals(s, full, StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		/// <summary>True jika ditambahkan (false = sudah ada atau daftar penuh).</summary>
		public static bool Add(string path)
		{
			if (Contains(path)) return false;
			List<string> l = Load();
			if (l.Count >= Max) return false;
			l.Add(Norm(path));
			Save(l);
			return true;
		}

		public static void Remove(string path)
		{
			string full = Norm(path);
			List<string> l = Load();
			l.RemoveAll(delegate(string s) { return string.Equals(s, full, StringComparison.OrdinalIgnoreCase); });
			Save(l);
		}

		/// <summary>Nama tampilan: nama folder, atau path penuh untuk root drive.</summary>
		public static string DisplayName(string path)
		{
			string n = Path.GetFileName(path.TrimEnd('\\', '/'));
			return n.Length == 0 ? path : n;
		}
	}
}
