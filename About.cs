using System;
using System.Drawing;
using System.Windows.Forms;

namespace LLArchiver
{
	public partial class About : Form
	{
		public About()
		{
			InitializeComponent();
			Text = Loc.T(Text);
			// versi, nama pembuat lengkap, dan keterangan lisensi (MIT)
			label1.Font = new Font(label1.Font.FontFamily, 9F);
			label1.Text = Loc.T("Versi 1.0 (Beta Version)") + "\r\n" +
				"by Andi Arsal Nur  © 2026\r\n" +
				Loc.T("Lisensi MIT: bebas dipakai ulang dengan menyertakan nama pembuat asli.");
			// desain About tetap gelap; judul jendela mengikuti tema dan muncul memudar
			HandleCreated += delegate { Theme.ApplyTitleBar(this); };
			MetroDialog.FadeOnShow(this);
		}
		void PictureBox2Click(object sender, EventArgs e)
		{
			if (pictureBox2.Image == null) return;
		    pictureBox2.Image.RotateFlip(RotateFlipType.Rotate90FlipNone);
		    pictureBox2.Refresh();
		}
		void PictureBox2MouseDown(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
		    {
		        pictureBox2.Image.RotateFlip(RotateFlipType.RotateNoneFlipNone);
		        pictureBox2.Refresh();
		    }
		}
	}
}
