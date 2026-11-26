/*
 * Created by SharpDevelop.
 * User: andi_arsal
 * Date: 08/01/2026
 * Time: 13.53
 * 
 * To change this template use Tools | Options | Coding | Edit Standard Headers.
 */
namespace LLArchiver
{
	partial class MainForm
	{
		/// <summary>
		/// Designer variable used to keep track of non-visual components.
		/// </summary>
		private System.ComponentModel.IContainer components = null;
		private System.Windows.Forms.Panel panelKiri;
		private System.Windows.Forms.Panel panelKanan;
		private System.Windows.Forms.ListView listView1;
		private System.Windows.Forms.ImageList imageList1;
		private System.Windows.Forms.Panel panelArchive;
		private System.Windows.Forms.Button btnArchiveHeader;
		private System.Windows.Forms.Panel panelNav;
		private System.Windows.Forms.Button btnNavHeader;
		private System.Windows.Forms.Panel panelAbout;
		private System.Windows.Forms.Button btnAboutHeader;
		private System.Windows.Forms.Panel panelTools;
		private System.Windows.Forms.Button btnToolsHeader;
		private System.Windows.Forms.Panel panelFile;
		private System.Windows.Forms.Button btnFileHeader;
		private System.Windows.Forms.LinkLabel linkAbout;
		private System.Windows.Forms.LinkLabel linkReload;
		private System.Windows.Forms.LinkLabel linkProperties;
		private System.Windows.Forms.LinkLabel linkDelete;
		private System.Windows.Forms.LinkLabel linkOpFile;
		private System.Windows.Forms.LinkLabel linkOpArch;
		private System.Windows.Forms.LinkLabel linkNewArch;
		private System.Windows.Forms.LinkLabel linkMyDocs;
		private System.Windows.Forms.LinkLabel linkMyComputer;
		private System.Windows.Forms.LinkLabel linkDesktop;
		private System.Windows.Forms.LinkLabel linkRecent;
		
		/// <summary>
		/// Disposes resources used by the form.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing)
		{
			if (disposing) {
				if (components != null) {
					components.Dispose();
				}
			}
			base.Dispose(disposing);
		}
		
