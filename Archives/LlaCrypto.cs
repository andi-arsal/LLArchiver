using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace LLArchiver.Archives
{
	/// <summary>
	/// Kriptografi arsip terenkripsi versi 2:
	///  master = PBKDF2-HMAC-SHA256(password, salt, iterasi) 32 byte
	///  kunci AES-256, kunci HMAC, dan nilai pemeriksa password diturunkan terpisah dari master.
	///  Skemanya "encrypt-then-MAC": HMAC-SHA256 dihitung atas data terenkripsi dan diperiksa sebelum dekripsi.
	/// </summary>
	static class LlaCrypto
	{
		public const int DefaultIterations = 600000;
		public const int MinIterations = 100000;
		public const int MaxIterations = 10000000;   // mencegah arsip jahat membuat aplikasi macet
		public const int MacSize = 32;
		public const int CheckSize = 16;

		static readonly byte[] SegmentLabel = Encoding.ASCII.GetBytes("LLA2-SEG");
		static readonly byte[] DirectoryLabel = Encoding.ASCII.GetBytes("LLA2-DIR");

		// PBKDF2 bawaan Windows (CNG): hasilnya sama dengan Rfc2898DeriveBytes tetapi jauh lebih cepat di proses 32-bit
		[DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
		static extern int BCryptOpenAlgorithmProvider(out IntPtr handle, string algorithm, string implementation, int flags);
		[DllImport("bcrypt.dll")]
		static extern int BCryptCloseAlgorithmProvider(IntPtr handle, int flags);
		[DllImport("bcrypt.dll")]
		static extern int BCryptDeriveKeyPBKDF2(IntPtr handle, byte[] password, int passwordLength, byte[] salt, int saltLength,
			ulong iterations, byte[] derivedKey, int derivedKeyLength, int flags);
		const int HmacFlag = 0x00000008;

		public static void DeriveKeys(string password, byte[] salt, int iterations, out byte[] encKey, out byte[] macKey, out byte[] check)
		{
			byte[] pwd = Encoding.UTF8.GetBytes(password);
			byte[] master = new byte[32];
			try
			{
				if (Environment.OSVersion.Platform == PlatformID.Win32NT)
				{
					IntPtr alg;
					if (BCryptOpenAlgorithmProvider(out alg, "SHA256", null, HmacFlag) != 0)
						throw new CryptographicException("BCryptOpenAlgorithmProvider");
					try
					{
						if (BCryptDeriveKeyPBKDF2(alg, pwd, pwd.Length, salt, salt.Length, (ulong)iterations, master, master.Length, 0) != 0)
							throw new CryptographicException("BCryptDeriveKeyPBKDF2");
					}
					finally { BCryptCloseAlgorithmProvider(alg, 0); }
				}
				else
				{
					// Linux, macOS: PBKDF2-HMAC-SHA256 bawaan .NET (hasil identik dengan CNG)
					using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(pwd, salt, iterations, HashAlgorithmName.SHA256))
						Buffer.BlockCopy(kdf.GetBytes(32), 0, master, 0, 32);
				}

				encKey = Expand(master, "LLA2 encryption");
				macKey = Expand(master, "LLA2 authentication");
				byte[] full = Expand(master, "LLA2 password check");
				check = new byte[CheckSize];
				Buffer.BlockCopy(full, 0, check, 0, CheckSize);
			}
			finally
			{
				Array.Clear(pwd, 0, pwd.Length);
				Array.Clear(master, 0, master.Length);
			}
		}

		static byte[] Expand(byte[] master, string label)
		{
			using (HMACSHA256 h = new HMACSHA256(master))
				return h.ComputeHash(Encoding.ASCII.GetBytes(label));
		}

		/// <summary>HMAC satu potongan data (IV + ciphertext) di dalam file. Posisi stream dikembalikan.</summary>
		public static byte[] SegmentMac(byte[] macKey, Stream file, long offset, long length, OpContext ctx)
		{
			long previous = file.Position;
			using (HMACSHA256 h = new HMACSHA256(macKey))
			{
				h.TransformBlock(SegmentLabel, 0, SegmentLabel.Length, null, 0);
				file.Seek(offset, SeekOrigin.Begin);
				byte[] buf = new byte[1 << 20];
				long left = length;
				while (left > 0)
				{
					int n = file.Read(buf, 0, (int)Math.Min(buf.Length, left));
					if (n <= 0) throw new EndOfStreamException();
					h.TransformBlock(buf, 0, n, null, 0);
					left -= n;
					if (ctx != null) ctx.Check();
				}
				h.TransformFinalBlock(buf, 0, 0);
				file.Position = previous;
				return h.Hash;
			}
		}

		/// <summary>HMAC daftar isi beserta semua nilai header dan footer.</summary>
		public static byte[] DirectoryMac(byte[] macKey, byte[] magic, int iterations, byte[] salt,
			long dirOffset, int count, int flags, byte[] directory)
		{
			MemoryStream ms = new MemoryStream();
			BinaryWriter w = new BinaryWriter(ms);
			w.Write(DirectoryLabel);
			w.Write(magic);
			w.Write(iterations);
			w.Write(salt);
			w.Write(dirOffset);
			w.Write((long)directory.Length);
			w.Write(count);
			w.Write(flags);
			w.Write(directory);
			w.Flush();
			using (HMACSHA256 h = new HMACSHA256(macKey))
				return h.ComputeHash(ms.ToArray());
		}

		/// <summary>Perbandingan berwaktu tetap.</summary>
		public static bool Same(byte[] a, byte[] b)
		{
			if (a == null || b == null || a.Length != b.Length) return false;
			int diff = 0;
			for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
			return diff == 0;
		}
	}
}
