using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LLArchiver.Archives
{
	/// <summary>Satu entri (file/folder) di dalam arsip. Path memakai '/' tanpa awalan dan akhiran '/'.</summary>
	public class ArchiveEntry
	{
		public string Path;
		public bool IsDirectory;
		public long Size;
		public long PackedSize;
		public DateTime Modified; // DateTime.MinValue = tidak diketahui
		public bool HasCrc;
		public uint Crc;
		public bool Encrypted;
		public object Tag;

		public string Name
		{
			get
			{
				int i = Path.LastIndexOf('/');
				return i < 0 ? Path : Path.Substring(i + 1);
			}
		}
	}

	/// <summary>File/folder di disk yang akan dimasukkan ke arsip.</summary>
	public class AddItem
	{
		public string DiskPath;
		public string ArchivePath;
		public bool IsDirectory;
	}

	public class PasswordRequiredException : Exception
	{
		public bool WrongPassword;
		public PasswordRequiredException(bool wrong)
			: base(wrong ? Loc.T("Password salah.") : Loc.T("Arsip ini dilindungi password."))
		{
			WrongPassword = wrong;
		}
	}

	/// <summary>Callback progres + pembatalan untuk operasi arsip (jalan di thread lain).</summary>
	public class OpContext
	{
		public volatile bool Cancel;
		public Action<string> OnFile;
		public Action<long> OnBytes;

		public static readonly OpContext None = new OpContext();

		public void File(string name)
		{
			if (OnFile != null) OnFile(name);
			Check();
		}
		public void Bytes(long n)
		{
			if (OnBytes != null) OnBytes(n);
		}
		public void Check()
		{
			if (Cancel) throw new OperationCanceledException();
		}
	}

	public interface IArchiveProvider : IDisposable
	{
		string FilePath { get; }
		string FormatName { get; }
		/// <summary>false = read only (RAR, 7z, TAR, dst).</summary>
		bool CanModify { get; }
		bool IsEncrypted { get; }
		IList<ArchiveEntry> Entries { get; }

		/// <summary>Ekstrak entri. openOutput mengembalikan stream tujuan (ditutup oleh provider) atau null untuk dilewati.</summary>
		void Extract(IList<ArchiveEntry> entries, Func<ArchiveEntry, Stream> openOutput, OpContext ctx);
		/// <summary>level: 0 = Store, 1 = Cepat, 2 = Normal, 3 = Terbaik.</summary>
		void Add(IList<AddItem> items, int level, OpContext ctx);
		void Delete(IList<string> paths, OpContext ctx);
	}

	public static class ArchiveUtil
	{
		/// <summary>Bit tambahan pada parameter level: kompres sebagai satu blok solid (hanya LLARCHIVE).</summary>
		public const int SolidFlag = 0x100;
		/// <summary>Bit tambahan pada parameter level: kompres gambar BMP 24-bit dengan llacc.dll (hanya LLARCHIVE).</summary>
		public const int LlaccFlag = 0x200;
		/// <summary>Posisi ukuran kamus (log2) pada parameter level; 0 = otomatis.</summary>
		const int DictionaryShift = 16;

		/// <summary>Ukuran kamus (byte, pangkat 2) sebagai bit parameter level; 0 = otomatis.</summary>
		public static int DictionaryFlag(int bytes)
		{
			int log = 0;
			while (bytes > 1) { bytes >>= 1; log++; }
			return log << DictionaryShift;
		}

		/// <summary>Ukuran kamus pilihan pengguna dari parameter level; 0 = otomatis.</summary>
		public static int DictionaryOf(int level)
		{
			int log = (level >> DictionaryShift) & 0x1F;
			return log == 0 ? 0 : 1 << log;
		}

		public static string NormalizePath(string p)
		{
			if (p == null) return "";
			p = p.Replace('\\', '/');
			return p.Trim('/');
		}

		/// <summary>True jika path sama dengan folder atau berada di dalam folder.</summary>
		public static bool IsUnder(string path, string folder)
		{
			if (folder.Length == 0) return true;
			if (path.Length < folder.Length) return false;
			if (!path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return false;
			return path.Length == folder.Length || path[folder.Length] == '/';
		}

		/// <summary>Gabungkan root + path relatif dari arsip dengan perlindungan path traversal ("..", drive, dll).</summary>
		public static string SafeCombine(string root, string rel)
		{
			string rootFull = Path.GetFullPath(root).TrimEnd('\\', '/');
			string cur = rootFull;
			foreach (string seg in NormalizePath(rel).Split('/'))
			{
				if (seg.Length == 0 || seg == ".") continue;
				if (seg == ".." || seg.IndexOf(':') >= 0)
					throw new InvalidDataException(Loc.F("Path tidak aman di dalam arsip: {0}", rel));
				cur = Path.Combine(cur, seg);
			}
			string full;
			try { full = Path.GetFullPath(cur); }
			catch (Exception) { throw new InvalidDataException(Loc.F("Nama file tidak valid di dalam arsip: {0}", rel)); }
			if (!full.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
			    !string.Equals(full, rootFull, StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException(Loc.F("Path tidak aman di dalam arsip: {0}", rel));
			return full;
		}

		public static void Copy(Stream src, Stream dst, OpContext ctx)
		{
			byte[] buf = new byte[81920];
			int n;
			while ((n = src.Read(buf, 0, buf.Length)) > 0)
			{
				dst.Write(buf, 0, n);
				ctx.Bytes(n);
				ctx.Check();
			}
		}

		public static string FormatSize(long bytes)
		{
			double size = bytes;
			string[] units = { "B", "KB", "MB", "GB", "TB" };
			int u = 0;
			while (size >= 1024 && u < units.Length - 1) { size /= 1024; u++; }
			return size.ToString(u == 0 ? "0" : "0.##") + " " + units[u];
		}

		public static string TypeName(string name)
		{
			string ext = Path.GetExtension(name);
			if (string.IsNullOrEmpty(ext)) return Loc.T("File");
			return ext.Substring(1).ToUpperInvariant() + " File";
		}
	}

	public class Crc32
	{
		static readonly uint[] table = MakeTable();
		uint c = 0xFFFFFFFF;

		static uint[] MakeTable()
		{
			uint[] t = new uint[256];
			for (uint i = 0; i < 256; i++)
			{
				uint v = i;
				for (int k = 0; k < 8; k++)
					v = (v & 1) != 0 ? (0xEDB88320 ^ (v >> 1)) : (v >> 1);
				t[i] = v;
			}
			return t;
		}

		public void Update(byte[] buf, int off, int len)
		{
			uint v = c;
			for (int i = off; i < off + len; i++)
				v = table[(v ^ buf[i]) & 0xFF] ^ (v >> 8);
			c = v;
		}

		public uint Value { get { return ~c; } }
	}

	public enum ArchiveFormat { Llarchive, Zip }

	public static class ArchiveFormats
	{
		public const string LlaExt = ".llarchive";

		static readonly string[] readOnlyExts = { ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".lz" };

		public static string[] AllExtensions
		{
			get
			{
				List<string> l = new List<string>();
				l.Add(".llarchive");
				l.Add(".zip");
				l.AddRange(readOnlyExts);
				return l.ToArray();
			}
		}

		public static bool IsArchiveFile(string path)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();
			return Array.IndexOf(AllExtensions, ext) >= 0;
		}

		public static string OpenFilter
		{
			get
			{
				return Loc.T("Semua arsip") + "|*.llarchive;*.zip;*.rar;*.7z;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.lz" +
					"|LLArchive (*.llarchive)|*.llarchive|ZIP (*.zip)|*.zip|RAR (*.rar)|*.rar|7-Zip (*.7z)|*.7z|" +
					Loc.T("Semua file (*.*)") + "|*.*";
			}
		}

		public static string ExtensionFor(ArchiveFormat f)
		{
			return f == ArchiveFormat.Zip ? ".zip" : LlaExt;
		}

		public static IArchiveProvider Open(string path, string password)
		{
			byte[] head = new byte[6];
			int got = 0;
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				got = fs.Read(head, 0, head.Length);

			string ext = Path.GetExtension(path).ToLowerInvariant();
			bool isLla = got >= 6 && head[0] == 'L' && head[1] == 'L' && head[2] == 'A' && head[3] == 'R' && head[4] == 'C' && head[5] == 'H';
			bool isZip = got >= 4 && head[0] == 'P' && head[1] == 'K' && (head[2] == 3 || head[2] == 5);

			if (isLla || (got < 6 && ext == LlaExt)) return LlaArchive.Open(path, password);
			if (isZip || (got < 4 && ext == ".zip")) return new ZipProvider(path);
			return new ExternalProvider(path, password);
		}

		/// <summary>Buat arsip kosong baru (ZIP atau LLARCHIVE). Password hanya untuk LLARCHIVE.</summary>
		public static void CreateEmpty(string path, ArchiveFormat format, string password)
		{
			if (format == ArchiveFormat.Zip) ZipProvider.CreateEmpty(path);
			else LlaArchive.CreateEmpty(path, password);
		}
	}
}
