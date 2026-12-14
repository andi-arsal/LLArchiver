using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SharpCompress.Compressors.LZMA;

namespace LLArchiver.Archives
{
	/*
	 * Format LLARCHIVE (.llarchive) v1
	 * --------------------------------
	 *  [Magic 8 byte : "LLARCH" 1A 01]
	 *  [Blok data entri ... (tiap entri: Store/Deflate, opsional AES-256-CBC dengan IV 16 byte di depan)]
	 *  [Direktori (Deflate, opsional AES) : "LLD1", lalu per entri:
	 *       string path(UTF-8), byte flags (1=folder, 2=terenkripsi), byte method (0 store, 1 deflate, 2 LZMA,
	 *       3 anggota blok solid, 4 LLACC untuk BMP 24-bit),
	 *       long size, long packed, long offset, uint crc32, long mtimeUtcTicks]
	 *  [Footer 48 byte : long dirOffset, long dirLength, int count, int flags(1=terenkripsi),
	 *       byte[16] salt PBKDF2, "LLEND" 1A 01 00]
	 *
	 * Arsip BERPASSWORD yang dibuat sekarang memakai versi 2 (byte magic terakhir = 02):
 *  [Magic "LLARCH" 1A 02][data: IV + AES-256-CBC][direktori "LLD3" terkompresi + terenkripsi]
 *  [trailer 52 byte : int iterasi PBKDF2, byte[16] pemeriksa password, byte[32] HMAC direktori][footer 48 byte]
 *  Direktori LLD3 = LLD2 ditambah HMAC-SHA256 (32 byte) untuk tiap blok solid dan tiap file non-solid.
 *  HMAC diperiksa sebelum data didekripsi (lihat LlaCrypto.cs).
 *  Arsip berpassword versi 1 (PBKDF2-SHA1, tanpa HMAC) tetap bisa dibuka dan diubah dalam format versi 1.
 *  Arsip tanpa password selalu versi 1.
 *
 * Direktori ada di akhir file sehingga tambah/hapus cukup menulis ulang ke file sementara.
	 * Jika diberi password, nama file ikut terenkripsi (header encryption seperti WinRAR -hp).
	 */
	public sealed class LlaArchive : IArchiveProvider
	{
		static readonly byte[] Magic = { 0x4C, 0x4C, 0x41, 0x52, 0x43, 0x48, 0x1A, 0x01 };
		static readonly byte[] MagicSecure = { 0x4C, 0x4C, 0x41, 0x52, 0x43, 0x48, 0x1A, 0x02 };   // berpassword + HMAC
		const int TrailerSize = 4 + LlaCrypto.CheckSize + LlaCrypto.MacSize;
		static readonly byte[] EndMagic = { 0x4C, 0x4C, 0x45, 0x4E, 0x44, 0x1A, 0x01, 0x00 };
		const int FooterSize = 8 + 8 + 4 + 4 + 16 + 8;
		const int LegacyIterations = 50000;   // arsip berpassword versi 1
		const byte MethodLlacc = 4;           // isi = data llacc.dll (opsional AES); tidak pernah masuk blok solid
		sealed class Rec
		{
			public string Path;
			public bool IsDir;
			public bool Encrypted;
			public byte Method;
			public long Size, Packed, Offset;
			public uint Crc;
			public long MTicks;
			public int Block = -1;   // >= 0: anggota blok solid (Method 3); Offset = posisi di aliran tak terkompresi blok
			public byte[] Mac;       // versi 2: HMAC data file non-solid
		}

		/// <summary>Blok solid: banyak file digabung jadi satu aliran LZMA (opsional AES).</summary>
		sealed class Blk
		{
			public long Offset, Packed, Size;
			public bool Encrypted;
			public byte[] Mac;       // versi 2: HMAC seluruh blok
		}

		List<Blk> blocks = new List<Blk>();

		readonly string path;
		byte[] salt;
		byte[] key;
		bool encrypted;
		bool secure;          // true = arsip berpassword versi 2 (dengan HMAC)
		byte[] macKey, passwordCheck;
		int iterations;
		List<Rec> recs = new List<Rec>();
		List<ArchiveEntry> entries = new List<ArchiveEntry>();

		LlaArchive(string path)
		{
			this.path = path;
		}

		public static LlaArchive Open(string path, string password)
		{
			LlaArchive a = new LlaArchive(path);
			a.Load(password);
			return a;
		}

		public static void CreateEmpty(string path, string password)
		{
			LlaArchive a = new LlaArchive(path);
			a.salt = new byte[16];
			using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(a.salt);
			if (!string.IsNullOrEmpty(password))
			{
				a.encrypted = true;
				a.secure = true;
				a.iterations = LlaCrypto.DefaultIterations;
				LlaCrypto.DeriveKeys(password, a.salt, a.iterations, out a.key, out a.macKey, out a.passwordCheck);
			}
			a.Rewrite(delegate(Rec r) { return true; }, new List<AddItem>(), 2, 0, false, false, OpContext.None);
		}

		public string FilePath { get { return path; } }
		public string FormatName { get { return "LLARCHIVE"; } }
		public bool CanModify { get { return true; } }
		public bool IsEncrypted { get { return encrypted; } }
		public IList<ArchiveEntry> Entries { get { return entries; } }
		public void Dispose() { }

