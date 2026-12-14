using System;
using System.IO;
using SharpCompress.Compressors.LZMA;

namespace LLArchiver.Archives
{
	/// <summary>Pembuat encoder LZMA dengan ukuran kamus pilihan pengguna (dipakai ZIP dan LLARCHIVE).</summary>
	static class LzmaTools
	{
		/// <summary>Kamus maksimum untuk mode "Otomatis" menurut level.</summary>
		public static int AutoCap(int level)
		{
			return level <= 1 ? 4 << 20 : (level == 2 ? 16 << 20 : 64 << 20);
		}

		static int FastBytes(int level)
		{
			return level <= 1 ? 32 : (level == 2 ? 64 : (level == 3 ? 128 : 273));
		}

		/// <summary>
		/// Kamus yang lebih besar dari datanya hanya membuang RAM, jadi ukurannya mengikuti data
		/// (dibulatkan ke pangkat 2) dan dibatasi oleh cap. length &lt;= 0 = tidak diketahui.
		/// </summary>
		static int Fit(long length, int cap)
		{
			if (length <= 0) return cap;
			int dict = 1 << 16;
			while (dict < length && dict < cap) dict <<= 1;
			return dict;
		}

		/// <summary>eos = tulis penanda akhir aliran (diperlukan entri ZIP).</summary>
		public static LzmaStream Create(Stream output, long length, int cap, int level, bool eos)
		{
			int dict = Fit(length, cap);
			try { return new LzmaStream(new LzmaEncoderProperties(eos, dict, FastBytes(level)), false, output); }
			catch (OutOfMemoryException) { throw OutOfMemory(dict); }
		}

		public static InvalidOperationException OutOfMemory(int dictionary)
		{
			return new InvalidOperationException(Loc.F("Memori tidak cukup untuk kamus {0}. Pilih ukuran kamus yang lebih kecil.", ArchiveUtil.FormatSize(dictionary)));
		}
	}
}
