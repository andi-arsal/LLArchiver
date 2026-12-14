using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using ScZip = SharpCompress.Archives.Zip.ZipArchive;
using ScEntry = SharpCompress.Archives.Zip.ZipArchiveEntry;

namespace LLArchiver.Archives
{
	/*
	 * ZIP biasa: tiap file satu entri. Deflate (bawaan) atau LZMA bila pengguna memilih ukuran kamus.
	 * ZIP solid: satu entri LZMA bernama SolidName yang berisi ZIP tanpa kompresi dengan semua file,
	 * sehingga kemiripan antar file dimanfaatkan. Tetap ZIP yang sah; aplikasi lain harus mengekstrak dua kali.
	 */
	public sealed class ZipProvider : IArchiveProvider
	{
		public const string SolidName = "LLArchiver.solid.zip";

		readonly string path;
		ZipArchive zip;            // ZIP solid: ZIP bagian dalam (file sementara)
		bool solid;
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
		public bool IsSolid { get { return solid; } }
		public IList<ArchiveEntry> Entries { get { return entries; } }

		void OpenRead()
		{
			solid = false;
			FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
			try { zip = new ZipArchive(fs, ZipArchiveMode.Read); }
			catch (Exception) { fs.Dispose(); throw; }

			long solidPacked = 0;
			if (zip.Entries.Count == 1 && zip.Entries[0].FullName == SolidName)
			{
				solidPacked = zip.Entries[0].CompressedLength;
				try { OpenInner(); }
				catch (Exception) { CloseRead(); throw; }
			}

			long total = 0;
			if (solid) foreach (ZipArchiveEntry z in zip.Entries) total += z.Length;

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
				// solid: perkiraan porsi tiap file (untuk tampilan)
				if (solid) e.PackedSize = dir || total == 0 ? 0 : (long)((double)solidPacked * z.Length / total);
				e.Modified = z.LastWriteTime.DateTime;
				e.Tag = z;
				list.Add(e);
			}
			entries = list;
		}