		// ================== crypto helpers ==================
		static byte[] Derive(string password, byte[] salt)
		{
			using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, LegacyIterations))
				return kdf.GetBytes(32);
		}

		static Aes NewAes()
		{
			Aes aes = Aes.Create();
			aes.Mode = CipherMode.CBC;
			aes.Padding = PaddingMode.PKCS7;
			return aes;
		}

		static byte[] RandomBytes(int n)
		{
			byte[] b = new byte[n];
			using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
			return b;
		}

		static void ReadExact(Stream s, byte[] buf)
		{
			int off = 0;
			while (off < buf.Length)
			{
				int n = s.Read(buf, off, buf.Length - off);
				if (n <= 0) throw new EndOfStreamException();
				off += n;
			}
		}

		// ================== load ==================
		void Load(string password)
		{
			byte[] raw;
			int count;
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				if (fs.Length < Magic.Length + FooterSize) throw new InvalidDataException(Loc.T("File LLARCHIVE tidak valid."));
				byte[] head = new byte[8];
				ReadExact(fs, head);
				for (int i = 0; i < 6; i++)
					if (head[i] != Magic[i]) throw new InvalidDataException(Loc.T("Bukan file LLARCHIVE."));
				if (head[7] != Magic[7] && head[7] != MagicSecure[7]) throw new InvalidDataException(Loc.T("Versi LLARCHIVE tidak didukung."));
				secure = head[7] == MagicSecure[7];
				if (secure && head[6] != MagicSecure[6]) throw new InvalidDataException(Loc.T("Bukan file LLARCHIVE."));

				fs.Seek(-FooterSize, SeekOrigin.End);
				BinaryReader br = new BinaryReader(fs);
				long dirOff = br.ReadInt64();
				long dirLen = br.ReadInt64();
				count = br.ReadInt32();
				int flags = br.ReadInt32();
				salt = br.ReadBytes(16);
				byte[] end = br.ReadBytes(8);
				for (int i = 0; i < 8; i++)
					if (end[i] != EndMagic[i]) throw new InvalidDataException(Loc.T("Footer LLARCHIVE rusak (file terpotong?)."));
				if (dirOff < 8 || dirLen < 0 || dirOff + dirLen > fs.Length - FooterSize || count < 0)
					throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
				encrypted = (flags & 1) != 0;

				byte[] storedCheck = null, storedMac = null;
				if (secure)
				{
					// versi 2 selalu berpassword; trailer berada tepat di antara direktori dan footer
					if (!encrypted || dirLen > int.MaxValue / 2 || dirOff + dirLen != fs.Length - FooterSize - TrailerSize)
						throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
					fs.Seek(dirOff + dirLen, SeekOrigin.Begin);
					iterations = br.ReadInt32();
					storedCheck = br.ReadBytes(LlaCrypto.CheckSize);
					storedMac = br.ReadBytes(LlaCrypto.MacSize);
					if (iterations < LlaCrypto.MinIterations || iterations > LlaCrypto.MaxIterations)
						throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
				}

				if (encrypted)
				{
					if (string.IsNullOrEmpty(password)) throw new PasswordRequiredException(false);
					if (!secure) key = Derive(password, salt);
					else
					{
						LlaCrypto.DeriveKeys(password, salt, iterations, out key, out macKey, out passwordCheck);
						if (!LlaCrypto.Same(passwordCheck, storedCheck)) throw new PasswordRequiredException(true);
					}
				}

				fs.Seek(dirOff, SeekOrigin.Begin);
				raw = new byte[dirLen];
				ReadExact(fs, raw);

				// password sudah cocok, jadi HMAC yang berbeda berarti arsip rusak atau diubah
				if (secure && !LlaCrypto.Same(storedMac, LlaCrypto.DirectoryMac(macKey, MagicSecure, iterations, salt, dirOff, count, flags, raw)))
					throw Tampered(null);
			}

			byte[] plain;
			try { plain = DecodeBlock(raw); }
			catch (CryptographicException) { throw new PasswordRequiredException(true); }
			catch (InvalidDataException)
			{
				if (encrypted) throw new PasswordRequiredException(true);
				throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
			}

			List<Rec> list = new List<Rec>();
			List<Blk> blkList = new List<Blk>();
			using (BinaryReader r = new BinaryReader(new MemoryStream(plain), Encoding.UTF8))
			{
				string dirMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
				bool v3 = dirMagic == "LLD3";
				bool v2 = v3 || dirMagic == "LLD2";
				if (secure != v3 || (dirMagic != "LLD1" && !v2))
				{
					if (encrypted) throw new PasswordRequiredException(true);
					throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
				}
				if (v2)
				{
					int bc = r.ReadInt32();
					for (int i = 0; i < bc; i++)
					{
						Blk b = new Blk();
						b.Offset = r.ReadInt64();
						b.Packed = r.ReadInt64();
						b.Size = r.ReadInt64();
						b.Encrypted = r.ReadByte() != 0;
						if (v3)
						{
							if (!b.Encrypted) throw Tampered(null);
							b.Mac = r.ReadBytes(LlaCrypto.MacSize);
						}
						blkList.Add(b);
					}
				}
				for (int i = 0; i < count; i++)
				{
					Rec e = new Rec();
					e.Path = ArchiveUtil.NormalizePath(r.ReadString());
					byte fl = r.ReadByte();
					e.IsDir = (fl & 1) != 0;
					e.Encrypted = (fl & 2) != 0;
					e.Method = r.ReadByte();
					e.Size = r.ReadInt64();
					e.Packed = r.ReadInt64();
					e.Offset = r.ReadInt64();
					e.Crc = r.ReadUInt32();
					e.MTicks = r.ReadInt64();
					if (v2) e.Block = r.ReadInt32();
					if (v3 && !e.IsDir)
					{
						if (!e.Encrypted) throw Tampered(null);
						if (e.Method != 3) e.Mac = r.ReadBytes(LlaCrypto.MacSize);
					}
					if (e.Method == 3 && (e.Block < 0 || e.Block >= blkList.Count))
						throw new InvalidDataException(Loc.T("Direktori LLARCHIVE rusak."));
					list.Add(e);
				}
			}
			recs = list;
			blocks = blkList;
			RebuildEntries();
		}

		static InvalidDataException Tampered(string entryPath)
		{
			return new InvalidDataException(entryPath == null
				? Loc.T("Arsip rusak atau telah diubah (pemeriksaan keamanan gagal).")
				: Loc.F("Arsip rusak atau telah diubah (pemeriksaan keamanan gagal): {0}", entryPath));
		}

		/// <summary>Versi 2: periksa HMAC potongan data SEBELUM didekripsi. Arsip lain tidak diperiksa.</summary>
		void VerifySegment(Stream file, long offset, long length, byte[] mac, string name, OpContext ctx)
		{
			if (!secure) return;
			if (offset < 0 || length < 0 || offset + length > file.Length ||
				!LlaCrypto.Same(mac, LlaCrypto.SegmentMac(macKey, file, offset, length, ctx)))
				throw Tampered(name);
		}

		void RebuildEntries()
		{
			entries = new List<ArchiveEntry>(recs.Count);
			foreach (Rec r in recs)
			{
				ArchiveEntry e = new ArchiveEntry();
				e.Path = r.Path;
				e.IsDirectory = r.IsDir;
				e.Size = r.Size;
				e.PackedSize = r.Packed;
				e.HasCrc = !r.IsDir;
				e.Crc = r.Crc;
				e.Encrypted = r.Encrypted;
				try { e.Modified = new DateTime(r.MTicks, DateTimeKind.Utc).ToLocalTime(); }
				catch (Exception) { e.Modified = DateTime.MinValue; }
				e.Tag = r;
				entries.Add(e);
			}
		}

		// ================== direktori ==================
		byte[] DecodeBlock(byte[] raw)
		{
			Stream s = new MemoryStream(raw);
			if (encrypted)
			{
				byte[] iv = new byte[16];
				ReadExact(s, iv);
				using (Aes aes = NewAes())
				{
					s = new CryptoStream(s, aes.CreateDecryptor(key, iv), CryptoStreamMode.Read);
					return Inflate(s);
				}
			}
			return Inflate(s);
		}

		static byte[] Inflate(Stream s)
		{
			using (DeflateStream ds = new DeflateStream(s, CompressionMode.Decompress))
			using (MemoryStream ms = new MemoryStream())
			{
				byte[] buf = new byte[8192];
				int n;
				while ((n = ds.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
				return ms.ToArray();
			}
		}

		byte[] EncodeBlock(byte[] plain)
		{
			MemoryStream comp = new MemoryStream();
			using (DeflateStream ds = new DeflateStream(comp, CompressionLevel.Optimal, true))
				ds.Write(plain, 0, plain.Length);
			byte[] data = comp.ToArray();
			if (!encrypted) return data;

			byte[] iv = RandomBytes(16);
			using (Aes aes = NewAes())
			using (MemoryStream o = new MemoryStream())
			{
				o.Write(iv, 0, 16);
				using (CryptoStream cs = new CryptoStream(o, aes.CreateEncryptor(key, iv), CryptoStreamMode.Write))
				{
					cs.Write(data, 0, data.Length);
					cs.FlushFinalBlock();
				}
				return o.ToArray();
			}
		}

		void WriteDirectory(Stream o, List<Rec> list, List<Blk> blkList)
		{
			MemoryStream ms = new MemoryStream();
			BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8);
			w.Write(Encoding.ASCII.GetBytes(secure ? "LLD3" : "LLD2"));
			w.Write(blkList.Count);
			foreach (Blk b in blkList)
			{
				w.Write(b.Offset);
				w.Write(b.Packed);
				w.Write(b.Size);
				w.Write((byte)(b.Encrypted ? 1 : 0));
				if (secure) w.Write(b.Mac);
			}
			foreach (Rec e in list)
			{
				w.Write(e.Path);
				w.Write((byte)((e.IsDir ? 1 : 0) | (e.Encrypted ? 2 : 0)));
				w.Write(e.Method);
				w.Write(e.Size);
				w.Write(e.Packed);
				w.Write(e.Offset);
				w.Write(e.Crc);
				w.Write(e.MTicks);
				w.Write(e.Block);
				if (secure && !e.IsDir && e.Method != 3) w.Write(e.Mac);
			}
			w.Flush();
			byte[] block = EncodeBlock(ms.ToArray());

			long dirOff = o.Position;
			o.Write(block, 0, block.Length);
			BinaryWriter fw = new BinaryWriter(o);
			if (secure)
			{
				byte[] dirMac = LlaCrypto.DirectoryMac(macKey, MagicSecure, iterations, salt, dirOff, list.Count, 1, block);
				fw.Write(iterations);
				fw.Write(passwordCheck);
				fw.Write(dirMac);
			}
			fw.Write(dirOff);
			fw.Write((long)block.Length);
			fw.Write(list.Count);
			fw.Write(encrypted ? 1 : 0);
			fw.Write(salt, 0, 16);
			fw.Write(EndMagic, 0, 8);
			fw.Flush();
		}

		// ================== ekstrak ==================
		public void Extract(IList<ArchiveEntry> list, Func<ArchiveEntry, Stream> openOutput, OpContext ctx)
		{
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				Dictionary<int, List<ArchiveEntry>> solid = new Dictionary<int, List<ArchiveEntry>>();
				foreach (ArchiveEntry e in list)
				{
					Rec rec = (Rec)e.Tag;
					if (!e.IsDirectory && rec.Method == 3)
					{
						List<ArchiveEntry> g;
						if (!solid.TryGetValue(rec.Block, out g)) { g = new List<ArchiveEntry>(); solid[rec.Block] = g; }
						g.Add(e);
						continue;
					}
					ctx.File(e.Path);
					if (e.IsDirectory) continue;
					// diperiksa sebelum file tujuan dibuka, agar arsip rusak tidak mengosongkan file yang sudah ada
					VerifySegment(fs, rec.Offset, rec.Packed, rec.Mac, e.Path, ctx);
					if (rec.Method > MethodLlacc) throw new InvalidDataException(Loc.F("Metode kompresi tidak didukung: {0}", e.Path));
					if (rec.Method == MethodLlacc) LlaccPlugin.Require(e.Path);
					Stream o = openOutput(e);
					if (o == null) continue;
					using (o) ExtractOne(fs, rec, o, ctx);
				}

				// anggota blok solid: satu kali baca berurutan per blok
				foreach (KeyValuePair<int, List<ArchiveEntry>> kv in solid)
				{
					List<ArchiveEntry> g = kv.Value;
					g.Sort(delegate(ArchiveEntry a, ArchiveEntry b) { return CompareInBlock((Rec)a.Tag, (Rec)b.Tag); });
					Blk blk = blocks[kv.Key];
					Stream src = OpenBlockStream(fs, blk, ((Rec)g[0].Tag).Path, ctx);
					long pos = 0;
					foreach (ArchiveEntry e in g)
					{
						Rec rec = (Rec)e.Tag;
						ctx.File(e.Path);
						SkipBytes(src, rec.Offset - pos, ctx);
						pos = rec.Offset;
						Stream o = openOutput(e);
						try { ReadMember(src, rec, o, ctx); }
						finally { if (o != null) o.Dispose(); }
						pos += rec.Size;
					}
				}
			}
		}

		/// <summary>
		/// Urutan baca anggota blok solid. File kosong punya posisi yang sama dengan file sesudahnya,
		/// sehingga harus didahulukan; bila tertukar, posisi baca meleset dan file berikutnya dianggap rusak.
		/// </summary>
		static int CompareInBlock(Rec a, Rec b)
		{
			int c = a.Offset.CompareTo(b.Offset);
			return c != 0 ? c : a.Size.CompareTo(b.Size);
		}

		/// <summary>Buka aliran tak terkompresi sebuah blok solid (dekripsi + LZMA).</summary>
		Stream OpenBlockStream(FileStream fs, Blk blk, string name, OpContext ctx)
		{
			VerifySegment(fs, blk.Offset, blk.Packed, blk.Mac, name, ctx);
			fs.Seek(blk.Offset, SeekOrigin.Begin);
			Stream src = new SubStream(fs, blk.Packed);
			if (blk.Encrypted)
			{
				if (key == null) throw new PasswordRequiredException(false);
				byte[] iv = new byte[16];
				ReadExact(src, iv);
				Aes aes = NewAes();
				src = new CryptoStream(src, aes.CreateDecryptor(key, iv), CryptoStreamMode.Read);
			}
			byte[] props = new byte[5];
			ReadExact(src, props);
			return new LzmaStream(props, src, -1, blk.Size);
		}

		static void SkipBytes(Stream s, long count, OpContext ctx)
		{
			byte[] buf = new byte[81920];
			while (count > 0)
			{
				int n = s.Read(buf, 0, (int)Math.Min(buf.Length, count));
				if (n <= 0) throw new EndOfStreamException();
				count -= n;
				ctx.Check();
			}
		}

		/// <summary>Baca satu anggota solid dari aliran blok; dst boleh null (dilewati). Verifikasi CRC.</summary>
		static void ReadMember(Stream src, Rec rec, Stream dst, OpContext ctx)
		{
			Crc32 crc = new Crc32();
			byte[] buf = new byte[81920];
			long left = rec.Size;
			while (left > 0)
			{
				int n = src.Read(buf, 0, (int)Math.Min(buf.Length, left));
				if (n <= 0) throw new EndOfStreamException();
				crc.Update(buf, 0, n);
				if (dst != null) dst.Write(buf, 0, n);
				left -= n;
				ctx.Bytes(n);
				ctx.Check();
			}
			if (crc.Value != rec.Crc)
				throw new InvalidDataException(Loc.F("Pemeriksaan CRC gagal (data rusak): {0}", rec.Path));
		}

		void ExtractOne(FileStream fs, Rec rec, Stream dst, OpContext ctx)
		{
			fs.Seek(rec.Offset, SeekOrigin.Begin);
			Stream src = new SubStream(fs, rec.Packed);
			Aes aes = null;
			try
			{
				if (rec.Encrypted)
				{
					if (key == null) throw new PasswordRequiredException(false);
					byte[] iv = new byte[16];
					ReadExact(src, iv);
					aes = NewAes();
					src = new CryptoStream(src, aes.CreateDecryptor(key, iv), CryptoStreamMode.Read);
				}
				if (rec.Method == MethodLlacc) { ExtractLlacc(src, rec, dst, ctx); return; }
				if (rec.Method == 1) src = new DeflateStream(src, CompressionMode.Decompress);
				else if (rec.Method == 2)
				{
					byte[] lzProps = new byte[5];
					ReadExact(src, lzProps);
					src = new LzmaStream(lzProps, src, -1, rec.Size);
				}

				Crc32 crc = new Crc32();
				byte[] buf = new byte[81920];
				long total = 0;
				int n;
				while ((n = src.Read(buf, 0, buf.Length)) > 0)
				{
					crc.Update(buf, 0, n);
					dst.Write(buf, 0, n);
					total += n;
					ctx.Bytes(n);
					ctx.Check();
				}
				if (total != rec.Size || crc.Value != rec.Crc)
					throw new InvalidDataException(Loc.F("Pemeriksaan CRC gagal (data rusak): {0}", rec.Path));
			}
			finally
			{
				if (aes != null) aes.Dispose();
			}
		}

		/// <summary>Method 4: seluruh data dibongkar di memori lalu diperiksa sebelum ditulis.</summary>
		static void ExtractLlacc(Stream src, Rec rec, Stream dst, OpContext ctx)
		{
			InvalidDataException damaged = new InvalidDataException(Loc.F("Pemeriksaan CRC gagal (data rusak): {0}", rec.Path));
			if (rec.Size < 0 || rec.Size > LlaccPlugin.MaxExtractSize) throw damaged;
			MemoryStream packed = new MemoryStream();
			byte[] buf = new byte[81920];
			int n;
			while ((n = src.Read(buf, 0, buf.Length)) > 0)
			{
				// hasil LLACC tidak pernah lebih besar dari data asli + header kecil
				if (packed.Length + n > rec.Size + 64) throw damaged;
				packed.Write(buf, 0, n);
				ctx.Check();
			}
			byte[] data;
			try { data = LlaccPlugin.Decompress(packed.ToArray(), (int)rec.Size); }
			catch (InvalidDataException) { throw damaged; }
			Crc32 crc = new Crc32();
			crc.Update(data, 0, data.Length);
			if (data.Length != rec.Size || crc.Value != rec.Crc) throw damaged;
			for (int at = 0; at < data.Length; at += buf.Length)
			{
				int part = Math.Min(buf.Length, data.Length - at);
				dst.Write(data, at, part);
				ctx.Bytes(part);
				ctx.Check();
			}
		}

		// ================== ubah isi ==================
		public void Add(IList<AddItem> items, int level, OpContext ctx)
		{
			bool solid = (level & ArchiveUtil.SolidFlag) != 0 && (level & 0xFF) > 0;
			bool llacc = (level & ArchiveUtil.LlaccFlag) != 0 && (level & 0xFF) > 0;
			if (llacc) LlaccPlugin.Require(null);
			int dictionary = ArchiveUtil.DictionaryOf(level);
			level &= 0xFF;
			HashSet<string> replaced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (AddItem a in items) replaced.Add(ArchiveUtil.NormalizePath(a.ArchivePath));
			try
			{
				Rewrite(delegate(Rec r) { return !replaced.Contains(r.Path); }, items, level, dictionary, solid, llacc, ctx);
			}
			catch (OutOfMemoryException)
			{
				if (dictionary == 0) throw;
				throw LzmaTools.OutOfMemory(dictionary);
			}
		}

		public void Delete(IList<string> paths, OpContext ctx)
		{
			List<string> norm = new List<string>();
			foreach (string p in paths) norm.Add(ArchiveUtil.NormalizePath(p));
			Rewrite(delegate(Rec r)
			{
				foreach (string p in norm)
					if (ArchiveUtil.IsUnder(r.Path, p)) return false;
				return true;
			}, new List<AddItem>(), 3, 0, false, false, ctx);
		}

		void Rewrite(Func<Rec, bool> keep, IList<AddItem> adds, int level, int dictionary, bool solid, bool llacc, OpContext ctx)
		{
			string tmp = path + ".~" + Guid.NewGuid().ToString("N").Substring(0, 8);
			bool exists = File.Exists(path);
			List<Rec> result = new List<Rec>();
			List<Blk> newBlocks = new List<Blk>();
			try
			{
				FileStream src = exists ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
				try
				{
					// ReadWrite: versi 2 membaca ulang data yang baru ditulis untuk menghitung HMAC-nya
					using (FileStream o = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
					{
						o.Write(secure ? MagicSecure : Magic, 0, Magic.Length);

						// --- entri lama yang dipertahankan ---
						List<Rec> kept = new List<Rec>();
						foreach (Rec r in recs) if (keep(r)) kept.Add(r);

						Dictionary<int, int> totalPerBlock = new Dictionary<int, int>();
						Dictionary<int, int> keptPerBlock = new Dictionary<int, int>();
						foreach (Rec r in recs)
							if (r.Method == 3 && !r.IsDir) { int c; totalPerBlock.TryGetValue(r.Block, out c); totalPerBlock[r.Block] = c + 1; }
						foreach (Rec r in kept)
							if (r.Method == 3 && !r.IsDir) { int c; keptPerBlock.TryGetValue(r.Block, out c); keptPerBlock[r.Block] = c + 1; }

						Dictionary<int, int> blockMap = new Dictionary<int, int>();   // blok lama -> indeks blok baru (blok utuh disalin mentah)
						List<Rec> rebuild = new List<Rec>();                           // anggota blok yang sebagian dihapus -> dikompres ulang

						foreach (Rec r in kept)
						{
							ctx.Check();
							if (!r.IsDir && r.Method == 3)
							{
								if (keptPerBlock[r.Block] != totalPerBlock[r.Block]) { rebuild.Add(r); continue; }
								int idx;
								if (!blockMap.TryGetValue(r.Block, out idx))
								{
									Blk ob = blocks[r.Block];
									Blk nb = new Blk();
									nb.Offset = o.Position; nb.Packed = ob.Packed; nb.Size = ob.Size; nb.Encrypted = ob.Encrypted; nb.Mac = ob.Mac;
									src.Seek(ob.Offset, SeekOrigin.Begin);
									CopyBytes(src, o, ob.Packed);
									idx = newBlocks.Count;
									newBlocks.Add(nb);
									blockMap[r.Block] = idx;
								}
								Rec m = CloneRec(r);
								m.Block = idx;
								result.Add(m);
								continue;
							}

							Rec n = CloneRec(r);
							n.Offset = o.Position;
							n.Block = -1;
							if (!r.IsDir && r.Packed > 0)
							{
								src.Seek(r.Offset, SeekOrigin.Begin);
								CopyBytes(src, o, r.Packed);
							}
							result.Add(n);
						}

						// --- entri baru: folder & non-solid dulu (blok solid ditulis terakhir agar byte tidak bercampur) ---
						List<AddItem> solidAdds = new List<AddItem>();
						foreach (AddItem a in adds)
						{
							// gambar BMP yang akan dikompres LLACC selalu disimpan sendiri, tidak ikut blok solid
							bool useLlacc = llacc && !a.IsDirectory && LlaccPlugin.IsCandidate(a.DiskPath);
							if (!a.IsDirectory && solid && !useLlacc) { solidAdds.Add(a); continue; }
							ctx.File(a.ArchivePath);
							Rec n = new Rec();
							n.Path = ArchiveUtil.NormalizePath(a.ArchivePath);
							n.Offset = o.Position;
							if (a.IsDirectory)
							{
								n.IsDir = true;
								n.MTicks = SafeUtc(Directory.GetLastWriteTimeUtc(a.DiskPath));
							}
							else
							{
								n.MTicks = SafeUtc(File.GetLastWriteTimeUtc(a.DiskPath));
								if (!useLlacc || !WriteLlacc(o, a.DiskPath, level, n, ctx))
									using (FileStream f = new FileStream(a.DiskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
										WriteEntry(o, f, level, dictionary, n, ctx);
								if (secure) n.Mac = LlaCrypto.SegmentMac(macKey, o, n.Offset, n.Packed, ctx);
							}
							result.Add(n);
						}

						// --- satu blok solid baru: anggota yang dikompres ulang + file baru ---
						if (rebuild.Count > 0 || solidAdds.Count > 0)
						{
							long hint = 0;
							foreach (Rec r in rebuild) hint += r.Size;
							foreach (AddItem a in solidAdds)
								try { hint += new FileInfo(a.DiskPath).Length; } catch (Exception) { }

							SolidWriter sw = new SolidWriter(this, o, level, dictionary, hint);
							try
							{
								// anggota lama per blok, berurutan menurut posisi
								Dictionary<int, List<Rec>> groups = new Dictionary<int, List<Rec>>();
								foreach (Rec r in rebuild)
								{
									List<Rec> g;
									if (!groups.TryGetValue(r.Block, out g)) { g = new List<Rec>(); groups[r.Block] = g; }
									g.Add(r);
								}
								foreach (KeyValuePair<int, List<Rec>> kv in groups)
								{
									kv.Value.Sort(CompareInBlock);
									Stream bs = OpenBlockStream(src, blocks[kv.Key], kv.Value[0].Path, ctx);
									long pos = 0;
									foreach (Rec r in kv.Value)
									{
										ctx.File(r.Path);
										SkipBytes(bs, r.Offset - pos, ctx);
										Rec m = CloneRec(r);
										sw.Append(new SubStream(bs, r.Size), m, ctx);
										pos = r.Offset + r.Size;
										result.Add(m);
									}
								}

								foreach (AddItem a in solidAdds)
								{
									ctx.File(a.ArchivePath);
									Rec n = new Rec();
									n.Path = ArchiveUtil.NormalizePath(a.ArchivePath);
									n.MTicks = SafeUtc(File.GetLastWriteTimeUtc(a.DiskPath));
									using (FileStream f = new FileStream(a.DiskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
										sw.Append(f, n, ctx);
									result.Add(n);
								}

								Blk created = sw.Finish(newBlocks.Count);
								if (secure) created.Mac = LlaCrypto.SegmentMac(macKey, o, created.Offset, created.Packed, ctx);
								newBlocks.Add(created);
							}
							finally { sw.Dispose(); }
						}

						WriteDirectory(o, result, newBlocks);
					}
				}
				finally
				{
					if (src != null) src.Dispose();
				}

				if (exists) File.Replace(tmp, path, null);
				else File.Move(tmp, path);
			}
			catch (Exception)
			{
				try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
				throw;
			}
			recs = result;
			blocks = newBlocks;
			RebuildEntries();
		}

		static Rec CloneRec(Rec r)
		{
			Rec n = new Rec();
			n.Path = r.Path; n.IsDir = r.IsDir; n.Encrypted = r.Encrypted; n.Method = r.Method;
			n.Size = r.Size; n.Packed = r.Packed; n.Crc = r.Crc; n.MTicks = r.MTicks;
			n.Offset = r.Offset; n.Block = r.Block; n.Mac = r.Mac;
			return n;
		}

		/// <summary>Penulis blok solid: banyak file ditulis berurutan ke satu aliran LZMA (opsional AES).</summary>
		sealed class SolidWriter : IDisposable
		{
			readonly LlaArchive owner;
			readonly CountingStream counting;
			readonly long startOffset;
			readonly List<Rec> members = new List<Rec>();
			Aes aes;
			CryptoStream cs;
			Stream lz;
			Stream sink;
			long extra, pos;

			public SolidWriter(LlaArchive owner, Stream o, int level, int dictionary, long totalHint)
			{
				this.owner = owner;
				startOffset = o.Position;
				counting = new CountingStream(o);
				sink = counting;
				if (owner.encrypted)
				{
					byte[] iv = RandomBytes(16);
					o.Write(iv, 0, 16);
					extra = 16;
					aes = NewAes();
					cs = new CryptoStream(counting, aes.CreateEncryptor(owner.key, iv), CryptoStreamMode.Write);
					sink = cs;
				}

				byte[] props = new byte[5];
				if (level >= 4 && dictionary == 0)
				{
					// Ekstrem: kamus besar dari plugin LLArchiver.Extreme.dll
					lz = ExtremePlugin.Create(new NonClosingStream(sink), totalHint, props);
				}
				else
				{
					// kamus: sebesar total data (dibulatkan ke pangkat 2), dibatasi pilihan pengguna atau level
					LzmaStream l = LzmaTools.Create(new NonClosingStream(sink), totalHint,
						dictionary > 0 ? dictionary : LzmaTools.AutoCap(level), level, false);
					Array.Copy(l.Properties, props, 5);
					lz = l;
				}
				sink.Write(props, 0, props.Length);
				sink = lz;
			}

			public void Append(Stream input, Rec rec, OpContext ctx)
			{
				rec.Method = 3;
				rec.Encrypted = owner.encrypted;
				rec.Offset = pos;
				Crc32 crc = new Crc32();
				byte[] buf = new byte[81920];
				long total = 0;
				int n;
				while ((n = input.Read(buf, 0, buf.Length)) > 0)
				{
					crc.Update(buf, 0, n);
					sink.Write(buf, 0, n);
					total += n;
					ctx.Bytes(n);
					ctx.Check();
				}
				rec.Size = total;
				rec.Crc = crc.Value;
				pos += total;
				members.Add(rec);
			}

			public Blk Finish(int blockIndex)
			{
				if (lz != null) { lz.Dispose(); lz = null; }
				if (cs != null) { cs.FlushFinalBlock(); cs.Dispose(); cs = null; }
				Blk b = new Blk();
				b.Offset = startOffset;
				b.Packed = counting.Count + extra;
				b.Size = pos;
				b.Encrypted = owner.encrypted;
				foreach (Rec m in members)
				{
					m.Block = blockIndex;
					m.Packed = pos > 0 ? (long)((double)b.Packed * m.Size / pos) : 0;   // perkiraan porsi (untuk tampilan)
				}
				return b;
			}

			public void Dispose()
			{
				if (lz != null) { lz.Dispose(); lz = null; }
				if (cs != null) { cs.Dispose(); cs = null; }
				if (aes != null) { aes.Dispose(); aes = null; }
			}
		}

		static long SafeUtc(DateTime utc)
		{
			return utc.Ticks > 0 ? utc.Ticks : DateTime.UtcNow.Ticks;
		}

		static void CopyBytes(Stream src, Stream dst, long count)
		{
			byte[] buf = new byte[81920];
			while (count > 0)
			{
				int n = src.Read(buf, 0, (int)Math.Min(buf.Length, count));
				if (n <= 0) throw new EndOfStreamException();
				dst.Write(buf, 0, n);
				count -= n;
			}
		}

		/// <summary>Tulis satu gambar dengan LLACC. False bila ternyata tidak didukung (dipakai metode biasa).</summary>
		bool WriteLlacc(Stream o, string diskPath, int level, Rec rec, OpContext ctx)
		{
			byte[] data;
			using (FileStream f = new FileStream(diskPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				if (f.Length > LlaccPlugin.MaxCompressSize) return false;
				data = new byte[f.Length];
				ReadExact(f, data);
			}
			if (!LlaccPlugin.IsSupportedImage(data)) return false;

			// level 1-2 (Cepat, Normal): satu cara saja; level 3-4 (Terbaik, Ekstrem): coba beberapa cara
			long reported = 0;
			byte[] packed = LlaccPlugin.Compress(data, level >= 3, delegate(double part)
			{
				ctx.Check();
				long now = (long)(part * data.Length);
				if (now > reported) { ctx.Bytes(now - reported); reported = now; }
			});
			if (data.Length > reported) ctx.Bytes(data.Length - reported);
			ctx.Check();

			CountingStream counting = new CountingStream(o);
			long extra = 0;
			if (encrypted)
			{
				byte[] iv = RandomBytes(16);
				o.Write(iv, 0, 16);
				extra = 16;
				using (Aes aes = NewAes())
				using (CryptoStream cs = new CryptoStream(counting, aes.CreateEncryptor(key, iv), CryptoStreamMode.Write))
				{
					cs.Write(packed, 0, packed.Length);
					cs.FlushFinalBlock();
				}
			}
			else counting.Write(packed, 0, packed.Length);

			Crc32 crc = new Crc32();
			crc.Update(data, 0, data.Length);
			rec.Method = MethodLlacc;
			rec.Encrypted = encrypted;
			rec.Size = data.Length;
			rec.Crc = crc.Value;
			rec.Packed = counting.Count + extra;
			return true;
		}

		void WriteEntry(Stream o, Stream input, int level, int dictionary, Rec rec, OpContext ctx)
		{
			// level: 0 simpan, 1 cepat, 2 normal, 3 terbaik (Deflate), 4 ekstrem (LZMA kamus besar)
			// kamus pilihan pengguna selalu memakai LZMA karena kamus Deflate tetap 32 KB
			rec.Method = (byte)(level <= 0 ? 0 : (level >= 4 || dictionary > 0 ? 2 : 1));
			rec.Encrypted = encrypted;
			CountingStream counting = new CountingStream(o);
			Stream sink = counting;
			Aes aes = null;
			CryptoStream cs = null;
			DeflateStream ds = null;
			Stream lz = null;
			long extra = 0;
			try
			{
				if (encrypted)
				{
					byte[] iv = RandomBytes(16);
					o.Write(iv, 0, 16);
					extra = 16;
					aes = NewAes();
					cs = new CryptoStream(counting, aes.CreateEncryptor(key, iv), CryptoStreamMode.Write);
					sink = cs;
				}
				if (rec.Method == 1)
				{
					ds = new DeflateStream(sink, level == 1 ? CompressionLevel.Fastest : CompressionLevel.Optimal, true);
					sink = ds;
				}
				else if (rec.Method == 2)
				{
					// LZMA kamus besar disediakan oleh plugin LLArchiver.Extreme.dll (kamus menyesuaikan ukuran file & RAM)
					long len = 0;
					try { if (input.CanSeek) len = input.Length; } catch (Exception) { }
					byte[] lzProps = new byte[5];
					if (dictionary == 0) lz = ExtremePlugin.Create(new NonClosingStream(sink), len, lzProps);
					else
					{
						LzmaStream l = LzmaTools.Create(new NonClosingStream(sink), len, dictionary, level, false);
						Array.Copy(l.Properties, lzProps, 5);
						lz = l;
					}
					sink.Write(lzProps, 0, lzProps.Length);   // 5 byte properti dekoder
					sink = lz;
				}

				Crc32 crc = new Crc32();
				byte[] buf = new byte[81920];
				long total = 0;
				int n;
				while ((n = input.Read(buf, 0, buf.Length)) > 0)
				{
					crc.Update(buf, 0, n);
					sink.Write(buf, 0, n);
					total += n;
					ctx.Bytes(n);
					ctx.Check();
				}
				if (ds != null) { ds.Dispose(); ds = null; }
				if (lz != null) { lz.Dispose(); lz = null; }
				if (cs != null) { cs.FlushFinalBlock(); cs.Dispose(); cs = null; }

				rec.Size = total;
				rec.Crc = crc.Value;
				rec.Packed = counting.Count + extra;
			}
			finally
			{
				if (ds != null) ds.Dispose();
				if (lz != null) lz.Dispose();
				if (cs != null) cs.Dispose();
				if (aes != null) aes.Dispose();
			}
		}

		// ================== stream helper ==================
		sealed class CountingStream : Stream
		{
			readonly Stream inner;
			public long Count;
			public CountingStream(Stream inner) { this.inner = inner; }
			public override bool CanRead { get { return false; } }
			public override bool CanSeek { get { return false; } }
			public override bool CanWrite { get { return true; } }
			public override long Length { get { throw new NotSupportedException(); } }
			public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
			public override void Flush() { inner.Flush(); }
			public override int Read(byte[] b, int o, int c) { throw new NotSupportedException(); }
			public override long Seek(long o, SeekOrigin s) { throw new NotSupportedException(); }
			public override void SetLength(long v) { throw new NotSupportedException(); }
			public override void Write(byte[] b, int o, int c) { inner.Write(b, o, c); Count += c; }
			// sengaja tidak menutup stream dasar
		}

		sealed class NonClosingStream : Stream
		{
			readonly Stream inner;
			public NonClosingStream(Stream inner) { this.inner = inner; }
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
			// sengaja tidak menutup stream dasar
		}

		sealed class SubStream : Stream
		{
			readonly Stream inner;
			long remaining;
			public SubStream(Stream inner, long length) { this.inner = inner; remaining = length; }
			public override bool CanRead { get { return true; } }
			public override bool CanSeek { get { return false; } }
			public override bool CanWrite { get { return false; } }
			public override long Length { get { throw new NotSupportedException(); } }
			public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
			public override void Flush() { }
			public override int Read(byte[] b, int o, int c)
			{
				if (remaining <= 0) return 0;
				int n = inner.Read(b, o, (int)Math.Min(c, remaining));
				remaining -= n;
				return n;
			}
			public override long Seek(long o, SeekOrigin s) { throw new NotSupportedException(); }
			public override void SetLength(long v) { throw new NotSupportedException(); }
			public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
		}
	}
}
