using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LLArchiver
{
	/// <summary>
	/// Lokalisasi dua bahasa (Indonesia / English).
	/// Teks sumber di kode boleh berbahasa Indonesia atau Inggris; T() mencari padanannya di tabel.
	/// Bahasa disimpan di %AppData%\LLArchiver\settings.txt.
	/// </summary>
	public static class Loc
	{
		public const string Id = "id";
		public const string En = "en";

		static string lang = Id;
		static readonly Dictionary<string, string> toEn = new Dictionary<string, string>(StringComparer.Ordinal);
		static readonly Dictionary<string, string> toId = new Dictionary<string, string>(StringComparer.Ordinal);

		public static event EventHandler Changed;

		static string SettingsPath
		{
			get
			{
				string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver");
				return Path.Combine(dir, "settings.txt");
			}
		}

		static Loc()
		{
			BuildTable();
			try
			{
				if (File.Exists(SettingsPath))
				{
					foreach (string line in File.ReadAllLines(SettingsPath))
					{
						if (line.StartsWith("language=", StringComparison.OrdinalIgnoreCase))
						{
							string v = line.Substring(9).Trim().ToLowerInvariant();
							if (v == En || v == Id) lang = v;
						}
					}
				}
			}
			catch (Exception) { }
		}

		public static string Language { get { return lang; } }
		public static bool IsEnglish { get { return lang == En; } }

		public static void SetLanguage(string newLang)
		{
			if (newLang != En && newLang != Id) return;
			if (newLang == lang) return;
			lang = newLang;
			AppSettings.Set("language", lang);
			if (Changed != null) Changed(null, EventArgs.Empty);
		}

		/// <summary>Terjemahkan teks. Teks yang tidak ada di tabel dikembalikan apa adanya.</summary>
		public static string T(string s)
		{
			if (string.IsNullOrEmpty(s)) return s;
			string r;
			if (lang == En) { if (toEn.TryGetValue(s, out r)) return r; }
			else { if (toId.TryGetValue(s, out r)) return r; }
			return s;
		}

		/// <summary>Terjemahkan format string lalu isi parameternya.</summary>
		public static string F(string format, params object[] args)
		{
			return string.Format(T(format), args);
		}

		static void P(string indonesian, string english)
		{
			toEn[indonesian] = english;
			toId[english] = indonesian;
		}

		static void BuildTable()
		{
			// ---------- panel kiri jendela utama ----------
			P("Arsip rusak atau telah diubah (pemeriksaan keamanan gagal).", "The archive is damaged or has been modified (security check failed).");
			P("Arsip rusak atau telah diubah (pemeriksaan keamanan gagal): {0}", "The archive is damaged or has been modified (security check failed): {0}");
			P("Nama arsip tidak boleh sama dengan file yang ditambahkan.", "The archive name must differ from the files being added.");
			P("Lihat di:", "Look in:");
			P("Jenis file:", "Files of type:");
			P("Daftar", "List");
			P("Rincian", "Details");
			P("Tampilan", "Views");
			P("Naik satu tingkat", "Up one level");
			P("File tidak ditemukan: {0}", "File not found: {0}");
			P("Kompresi LLACC untuk gambar BMP 24-bit", "LLACC compression for 24-bit BMP images");
			P("Gambar BMP 24-bit dikompres dengan LLACC sehingga biasanya lebih kecil.\nCepat dan Normal memakai satu cara; Terbaik dan Ekstrem mencoba beberapa cara (lebih lama).\nPerhatian: LLArchiver versi lama tidak bisa mengekstrak gambar tersebut.", "24-bit BMP images are compressed with LLACC, which usually makes them smaller.\nFast and Normal use one method; Best and Extreme try several (slower).\nNote: older LLArchiver versions cannot extract these images.");
			P("Kompresi LLACC membutuhkan file {0} di folder aplikasi.", "LLACC compression requires the file {0} in the application folder.");
			P("{0} dikompres dengan LLACC dan membutuhkan file {1} di folder aplikasi.", "{0} was compressed with LLACC and requires the file {1} in the application folder.");
			P("Metode kompresi tidak didukung: {0}", "Unsupported compression method: {0}");
			P("Tema", "Theme");
			P("Terang", "Light");
			P("Gelap", "Dark");
			P("Navigasi", "Navigation");
			P("Arsip", "Archive");
			P("Alat", "Tools");
			P("Tentang", "About");
			P("File", "File");
			P("Komputer Saya", "My Computer");
			P("Dokumen", "Documents");
			P("Desktop", "Desktop");
			P("Terbaru", "Recent");
			P("Unduhan", "Downloads");
			P("Gambar", "Pictures");
			P("Musik", "Music");
			P("Video", "Videos");
			P("Arsip Terbaru", "Recent Archives");
			P("Favorit", "Favorites");
			P("Buka Arsip", "Open Archive");
			P("Arsip Baru", "New Archive");
			P("Segarkan", "Refresh");
			P("Tutup Tab", "Close Tab");
			P("Bahasa / Language", "Bahasa / Language");
			P("Properti", "Properties");
			P("Hapus", "Delete");
			P("Buka", "Open");
			P("Tentang LLArchiver", "About LLArchiver");
			P("Kembali (Back)", "Back");
			P("Maju (Forward)", "Forward");
			P("Naik satu level (Up)", "Up one level");
			P("Path tidak ditemukan", "Path not found");

			// ---------- daftar file utama ----------
			P("Nama", "Name");
			P("Ukuran", "Size");
			P("Tipe", "Type");
			P("Diubah", "Modified");
			P("Folder Induk", "Parent Directory");
			P("Folder", "Directory");
			P("Akar", "Root");
			P("Total", "Total");
			P("Disk Lokal", "Local Disk");
			P("Disk Lepasan", "Removable Disk");
			P("Drive CD/DVD", "CD/DVD Drive");
			P("Drive Jaringan", "Network Drive");
			P("Disk RAM", "RAM Disk");
			P("Disk", "Disk");

			// ---------- favorit / arsip terbaru ----------
			P("(belum ada favorit)", "(no favorites yet)");
			P("Tambahkan folder ini", "Add this folder");
			P("Hapus dari Favorit", "Remove from Favorites");
			P("Folder tidak ditemukan:\n{0}\n\nHapus dari Favorit?", "Folder not found:\n{0}\n\nRemove it from Favorites?");
			P("Daftar favorit penuh (maksimal 30 folder).", "The favorites list is full (maximum 30 folders).");
			P("(belum ada arsip)", "(no archives yet)");
			P("Hapus daftar", "Clear list");
			P("File tidak ditemukan:\n{0}", "File not found:\n{0}");
			P("Buka arsip", "Open archive");

			// ---------- jendela arsip: kolom, menu, toolbar ----------
			P("Terkompresi", "Packed");
			P("CRC32", "CRC32");
			P("Lihat", "View");
			P("Ekstrak ke...", "Extract to...");
			P("Tambah file...", "Add files...");
			P("Hapus dari arsip", "Delete from archive");
			P("Pilih semua", "Select all");
			P("Tambah", "Add");
			P("Ekstrak ke", "Extract to");
			P("Uji", "Test");
			P("Info", "Info");
			P("&File", "&File");
			P("&Buka arsip...", "&Open archive...");
			P("&Properti arsip", "Archive &properties");
			P("&Tutup", "&Close");
			P("&Perintah", "&Commands");
			P("Tambah &file ke arsip...", "Add &files to archive...");
			P("Tambah fol&der ke arsip...", "Add fol&der to archive...");
			P("&Ekstrak ke folder...", "&Extract to folder...");
			P("&Uji file dalam arsip", "&Test archived files");
			P("&Lihat file", "&View file");
			P("&Hapus file", "&Delete files");
			P("Pilih &semua", "Select &all");
			P("&Alat", "&Tools");
			P("&Informasi arsip", "Archive &information");
			P("Hubungkan file .&llarchive dengan LLArchiver", "Associate .&llarchive files with LLArchiver");
			P("&Bahasa / Language", "&Bahasa / Language");
			P("&Bantuan", "&Help");
			P("&Tentang LLArchiver...", "&About LLArchiver...");
			P("Folder induk", "Parent folder");
			P("Dipilih: {0} file ({1}) dan {2} folder", "Selected: {0} files ({1}) and {2} folders");
			P("Total {0} folder dan {1} file, {2} byte", "Total {0} folders and {1} files, {2} bytes");

			// ---------- pesan jendela arsip ----------
			P("Buka file", "Open file");
			P("Lihat file", "View file");
			P("Hapus file", "Delete files");
			P("Uji arsip", "Test archive");
			P("Menguji arsip", "Testing archive");
			P("Menghapus dari arsip", "Deleting from archive");
			P("Mengekstrak", "Extracting");
			P("Menambahkan ke arsip", "Adding to archive");
			P("Membuat arsip", "Creating archive");
			P("Arsip {0} bersifat read-only dan tidak dapat diubah.\nHanya arsip ZIP dan LLARCHIVE yang bisa ditambah atau dihapus isinya.",
				"{0} archives are read-only and cannot be modified.\nOnly ZIP and LLARCHIVE archives can have files added or deleted.");
			P("Tidak ditemukan kesalahan pada {0} file.", "No errors found in {0} files.");
			P("\r\n\r\n[... file dipotong, hanya 1 juta karakter pertama yang ditampilkan ...]",
				"\r\n\r\n[... file truncated, only the first 1 million characters are shown ...]");
			P("Hapus \"{0}\" dari arsip?", "Delete \"{0}\" from the archive?");
			P("Hapus {0} item terpilih dari arsip?", "Delete {0} selected items from the archive?");
			P("Informasi arsip", "Archive information");
			P("Nama: {0}", "Name: {0}");
			P("Lokasi: {0}", "Location: {0}");
			P("Format: {0}", "Format: {0}");
			P("Akses: {0}", "Access: {0}");
			P("Dapat diubah", "Modifiable");
			P("Read-only", "Read-only");
			P("Enkripsi: {0}", "Encryption: {0}");
			P("Ya", "Yes");
			P("Tidak", "No");
			P("File: {0}", "Files: {0}");
			P("Folder: {0} (eksplisit)", "Folders: {0} (explicit)");
			P("Ukuran asli: {0} ({1} byte)", "Original size: {0} ({1} bytes)");
			P("Ukuran arsip: {0} ({1} byte)", "Archive size: {0} ({1} bytes)");
			P("Rasio kompresi: {0}", "Compression ratio: {0}");
			P("File .llarchive sekarang dibuka dengan LLArchiver.", "The .llarchive files now open with LLArchiver.");
			P("Hubungkan file", "Associate files");
			P("Nama file:", "File name:");
			P("PC Ini", "This PC");
			P("Metode Ekstrem membutuhkan file {0} di folder aplikasi.", "The Extreme method requires the file {0} in the application folder.");
			P("Arsip solid (rasio lebih baik)", "Solid archive (better ratio)");
			P("Semua file dikompres sebagai satu aliran sehingga kemiripan antar file dimanfaatkan. Rasio lebih baik untuk banyak file mirip, tetapi mengekstrak satu file lebih lambat.", "All files are compressed as one stream so similarity between files is exploited. Better ratio for many similar files, but extracting a single file is slower.");
			P("Cari", "Search");
			P("Akses cepat", "Quick access");
			P("Perangkat", "Devices");
			P("Pilih file dan folder untuk ditambahkan", "Select files and folders to add");
			P("Pilih folder untuk ditambahkan", "Select a folder to add");
			P("Tidak dapat membuka arsip:\n{0}\n\n{1}", "Cannot open archive:\n{0}\n\n{1}");
			P("Arsip baru", "New archive");
			P("{0} sudah ada.\nTambahkan file ke arsip tersebut?", "{0} already exists.\nAdd the files to that archive?");
			P("Arsip tersebut read-only.", "That archive is read-only.");

			// ---------- dialog ----------
			P("Tambah ke arsip", "Add to archive");
			P("Nama dan parameter arsip", "Archive name and parameters");
			P("Nama arsip:", "Archive name:");
			P("Telusuri...", "Browse...");
			P("Format arsip", "Archive format");
			P("Metode kompresi:", "Compression method:");
			P("Simpan (tanpa kompresi)", "Store (no compression)");
			P("Cepat", "Fast");
			P("Normal", "Normal");
			P("Terbaik", "Best");
			P("Password (opsional):", "Password (optional):");
			P("Tampilkan password", "Show password");
			P("Batal", "Cancel");
			P("Isi nama arsip terlebih dahulu.", "Enter an archive name first.");
			P("Nama arsip tidak valid.", "Invalid archive name.");
			P("Password ditentukan saat arsip dibuat dan tidak bisa diubah di sini.", "The password is set when the archive is created and cannot be changed here.");
			P("Password hanya tersedia untuk format LLARCHIVE (AES-256, nama file ikut terenkripsi).", "Passwords are only available for the LLARCHIVE format (AES-256, file names are encrypted too).");
			P("Jika diisi, isi arsip dan nama file dienkripsi dengan AES-256.", "If set, the contents and file names are encrypted with AES-256.");
			P("LLArchive (*.llarchive)|*.llarchive|ZIP (*.zip)|*.zip", "LLArchive (*.llarchive)|*.llarchive|ZIP (*.zip)|*.zip");
			P("Path dan opsi ekstraksi", "Extraction path and options");
			P("Ekstrak ke folder:", "Extract to folder:");
			P("File yang diekstrak", "Files to extract");
			P("Semua file", "All files");
			P("Hanya file terpilih", "Selected files only");
			P("Jika file sudah ada", "If a file already exists");
			P("Timpa", "Overwrite");
			P("Lewati file yang sudah ada", "Skip existing files");
			P("Simpan keduanya (ganti nama)", "Keep both (rename)");
			P("Buka folder tujuan setelah selesai", "Open destination folder when done");
			P("Folder tujuan tidak valid.", "Invalid destination folder.");
			P("Masukkan password", "Enter password");
			P("Password salah. ", "Wrong password. ");
			P("Password untuk {0}:", "Password for {0}:");
			P("Membatalkan...", "Cancelling...");

			// ---------- jendela utama: pesan & dialog ----------
			P("Buka arsip", "Open archive");
			P("Semua arsip", "All archives");
			P("Semua file (*.*)", "All files (*.*)");
			P("Gunakan", "Use");
			P("Ya", "Yes");

			// ---------- tab & sidebar arsip ----------
			P("Pengelola File", "File Manager");
			P("Arsip Aktif", "Active Archive");
			P("Ciutkan sidebar (Ctrl+B)", "Collapse sidebar (Ctrl+B)");
			P("Lebarkan sidebar (Ctrl+B)", "Expand sidebar (Ctrl+B)");
			P("Tambah folder...", "Add folder...");
			P("Tutup arsip", "Close archive");
			P("Hubungkan .llarchive", "Associate .llarchive");

			// ---------- metode Ekstrem ----------
			P("Ekstrem", "Extreme");
			P("PERINGATAN: Metode Ekstrem memakai kompresi LZMA dengan kamus besar. Penggunaan CPU akan penuh dan RAM naik tajam (ratusan MB hingga beberapa GB pada kamus 256 MB ke atas), dan proses jauh lebih lambat. Rasio ekstrem hanya tercapai pada data yang sangat berulang.",
				"WARNING: The Extreme method uses LZMA with a large dictionary. CPU will be maxed out, RAM usage rises sharply (hundreds of MB up to several GB with 256 MB+ dictionaries), and the process will be much slower. Extreme ratios are only reached on highly repetitive data.");

			// ---------- ukuran kamus & ZIP solid ----------
			P("Ukuran kamus:", "Dictionary size:");
			P("Otomatis", "Automatic");
			P("ZIP solid: aplikasi lain hanya melihat satu file {0} yang harus diekstrak lagi (pakai 7-Zip/WinRAR).",
				"Solid ZIP: other apps only see a single {0} file that must be extracted again (use 7-Zip/WinRAR).");
			P("ZIP dengan kamus memakai LZMA: bisa dibuka 7-Zip/WinRAR, tetapi tidak oleh Windows Explorer.",
				"ZIP with a dictionary uses LZMA: 7-Zip/WinRAR can open it, Windows Explorer cannot.");
			P("Otomatis: ZIP memakai Deflate (kamus 32 KB), bisa dibuka di mana saja.",
				"Automatic: ZIP uses Deflate (32 KB dictionary), readable everywhere.");
			P("RAM saat kompresi bisa sampai sekitar {0}.", "Compression may use up to about {0} of RAM.");
			P("Memori tidak cukup untuk kamus {0}. Pilih ukuran kamus yang lebih kecil.",
				"Not enough memory for a {0} dictionary. Choose a smaller dictionary size.");
			P("Direktori ZIP rusak.", "The ZIP directory is damaged.");
			P("File berubah saat dikompres: {0}", "File changed while being compressed: {0}");

			// ---------- lain-lain ----------
			P(" | terenkripsi", " | encrypted");
			P("Versi 1.0 (Beta Version)", "Version 1.0 (Beta Version)");
			P("Lisensi MIT: bebas dipakai ulang dengan menyertakan nama pembuat asli.", "MIT License: free to reuse, provided the original author's name is retained.");
			P("Versi 1.0 (Beta)", "Version 1.0 (Beta)");

			// ---------- pesan error lapisan arsip ----------
			P("Password salah.", "Wrong password.");
			P("Arsip ini dilindungi password.", "This archive is password protected.");
			P("Path tidak aman di dalam arsip: {0}", "Unsafe path inside the archive: {0}");
			P("Nama file tidak valid di dalam arsip: {0}", "Invalid file name inside the archive: {0}");
			P("File LLARCHIVE tidak valid.", "Invalid LLARCHIVE file.");
			P("Bukan file LLARCHIVE.", "Not an LLARCHIVE file.");
			P("Versi LLARCHIVE tidak didukung.", "Unsupported LLARCHIVE version.");
			P("Footer LLARCHIVE rusak (file terpotong?).", "The LLARCHIVE footer is damaged (truncated file?).");
			P("Direktori LLARCHIVE rusak.", "The LLARCHIVE directory is damaged.");
			P("Pemeriksaan CRC gagal (data rusak): {0}", "CRC check failed (corrupted data): {0}");
			P("Arsip {0} bersifat read-only.", "{0} archives are read-only.");
		}
	}
}