		/// <summary>ZIP solid: bongkar isinya ke file sementara yang otomatis terhapus saat ditutup.</summary>
		void OpenInner()
		{
			string tmp = Path.Combine(Path.GetTempPath(), "llarchiver-solid-" + Guid.NewGuid().ToString("N"));
			FileStream inner = new FileStream(tmp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
			try
			{
				using (ZipReader reader = new ZipReader(path))
				using (Stream s = reader.Open(zip.Entries[0]))
					ArchiveUtil.Copy(s, inner, OpContext.None);
				inner.Position = 0;
				ZipArchive opened = new ZipArchive(inner, ZipArchiveMode.Read);
				zip.Dispose();
				zip = opened;
				solid = true;
			}
			catch (Exception) { inner.Dispose(); throw; }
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
			using (ZipReader reader = new ZipReader(path))
			{
				foreach (ArchiveEntry e in list)
				{
					ctx.File(e.Path);
					if (e.IsDirectory) continue;
					// sumber dibuka lebih dulu agar entri yang tidak didukung tidak mengosongkan file tujuan
					using (Stream s = reader.Open((ZipArchiveEntry)e.Tag))
					{
						Stream o = openOutput(e);
						if (o == null) continue;
						using (o)
							ArchiveUtil.Copy(s, o, ctx);
					}
				}
			}
		}

		/// <summary>Ubah ZIP lewat salinan sementara agar arsip asli aman jika dibatalkan/gagal.</summary>
		void Modify(Action<string> action)
		{
			CloseRead();
			string tmp = TempName();
			try
			{
				File.Copy(path, tmp, true);
				action(tmp);
				File.Replace(tmp, path, null);
			}
			catch (Exception)
			{
				TryDelete(tmp);
				throw;
			}
			finally
			{
				OpenRead();
			}
		}

		string TempName()
		{
			return path + ".~" + Guid.NewGuid().ToString("N").Substring(0, 8);
		}

		static void TryDelete(string file)
		{
			try { if (File.Exists(file)) File.Delete(file); } catch (Exception) { }
		}

		static void Update(string file, Action<ZipArchive> action)
		{
			using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Update))
				action(z);
		}

		/// <summary>Hapus entri lama yang namanya akan ditimpa.</summary>
		static void DeleteNames(ZipArchive z, HashSet<string> names)
		{
			foreach (ZipArchiveEntry old in new List<ZipArchiveEntry>(z.Entries))
				if (names.Contains(ArchiveUtil.NormalizePath(old.FullName))) old.Delete();
		}

		public void Add(IList<AddItem> items, int level, OpContext ctx)
		{
			int dictionary = ArchiveUtil.DictionaryOf(level);
			bool makeSolid = (level & ArchiveUtil.SolidFlag) != 0 && (level & 0xFF) > 0;
			level &= 0xFF;   // bit LLACC hanya berlaku untuk LLARCHIVE

			// nama yang sama di daftar baru: yang terakhir menang
			Dictionary<string, AddItem> byName = new Dictionary<string, AddItem>(StringComparer.OrdinalIgnoreCase);
			foreach (AddItem a in items) byName[ArchiveUtil.NormalizePath(a.ArchivePath)] = a;
			List<AddItem> unique = new List<AddItem>();
			foreach (AddItem a in items)
				if (byName[ArchiveUtil.NormalizePath(a.ArchivePath)] == a) unique.Add(a);
			HashSet<string> names = new HashSet<string>(byName.Keys, StringComparer.OrdinalIgnoreCase);

			try
			{
				// arsip yang sudah solid tetap solid
				if (solid || makeSolid)
				{
					RewriteSolid(delegate(ArchiveEntry e) { return !names.Contains(e.Path); },
						unique, Math.Max(1, level), dictionary, ctx);
					return;
				}

				if (dictionary > 0 && level > 0)
				{
					bool overwrite = false;
					foreach (ArchiveEntry e in entries) if (names.Contains(e.Path)) { overwrite = true; break; }
					Modify(delegate(string tmp)
					{
						if (overwrite) Update(tmp, delegate(ZipArchive z) { DeleteNames(z, names); });
						ZipLzma.Append(tmp, unique, level, dictionary, ctx, ctx.Bytes);
					});
					return;
				}
			}
			catch (OutOfMemoryException)
			{
				throw LzmaTools.OutOfMemory(dictionary > 0 ? dictionary : LzmaTools.AutoCap(level));
			}

			CompressionLevel cl = level <= 0 ? CompressionLevel.NoCompression
				: (level == 1 ? CompressionLevel.Fastest : CompressionLevel.Optimal);

			Modify(delegate(string tmp)
			{
				Update(tmp, delegate(ZipArchive z)
				{
					DeleteNames(z, names);
					foreach (AddItem a in unique)
					{
						ctx.File(a.ArchivePath);
						string name = ArchiveUtil.NormalizePath(a.ArchivePath);
						if (a.IsDirectory)
						{
							z.CreateEntry(name + "/");
							continue;
						}
						AddFile(z, name, a.DiskPath, cl, ctx);
					}
				});
			});
		}

		static void AddFile(ZipArchive z, string name, string diskPath, CompressionLevel cl, OpContext ctx)
		{
			ZipArchiveEntry ne = z.CreateEntry(name, cl);
			DateTime t = File.GetLastWriteTime(diskPath);
			if (t.Year < 1980 || t.Year > 2107) t = DateTime.Now;
			ne.LastWriteTime = t;
			using (FileStream f = new FileStream(diskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			using (Stream es = ne.Open())
				ArchiveUtil.Copy(f, es, ctx);
		}

		/// <summary>Susun ulang ZIP solid: isi lama yang dipertahankan + file baru, lalu kompres sekali jalan.</summary>
		void RewriteSolid(Func<ArchiveEntry, bool> keep, IList<AddItem> adds, int level, int dictionary, OpContext ctx)
		{
			string inner = TempName();
			string outer = TempName();
			try
			{
				long newBytes = 0;
				int count = 0;
				// pembongkaran/penyalinan cepat: tidak ikut dihitung di bilah progres, tetapi tetap bisa dibatalkan
				OpContext quiet = new OpContext();
				quiet.OnBytes = delegate { ctx.Check(); };

				using (FileStream f = new FileStream(inner, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
				using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Create))
				using (ZipReader reader = new ZipReader(path))
				{
					foreach (ArchiveEntry e in entries)
					{
						if (!keep(e)) continue;
						ctx.File(e.Path);
						count++;
						if (e.IsDirectory) { z.CreateEntry(e.Path + "/"); continue; }
						ZipArchiveEntry old = (ZipArchiveEntry)e.Tag;
						ZipArchiveEntry ne = z.CreateEntry(e.Path, CompressionLevel.NoCompression);
						ne.LastWriteTime = old.LastWriteTime;
						using (Stream s = reader.Open(old))
						using (Stream es = ne.Open())
							ArchiveUtil.Copy(s, es, quiet);
					}
					foreach (AddItem a in adds)
					{
						ctx.File(a.ArchivePath);
						count++;
						string name = ArchiveUtil.NormalizePath(a.ArchivePath);
						if (a.IsDirectory) { z.CreateEntry(name + "/"); continue; }
						newBytes += new FileInfo(a.DiskPath).Length;
						AddFile(z, name, a.DiskPath, CompressionLevel.NoCompression, quiet);
					}
				}

				CreateEmpty(outer);
				if (count > 0)
				{
					AddItem all = new AddItem();
					all.DiskPath = inner;
					all.ArchivePath = SolidName;
					int cap = dictionary > 0 ? dictionary : LzmaTools.AutoCap(level);
					// progres kompresi diskalakan ke ukuran file baru (nilai total yang dipakai dialog progres)
					long innerLength = new FileInfo(inner).Length, read = 0, reported = 0;
					ZipLzma.Append(outer, new AddItem[] { all }, level, cap, ctx, delegate(long n)
					{
						read += n;
						long now = innerLength > 0 ? (long)((double)newBytes * read / innerLength) : 0;
						ctx.Bytes(now - reported);
						reported = now;
					});
				}

				CloseRead();
				try { File.Replace(outer, path, null); }
				finally { OpenRead(); }
			}
			finally
			{
				TryDelete(inner);
				TryDelete(outer);
			}
		}

		public void Delete(IList<string> paths, OpContext ctx)
		{
			List<string> norm = new List<string>();
			foreach (string p in paths) norm.Add(ArchiveUtil.NormalizePath(p));

			Func<string, bool> doomed = delegate(string ep)
			{
				foreach (string p in norm)
					if (ArchiveUtil.IsUnder(ep, p)) return true;
				return false;
			};

			if (solid)
			{
				RewriteSolid(delegate(ArchiveEntry e) { return !doomed(e.Path); }, new List<AddItem>(), 3, 0, ctx);
				return;
			}

			Modify(delegate(string tmp)
			{
				Update(tmp, delegate(ZipArchive z)
				{
					foreach (ZipArchiveEntry e in new List<ZipArchiveEntry>(z.Entries))
						if (doomed(ArchiveUtil.NormalizePath(e.FullName))) e.Delete();
				});
			});
		}

		/// <summary>
		/// Pembaca isi entri. Store/Deflate dibaca System.IO.Compression; metode lain (LZMA, BZip2, PPMd)
		/// dibaca SharpCompress dengan pemeriksaan CRC.
		/// </summary>
		sealed class ZipReader : IDisposable
		{
			readonly string path;
			ScZip other;
			Dictionary<string, ScEntry> byName;

			public ZipReader(string path) { this.path = path; }

			public Stream Open(ZipArchiveEntry entry)
			{
				try { return entry.Open(); }
				catch (InvalidDataException)
				{
					if (other == null)
					{
						other = ScZip.Open(new FileInfo(path));
						byName = new Dictionary<string, ScEntry>(StringComparer.Ordinal);
						foreach (ScEntry s in other.Entries) byName[s.Key.Replace('\\', '/')] = s;
					}
					ScEntry found;
					if (!byName.TryGetValue(entry.FullName.Replace('\\', '/'), out found) || found.IsEncrypted) throw;
					return new CrcStream(found.OpenEntryStream(), (uint)found.Crc, found.Size, entry.FullName);
				}
			}

			public void Dispose()
			{
				if (other != null) { other.Dispose(); other = null; }
			}
		}

		/// <summary>Periksa ukuran dan CRC saat aliran selesai dibaca.</summary>
		sealed class CrcStream : Stream
		{
			readonly Stream inner;
			readonly uint expected;
			readonly long size;
			readonly string name;
			readonly Crc32 crc = new Crc32();
			long total;

			public CrcStream(Stream inner, uint expected, long size, string name)
			{
				this.inner = inner; this.expected = expected; this.size = size; this.name = name;
			}
			public override bool CanRead { get { return true; } }
			public override bool CanSeek { get { return false; } }
			public override bool CanWrite { get { return false; } }
			public override long Length { get { throw new NotSupportedException(); } }
			public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
			public override void Flush() { }
			public override int Read(byte[] b, int o, int c)
			{
				int n = inner.Read(b, o, c);
				if (n > 0) { crc.Update(b, o, n); total += n; }
				else if (c > 0 && (total != size || crc.Value != expected))
					throw new InvalidDataException(Loc.F("Pemeriksaan CRC gagal (data rusak): {0}", name));
				return n;
			}
			public override long Seek(long o, SeekOrigin s) { throw new NotSupportedException(); }
			public override void SetLength(long v) { throw new NotSupportedException(); }
			public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
			protected override void Dispose(bool disposing)
			{
				if (disposing) inner.Dispose();
				base.Dispose(disposing);
			}
		}
	}
}
