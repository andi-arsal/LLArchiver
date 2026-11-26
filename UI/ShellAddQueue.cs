using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace LLArchiver
{
	/// <summary>
	/// Menu klik kanan "Tambahkan ke dalam arsip .llarchive": untuk pilihan banyak file, Explorer menjalankan
	/// aplikasi sekali per file. Semua proses menitipkan path-nya di folder antrean; satu proses menjadi
	/// pengumpul, menunggu sampai tidak ada kiriman baru, lalu membuka satu dialog untuk semuanya.
	/// </summary>
	public static class ShellAddQueue
	{
		const int QuietMs = 1200;      // dianggap lengkap setelah selama ini tidak ada kiriman baru
		const int MaxWaitMs = 30000;
		const int StaleSeconds = 60;   // sisa dari proses yang gagal di masa lalu diabaikan

		/// <summary>
		/// Titipkan satu path. Mengembalikan daftar semua path bila proses ini yang menjadi pengumpul,
		/// atau null bila path sudah diambil proses lain (proses ini cukup keluar).
		/// </summary>
		public static List<string> Collect(string path)
		{
			string dir = Path.Combine(Path.Combine(Path.GetTempPath(), "LLArchiver"), "addqueue");
			Directory.CreateDirectory(dir);
			string id = Guid.NewGuid().ToString("N");
			string mine = Path.Combine(dir, id + ".item");
			string temp = Path.Combine(dir, id + ".tmp");
			File.WriteAllText(temp, path, Encoding.UTF8);
			File.Move(temp, mine);   // muncul sekaligus lengkap

			using (Mutex leader = new Mutex(false, @"Local\LLArchiver.AddQueue"))
			{
				while (true)
				{
					if (!File.Exists(mine)) return null;
					bool owned;
					try { owned = leader.WaitOne(100); }
					catch (AbandonedMutexException) { owned = true; }
					if (!owned) continue;
					try
					{
						// bisa saja sudah diambil pengumpul sebelumnya tepat sebelum kunci dilepas
						if (!File.Exists(mine)) return null;
						return Gather(dir);
					}
					finally { leader.ReleaseMutex(); }
				}
			}
		}

		static List<string> Gather(string dir)
		{
			int started = Environment.TickCount, lastChange = started, count = -1;
			while (true)
			{
				int now = Directory.GetFiles(dir, "*.item").Length;
				if (now != count) { count = now; lastChange = Environment.TickCount; }
				if (Environment.TickCount - lastChange >= QuietMs || Environment.TickCount - started >= MaxWaitMs) break;
				Thread.Sleep(100);
			}

			List<string> result = new List<string>();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string f in Directory.GetFiles(dir, "*.item"))
			{
				try
				{
					bool stale = (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds > StaleSeconds;
					string p = File.ReadAllText(f, Encoding.UTF8);
					File.Delete(f);
					if (!stale && (File.Exists(p) || Directory.Exists(p)) && seen.Add(p)) result.Add(p);
				}
				catch (IOException) { }
				catch (UnauthorizedAccessException) { }
			}
			result.Sort(StringComparer.CurrentCultureIgnoreCase);
			return result;
		}
	}
}
