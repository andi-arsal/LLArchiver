using System;
using System.IO;
using System.Reflection;

namespace LLArchiver
{
	/// <summary>
	/// Memuat DLL pendukung (SharpCompress, System.Memory, dst.) dari dalam LLArchiver.exe sehingga
	/// aplikasi cukup berupa satu file .exe (plus .config). Harus dipasang sebelum tipe dari DLL itu dipakai.
	/// </summary>
	static class EmbeddedAssemblies
	{
		const string Prefix = "LLArchiver.Embedded.";
		static readonly System.Collections.Generic.Dictionary<string, Assembly> cache = new System.Collections.Generic.Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

		public static void Install()
		{
			AppDomain.CurrentDomain.AssemblyResolve += Resolve;
		}

		static Assembly Resolve(object sender, ResolveEventArgs args)
		{
			// versi diabaikan: DLL yang tertanam selalu dipakai (versi yang diminta bisa berbeda karena binding redirect)
			string name = new AssemblyName(args.Name).Name;
			if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) return null;

			lock (cache)
			{
				Assembly hit;
				if (cache.TryGetValue(name, out hit)) return hit;   // satu salinan saja agar identitas tipe konsisten
			}

			Assembly self = Assembly.GetExecutingAssembly();
			using (Stream s = self.GetManifestResourceStream(Prefix + name + ".dll"))
			{
				if (s == null) return null;
				byte[] data = new byte[s.Length];
				int off = 0;
				while (off < data.Length)
				{
					int n = s.Read(data, off, data.Length - off);
					if (n <= 0) break;
					off += n;
				}
				Assembly asm = Assembly.Load(data);
				lock (cache) { cache[name] = asm; }
				return asm;
			}
		}
	}
}
