using System;
using System.Collections.Generic;
using System.IO;

// Pengganti kelas WinForms/plugin Windows agar mesin arsip yang sama bisa dipakai di semua platform.

namespace LLArchiver
{
	/// <summary>Pengaturan "kunci=nilai" (sama dengan versi Windows, tersimpan di folder data pengguna).</summary>
	public static class AppSettings
	{
		static string FilePath
		{
			get
			{
				return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver"), "settings.txt");
			}
		}

		public static string Get(string key)
		{
			try
			{
				if (!File.Exists(FilePath)) return null;
				foreach (string line in File.ReadAllLines(FilePath))
					if (line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
						return line.Substring(key.Length + 1).Trim();
			}
			catch (Exception) { }
			return null;
		}

		public static void Set(string key, string value)
		{
			try
			{
				List<string> lines = new List<string>();
				if (File.Exists(FilePath))
					foreach (string line in File.ReadAllLines(FilePath))
						if (!line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) lines.Add(line);
				lines.Add(key + "=" + value);
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllLines(FilePath, lines.ToArray());
			}
			catch (Exception) { }
		}
	}
}

namespace LLArchiver.Archives
{
	/// <summary>Metode Ekstrem: LZMA kamus besar, dibangun langsung (di Windows ia berupa plugin LLArchiver.Extreme.dll).</summary>
	static class ExtremePlugin
	{
		public const string FileName = "LLArchiver.Extreme.dll";
		public static bool Available { get { return true; } }

		const int DictionaryMax = 256 * 1024 * 1024;

		static int DictionaryCap()
		{
			long avail = 0;
			try { avail = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes; } catch (Exception) { }
			if (avail <= 0) return 64 * 1024 * 1024;
			long budget = avail / 10 * 7 / 10;   // encoder butuh sekitar 10x ukuran kamus
			int cap = 1 << 20;
			while ((long)cap * 2 <= budget && cap * 2 <= DictionaryMax) cap <<= 1;
			return cap;
		}

		public static Stream Create(Stream output, long totalLength, byte[] props)
		{
			int cap = DictionaryCap();
			int dict = 1 << 16;
			while (dict < totalLength && dict < cap) dict <<= 1;
			SharpCompress.Compressors.LZMA.LzmaStream lz = new SharpCompress.Compressors.LZMA.LzmaStream(
				new SharpCompress.Compressors.LZMA.LzmaEncoderProperties(false, dict, 273), false, output);
			Array.Copy(lz.Properties, props, 5);
			return lz;
		}
	}

	/// <summary>LLACC (kompresi BMP 24-bit) memakai llacc.dll khusus Windows; di platform lain tidak tersedia.</summary>
	static class LlaccPlugin
	{
		public const string FileName = "llacc.dll";
		public static long MaxCompressSize { get { return 0; } }
		public const long MaxExtractSize = 256L << 20;
		public static bool Available { get { return false; } }
		public static bool IsCandidate(string path) { return false; }
		public static bool IsSupportedImage(byte[] data) { return false; }
		public static byte[] Compress(byte[] data, bool best, Action<double> progress) { Require(null); return null; }
		public static byte[] Decompress(byte[] packed, int maxSize) { Require(null); return null; }

		public static void Require(string entryName)
		{
			throw new InvalidOperationException(entryName == null
				? Loc.T("Kompresi LLACC hanya tersedia di LLArchiver untuk Windows.")
				: Loc.F("{0} dikompres dengan LLACC dan hanya bisa diekstrak dengan LLArchiver untuk Windows.", entryName));
		}
	}
}
