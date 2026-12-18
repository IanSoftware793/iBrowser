
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace iBrowser
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new BrowserForm());
        }
    }

    public class BrowserTab
    {
        public WebView2 View;
        public Panel Header;
        public Button TitleButton;
        public Button CloseButton;
        public bool Private;
        public bool Ready;
    }

    public class BrowserForm : Form
    {
        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(
            IntPtr hWnd, int msg, int wParam, int lParam);

        const int WM_NCLBUTTONDOWN = 0xA1;
        const int HTCAPTION = 2;
        const int WM_NCHITTEST = 0x84;

        const int HTLEFT = 10;
        const int HTRIGHT = 11;
        const int HTTOP = 12;
        const int HTTOPLEFT = 13;
        const int HTTOPRIGHT = 14;
        const int HTBOTTOM = 15;
        const int HTBOTTOMLEFT = 16;
        const int HTBOTTOMRIGHT = 17;

        Color chrome = Color.FromArgb(222, 225, 230);
        Color active = Color.White;
        Color inactive = Color.FromArgb(222, 225, 230);
        Color addressColor = Color.FromArgb(241, 243, 244);
        Color foreground = Color.FromArgb(60, 64, 67);

        Panel titleBar;
        Panel tabArea;
        Panel captionButtons;
        Panel navigationBar;
        Panel addressPanel;
        Panel bookmarksBar;
        Panel browserArea;

        FlowLayoutPanel tabFlow;
        FlowLayoutPanel bookmarkFlow;

        TextBox address;
        Label profileLabel;

        Button backButton;
        Button forwardButton;
        Button reloadButton;
        Button homeButton;

        Button minimizeButton;
        Button maximizeButton;
        Button exitButton;

        Button newTabButton;

        List<BrowserTab> tabs = new List<BrowserTab>();
        List<string> bookmarks = new List<string>();
        List<string> history = new List<string>();

        BrowserTab currentTab;

        string dataFolder;
        string profileFolder;
        string bookmarkFile;
        string historyFile;

        string homePage = "https://www.google.com/";

        string downloadFolder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.UserProfile),
            "Downloads");

        bool bookmarksVisible = false;
        bool maximized;
        bool fullscreen;

        public BrowserForm()
        {
            Text = "iBrowser 5.0";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            Size = new Size(1400, 850);
            MinimumSize = new Size(750, 450);

            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.White;
            KeyPreview = true;

            dataFolder = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData),
                "Ian Software",
                "iBrowser 5.0");

            profileFolder = Path.Combine(dataFolder, "Profile");
            bookmarkFile = Path.Combine(dataFolder, "Bookmarks.txt");
            historyFile = Path.Combine(dataFolder, "History.txt");

            Directory.CreateDirectory(dataFolder);
            Directory.CreateDirectory(profileFolder);
            Directory.CreateDirectory(downloadFolder);

            LoadData();
            BuildInterface();

            Shown += async (s, e) =>
            {
                await NewTab(homePage, false);
            };

            KeyDown += BrowserKeyDown;
        }

        // WINDOW

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);

                if ((int)m.Result == 0)
                {
                    Point p = PointToClient(
                        new Point(
                            (short)(long)m.LParam,
                            (short)((long)m.LParam >> 16)));

                    int border = 8;

                    bool left = p.X <= border;
                    bool right = p.X >= Width - border;
                    bool top = p.Y <= border;
                    bool bottom = p.Y >= Height - border;

                    if (top && left) m.Result = (IntPtr)HTTOPLEFT;
                    else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
                    else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
                    else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
                    else if (left) m.Result = (IntPtr)HTLEFT;
                    else if (right) m.Result = (IntPtr)HTRIGHT;
                    else if (top) m.Result = (IntPtr)HTTOP;
                    else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                }

                return;
            }

            base.WndProc(ref m);
        }

        void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left &&
                WindowState != FormWindowState.Maximized)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN,
                    HTCAPTION, 0);
            }
        }

        // INTERFACE

        void BuildInterface()
        {
            TableLayoutPanel main = new TableLayoutPanel();

            main.Dock = DockStyle.Fill;
            main.Margin = Padding.Empty;
            main.Padding = Padding.Empty;
            main.ColumnCount = 1;
            main.RowCount = 4;

            main.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 39));

            main.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 49));

            main.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 0));

            main.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            Controls.Add(main);

            // TOP TAB BAR

            titleBar = new Panel();
            titleBar.Dock = DockStyle.Fill;
            titleBar.BackColor = chrome;

            main.Controls.Add(titleBar, 0, 0);

            tabArea = new Panel();
            tabArea.Dock = DockStyle.Fill;

            titleBar.Controls.Add(tabArea);

            captionButtons = new Panel();
            captionButtons.Dock = DockStyle.Right;
            captionButtons.Width = 138;
            captionButtons.BackColor = chrome;

            titleBar.Controls.Add(captionButtons);
            captionButtons.BringToFront();

            tabFlow = new FlowLayoutPanel();
            tabFlow.Dock = DockStyle.Fill;
            tabFlow.WrapContents = false;
            tabFlow.AutoScroll = true;
            tabFlow.Padding = new Padding(4, 5, 0, 0);
            tabFlow.BackColor = chrome;

            tabArea.Controls.Add(tabFlow);

            newTabButton = new Button();
            newTabButton.Text = "+";
            newTabButton.Size = new Size(38, 30);
            newTabButton.FlatStyle = FlatStyle.Flat;
            newTabButton.FlatAppearance.BorderSize = 0;
            newTabButton.BackColor = chrome;
            newTabButton.ForeColor = foreground;
            newTabButton.Font = new Font("Segoe UI", 17);
            newTabButton.Click += async (s, e) =>
                await NewTab(homePage, false);

            tabFlow.Controls.Add(newTabButton);

            CreateWindowButtons();

            // NAVIGATION BAR

            navigationBar = new Panel();
            navigationBar.Dock = DockStyle.Fill;
            navigationBar.BackColor = chrome;

            main.Controls.Add(navigationBar, 0, 1);

            backButton = NavButton("←", 5);
            forwardButton = NavButton("→", 45);
            reloadButton = NavButton("⟳", 85);
            homeButton = NavButton("⌂", 125);

            backButton.Click += (s, e) =>
            {
                if (currentTab != null &&
                    currentTab.View.CanGoBack)
                    currentTab.View.GoBack();
            };

            forwardButton.Click += (s, e) =>
            {
                if (currentTab != null &&
                    currentTab.View.CanGoForward)
                    currentTab.View.GoForward();
            };

            reloadButton.Click += (s, e) =>
            {
                if (currentTab != null)
                    currentTab.View.Reload();
            };

            homeButton.Click += (s, e) =>
                Navigate(homePage);

            navigationBar.Controls.Add(backButton);
            navigationBar.Controls.Add(forwardButton);
            navigationBar.Controls.Add(reloadButton);
            navigationBar.Controls.Add(homeButton);

            // ADDRESS BAR

            addressPanel = new Panel();

            addressPanel.Location = new Point(175, 8);
            addressPanel.Size = new Size(800, 33);
            addressPanel.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            addressPanel.BackColor = addressColor;

            address = new TextBox();
            address.BorderStyle = BorderStyle.None;
            address.Font = new Font("Segoe UI", 10);
            address.BackColor = addressColor;
            address.ForeColor = foreground;
            address.Location = new Point(38, 8);
            address.Size = new Size(700, 22);
            address.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            Label siteIcon = new Label();
            siteIcon.Text = "⚙";
            siteIcon.Font = new Font("Segoe UI", 12);
            siteIcon.ForeColor = foreground;
            siteIcon.Location = new Point(10, 5);
            siteIcon.Size = new Size(25, 24);

            address.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    Navigate(address.Text);
                    e.SuppressKeyPress = true;
                }
            };

            addressPanel.Controls.Add(siteIcon);
            addressPanel.Controls.Add(address);

            navigationBar.Controls.Add(addressPanel);

            // RIGHT SIDE ICONS

            Button bookmarkButton = NavButton("☆", 0);
            Button extensionsButton = NavButton("▣", 0);
            Button downloadsButton = NavButton("↓", 0);
            Button profileButton = NavButton("●", 0);
            Button menuButton = NavButton("⋮", 0);

            bookmarkButton.Click += (s, e) => AddBookmark();

            extensionsButton.Click += (s, e) =>
                MessageBox.Show(
                    "Extensions support is not configured in this version.",
                    "iBrowser 5.0");

            downloadsButton.Click += (s, e) => OpenDownloads();

            profileButton.Click += (s, e) => ShowProfileMenu(profileButton);

            menuButton.Click += (s, e) => ShowMainMenu(menuButton);

            navigationBar.Controls.Add(bookmarkButton);
            navigationBar.Controls.Add(extensionsButton);
            navigationBar.Controls.Add(downloadsButton);
            navigationBar.Controls.Add(profileButton);
            navigationBar.Controls.Add(menuButton);

            navigationBar.Resize += (s, e) =>
            {
                addressPanel.Width = Math.Max(
                    150, navigationBar.Width - 535);

                int x = navigationBar.Width - 220;

                bookmarkButton.Location = new Point(x, 7);
                extensionsButton.Location = new Point(x + 42, 7);
                downloadsButton.Location = new Point(x + 84, 7);
                profileButton.Location = new Point(x + 126, 7);
                menuButton.Location = new Point(x + 168, 7);
            };

            // BOOKMARKS BAR

            bookmarksBar = new Panel();
            bookmarksBar.Dock = DockStyle.Fill;
            bookmarksBar.BackColor = chrome;
            bookmarksBar.Visible = false;

            bookmarkFlow = new FlowLayoutPanel();
            bookmarkFlow.Dock = DockStyle.Fill;
            bookmarkFlow.WrapContents = false;
            bookmarkFlow.AutoScroll = true;
            bookmarkFlow.Padding = new Padding(12, 2, 5, 2);
            bookmarkFlow.BackColor = chrome;

            bookmarksBar.Controls.Add(bookmarkFlow);

            main.Controls.Add(bookmarksBar, 0, 2);

            // WEB CONTENT

            browserArea = new Panel();
            browserArea.Dock = DockStyle.Fill;
            browserArea.BackColor = Color.White;

            main.Controls.Add(browserArea, 0, 3);

            RefreshBookmarks();
        }

        Button NavButton(string text, int x)
        {
            Button b = new Button();

            b.Text = text;
            b.Location = new Point(x, 7);
            b.Size = new Size(36, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = chrome;
            b.ForeColor = foreground;
            b.Font = new Font("Segoe UI", 14);
            b.Cursor = Cursors.Hand;

            return b;
        }

        void CreateWindowButtons()
        {
            minimizeButton = CaptionButton("—", 0);
            maximizeButton = CaptionButton("□", 46);
            exitButton = CaptionButton("×", 92);

            minimizeButton.Click += (s, e) =>
                WindowState = FormWindowState.Minimized;

            maximizeButton.Click += (s, e) =>
                ToggleMaximize();

            exitButton.Click += (s, e) => Close();

            captionButtons.Controls.Add(minimizeButton);
            captionButtons.Controls.Add(maximizeButton);
            captionButtons.Controls.Add(exitButton);

            captionButtons.Resize += (s, e) =>
            {
                minimizeButton.Left = 0;
                maximizeButton.Left = 46;
                exitButton.Left = 92;
            };
        }

        Button CaptionButton(string text, int x)
        {
            Button b = new Button();

            b.Text = text;
            b.Location = new Point(x, 0);
            b.Size = new Size(46, 39);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = chrome;
            b.ForeColor = foreground;
            b.Font = new Font("Segoe UI", 12);

            return b;
        }

        void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
                maximizeButton.Text = "□";
            }
            else
            {
                WindowState = FormWindowState.Maximized;
                maximizeButton.Text = "❐";
            }
        }

        // TABS

        async Task NewTab(string url, bool privateMode)
        {
            BrowserTab tab = new BrowserTab();

            tab.Private = privateMode;

            tab.View = new WebView2();
            tab.View.Dock = DockStyle.Fill;
            tab.View.Visible = false;

            tab.Header = new Panel();
            tab.Header.Size = new Size(270, 32);
            tab.Header.Margin = new Padding(2, 0, 2, 0);
            tab.Header.BackColor = inactive;

            tab.TitleButton = new Button();
            tab.TitleButton.Text = "🌐 New Tab";
            tab.TitleButton.Location = new Point(0, 0);
            tab.TitleButton.Size = new Size(225, 31);
            tab.TitleButton.FlatStyle = FlatStyle.Flat;
            tab.TitleButton.FlatAppearance.BorderSize = 0;
            tab.TitleButton.BackColor = inactive;
            tab.TitleButton.ForeColor = foreground;
            tab.TitleButton.TextAlign = ContentAlignment.MiddleLeft;
            tab.TitleButton.Padding = new Padding(10, 0, 0, 0);
            tab.TitleButton.Font = new Font("Segoe UI", 9);

            tab.CloseButton = new Button();
            tab.CloseButton.Text = "×";
            tab.CloseButton.Location = new Point(228, 0);
            tab.CloseButton.Size = new Size(36, 31);
            tab.CloseButton.FlatStyle = FlatStyle.Flat;
            tab.CloseButton.FlatAppearance.BorderSize = 0;
            tab.CloseButton.BackColor = inactive;
            tab.CloseButton.ForeColor = foreground;

            tab.TitleButton.Click += (s, e) => SelectTab(tab);

            tab.CloseButton.Click += (s, e) => CloseTab(tab);

            tab.Header.Controls.Add(tab.TitleButton);
            tab.Header.Controls.Add(tab.CloseButton);

            tabFlow.Controls.Remove(newTabButton);
            tabFlow.Controls.Add(tab.Header);
            tabFlow.Controls.Add(newTabButton);

            browserArea.Controls.Add(tab.View);
            tabs.Add(tab);

            SelectTab(tab);

            try
            {
                CoreWebView2Environment environment = null;

                if (privateMode)
                {
                    string privateFolder = Path.Combine(
                        Path.GetTempPath(),
                        "iBrowserPrivate_" +
                        Guid.NewGuid().ToString("N"));

                    Directory.CreateDirectory(privateFolder);

                    environment =
                        await CoreWebView2Environment.CreateAsync(
                            null, privateFolder);
                }
                else
                {
                    environment =
                        await CoreWebView2Environment.CreateAsync(
                            null, profileFolder);
                }

                await tab.View.EnsureCoreWebView2Async(environment);

                tab.Ready = true;

                CoreWebView2 core = tab.View.CoreWebView2;

                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = true;
                core.Settings.IsZoomControlEnabled = true;

                core.DocumentTitleChanged += (s, e) =>
                {
                    if (tab == null || tab.TitleButton.IsDisposed)
                        return;

                    string title = core.DocumentTitle;

                    if (string.IsNullOrWhiteSpace(title))
                        title = "New Tab";

                    if (title.Length > 27)
                        title = title.Substring(0, 27) + "...";

                    tab.TitleButton.Text = "🌐 " + title;
                };

                core.SourceChanged += (s, e) =>
                {
                    if (currentTab == tab)
                        UpdateAddress();
                };

                core.NewWindowRequested += async (s, e) =>
                {
                    e.Handled = true;

                    if (!string.IsNullOrEmpty(e.Uri))
                        await NewTab(e.Uri, privateMode);
                };

                tab.View.NavigationStarting += (s, e) =>
                {
                    if (currentTab == tab)
                        Text = "Loading... - iBrowser 5.0";
                };

                tab.View.NavigationCompleted += (s, e) =>
                {
                    if (!privateMode &&
                        tab.View.Source != null)
                    {
                        history.Add(tab.View.Source.ToString());
                        SaveData();
                    }

                    if (currentTab == tab)
                    {
                        UpdateAddress();

                        Text = "iBrowser 5.0";
                    }
                };

                core.DownloadStarting += (s, e) =>
                {
                    string filename =
                        Path.GetFileName(e.ResultFilePath);

                    if (string.IsNullOrWhiteSpace(filename))
                        filename = "download";

                    string destination =
                        Path.Combine(downloadFolder, filename);

                    int number = 1;

                    while (File.Exists(destination))
                    {
                        string name =
                            Path.GetFileNameWithoutExtension(filename);

                        string extension =
                            Path.GetExtension(filename);

                        destination = Path.Combine(
                            downloadFolder,
                            name + " (" + number++ + ")" + extension);
                    }

                    e.ResultFilePath = destination;
                };

                core.Navigate(url);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "WebView2 initialization failed.\n\n" +
                    "Install the Microsoft Edge WebView2 Runtime.\n\n" +
                    ex.Message,
                    "iBrowser 5.0",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        void SelectTab(BrowserTab tab)
        {
            if (!tabs.Contains(tab))
                return;

            currentTab = tab;

            foreach (BrowserTab item in tabs)
            {
                bool selected = item == tab;

                item.View.Visible = selected;

                item.Header.BackColor =
                    selected ? active : inactive;

                item.TitleButton.BackColor =
                    selected ? active : inactive;

                item.CloseButton.BackColor =
                    selected ? active : inactive;
            }

            tab.View.BringToFront();
            UpdateAddress();
        }

        void CloseTab(BrowserTab tab)
        {
            if (!tabs.Contains(tab))
                return;

            int index = tabs.IndexOf(tab);

            tabs.Remove(tab);

            tabFlow.Controls.Remove(tab.Header);
            browserArea.Controls.Remove(tab.View);

            tab.View.Dispose();
            tab.Header.Dispose();

            if (tabs.Count == 0)
            {
                currentTab = null;
                _ = NewTab(homePage, false);
            }
            else
            {
                SelectTab(tabs[Math.Min(index, tabs.Count - 1)]);
            }
        }

        // ADDRESS BAR

        void Navigate(string input)
        {
            if (currentTab == null || !currentTab.Ready)
                return;

            input = input.Trim();

            if (input.Length == 0)
                return;

            Uri uri;

            if (Uri.TryCreate(input, UriKind.Absolute, out uri) &&
                (uri.Scheme == "http" ||
                 uri.Scheme == "https" ||
                 uri.Scheme == "file"))
            {
                currentTab.View.CoreWebView2.Navigate(
                    uri.ToString());

                return;
            }

            if (!input.Contains(" ") &&
                input.Contains(".") &&
                Uri.TryCreate("https://" + input,
                    UriKind.Absolute, out uri))
            {
                currentTab.View.CoreWebView2.Navigate(
                    uri.ToString());

                return;
            }

            currentTab.View.CoreWebView2.Navigate(
                "https://www.google.com/search?q=" +
                Uri.EscapeDataString(input));
        }

        void UpdateAddress()
        {
            if (currentTab == null)
                return;

            if (currentTab.View.Source != null)
                address.Text = currentTab.View.Source.ToString();

            backButton.Enabled = currentTab.View.CanGoBack;
            forwardButton.Enabled = currentTab.View.CanGoForward;
        }

        // BOOKMARKS

        void AddBookmark()
        {
            if (currentTab == null ||
                currentTab.View.Source == null)
                return;

            string url = currentTab.View.Source.ToString();

            if (!bookmarks.Contains(url))
            {
                bookmarks.Add(url);
                SaveData();
                RefreshBookmarks();

                MessageBox.Show(
                    "Bookmark added!",
                    "iBrowser 5.0");
            }
        }

        void RefreshBookmarks()
        {
            bookmarkFlow.Controls.Clear();

            Button all = new Button();
            all.Text = "▦ Bookmarks";
            all.AutoSize = true;
            all.Height = 27;
            all.FlatStyle = FlatStyle.Flat;
            all.FlatAppearance.BorderSize = 0;
            all.BackColor = chrome;
            all.ForeColor = foreground;
            all.Click += (s, e) => ShowBookmarks();

            bookmarkFlow.Controls.Add(all);

            foreach (string item in bookmarks)
            {
                string url = item;

                Button b = new Button();
                b.Text = GetDomain(url);
                b.AutoSize = true;
                b.Height = 27;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = chrome;
                b.ForeColor = foreground;

                b.Click += (s, e) => Navigate(url);

                bookmarkFlow.Controls.Add(b);
            }
        }

        string GetDomain(string url)
        {
            Uri uri;

            if (Uri.TryCreate(url, UriKind.Absolute, out uri))
                return uri.Host;

            return url;
        }

        void ShowBookmarks()
        {
            ShowList("Bookmarks", bookmarks, true);
        }

        void ShowHistory()
        {
            ShowList("History", history, false);
        }

        void ShowList(
            string title,
            List<string> items,
            bool canDelete)
        {
            Form f = new Form();

            f.Text = "iBrowser - " + title;
            f.Size = new Size(700, 450);
            f.StartPosition = FormStartPosition.CenterParent;
            f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            ListBox list = new ListBox();
            list.Dock = DockStyle.Fill;
            list.Font = new Font("Segoe UI", 10);

            foreach (string item in items)
                list.Items.Add(item);

            list.DoubleClick += (s, e) =>
            {
                if (list.SelectedItem != null)
                {
                    Navigate(list.SelectedItem.ToString());
                    f.Close();
                }
            };

            Button remove = new Button();
            remove.Text = "Remove selected";
            remove.Dock = DockStyle.Bottom;
            remove.Height = 35;
            remove.Visible = canDelete;

            remove.Click += (s, e) =>
            {
                if (list.SelectedItem == null)
                    return;

                string value = list.SelectedItem.ToString();

                bookmarks.Remove(value);
                list.Items.Remove(value);

                SaveData();
                RefreshBookmarks();
            };

            f.Controls.Add(list);
            f.Controls.Add(remove);

            f.Show(this);
        }

        // DATA

        void LoadData()
        {
            if (File.Exists(bookmarkFile))
                bookmarks = File.ReadAllLines(bookmarkFile).ToList();

            if (File.Exists(historyFile))
                history = File.ReadAllLines(historyFile).ToList();
        }

        void SaveData()
        {
            File.WriteAllLines(bookmarkFile, bookmarks);
            File.WriteAllLines(historyFile, history);
        }

        // MENUS

        void ShowMainMenu(Control control)
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            menu.Items.Add("New Tab",
                null,
                async (s, e) => await NewTab(homePage, false));

            menu.Items.Add("New Private Tab",
                null,
                async (s, e) => await NewTab(homePage, true));

            menu.Items.Add("New Window",
                null,
                (s, e) => OpenNewWindow());

            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Bookmarks",
                null,
                (s, e) => ShowBookmarks());

            menu.Items.Add("History",
                null,
                (s, e) => ShowHistory());

            menu.Items.Add("Downloads",
                null,
                (s, e) => OpenDownloads());

            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Show Bookmarks Bar",
                null,
                (s, e) => ToggleBookmarksBar());

            menu.Items.Add("Full Screen",
                null,
                (s, e) => ToggleFullscreen());

            menu.Items.Add("Zoom In",
                null,
                (s, e) => ChangeZoom(0.1));

            menu.Items.Add("Zoom Out",
                null,
                (s, e) => ChangeZoom(-0.1));

            menu.Items.Add("Reset Zoom",
                null,
                (s, e) => ChangeZoom(0, true));

            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Settings",
                null,
                (s, e) => ShowSettings());

            menu.Items.Add("About iBrowser",
                null,
                (s, e) => ShowAbout());

            menu.Show(control, new Point(0, control.Height));
        }

        void ShowProfileMenu(Control control)
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            menu.Items.Add("iBrowser Profile");
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("New Private Tab",
                null,
                async (s, e) => await NewTab(homePage, true));

            menu.Items.Add("Manage Bookmarks",
                null,
                (s, e) => ShowBookmarks());

            menu.Items.Add("Settings",
                null,
                (s, e) => ShowSettings());

            menu.Show(control, new Point(0, control.Height));
        }

        void ToggleBookmarksBar()
        {
            bookmarksVisible = !bookmarksVisible;

            bookmarksBar.Visible = bookmarksVisible;

            TableLayoutPanel main =
                Controls.OfType<TableLayoutPanel>().FirstOrDefault();

            if (main != null)
            {
                main.RowStyles[2].Height =
                    bookmarksVisible ? 32 : 0;

                main.PerformLayout();
            }
        }

        void ChangeZoom(double amount, bool reset = false)
        {
            if (currentTab == null || !currentTab.Ready)
                return;

            currentTab.View.ZoomFactor = reset
                ? 1.0
                : Math.Max(0.25, Math.Min(
                    5.0,
                    currentTab.View.ZoomFactor + amount));
        }

        void OpenDownloads()
        {
            Directory.CreateDirectory(downloadFolder);

            System.Diagnostics.Process.Start(
                "explorer.exe", downloadFolder);
        }

        void OpenNewWindow()
        {
            BrowserForm f = new BrowserForm();
            f.Show();
        }

        void ShowSettings()
        {
            Form f = new Form();

            f.Text = "iBrowser Settings";
            f.Size = new Size(500, 260);
            f.StartPosition = FormStartPosition.CenterParent;
            f.BackColor = Color.White;
            f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            Label title = new Label();
            title.Text = "Settings";
            title.Font = new Font("Segoe UI", 16);
            title.Location = new Point(20, 15);
            title.AutoSize = true;

            Label homeLabel = new Label();
            homeLabel.Text = "Startup page";
            homeLabel.Location = new Point(20, 65);
            homeLabel.AutoSize = true;

            TextBox homeInput = new TextBox();
            homeInput.Text = homePage;
            homeInput.Location = new Point(20, 90);
            homeInput.Width = 440;

            Button save = new Button();
            save.Text = "Save";
            save.Location = new Point(20, 140);
            save.Size = new Size(100, 35);

            save.Click += (s, e) =>
            {
                homePage = homeInput.Text.Trim();

                if (string.IsNullOrWhiteSpace(homePage))
                    homePage = "https://www.google.com/";

                File.WriteAllText(
                    Path.Combine(dataFolder, "HomePage.txt"),
                    homePage);

                MessageBox.Show("Settings saved.");

                f.Close();
            };

            f.Controls.Add(title);
            f.Controls.Add(homeLabel);
            f.Controls.Add(homeInput);
            f.Controls.Add(save);

            f.ShowDialog(this);
        }

        void ShowAbout()
        {
            MessageBox.Show(
                "iBrowser 5.0\n\n" +
                "Ian Software",
                "About iBrowser",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        // FULL SCREEN

        void ToggleFullscreen()
        {
            fullscreen = !fullscreen;

            if (fullscreen)
            {
                titleBar.Visible = false;
                navigationBar.Visible = false;
                bookmarksBar.Visible = false;
                FormBorderStyle = FormBorderStyle.None;
            }
            else
            {
                titleBar.Visible = true;
                navigationBar.Visible = true;
                bookmarksBar.Visible = bookmarksVisible;
            }
        }

        // KEYBOARD SHORTCUTS

        void BrowserKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.T)
            {
                _ = NewTab(homePage, false);
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.W)
            {
                if (currentTab != null)
                    CloseTab(currentTab);

                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.L)
            {
                address.Focus();
                address.SelectAll();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.D)
            {
                AddBookmark();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.H)
            {
                ShowHistory();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.J)
            {
                OpenDownloads();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5)
            {
                if (currentTab != null)
                    currentTab.View.Reload();
            }
            else if (e.KeyCode == Keys.F11)
            {
                ToggleFullscreen();
            }
            else if (e.Alt && e.KeyCode == Keys.Left)
            {
                if (currentTab != null &&
                    currentTab.View.CanGoBack)
                    currentTab.View.GoBack();
            }
            else if (e.Alt && e.KeyCode == Keys.Right)
            {
                if (currentTab != null &&
                    currentTab.View.CanGoForward)
                    currentTab.View.GoForward();
            }
        }
    }
}
