using System;
using System.Collections.Generic;
using System.IO;

namespace LLArchiver
{
	/// <summary>Daftar arsip yang terakhir dibuka (disimpan di %AppData%\LLArchiver\recent.txt).</summary>
	public static class RecentArchives
	{
		const int Max = 10;

		static string FilePath
		{
			get
			{
				string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver");
				return Path.Combine(dir, "recent.txt");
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

		public static void Add(string path)
		{
			string full;
			try { full = Path.GetFullPath(path); } catch (Exception) { return; }
			List<string> l = Load();
			l.RemoveAll(delegate(string s) { return string.Equals(s, full, StringComparison.OrdinalIgnoreCase); });
			l.Insert(0, full);
			if (l.Count > Max) l.RemoveRange(Max, l.Count - Max);
			Save(l);
		}

		public static void Remove(string path)
		{
			List<string> l = Load();
			l.RemoveAll(delegate(string s) { return string.Equals(s, path, StringComparison.OrdinalIgnoreCase); });
			Save(l);
		}

		public static void Clear() { Save(new List<string>()); }
	}
}