		/// <summary>
		/// This method is required for Windows Forms designer support.
		/// Do not change the method contents inside the source code editor. The Forms designer might
		/// not be able to load this method if it was changed manually.
		/// </summary>
		private void InitializeComponent()
		{
			this.components = new System.ComponentModel.Container();
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
			this.panelKiri = new System.Windows.Forms.Panel();
			this.panelAbout = new System.Windows.Forms.Panel();
			this.linkAbout = new System.Windows.Forms.LinkLabel();
			this.btnAboutHeader = new System.Windows.Forms.Button();
			this.panelTools = new System.Windows.Forms.Panel();
			this.linkReload = new System.Windows.Forms.LinkLabel();
			this.btnToolsHeader = new System.Windows.Forms.Button();
			this.panelFile = new System.Windows.Forms.Panel();
			this.linkProperties = new System.Windows.Forms.LinkLabel();
			this.linkDelete = new System.Windows.Forms.LinkLabel();
			this.linkOpFile = new System.Windows.Forms.LinkLabel();
			this.btnFileHeader = new System.Windows.Forms.Button();
			this.panelArchive = new System.Windows.Forms.Panel();
			this.linkOpArch = new System.Windows.Forms.LinkLabel();
			this.linkNewArch = new System.Windows.Forms.LinkLabel();
			this.btnArchiveHeader = new System.Windows.Forms.Button();
			this.panelNav = new System.Windows.Forms.Panel();
			this.linkRecent = new System.Windows.Forms.LinkLabel();
			this.linkDesktop = new System.Windows.Forms.LinkLabel();
			this.linkMyDocs = new System.Windows.Forms.LinkLabel();
			this.linkMyComputer = new System.Windows.Forms.LinkLabel();
			this.btnNavHeader = new System.Windows.Forms.Button();
			this.panelKanan = new System.Windows.Forms.Panel();
			this.listView1 = new System.Windows.Forms.ListView();
			this.imageList1 = new System.Windows.Forms.ImageList(this.components);
			this.panelKiri.SuspendLayout();
			this.panelAbout.SuspendLayout();
			this.panelTools.SuspendLayout();
			this.panelFile.SuspendLayout();
			this.panelArchive.SuspendLayout();
			this.panelNav.SuspendLayout();
			this.panelKanan.SuspendLayout();
			this.SuspendLayout();
			// 
			// panelKiri
			// 
			resources.ApplyResources(this.panelKiri, "panelKiri");
			this.panelKiri.BackColor = System.Drawing.Color.White;
			this.panelKiri.Controls.Add(this.panelAbout);
			this.panelKiri.Controls.Add(this.btnAboutHeader);
			this.panelKiri.Controls.Add(this.panelTools);
			this.panelKiri.Controls.Add(this.btnToolsHeader);
			this.panelKiri.Controls.Add(this.panelFile);
			this.panelKiri.Controls.Add(this.btnFileHeader);
			this.panelKiri.Controls.Add(this.panelArchive);
			this.panelKiri.Controls.Add(this.btnArchiveHeader);
			this.panelKiri.Controls.Add(this.panelNav);
			this.panelKiri.Controls.Add(this.btnNavHeader);
			this.panelKiri.Name = "panelKiri";
			this.panelKiri.Click += new System.EventHandler(this.PanelKiriClick);
			// 
			// panelAbout
			// 
			this.panelAbout.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.panelAbout.Controls.Add(this.linkAbout);
			resources.ApplyResources(this.panelAbout, "panelAbout");
			this.panelAbout.Name = "panelAbout";
			// 
			// linkAbout
			// 
			resources.ApplyResources(this.linkAbout, "linkAbout");
			this.linkAbout.Name = "linkAbout";
			this.linkAbout.TabStop = true;
			this.linkAbout.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.LinkAboutLinkClicked);
			// 
			// btnAboutHeader
			// 
			this.btnAboutHeader.BackColor = System.Drawing.Color.Teal;
			resources.ApplyResources(this.btnAboutHeader, "btnAboutHeader");
			this.btnAboutHeader.ForeColor = System.Drawing.Color.White;
			this.btnAboutHeader.Name = "btnAboutHeader";
			this.btnAboutHeader.UseVisualStyleBackColor = false;
			this.btnAboutHeader.Click += new System.EventHandler(this.BtnAboutHeaderClick);
			// 
			// panelTools
			// 
			this.panelTools.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.panelTools.Controls.Add(this.linkReload);
			resources.ApplyResources(this.panelTools, "panelTools");
			this.panelTools.Name = "panelTools";
			// 
			// linkReload
			// 
			resources.ApplyResources(this.linkReload, "linkReload");
			this.linkReload.Name = "linkReload";
			this.linkReload.TabStop = true;
			this.linkReload.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.LinkReloadLinkClicked);
			// 
			// btnToolsHeader
			// 
			this.btnToolsHeader.BackColor = System.Drawing.Color.Teal;
			resources.ApplyResources(this.btnToolsHeader, "btnToolsHeader");
			this.btnToolsHeader.ForeColor = System.Drawing.Color.White;
			this.btnToolsHeader.Name = "btnToolsHeader";
			this.btnToolsHeader.UseVisualStyleBackColor = false;
			this.btnToolsHeader.Click += new System.EventHandler(this.BtnToolsHeaderClick);
			// 
			// panelFile
			// 
			this.panelFile.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.panelFile.Controls.Add(this.linkProperties);
			this.panelFile.Controls.Add(this.linkDelete);
			this.panelFile.Controls.Add(this.linkOpFile);
			resources.ApplyResources(this.panelFile, "panelFile");
			this.panelFile.Name = "panelFile";
			// 
			// linkProperties
			// 
			resources.ApplyResources(this.linkProperties, "linkProperties");
			this.linkProperties.Name = "linkProperties";
			this.linkProperties.TabStop = true;
			// 
			// linkDelete
			// 
			resources.ApplyResources(this.linkDelete, "linkDelete");
			this.linkDelete.Name = "linkDelete";
			this.linkDelete.TabStop = true;
			// 
			// linkOpFile
			// 
			resources.ApplyResources(this.linkOpFile, "linkOpFile");
			this.linkOpFile.Name = "linkOpFile";
			this.linkOpFile.TabStop = true;
			// 
			// btnFileHeader
			// 
			this.btnFileHeader.BackColor = System.Drawing.Color.Teal;
			resources.ApplyResources(this.btnFileHeader, "btnFileHeader");
			this.btnFileHeader.ForeColor = System.Drawing.Color.White;
			this.btnFileHeader.Name = "btnFileHeader";
			this.btnFileHeader.UseVisualStyleBackColor = false;
			this.btnFileHeader.Click += new System.EventHandler(this.BtnFileHeaderClick);
			// 
			// panelArchive
			// 
			this.panelArchive.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.panelArchive.Controls.Add(this.linkOpArch);
			this.panelArchive.Controls.Add(this.linkNewArch);
			resources.ApplyResources(this.panelArchive, "panelArchive");
			this.panelArchive.Name = "panelArchive";
			// 
			// linkOpArch
			// 
			resources.ApplyResources(this.linkOpArch, "linkOpArch");
			this.linkOpArch.Name = "linkOpArch";
			this.linkOpArch.TabStop = true;
			this.linkOpArch.Click += new System.EventHandler(this.LinkOpArchClick);
			// 
			// linkNewArch
			// 
			resources.ApplyResources(this.linkNewArch, "linkNewArch");
			this.linkNewArch.Name = "linkNewArch";
			this.linkNewArch.TabStop = true;
			// 
			// btnArchiveHeader
			// 
			this.btnArchiveHeader.BackColor = System.Drawing.Color.Teal;
			resources.ApplyResources(this.btnArchiveHeader, "btnArchiveHeader");
			this.btnArchiveHeader.ForeColor = System.Drawing.Color.White;
			this.btnArchiveHeader.Name = "btnArchiveHeader";
			this.btnArchiveHeader.UseVisualStyleBackColor = false;
			this.btnArchiveHeader.Click += new System.EventHandler(this.BtnArchiveHeaderClick);
			// 
			// panelNav
			// 
			this.panelNav.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.panelNav.Controls.Add(this.linkRecent);
			this.panelNav.Controls.Add(this.linkDesktop);
			this.panelNav.Controls.Add(this.linkMyDocs);
			this.panelNav.Controls.Add(this.linkMyComputer);
			resources.ApplyResources(this.panelNav, "panelNav");
			this.panelNav.Name = "panelNav";
			// 
			// linkRecent
			// 
			resources.ApplyResources(this.linkRecent, "linkRecent");
			this.linkRecent.Name = "linkRecent";
			this.linkRecent.TabStop = true;
			this.linkRecent.Click += new System.EventHandler(this.LinkRecentClick);
			// 
			// linkDesktop
			// 
			resources.ApplyResources(this.linkDesktop, "linkDesktop");
			this.linkDesktop.Name = "linkDesktop";
			this.linkDesktop.TabStop = true;
			this.linkDesktop.Click += new System.EventHandler(this.LinkDesktopClick);
			// 
			// linkMyDocs
			// 
			resources.ApplyResources(this.linkMyDocs, "linkMyDocs");
			this.linkMyDocs.Name = "linkMyDocs";
			this.linkMyDocs.TabStop = true;
			this.linkMyDocs.Click += new System.EventHandler(this.LinkMyDocsClick);
			// 
			// linkMyComputer
			// 
			resources.ApplyResources(this.linkMyComputer, "linkMyComputer");
			this.linkMyComputer.Name = "linkMyComputer";
			this.linkMyComputer.TabStop = true;
			this.linkMyComputer.Click += new System.EventHandler(this.LinkMyComputerClick);
			// 
			// btnNavHeader
			// 
			this.btnNavHeader.BackColor = System.Drawing.Color.Teal;
			resources.ApplyResources(this.btnNavHeader, "btnNavHeader");
			this.btnNavHeader.ForeColor = System.Drawing.Color.White;
			this.btnNavHeader.Name = "btnNavHeader";
			this.btnNavHeader.UseVisualStyleBackColor = false;
			this.btnNavHeader.Click += new System.EventHandler(this.BtnNavHeaderClick);
			// 
			// panelKanan
			// 
			resources.ApplyResources(this.panelKanan, "panelKanan");
			this.panelKanan.Controls.Add(this.listView1);
			this.panelKanan.Name = "panelKanan";
			// 
			// listView1
			// 
			this.listView1.AllowDrop = true;
			resources.ApplyResources(this.listView1, "listView1");
			this.listView1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
			this.listView1.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
			this.listView1.ForeColor = System.Drawing.Color.Black;
			this.listView1.HideSelection = false;
			this.listView1.LabelEdit = true;
			this.listView1.LargeImageList = this.imageList1;
			this.listView1.Name = "listView1";
			this.listView1.SmallImageList = this.imageList1;
			this.listView1.UseCompatibleStateImageBehavior = false;
			this.listView1.View = System.Windows.Forms.View.Details;
			this.listView1.ColumnClick += new System.Windows.Forms.ColumnClickEventHandler(this.ListView1ColumnClick);
			this.listView1.ItemActivate += new System.EventHandler(this.ListView1ItemActivate);
			this.listView1.SelectedIndexChanged += new System.EventHandler(this.ListView1SelectedIndexChanged);
			this.listView1.DoubleClick += new System.EventHandler(this.ListView1DoubleClick);
			// 
			// imageList1
			// 
			this.imageList1.ColorDepth = System.Windows.Forms.ColorDepth.Depth32Bit;
			resources.ApplyResources(this.imageList1, "imageList1");
			this.imageList1.TransparentColor = System.Drawing.Color.Transparent;
			// 
			// MainForm
			// 
			resources.ApplyResources(this, "$this");
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
			this.Controls.Add(this.panelKanan);
			this.Controls.Add(this.panelKiri);
			this.DoubleBuffered = true;
			this.HelpButton = true;
			this.Name = "MainForm";
			this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.MainFormFormClosed);
			this.Load += new System.EventHandler(this.MainFormLoad);
			this.Click += new System.EventHandler(this.MainFormClick);
			this.MouseDown += new System.Windows.Forms.MouseEventHandler(this.MainFormMouseDown);
			this.panelKiri.ResumeLayout(false);
			this.panelAbout.ResumeLayout(false);
			this.panelTools.ResumeLayout(false);
			this.panelFile.ResumeLayout(false);
			this.panelArchive.ResumeLayout(false);
			this.panelNav.ResumeLayout(false);
			this.panelKanan.ResumeLayout(false);
			this.ResumeLayout(false);

		}
	}
}
