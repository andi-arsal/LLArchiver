using System;
using System.IO;
using System.Runtime.InteropServices;
using SharpCompress.Compressors.LZMA;

namespace LLArchiver.Extreme
{
	/// <summary>
	/// Mesin kompresi metode "Ekstrem" untuk .llarchive: LZMA dengan kamus besar (sampai 1 GB pada proses 64-bit).
	/// Dimuat oleh LLArchiver.exe lewat refleksi; jika file DLL ini tidak ada, metode Ekstrem tidak tersedia.
	/// </summary>
	public static class ExtremeEncoder
	{
		/// <summary>Kamus maksimum; encoder membutuhkan sekitar 10x ukuran kamus sebagai RAM.</summary>
		const int DictionaryMax = 1024 * 1024 * 1024;

		[StructLayout(LayoutKind.Sequential)]
		struct MEMORYSTATUSEX
		{
			public uint dwLength, dwMemoryLoad;
			public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
		}

		[DllImport("kernel32.dll")]
		static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

		/// <summary>Batas kamus agar encoder tidak melebihi sekitar 70% RAM yang tersedia.</summary>
		static int DictionaryCapForRam()
		{
			long avail = 0;
			try
			{
				MEMORYSTATUSEX m = new MEMORYSTATUSEX();
				m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
				if (GlobalMemoryStatusEx(ref m)) avail = (long)m.ullAvailPhys;
			}
			catch (Exception) { }
			if (!Environment.Is64BitProcess) return 128 * 1024 * 1024;   // 32-bit: maksimum 128 MB (ruang alamat terbatas; turun otomatis bila memori kurang, lihat Create)
			// 64-bit: minimal 256 MB meski RAM tampak sempit (OS memakai memori virtual/page file)
			if (avail <= 0) return 256 * 1024 * 1024;
			long budget = avail / 10 * 7 / 10;
			int cap = 1 << 20;
			while ((long)cap * 2 <= budget && cap * 2 <= DictionaryMax) cap <<= 1;
			if (cap < 256 * 1024 * 1024) cap = 256 * 1024 * 1024;
			return cap;
		}

		/// <summary>
		/// Buat aliran penulis LZMA. propsOut (5 byte) diisi properti dekoder yang harus ditulis sebelum data.
		/// totalLength = perkiraan jumlah byte yang akan ditulis (menentukan ukuran kamus).
		/// </summary>
		public static Stream Create(Stream output, long totalLength, byte[] propsOut)
		{
			int cap = DictionaryCapForRam();
			int dict = 1 << 16;
			while (dict < totalLength && dict < cap) dict <<= 1;

			// Proses 32-bit: kamus 128 MB dicoba lebih dulu, tetapi ruang alamat 2 GB bisa tidak cukup
			// (OutOfMemoryException saat encoder dibuat). Jika gagal, kamus dihalvakan sampai berhasil (minimal 1 MB).
			while (true)
			{
				try
				{
					LzmaStream lz = new LzmaStream(new LzmaEncoderProperties(false, dict, 273), false, output);
					Array.Copy(lz.Properties, propsOut, 5);
					return lz;
				}
				catch (OutOfMemoryException)
				{
					if (dict <= (1 << 20)) throw;
					dict >>= 1;
					GC.Collect();
				}
			}
		}
	}
}
