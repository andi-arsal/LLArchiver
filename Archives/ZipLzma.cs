using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SharpCompress.Compressors.LZMA;

namespace LLArchiver.Archives
{
	/// <summary>
	/// Menambahkan entri LZMA (metode ZIP 14) ke file ZIP. System.IO.Compression hanya bisa menulis Deflate,
	/// yang kamusnya tetap 32 KB. Data entri lama tidak disentuh; direktori pusatnya disalin apa adanya.
	/// </summary>
	static class ZipLzma
	{
		const uint LocalSig = 0x04034b50, CentralSig = 0x02014b50, EndSig = 0x06054b50;
		const uint End64Sig = 0x06064b50, Locator64Sig = 0x07064b50;
		const ushort Zip64Id = 1;
		const long Max32 = 0xFFFFFFFFL;
		// di atas ukuran ini header lokal menyediakan tempat ukuran 64-bit (hasil kompresi bisa sedikit membesar)
		const long Zip64Threshold = 0xF0000000L;

		/// <param name="cap">Ukuran kamus maksimum dalam byte.</param>
		/// <param name="progress">Dipanggil dengan jumlah byte sumber yang sudah dibaca; boleh null.</param>
		public static void Append(string zipPath, IList<AddItem> items, int level, int cap, OpContext ctx, Action<long> progress)
		{
			using (FileStream f = new FileStream(zipPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			{
				BinaryReader r = new BinaryReader(f);
				BinaryWriter w = new BinaryWriter(f);
				long count, cdStart, cdSize, delta;
				byte[] comment;
				ReadEnd(f, r, out count, out cdStart, out cdSize, out delta, out comment);

				f.Position = cdStart;
				byte[] oldDirectory = r.ReadBytes(checked((int)cdSize));
				f.SetLength(cdStart);
				f.Position = cdStart;

				MemoryStream added = new MemoryStream();
				BinaryWriter cd = new BinaryWriter(added);
				foreach (AddItem a in items)
				{
					ctx.File(a.ArchivePath);
					WriteEntry(f, w, cd, a, level, cap, delta, ctx, progress);
					count++;
				}
				cd.Flush();

				long newStart = f.Position;
				w.Write(oldDirectory);
				w.Write(added.GetBuffer(), 0, (int)added.Length);
				w.Flush();
				long newSize = f.Position - newStart;
				long offset = newStart - delta;

				if (count >= 0xFFFF || newSize >= Max32 || offset >= Max32)
				{
					long end64 = f.Position - delta;
					w.Write(End64Sig); w.Write(44L); w.Write((ushort)45); w.Write((ushort)45);
					w.Write(0); w.Write(0); w.Write(count); w.Write(count); w.Write(newSize); w.Write(offset);
					w.Write(Locator64Sig); w.Write(0); w.Write(end64); w.Write(1);
				}
				w.Write(EndSig); w.Write((ushort)0); w.Write((ushort)0);
				w.Write((ushort)Math.Min(count, 0xFFFF)); w.Write((ushort)Math.Min(count, 0xFFFF));
				w.Write((uint)Math.Min(newSize, Max32)); w.Write((uint)Math.Min(offset, Max32));
				w.Write((ushort)comment.Length); w.Write(comment);
				w.Flush();
			}
		}

		static void ReadEnd(FileStream f, BinaryReader r, out long count, out long cdStart, out long cdSize, out long delta, out byte[] comment)
		{
			int tail = (int)Math.Min(f.Length, 22 + 0xFFFF);
			f.Position = f.Length - tail;
			byte[] buf = r.ReadBytes(tail);
			int at = -1;
			for (int i = buf.Length - 22; i >= 0; i--)
				if (buf[i] == 0x50 && buf[i + 1] == 0x4B && buf[i + 2] == 5 && buf[i + 3] == 6) { at = i; break; }
			if (at < 0) throw new InvalidDataException(Loc.T("Direktori ZIP rusak."));

			long endPos = f.Length - tail + at;
			count = BitConverter.ToUInt16(buf, at + 10);
			cdSize = BitConverter.ToUInt32(buf, at + 12);
			long cdOffset = BitConverter.ToUInt32(buf, at + 16);
			int commentLen = Math.Min(BitConverter.ToUInt16(buf, at + 20), buf.Length - at - 22);
			comment = new byte[commentLen];
			Array.Copy(buf, at + 22, comment, 0, commentLen);

			long directoryEnd = endPos;
			if (endPos >= 20 + 56)
			{
				f.Position = endPos - 20;
				if (r.ReadUInt32() == Locator64Sig)
				{
					// ZIP64: rekaman 56 byte tepat sebelum locator
					f.Position = endPos - 20 - 56;
					if (r.ReadUInt32() != End64Sig) throw new InvalidDataException(Loc.T("Direktori ZIP rusak."));
					f.Position += 28;
					count = r.ReadInt64();
					cdSize = r.ReadInt64();
					cdOffset = r.ReadInt64();
					directoryEnd = endPos - 20 - 56;
				}
			}
			cdStart = directoryEnd - cdSize;
			delta = cdStart - cdOffset;   // data tambahan di depan ZIP (mis. self-extracting)
			if (cdStart < 0 || cdSize < 0 || delta < 0) throw new InvalidDataException(Loc.T("Direktori ZIP rusak."));
		}

		static void WriteEntry(FileStream f, BinaryWriter w, BinaryWriter cd, AddItem a, int level, int cap,
			long delta, OpContext ctx, Action<long> progress)
		{
			string name = ArchiveUtil.NormalizePath(a.ArchivePath);
			if (a.IsDirectory) name += "/";
			byte[] nameBytes = Encoding.UTF8.GetBytes(name);
			if (nameBytes.Length > 0xFFFF) throw new InvalidDataException(Loc.F("Nama file tidak valid di dalam arsip: {0}", name));

			FileStream input = a.IsDirectory ? null
				: new FileStream(a.DiskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			try
			{
				DateTime t = a.IsDirectory ? Directory.GetLastWriteTime(a.DiskPath) : File.GetLastWriteTime(a.DiskPath);
				if (t.Year < 1980 || t.Year > 2107) t = DateTime.Now;
				uint dosTime = (uint)(((t.Year - 1980) << 25) | (t.Month << 21) | (t.Day << 16) | (t.Hour << 11) | (t.Minute << 5) | (t.Second / 2));

				long length = input == null ? 0 : input.Length;
				// file kosong harus Store: System.IO.Compression menandai ulang entri kosong sebagai Store
				// saat ZIP diubah tetapi tetap menyalin datanya, sehingga entri LZMA kosong menjadi rusak
				bool lzma = length > 0 && level > 0;
				bool big = length >= Zip64Threshold;
				ushort method = (ushort)(lzma ? 14 : 0);
				ushort flags = (ushort)(0x0800 | (lzma ? 2 : 0));   // nama UTF-8; LZMA memakai penanda akhir
				ushort version = (ushort)(lzma ? 63 : (big ? 45 : 20));

				long headerPos = f.Position;
				w.Write(LocalSig); w.Write(version); w.Write(flags); w.Write(method); w.Write(dosTime);
				w.Write(0u); w.Write(0u); w.Write(0u);   // CRC dan ukuran diisi setelah data ditulis
				w.Write((ushort)nameBytes.Length); w.Write((ushort)(big ? 20 : 0));
				w.Write(nameBytes);
				w.Flush();
				long extraPos = f.Position;
				if (big) { w.Write(Zip64Id); w.Write((ushort)16); w.Write(0L); w.Write(0L); }
				w.Flush();

				long dataPos = f.Position;
				Crc32 crc = new Crc32();
				long size = 0;
				if (input != null)
				{
					LzmaStream lz = null;
					try
					{
						Stream sink = f;
						if (lzma)
						{
							lz = LzmaTools.Create(new NonClosing(f), length, cap, level, true);
							// awalan ZIP-LZMA: versi SDK 9.20, panjang properti, lalu 5 byte properti
							w.Write((byte)9); w.Write((byte)20); w.Write((ushort)5);
							w.Write(lz.Properties, 0, 5);
							w.Flush();
							sink = lz;
						}
						byte[] buf = new byte[81920];
						int n;
						while ((n = input.Read(buf, 0, buf.Length)) > 0)
						{
							crc.Update(buf, 0, n);
							sink.Write(buf, 0, n);
							size += n;
							if (progress != null) progress(n);
							ctx.Check();
						}
					}
					finally
					{
						if (lz != null) lz.Dispose();
					}
				}

				long endPos = f.Position;
				long packed = endPos - dataPos;
				uint crcValue = input == null ? 0u : crc.Value;
				if (!big && (size >= Max32 || packed >= Max32))
					throw new IOException(Loc.F("File berubah saat dikompres: {0}", name));

				f.Position = headerPos + 14;
				w.Write(crcValue);
				w.Write(big ? uint.MaxValue : (uint)packed);
				w.Write(big ? uint.MaxValue : (uint)size);
				w.Flush();
				if (big) { f.Position = extraPos + 4; w.Write(size); w.Write(packed); w.Flush(); }
				f.Position = endPos;

				long offset = headerPos - delta;
				bool offset64 = offset >= Max32;
				int extraLen = (big ? 16 : 0) + (offset64 ? 8 : 0);
				cd.Write(CentralSig); cd.Write(version); cd.Write(version); cd.Write(flags); cd.Write(method); cd.Write(dosTime);
				cd.Write(crcValue);
				cd.Write(big ? uint.MaxValue : (uint)packed);
				cd.Write(big ? uint.MaxValue : (uint)size);
				cd.Write((ushort)nameBytes.Length);
				cd.Write((ushort)(extraLen > 0 ? extraLen + 4 : 0));
				cd.Write((ushort)0); cd.Write((ushort)0); cd.Write((ushort)0);
				cd.Write(a.IsDirectory ? 0x10u : 0x20u);
				cd.Write(offset64 ? uint.MaxValue : (uint)offset);
				cd.Write(nameBytes);
				if (extraLen > 0)
				{
					cd.Write(Zip64Id); cd.Write((ushort)extraLen);
					if (big) { cd.Write(size); cd.Write(packed); }
					if (offset64) cd.Write(offset);
				}
			}
			finally
			{
				if (input != null) input.Dispose();
			}
		}

		/// <summary>Encoder LZMA menutup aliran tujuannya; pembungkus ini mencegah file ZIP ikut tertutup.</summary>
		sealed class NonClosing : Stream
		{
			readonly Stream inner;
			public NonClosing(Stream inner) { this.inner = inner; }
			public override bool CanRead { get { return false; } }
			public override bool CanSeek { get { return false; } }
			public override bool CanWrite { get { return true; } }
			public override long Length { get { throw new NotSupportedException(); } }
			public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
			public override void Flush() { inner.Flush(); }
			public override int Read(byte[] b, int o, int c) { throw new NotSupportedException(); }
			public override long Seek(long o, SeekOrigin s) { throw new NotSupportedException(); }
			public override void SetLength(long v) { throw new NotSupportedException(); }
			public override void Write(byte[] b, int o, int c) { inner.Write(b, o, c); }
		}
	}
}
