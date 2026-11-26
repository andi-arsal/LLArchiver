using System;
using System.IO;
using System.Reflection;

namespace LLArchiver.Archives
{
	/// <summary>
	/// Pemuat pustaka LLACC (llacc.dll, di folder yang sama dengan .exe): kompresi khusus gambar BMP 24-bit.
	/// Berbeda dengan metode Ekstrem, DLL ini dibutuhkan juga untuk MENGEKSTRAK file yang dikompres dengan LLACC.
	/// llacc.dll memakai SharpCompress yang tertanam di LLArchiver.exe (lihat EmbeddedAssemblies).
	/// </summary>
	static class LlaccPlugin
	{
		public const string FileName = "llacc.dll";

		/// <summary>Batas ukuran satu file. Seluruh file diproses di memori, sehingga proses 32-bit dibatasi lebih kecil.</summary>
		public static long MaxCompressSize { get { return IntPtr.Size == 8 ? 256L << 20 : 64L << 20; } }
		public const long MaxExtractSize = 256L << 20;

		static MethodInfo compress, decompress, supported;
		static Type modeType;
		static bool tried;

		public static bool Available
		{
			get { Load(); return compress != null; }
		}

		static void Load()
		{
			if (tried) return;
			tried = true;
			try
			{
				string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName);
				if (!File.Exists(path)) return;
				Assembly a = Assembly.LoadFrom(path);
				Type codec = a.GetType("Llacc.LlaccCodec");
				Type mode = a.GetType("Llacc.LlaccMode");
				if (codec == null || mode == null) return;
				MethodInfo c = codec.GetMethod("Compress", new Type[] { typeof(byte[]), mode, typeof(Action<double>) });
				MethodInfo d = codec.GetMethod("Decompress", new Type[] { typeof(byte[]), typeof(int) });
				MethodInfo s = codec.GetMethod("IsSupportedImage", new Type[] { typeof(byte[]) });
				if (c == null || d == null || s == null) return;
				modeType = mode;
				decompress = d;
				supported = s;
				compress = c;
			}
			catch (Exception) { compress = null; }
		}

		static object Call(MethodInfo method, params object[] args)
		{
			try { return method.Invoke(null, args); }
			catch (TargetInvocationException e) { throw e.InnerException ?? e; }   // termasuk pembatalan
		}

		/// <summary>Pemeriksaan murah dari header saja: apakah file ini layak dibaca untuk LLACC.</summary>
		public static bool IsCandidate(string path)
		{
			try
			{
				byte[] head = new byte[34];
				using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					long length = f.Length;
					if (length < 54 || length > MaxCompressSize) return false;
					int got = 0, n;
					while (got < head.Length && (n = f.Read(head, got, head.Length - got)) > 0) got += n;
					if (got < head.Length || head[0] != 'B' || head[1] != 'M') return false;
					int offset = BitConverter.ToInt32(head, 10), width = BitConverter.ToInt32(head, 18), height = BitConverter.ToInt32(head, 22);
					if (BitConverter.ToInt32(head, 14) < 40 || BitConverter.ToInt16(head, 28) != 24 || BitConverter.ToInt32(head, 30) != 0) return false;
					if (width <= 0 || height == 0 || height == int.MinValue) return false;
					long stride = (width * 3L + 3) / 4 * 4;
					return offset >= 54 && offset <= length && stride * Math.Abs((long)height) <= length - offset;
				}
			}
			catch (IOException) { return false; }
			catch (UnauthorizedAccessException) { return false; }
		}

		public static bool IsSupportedImage(byte[] data)
		{
			return Available && (bool)Call(supported, new object[] { data });
		}

		/// <param name="best">true = coba beberapa cara dan ambil yang terkecil (lebih lama).</param>
		public static byte[] Compress(byte[] data, bool best, Action<double> progress)
		{
			Require(null);
			object mode = Enum.Parse(modeType, best ? "Best" : "Fast");
			return (byte[])Call(compress, data, mode, progress);
		}

		public static byte[] Decompress(byte[] packed, int maxSize)
		{
			Require(null);
			return (byte[])Call(decompress, packed, maxSize);
		}

		/// <summary>Gagal dengan pesan jelas bila llacc.dll tidak ada.</summary>
		public static void Require(string entryName)
		{
			if (Available) return;
			throw new InvalidOperationException(entryName == null
				? Loc.F("Kompresi LLACC membutuhkan file {0} di folder aplikasi.", FileName)
				: Loc.F("{0} dikompres dengan LLACC dan membutuhkan file {1} di folder aplikasi.", entryName, FileName));
		}
	}
}
