using System;
using System.Windows.Forms;

namespace LLArchiver
{
	public class SplashContext : ApplicationContext
	{
		private SplashScreen splash;
    	private Timer timer;
		private string[] startupArgs;
		public SplashContext(string[] args)
		{
			startupArgs = args;
			splash = new SplashScreen();
	        splash.Show();
	
	        timer = new Timer();
	        timer.Interval = 50; // cukup agar splash sempat tampil; jendela utama langsung dibuat (tanpa penundaan buatan)
	        timer.Tick += Timer_Tick;
	        timer.Start();
		}
		void Timer_Tick(object sender, EventArgs e)
	    {
			timer.Stop();
	        MainForm main = new MainForm();
	        main.Show();
	        splash.Close();

	        // dibuka lewat 'Open with' / asosiasi file: LLArchiver.exe arsip.llarchive
	        if (startupArgs != null && startupArgs.Length > 0 && System.IO.File.Exists(startupArgs[0]))
	            main.OpenArchive(startupArgs[0]);
	    }
	}
}
