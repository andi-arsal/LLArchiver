using System;
using System.Collections.Generic;
using System.IO;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace LLArchiver.Archives
{
	/// <summary>
	/// Pembaca read-only untuk RAR, 7z, TAR, GZ, BZ2, XZ, dll (memakai SharpCompress).
	/// Sengaja tidak mengimplementasikan Add/Delete: format ini tidak boleh diubah.
	/// </summary>
	public sealed class ExternalProvider : IArchiveProvider
	{
		readonly string path;
		SharpCompress.Archives.IArchive arc;
		List<ArchiveEntry> entries = new List<ArchiveEntry>();
		string format = Loc.T("Arsip");
		bool encrypted;
		ReaderOptions options;

		public ExternalProvider(string path, string password)
		{
			this.path = path;
			ReaderOptions opts = new ReaderOptions();
			if (!string.IsNullOrEmpty(password)) opts.Password = password;
			options = opts;

			try
			{
				arc = ArchiveFactory.Open(path, opts);
				Load();
			}
			catch (Exception ex)
			{
				if (arc != null) { arc.Dispose(); arc = null; }
				if (ex is PasswordRequiredException) throw;
				// Header terenkripsi yang didekripsi dengan password salah menghasilkan sampah
				// (CryptographicException / OverflowException / InvalidFormatException, dll.)
				if (!string.IsNullOrEmpty(password))
					throw new PasswordRequiredException(true);
				if (ex is System.Security.Cryptography.CryptographicException ||
				    ex.Message.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
					throw new PasswordRequiredException(false);
				throw;
			}

			if (encrypted && string.IsNullOrEmpty(password))
			{
				arc.Dispose();
				arc = null;
				throw new PasswordRequiredException(false);
			}
		}

		void Load()
		{
			switch (arc.Type)
			{
				case ArchiveType.Rar: format = "RAR"; break;
				case ArchiveType.SevenZip: format = "7-Zip"; break;
				case ArchiveType.Tar: format = "TAR"; break;
				case ArchiveType.GZip: format = "GZIP"; break;
				case ArchiveType.Zip: format = "ZIP"; break;
				default: format = arc.Type.ToString(); break;
			}

			string fallbackName = Path.GetFileNameWithoutExtension(path);
			List<ArchiveEntry> list = new List<ArchiveEntry>();
			foreach (IArchiveEntry se in arc.Entries)
			{
				string key = se.Key;
				if (string.IsNullOrEmpty(key)) key = fallbackName;
				ArchiveEntry e = new ArchiveEntry();
				e.Path = ArchiveUtil.NormalizePath(key);
				if (e.Path.Length == 0) continue;
				e.IsDirectory = se.IsDirectory;
				e.Size = se.IsDirectory ? 0 : se.Size;
				e.PackedSize = se.IsDirectory ? 0 : se.CompressedSize;
				e.Modified = se.LastModifiedTime.HasValue ? se.LastModifiedTime.Value : DateTime.MinValue;
				try
				{
					// beberapa format (mis. RAR5 di SharpCompress lama) melempar exception saat membaca CRC
					long crc = se.IsDirectory ? 0 : se.Crc;
					e.HasCrc = crc != 0;
					e.Crc = unchecked((uint)crc);
				}
				catch (Exception) { e.HasCrc = false; }
				e.Encrypted = se.IsEncrypted;
				if (se.IsEncrypted) encrypted = true;
				e.Tag = se;
				list.Add(e);
			}
			entries = list;
		}

		public string FilePath { get { return path; } }
		public string FormatName { get { return format; } }
		public bool CanModify { get { return false; } }
		public bool IsEncrypted { get { return encrypted; } }
		public IList<ArchiveEntry> Entries { get { return entries; } }

		public void Dispose()
		{
			if (arc != null) { arc.Dispose(); arc = null; }
		}

		public void Extract(IList<ArchiveEntry> list, Func<ArchiveEntry, Stream> openOutput, OpContext ctx)
		{
			if (arc.IsSolid)
			{
				// Arsip solid harus dibaca berurutan
				Dictionary<string, ArchiveEntry> wanted = new Dictionary<string, ArchiveEntry>(StringComparer.Ordinal);
				foreach (ArchiveEntry e in list)
					if (!e.IsDirectory) wanted[((IArchiveEntry)e.Tag).Key ?? ""] = e;

				if (wanted.Count == 0) return;
				// instance baru: reader solid menutup stream arsip saat di-dispose, sehingga tidak bisa dipakai ulang
				using (SharpCompress.Archives.IArchive fresh = ArchiveFactory.Open(path, options))
				using (IReader reader = fresh.ExtractAllEntries())
				{
					while (reader.MoveToNextEntry())
					{
						ctx.Check();
						if (reader.Entry.IsDirectory) continue;
						ArchiveEntry ours;
						if (!wanted.TryGetValue(reader.Entry.Key ?? "", out ours)) continue;
						ctx.File(ours.Path);
						Stream o = openOutput(ours);
						if (o == null) continue;
						using (o)
						using (Stream s = reader.OpenEntryStream())
							ArchiveUtil.Copy(s, o, ctx);
					}
				}
				return;
			}

			foreach (ArchiveEntry e in list)
			{
				ctx.File(e.Path);
				if (e.IsDirectory) continue;
				Stream o = openOutput(e);
				if (o == null) continue;
				using (o)
				using (Stream s = ((IArchiveEntry)e.Tag).OpenEntryStream())
					ArchiveUtil.Copy(s, o, ctx);
			}
		}

		public void Add(IList<AddItem> items, int level, OpContext ctx)
		{
			throw new NotSupportedException(Loc.F("Arsip {0} bersifat read-only.", format));
		}

		public void Delete(IList<string> paths, OpContext ctx)
		{
			throw new NotSupportedException(Loc.F("Arsip {0} bersifat read-only.", format));
		}
	}
}
