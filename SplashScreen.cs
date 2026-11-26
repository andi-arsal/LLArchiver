using System;
using System.Drawing;
using System.Windows.Forms;

namespace LLArchiver
{
	public partial class SplashScreen : Form
	{
		Timer fadeTimer;
		
		public SplashScreen()
		{
			Opacity = 0;
			fadeTimer = new Timer();
			fadeTimer.Interval = 20;
		    fadeTimer.Tick += FadeTimer_Tick;
		    // splash bisa ditutup kapan saja (mis. jendela utama sudah siap): hentikan timer agar tidak menyentuh form yang sudah di-dispose
		    FormClosed += delegate { fadeTimer.Stop(); fadeTimer.Dispose(); };
			InitializeComponent();
			label1.Text = Loc.T(label1.Text);
		}
		void FadeTimer_Tick(object sender, EventArgs e)
		{
		    if (IsDisposed || Disposing) { fadeTimer.Stop(); return; }
		    if (this.Opacity < 1)
		    {
		        this.Opacity += 0.05;
		    }
		    else
		    {
		        fadeTimer.Stop();
		        progressBar1.Value += 85;
		    }
		}
		void BtnCloseClick(object sender, EventArgs e)
		{
			Application.Exit();
		}
		void SplashScreenShown(object sender, EventArgs e)
		{
			fadeTimer.Start();
		}
	}
}
