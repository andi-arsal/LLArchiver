using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace LLArchiver.Archives
{
	public sealed class ZipProvider : IArchiveProvider
	{
		readonly string path;
		ZipArchive zip;
		List<ArchiveEntry> entries = new List<ArchiveEntry>();

		public ZipProvider(string path)
		{
			this.path = path;
			OpenRead();
		}

		public static void CreateEmpty(string path)
		{
			// End Of Central Directory kosong (22 byte)
			byte[] eocd = new byte[22];
			eocd[0] = 0x50; eocd[1] = 0x4B; eocd[2] = 0x05; eocd[3] = 0x06;
			File.WriteAllBytes(path, eocd);
		}

		public string FilePath { get { return path; } }
		public string FormatName { get { return "ZIP"; } }
		public bool CanModify { get { return true; } }
		public bool IsEncrypted { get { return false; } }
		public IList<ArchiveEntry> Entries { get { return entries; } }

		void OpenRead()
		{
			FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
			try { zip = new ZipArchive(fs, ZipArchiveMode.Read); }
			catch (Exception) { fs.Dispose(); throw; }

			List<ArchiveEntry> list = new List<ArchiveEntry>();
			foreach (ZipArchiveEntry z in zip.Entries)
			{
				string full = z.FullName.Replace('\\', '/');
				bool dir = full.EndsWith("/");
				ArchiveEntry e = new ArchiveEntry();
				e.Path = ArchiveUtil.NormalizePath(full);
				if (e.Path.Length == 0) continue;
				e.IsDirectory = dir;
				e.Size = dir ? 0 : z.Length;
				e.PackedSize = dir ? 0 : z.CompressedLength;
				e.Modified = z.LastWriteTime.DateTime;
				e.Tag = z;
				list.Add(e);
			}
			entries = list;
		}

		void CloseRead()
		{
			if (zip != null) { zip.Dispose(); zip = null; }
		}

		public void Dispose()
		{
			CloseRead();
		}

		public void Extract(IList<ArchiveEntry> list, Func<ArchiveEntry, Stream> openOutput, OpContext ctx)
		{
			foreach (ArchiveEntry e in list)
			{
				ctx.File(e.Path);
				if (e.IsDirectory) continue;
				Stream o = openOutput(e);
				if (o == null) continue;
				using (o)
				using (Stream s = ((ZipArchiveEntry)e.Tag).Open())
					ArchiveUtil.Copy(s, o, ctx);
			}
		}

		/// <summary>Ubah ZIP lewat salinan sementara agar arsip asli aman jika dibatalkan/gagal.</summary>
		void Modify(Action<ZipArchive> action)
		{
			CloseRead();
			string tmp = path + ".~" + Guid.NewGuid().ToString("N").Substring(0, 8);
			try
			{
				File.Copy(path, tmp, true);
				using (FileStream f = new FileStream(tmp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
				using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Update))
					action(z);
				File.Replace(tmp, path, null);
			}
			catch (Exception)
			{
				try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
				throw;
			}
			finally
			{
				OpenRead();
			}
		}

		public void Add(IList<AddItem> items, int level, OpContext ctx)
		{
			level &= 0xFF;
			level &= 0xFF;   // bit tambahan (solid, LLACC) hanya berlaku untuk LLARCHIVE
			CompressionLevel cl = level <= 0 ? CompressionLevel.NoCompression
				: (level == 1 ? CompressionLevel.Fastest : CompressionLevel.Optimal);

			Modify(delegate(ZipArchive z)
			{
				foreach (AddItem a in items)
				{
					ctx.File(a.ArchivePath);
					string name = ArchiveUtil.NormalizePath(a.ArchivePath);

					// timpa entri lama dengan nama sama
					foreach (ZipArchiveEntry old in new List<ZipArchiveEntry>(z.Entries))
					{
						string on = ArchiveUtil.NormalizePath(old.FullName);
						if (string.Equals(on, name, StringComparison.OrdinalIgnoreCase)) old.Delete();
					}

					if (a.IsDirectory)
					{
						z.CreateEntry(name + "/");
						continue;
					}

					ZipArchiveEntry ne = z.CreateEntry(name, cl);
					DateTime t = File.GetLastWriteTime(a.DiskPath);
					if (t.Year < 1980 || t.Year > 2107) t = DateTime.Now;
					ne.LastWriteTime = t;
					using (FileStream f = new FileStream(a.DiskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					using (Stream es = ne.Open())
						ArchiveUtil.Copy(f, es, ctx);
				}
			});
		}

		public void Delete(IList<string> paths, OpContext ctx)
		{
			List<string> norm = new List<string>();
			foreach (string p in paths) norm.Add(ArchiveUtil.NormalizePath(p));

			Modify(delegate(ZipArchive z)
			{
				foreach (ZipArchiveEntry e in new List<ZipArchiveEntry>(z.Entries))
				{
					string ep = ArchiveUtil.NormalizePath(e.FullName);
					foreach (string p in norm)
					{
						if (ArchiveUtil.IsUnder(ep, p)) { e.Delete(); break; }
					}
				}
			});
		}
	}
}
