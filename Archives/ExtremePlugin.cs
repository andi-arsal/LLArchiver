using System;
using System.IO;
using System.Reflection;

namespace LLArchiver.Archives
{
	/// <summary>
	/// Pemuat plugin metode kompresi "Ekstrem" (LLArchiver.Extreme.dll, di folder yang sama dengan .exe).
	/// Jika DLL tidak ada, <see cref="Available"/> = false dan metode Ekstrem tidak bisa dipakai untuk membuat arsip.
	/// Membaca (mengekstrak) arsip yang sudah dibuat dengan Ekstrem tetap bisa tanpa plugin.
	/// </summary>
	static class ExtremePlugin
	{
		public const string FileName = "LLArchiver.Extreme.dll";

		static MethodInfo create;
		static bool tried;

		public static bool Available
		{
			get { Load(); return create != null; }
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
				Type t = a.GetType("LLArchiver.Extreme.ExtremeEncoder");
				if (t == null) return;
				MethodInfo m = t.GetMethod("Create", BindingFlags.Public | BindingFlags.Static);
				if (m != null && m.ReturnType == typeof(Stream)) create = m;
			}
			catch (Exception) { create = null; }
		}

		/// <summary>Buat aliran penulis LZMA besar. props (5 byte) harus ditulis ke arsip sebelum data.</summary>
		public static Stream Create(Stream output, long totalLength, byte[] props)
		{
			if (!Available)
				throw new InvalidOperationException(Loc.F("Metode Ekstrem membutuhkan file {0} di folder aplikasi.", FileName));
			try { return (Stream)create.Invoke(null, new object[] { output, totalLength, props }); }
			catch (TargetInvocationException e) { throw e.InnerException ?? e; }
		}
	}
}
