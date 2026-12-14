using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LLArchiver.Archives;

namespace LLArchiver.App
{
	public sealed class Row
	{
		public string Icon { get; set; }
		public string Name { get; set; }
		public string Info { get; set; }
		public bool IsDir;
		public string Path;
	}

	public partial class MainView : UserControl
	{
		IArchiveProvider prov;
		string archivePath;
		IStorageFile origin;      // arsip asli bila bukan file lokal (mis. lewat portal berkas); archivePath = salinan kerja
		string cur = "";          // folder yang sedang dilihat di dalam arsip
		bool busy;

		static string Tx(string id, string en) { return Loc.IsEnglish ? en : id; }

		TopLevel Top { get { return TopLevel.GetTopLevel(this); } }
		IStorageProvider Storage { get { return Top.StorageProvider; } }

		public MainView()
		{
			InitializeComponent();
			BtnLang.Click += delegate { ToggleLanguage(); };
			BtnAbout.Click += async delegate { await ShowAbout(); };
			BtnOpen.Click += async delegate { await OpenDialog(); };
			BtnWelcomeOpen.Click += async delegate { await OpenDialog(); };
			BtnNew.Click += async delegate { await NewArchive(); };
			BtnWelcomeNew.Click += async delegate { await NewArchive(); };
			BtnExtract.Click += async delegate { await ExtractFlow(); };
			BtnAdd.Click += async delegate { await AddFilesFlow(false); };
			BtnAddFolder.Click += async delegate { await AddFilesFlow(true); };
			BtnDelete.Click += async delegate { await DeleteFlow(); };
			BtnUp.Click += delegate { GoUp(); };
			List.DoubleTapped += delegate { EnterSelected(); };
			List.SelectionChanged += delegate { UpdateButtons(); };

			if (!File.Exists(MarkerPath))
			{
				// pertama kali: ikuti bahasa sistem
				string ui = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
				Loc.SetLanguage(string.Equals(ui, "id", StringComparison.OrdinalIgnoreCase) ? Loc.Id : Loc.En);
				try { Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath)); File.WriteAllText(MarkerPath, "1"); } catch (Exception) { }
			}
			ApplyLanguage();
			Refresh();
			Loaded += async delegate
			{
				if (!string.IsNullOrEmpty(App.StartupFile) && File.Exists(App.StartupFile))
				{
					string f = App.StartupFile; App.StartupFile = null;
					await OpenArchive(f, null);
				}
			};
		}

		static string MarkerPath
		{
			get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver", "lang-chosen"); }
		}

		// ===================== bahasa & tampilan =====================
		void ToggleLanguage()
		{
			Loc.SetLanguage(Loc.IsEnglish ? Loc.Id : Loc.En);
			try { Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath)); File.WriteAllText(MarkerPath, "1"); } catch (Exception) { }
			ApplyLanguage();
			Refresh();
		}

		void ApplyLanguage()
		{
			BtnLang.Content = Loc.IsEnglish ? "ID" : "EN";
			WelcomeText.Text = Tx("Pengarsip file yang ringan dan sederhana. Buka arsip (ZIP, LLARCHIVE, RAR, 7z, TAR, ...) atau buat yang baru.",
				"A light and simple file archiver. Open an archive (ZIP, LLARCHIVE, RAR, 7z, TAR, ...) or create a new one.");
			BtnOpen.Content = BtnWelcomeOpen.Content = Tx("Buka", "Open");
			BtnNew.Content = BtnWelcomeNew.Content = Tx("Baru", "New");
			BtnExtract.Content = Tx("Ekstrak", "Extract");
			BtnAdd.Content = Tx("Tambah file", "Add files");
			BtnAddFolder.Content = Tx("Tambah folder", "Add folder");
			BtnDelete.Content = Tx("Hapus", "Delete");
		}

		void UpdateButtons()
		{
			bool has = prov != null;
			bool mod = has && prov.CanModify;
			BtnExtract.IsEnabled = has && !busy;
			BtnAdd.IsEnabled = mod && !busy;
			BtnAddFolder.IsEnabled = mod && !busy;
			BtnDelete.IsEnabled = mod && !busy && List.SelectedItems != null && List.SelectedItems.Count > 0;
			BtnUp.IsEnabled = has && cur.Length > 0;
			BtnExtract.Content = (has && List.SelectedItems != null && List.SelectedItems.Count > 0)
				? Tx("Ekstrak pilihan", "Extract selected") : Tx("Ekstrak semua", "Extract all");
		}

		void Refresh()
		{
			bool has = prov != null;
			Welcome.IsVisible = !has;
			Browser.IsVisible = has;
			BtnExtract.IsVisible = BtnAdd.IsVisible = BtnAddFolder.IsVisible = BtnDelete.IsVisible = has;
			if (has)
			{
				ArchiveName.Text = System.IO.Path.GetFileName(origin != null ? origin.Name : archivePath);
				FolderPath.Text = "/" + cur;
				var rows = BuildRows();
				List.ItemsSource = rows;
				ArchiveInfo.Text = prov.FormatName + (prov.IsEncrypted ? " · " + Tx("terenkripsi", "encrypted") : "") + " · " +
					prov.Entries.Count(e => !e.IsDirectory) + " " + Tx("file", "files");
			}
			UpdateButtons();
		}

		List<Row> BuildRows()
		{
			var folders = new SortedDictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
			var files = new List<Row>();
			string prefix = cur.Length == 0 ? "" : cur + "/";
			foreach (ArchiveEntry e in prov.Entries)
			{
				if (prefix.Length > 0 && !e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
				string rel = e.Path.Substring(prefix.Length);
				if (rel.Length == 0) continue;
				int slash = rel.IndexOf('/');
				if (slash >= 0 || e.IsDirectory)
				{
					string seg = slash >= 0 ? rel.Substring(0, slash) : rel;
					if (!folders.ContainsKey(seg))
						folders[seg] = new Row { Icon = "▸", Name = seg, Info = "", IsDir = true, Path = prefix + seg };
				}
				else
				{
					string info = ArchiveUtil.FormatSize(e.Size);
					if (e.Modified > DateTime.MinValue) info += "  " + e.Modified.ToString("yyyy-MM-dd HH:mm");
					files.Add(new Row { Icon = e.Encrypted ? "•" : " ", Name = e.Name, Info = info, IsDir = false, Path = e.Path });
				}
			}
			files.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
			var all = new List<Row>(folders.Values);
			all.AddRange(files);
			return all;
		}

		void GoUp()
		{
			if (cur.Length == 0) return;
			int i = cur.LastIndexOf('/');
			cur = i < 0 ? "" : cur.Substring(0, i);
			Refresh();
		}

		void EnterSelected()
		{
			var r = List.SelectedItem as Row;
			if (r != null && r.IsDir) { cur = r.Path; Refresh(); }
		}

		// ===================== dialog (overlay) =====================
		void ShowCard(Control content)
		{
			OverlayCard.Child = content;
			Overlay.IsVisible = true;
		}

		void HideCard()
		{
			Overlay.IsVisible = false;
			OverlayCard.Child = null;
		}

		static TextBlock Label(string text, bool bold = false)
		{
			return new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, FontSize = bold ? 18 : 14 };
		}

		static Button Btn(string text, bool primary)
		{
			var b = new Button { Content = text };
			b.Classes.Add(primary ? "primary" : "plain");
			return b;
		}

		Task Msg(string title, string text)
		{
			var tcs = new TaskCompletionSource<bool>();
			var ok = Btn("OK", true);
			ok.Click += delegate { HideCard(); tcs.TrySetResult(true); };
			var p = new StackPanel { Spacing = 12 };
			p.Children.Add(Label(title, true));
			p.Children.Add(Label(text));
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } });
			ShowCard(p);
			return tcs.Task;
		}

		Task<bool> Confirm(string title, string text, string yes)
		{
			var tcs = new TaskCompletionSource<bool>();
			var y = Btn(yes, true);
			var n = Btn(Tx("Batal", "Cancel"), false);
			y.Click += delegate { HideCard(); tcs.TrySetResult(true); };
			n.Click += delegate { HideCard(); tcs.TrySetResult(false); };
			var p = new StackPanel { Spacing = 12 };
			p.Children.Add(Label(title, true));
			p.Children.Add(Label(text));
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { n, y } });
			ShowCard(p);
			return tcs.Task;
		}

		Task<string> AskPassword(bool wrong)
		{
			var tcs = new TaskCompletionSource<string>();
			var tb = new TextBox { PasswordChar = '•', Watermark = Tx("Kata sandi", "Password") };
			var ok = Btn("OK", true);
			var cancel = Btn(Tx("Batal", "Cancel"), false);
			Action submit = delegate { string v = tb.Text; HideCard(); tcs.TrySetResult(string.IsNullOrEmpty(v) ? null : v); };
			ok.Click += delegate { submit(); };
			cancel.Click += delegate { HideCard(); tcs.TrySetResult(null); };
			tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) submit(); };
			var p = new StackPanel { Spacing = 12 };
			p.Children.Add(Label(Tx("Arsip dilindungi kata sandi", "Archive is password protected"), true));
			if (wrong) p.Children.Add(new TextBlock { Text = Tx("Kata sandi salah.", "Wrong password."), Foreground = Brushes.Firebrick });
			p.Children.Add(tb);
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
			ShowCard(p);
			tb.Focus();
			return tcs.Task;
		}

		sealed class NewOpts { public bool Zip; public string Password; }

		Task<NewOpts> AskNewOptions()
		{
			var tcs = new TaskCompletionSource<NewOpts>();
			var fmt = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0 };
			fmt.Items.Add("LLARCHIVE (.llarchive)");
			fmt.Items.Add("ZIP (.zip)");
			var pw = new TextBox { PasswordChar = '•', Watermark = Tx("Kata sandi (opsional)", "Password (optional)") };
			var pw2 = new TextBox { PasswordChar = '•', Watermark = Tx("Ulangi kata sandi", "Repeat password") };
			var err = new TextBlock { Foreground = Brushes.Firebrick, IsVisible = false };
			var ok = Btn(Tx("Lanjut", "Continue"), true);
			var cancel = Btn(Tx("Batal", "Cancel"), false);
			fmt.SelectionChanged += delegate { bool z = fmt.SelectedIndex == 1; pw.IsEnabled = pw2.IsEnabled = !z; };
			ok.Click += delegate
			{
				bool zip = fmt.SelectedIndex == 1;
				if (!zip && (pw.Text ?? "") != (pw2.Text ?? "")) { err.Text = Tx("Kata sandi tidak sama.", "Passwords do not match."); err.IsVisible = true; return; }
				string pass = zip || string.IsNullOrEmpty(pw.Text) ? null : pw.Text;
				HideCard();
				tcs.TrySetResult(new NewOpts { Zip = zip, Password = pass });
			};
			cancel.Click += delegate { HideCard(); tcs.TrySetResult(null); };
			var p = new StackPanel { Spacing = 10 };
			p.Children.Add(Label(Tx("Arsip baru", "New archive"), true));
			p.Children.Add(Label(Tx("Format", "Format")));
			p.Children.Add(fmt);
			p.Children.Add(pw);
			p.Children.Add(pw2);
			p.Children.Add(err);
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
			ShowCard(p);
			return tcs.Task;
		}

		/// <summary>Pilih tingkat kompresi, ukuran kamus, dan mode solid. Hasil -1 = batal.</summary>
		Task<int> AskLevel(bool lla, bool solidLocked)
		{
			var tcs = new TaskCompletionSource<int>();
			var lv = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
			lv.Items.Add(Tx("Simpan (tanpa kompresi)", "Store (no compression)"));
			lv.Items.Add(Tx("Cepat", "Fast"));
			lv.Items.Add("Normal");
			lv.Items.Add(Tx("Terbaik", "Best"));
			if (lla) lv.Items.Add(Tx("Ekstrem", "Extreme"));
			lv.SelectedIndex = 2;
			var solid = new CheckBox { Content = Tx("Arsip solid (rasio lebih baik)", "Solid archive (better ratio)"), IsChecked = lla || solidLocked, IsEnabled = !solidLocked };
			// ukuran kamus dalam byte; 0 = otomatis
			int[] sizes = { 0, 64 << 10, 1 << 20, 4 << 20, 8 << 20, 16 << 20, 32 << 20, 64 << 20, 128 << 20, 256 << 20 };
			var dict = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
			foreach (int size in sizes) dict.Items.Add(size == 0 ? Tx("Otomatis", "Automatic") : ArchiveUtil.FormatSize(size));
			dict.SelectedIndex = 0;
			var note = Label("");
			Action updateNote = delegate
			{
				int size = sizes[Math.Max(0, dict.SelectedIndex)];
				string text = "";
				if (!lla && solid.IsChecked == true)
					text = Tx("ZIP solid: aplikasi lain hanya melihat satu file " + ZipProvider.SolidName + " yang harus diekstrak lagi.",
						"Solid ZIP: other apps only see a single " + ZipProvider.SolidName + " file that must be extracted again.");
				else if (!lla && size > 0)
					text = Tx("ZIP dengan kamus memakai LZMA; tidak semua aplikasi bisa membukanya.",
						"ZIP with a dictionary uses LZMA; not every app can open it.");
				if (size > 0)
					text += (text.Length > 0 ? " " : "") + Tx("RAM saat kompresi bisa sampai sekitar ", "Compression may use RAM up to about ") + ArchiveUtil.FormatSize(size * 11L) + ".";
				note.Text = text;
				note.IsVisible = text.Length > 0;
			};
			dict.SelectionChanged += delegate { updateNote(); };
			solid.IsCheckedChanged += delegate { updateNote(); };
			updateNote();
			var ok = Btn(Tx("Tambahkan", "Add"), true);
			var cancel = Btn(Tx("Batal", "Cancel"), false);
			ok.Click += delegate
			{
				int level = lv.SelectedIndex;
				if (level > 0)
				{
					if (solid.IsChecked == true) level |= ArchiveUtil.SolidFlag;
					level |= ArchiveUtil.DictionaryFlag(sizes[Math.Max(0, dict.SelectedIndex)]);
				}
				HideCard(); tcs.TrySetResult(level);
			};
			cancel.Click += delegate { HideCard(); tcs.TrySetResult(-1); };
			var p = new StackPanel { Spacing = 10 };
			p.Children.Add(Label(Tx("Tingkat kompresi", "Compression level"), true));
			p.Children.Add(lv);
			p.Children.Add(Label(Tx("Ukuran kamus", "Dictionary size")));
			p.Children.Add(dict);
			p.Children.Add(solid);
			p.Children.Add(note);
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
			ShowCard(p);
			return tcs.Task;
		}

		Task ShowAbout()
		{
			var tcs = new TaskCompletionSource<bool>();
			var ok = Btn("OK", true);
			ok.Click += delegate { HideCard(); tcs.TrySetResult(true); };
			var p = new StackPanel { Spacing = 8 };
			p.Children.Add(Label("LLArchiver 1.0", true));
			p.Children.Add(Label(Tx("Pengarsip file yang ringan dan sederhana.", "A light and simple file archiver.")));
			p.Children.Add(Label("© Andi Arsal Nur · " + Tx("Lisensi MIT", "MIT License")));
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } });
			ShowCard(p);
			return tcs.Task;
		}

		// ===================== operasi dengan progres =====================
		/// <summary>Jalankan pekerjaan berat di thread lain dengan dialog progres. True bila selesai tanpa batal/gagal.</summary>
		async Task<bool> RunOp(string title, Action<OpContext> work)
		{
			var ctx = new OpContext();
			var file = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brushes.Gray, FontSize = 12 };
			var cancel = Btn(Tx("Batal", "Cancel"), false);
			cancel.Click += delegate { ctx.Cancel = true; };
			var p = new StackPanel { Spacing = 12, MinWidth = 280 };
			p.Children.Add(Label(title, true));
			p.Children.Add(new ProgressBar { IsIndeterminate = true });
			p.Children.Add(file);
			p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel } });
			ctx.OnFile = n => Dispatcher.UIThread.Post(() => file.Text = n);
			busy = true; UpdateButtons();
			ShowCard(p);
			string error = null;
			bool done = false;
			try { await Task.Run(() => work(ctx)); done = true; }
			catch (OperationCanceledException) { }
			catch (Exception ex) { error = ex.Message; }
			HideCard();
			busy = false; UpdateButtons();
			if (error != null) await Msg(Tx("Gagal", "Failed"), error);
			return done;
		}

		// ===================== file: lokal vs penyimpanan non-lokal =====================
		static string WorkDir()
		{
			string d = Path.Combine(Path.GetTempPath(), "llarchiver-" + Guid.NewGuid().ToString("N").Substring(0, 8));
			Directory.CreateDirectory(d);
			return d;
		}

		/// <summary>Path lokal untuk file terpilih; jika bukan file lokal, salin ke folder sementara.</summary>
		static async Task<string> Materialize(IStorageFile f)
		{
			string local = f.TryGetLocalPath();
			if (local != null) return local;
			string dest = Path.Combine(WorkDir(), SafeName(f.Name));
			using (Stream src = await f.OpenReadAsync())
			using (FileStream dst = new FileStream(dest, FileMode.Create, FileAccess.Write))
				await src.CopyToAsync(dst);
			return dest;
		}

		static string SafeName(string n)
		{
			foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
			return string.IsNullOrEmpty(n) ? "file" : n;
		}

		async Task SyncBack()
		{
			if (origin == null) return;
			try
			{
				using (FileStream src = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				using (Stream dst = await origin.OpenWriteAsync())
				{
					try { dst.SetLength(0); } catch (Exception) { }
					await src.CopyToAsync(dst);
				}
			}
			catch (Exception ex) { await Msg(Tx("Gagal menyimpan ke lokasi asal", "Could not save to the original location"), ex.Message); }
		}

		/// <summary>Salin folder penyimpanan (non-lokal) beserta isinya ke folder sementara.</summary>
		static async Task CopyFolderToDisk(IStorageFolder folder, string dest)
		{
			Directory.CreateDirectory(dest);
			await foreach (IStorageItem it in folder.GetItemsAsync())
			{
				string target = Path.Combine(dest, SafeName(it.Name));
				if (it is IStorageFolder sub) await CopyFolderToDisk(sub, target);
				else if (it is IStorageFile file)
				{
					using (Stream src = await file.OpenReadAsync())
					using (FileStream dst = new FileStream(target, FileMode.Create, FileAccess.Write))
						await src.CopyToAsync(dst);
				}
			}
		}

		/// <summary>Salin isi folder lokal ke folder penyimpanan (non-lokal).</summary>
		static async Task CopyDiskToFolder(string src, IStorageFolder dest)
		{
			foreach (string f in Directory.GetFiles(src))
			{
				IStorageFile nf = await dest.CreateFileAsync(Path.GetFileName(f));
				if (nf == null) continue;
				using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read))
				using (Stream d = await nf.OpenWriteAsync())
					await s.CopyToAsync(d);
			}
			foreach (string d in Directory.GetDirectories(src))
			{
				IStorageFolder nd = await dest.CreateFolderAsync(Path.GetFileName(d));
				if (nd != null) await CopyDiskToFolder(d, nd);
			}
		}

		// ===================== buka / baru =====================
		async Task OpenDialog()
		{
			if (busy) return;
			var types = new List<FilePickerFileType>();
			types.Add(new FilePickerFileType(Tx("Arsip", "Archives")) { Patterns = new[] { "*.llarchive", "*.zip", "*.rar", "*.7z", "*.tar", "*.gz", "*.tgz", "*.bz2", "*.xz", "*.lz" } });
			types.Add(FilePickerFileTypes.All);
			var res = await Storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Tx("Buka arsip", "Open archive"), AllowMultiple = false, FileTypeFilter = types });
			if (res == null || res.Count == 0) return;
			string path;
			try { path = await Materialize(res[0]); }
			catch (Exception ex) { await Msg(Tx("Gagal membuka", "Failed to open"), ex.Message); return; }
			await OpenArchive(path, res[0].TryGetLocalPath() == null ? res[0] : null);
		}

		async Task OpenArchive(string path, IStorageFile originFile)
		{
			string pwd = null;
			while (true)
			{
				try
				{
					string p = pwd;
					IArchiveProvider np = await Task.Run(() => ArchiveFormats.Open(path, p));
					if (prov != null) prov.Dispose();
					prov = np; archivePath = path; origin = originFile; cur = "";
					Refresh();
					return;
				}
				catch (PasswordRequiredException ex)
				{
					pwd = await AskPassword(ex.WrongPassword);
					if (pwd == null) return;
				}
				catch (Exception ex)
				{
					await Msg(Tx("Gagal membuka arsip", "Failed to open archive"), ex.Message);
					return;
				}
			}
		}

		async Task NewArchive()
		{
			if (busy) return;
			NewOpts o = await AskNewOptions();
			if (o == null) return;
			string ext = o.Zip ? ".zip" : ".llarchive";
			var types = new List<FilePickerFileType> { new FilePickerFileType(o.Zip ? "ZIP" : "LLARCHIVE") { Patterns = new[] { "*" + ext } } };
			var file = await Storage.SaveFilePickerAsync(new FilePickerSaveOptions
			{
				Title = Tx("Simpan arsip baru", "Save new archive"),
				SuggestedFileName = "archive" + ext,
				DefaultExtension = ext.TrimStart('.'),
				FileTypeChoices = types,
				ShowOverwritePrompt = true
			});
			if (file == null) return;
			try
			{
				string local = file.TryGetLocalPath();
				string path = local ?? Path.Combine(WorkDir(), SafeName(file.Name));
				if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && local != null) path += ext;
				if (File.Exists(path)) File.Delete(path);
				await Task.Run(() => ArchiveFormats.CreateEmpty(path, o.Zip ? ArchiveFormat.Zip : ArchiveFormat.Llarchive, o.Password));
				await OpenArchive(path, local == null ? file : null);
				if (origin != null) await SyncBack();
			}
			catch (Exception ex) { await Msg(Tx("Gagal membuat arsip", "Failed to create archive"), ex.Message); }
		}

		// ===================== ekstrak =====================
		List<ArchiveEntry> SelectedEntries()
		{
			var picked = List.SelectedItems == null ? new List<Row>() : List.SelectedItems.Cast<Row>().ToList();
			if (picked.Count == 0) return new List<ArchiveEntry>(prov.Entries);
			var res = new List<ArchiveEntry>();
			foreach (ArchiveEntry e in prov.Entries)
				foreach (Row r in picked)
					if (r.IsDir ? ArchiveUtil.IsUnder(e.Path, r.Path) : string.Equals(e.Path, r.Path, StringComparison.OrdinalIgnoreCase))
					{ res.Add(e); break; }
			return res;
		}

		void ExtractTo(string root, List<ArchiveEntry> list, OpContext ctx)
		{
			foreach (ArchiveEntry e in list)
				if (e.IsDirectory) Directory.CreateDirectory(ArchiveUtil.SafeCombine(root, e.Path));
			prov.Extract(list, delegate(ArchiveEntry e)
			{
				string dest = ArchiveUtil.SafeCombine(root, e.Path);
				if (e.IsDirectory) { Directory.CreateDirectory(dest); return null; }
				Directory.CreateDirectory(Path.GetDirectoryName(dest));
				return new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None);
			}, ctx);
		}

		async Task ExtractFlow()
		{
			if (prov == null || busy) return;
			var folders = await Storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Tx("Ekstrak ke folder", "Extract to folder"), AllowMultiple = false });
			if (folders == null || folders.Count == 0) return;
			IStorageFolder target = folders[0];
			string local = target.TryGetLocalPath();
			var list = SelectedEntries();
			string tmp = local == null ? WorkDir() : null;
			bool ok = await RunOp(Tx("Mengekstrak...", "Extracting..."), ctx => ExtractTo(local ?? tmp, list, ctx));
			if (ok && tmp != null)
			{
				try { ok = await RunOp(Tx("Menyalin ke penyimpanan...", "Copying to storage..."), ctx => CopyDiskToFolder(tmp, target).GetAwaiter().GetResult()); }
				finally { try { Directory.Delete(tmp, true); } catch (Exception) { } }
			}
			if (ok) await Msg(Tx("Selesai", "Done"), Tx("Ekstrak selesai.", "Extraction finished."));
		}

		// ===================== tambah / hapus =====================
		static void CollectDir(string disk, string arc, List<AddItem> items)
		{
			items.Add(new AddItem { DiskPath = disk, ArchivePath = arc, IsDirectory = true });
			foreach (string f in Directory.GetFiles(disk))
				items.Add(new AddItem { DiskPath = f, ArchivePath = arc + "/" + Path.GetFileName(f) });
			foreach (string d in Directory.GetDirectories(disk))
				CollectDir(d, arc + "/" + Path.GetFileName(d), items);
		}

		async Task AddFilesFlow(bool folder)
		{
			if (prov == null || !prov.CanModify || busy) return;
			string prefix = cur.Length == 0 ? "" : cur + "/";
			var items = new List<AddItem>();
			try
			{
				if (folder)
				{
					var res = await Storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Tx("Pilih folder", "Choose folder"), AllowMultiple = false });
					if (res == null || res.Count == 0) return;
					string local = res[0].TryGetLocalPath();
					if (local == null)
					{
						local = Path.Combine(WorkDir(), SafeName(res[0].Name));
						await CopyFolderToDisk(res[0], local);
					}
					CollectDir(local, prefix + Path.GetFileName(local.TrimEnd('/', '\\')), items);
				}
				else
				{
					var res = await Storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Tx("Pilih file", "Choose files"), AllowMultiple = true });
					if (res == null || res.Count == 0) return;
					foreach (IStorageFile f in res)
					{
						string p = await Materialize(f);
						items.Add(new AddItem { DiskPath = p, ArchivePath = prefix + (f.TryGetLocalPath() != null ? Path.GetFileName(p) : SafeName(f.Name)) });
					}
				}
			}
			catch (Exception ex) { await Msg(Tx("Gagal membaca file", "Could not read files"), ex.Message); return; }

			bool lla = string.Equals(prov.FormatName, "LLARCHIVE", StringComparison.OrdinalIgnoreCase);
			int level = await AskLevel(lla, (prov as ZipProvider)?.IsSolid == true);
			if (level < 0) return;
			bool ok = await RunOp(Tx("Menambahkan...", "Adding..."), ctx => prov.Add(items, level, ctx));
			if (ok) await SyncBack();
			Refresh();
		}

		async Task DeleteFlow()
		{
			if (prov == null || !prov.CanModify || busy) return;
			var picked = List.SelectedItems == null ? new List<Row>() : List.SelectedItems.Cast<Row>().ToList();
			if (picked.Count == 0) return;
			if (!await Confirm(Tx("Hapus dari arsip", "Delete from archive"),
				Loc.IsEnglish ? picked.Count + " item(s) will be removed from the archive." : picked.Count + " item akan dihapus dari arsip.",
				Tx("Hapus", "Delete"))) return;
			var paths = picked.Select(r => r.Path).ToList();
			bool ok = await RunOp(Tx("Menghapus...", "Deleting..."), ctx => prov.Delete(paths, ctx));
			if (ok) await SyncBack();
			Refresh();
		}
	}
}
