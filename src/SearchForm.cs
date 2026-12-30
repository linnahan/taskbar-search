using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace TaskbarSearch
{
    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT pt);
    }

    internal sealed class BufferedListBox : ListBox
    {
        public BufferedListBox()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            DoubleBuffered = true;
            UpdateStyles();
        }
    }

    internal static class TraceLog
    {
        private static readonly bool Enabled = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trace.on"));
        private static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trace.log");

        public static void Write(string msg)
        {
            if (Enabled == false) return;
            try
            {
                File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        public static string FgInfo()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return "fg=none";
            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            StringBuilder cls = new StringBuilder(128);
            NativeMethods.GetClassName(fg, cls, cls.Capacity);
            return "fg=" + pid + ":" + cls.ToString();
        }

        public static void WriteStack(string tag)
        {
            if (Enabled == false) return;
            try
            {
                StackTrace st = new StackTrace(1, false);
                StackFrame[] frames = st.GetFrames();
                StringBuilder sb = new StringBuilder();
                if (frames != null)
                {
                    for (int i = 0; i < frames.Length && i < 8; i++)
                    {
                        if (i > 0) sb.Append("<-");
                        sb.Append(frames[i].GetMethod() == null ? "?" : frames[i].GetMethod().Name);
                    }
                }
                Write(tag + " stack=" + sb.ToString());
            }
            catch { }
        }
    }

    public sealed class ResultPopup : Form
    {
        public const int RowHeight = 52;
        private const int CardRadius = 12;
        private const int HeaderHeight = 42;
        private const int BottomPad = 8;
        private const int SidePad = 8;
        private const int TileSize = 34;

        private readonly BufferedListBox _list;
        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _tagFont;
        private readonly Font _headerFont;
        private readonly Font _countFont;
        private string _query = "";
        private int _hoverIndex = -1;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _miLocate;
        private readonly ToolStripMenuItem _miOpen;
        private readonly ToolStripMenuItem _miCopy;
        private readonly Timer _toastTimer;
        private string _toast;

        public event Action<ResultItem> ItemChosen;
        public event Action<ResultItem> ItemLocated;
        public event Action FocusLost;
        public event Action MenuClosed;

        public ResultPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.White;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Text = "搜索";
            Padding = new Padding(0);
            _titleFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
            _subFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _tagFont = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
            _headerFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            _countFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _list = new BufferedListBox();
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = RowHeight;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Color.White;
            _list.IntegralHeight = false;
            _list.ScrollAlwaysVisible = false;
            _list.TabStop = false;
            _list.Location = new Point(SidePad, HeaderHeight);
            _list.DrawItem += List_DrawItem;
            _list.KeyDown += List_KeyDown;
            _list.MouseDown += List_MouseDown;
            _list.MouseMove += List_MouseMove;
            _list.MouseLeave += List_MouseLeave;
            _list.MouseUp += List_MouseUp;
            Controls.Add(_list);
            Deactivate += Popup_Deactivate;

            _menu = new ContextMenuStrip();
            _menu.ShowImageMargin = false;
            _menu.ShowCheckMargin = false;
            _menu.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            _menu.Renderer = new ModernMenuRenderer();
            _menu.MinimumSize = new Size(220, 0);
            _menu.Closed += delegate
            {
                TraceLog.Write("menu.Closed popupVisible=" + Visible + " menuVisible=" + _menu.Visible + " " + TraceLog.FgInfo());
                Action handler = MenuClosed;
                if (handler != null) handler();
            };
            _menu.Opened += delegate { TraceLog.Write("menu.Opened popupVisible=" + Visible + " " + TraceLog.FgInfo()); };
            _miLocate = new ToolStripMenuItem("打开文件所在位置");
            _miLocate.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            _miOpen = new ToolStripMenuItem("打开");
            _miCopy = new ToolStripMenuItem("复制完整路径");
            _miLocate.Click += delegate { LocateSelected(); };
            _miOpen.Click += delegate { ActivateSelected(); };
            _miCopy.Click += delegate { CopySelectedPath(); };
            _menu.Items.Add(_miLocate);
            _menu.Items.Add(_miOpen);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miCopy);
            _toastTimer = new Timer();
            _toastTimer.Interval = 1600;
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _toast = null;
                Invalidate();
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE - the search box keeps keyboard focus
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public static int GetHeight(int rows)
        {
            if (rows < 1) rows = 1;
            return HeaderHeight + rows * RowHeight + BottomPad;
        }

        public List<ResultItem> Items
        {
            get
            {
                List<ResultItem> list = new List<ResultItem>();
                for (int i = 0; i < _list.Items.Count; i++) list.Add((ResultItem)_list.Items[i]);
                return list;
            }
        }

        public int SelectedIndex
        {
            get { return _list.SelectedIndex; }
            set { _list.SelectedIndex = value; }
        }

        public void ShowResults(List<ResultItem> items, Rectangle bounds, string query)
        {
            TraceLog.Write("ShowResults start n=" + items.Count + " menu=" + IsMenuVisible + " popupVisible=" + Visible + " " + TraceLog.FgInfo());
            _query = query ?? "";
            _hoverIndex = -1;
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < items.Count; i++) _list.Items.Add(items[i]);
            _list.EndUpdate();
            if (items.Count > 0) _list.SelectedIndex = 0;
            else _list.SelectedIndex = -1;
            _list.TopIndex = 0;
            Bounds = bounds;
            ApplyLayout();
            if (Visible == false) Show();
            _list.Invalidate();
            Invalidate();
            TraceLog.Write("ShowResults end popupVisible=" + Visible + " menu=" + IsMenuVisible + " " + TraceLog.FgInfo());
        }

        public bool IsMenuVisible
        {
            get
            {
                try { return _menu.Visible; }
                catch { return false; }
            }
        }

        public void CloseMenu()
        {
            try
            {
                if (_menu.Visible)
                {
                    TraceLog.Write("CloseMenu menuVisible=true " + TraceLog.FgInfo());
                    _menu.Close();
                    TraceLog.Write("CloseMenu after menuVisible=" + _menu.Visible + " " + TraceLog.FgInfo());
                }
            }
            catch { }
        }

        public void MoveSelection(int delta)
        {
            if (_list.Items.Count == 0) return;
            int old = _list.SelectedIndex;
            int idx = _list.SelectedIndex + delta;
            if (idx < 0) idx = 0;
            if (idx >= _list.Items.Count) idx = _list.Items.Count - 1;
            _list.SelectedIndex = idx;
            _hoverIndex = -1;
            int visibleRows = Math.Max(1, _list.ClientSize.Height / RowHeight);
            if (idx < _list.TopIndex) _list.TopIndex = idx;
            else if (idx >= _list.TopIndex + visibleRows) _list.TopIndex = idx - visibleRows + 1;
            InvalidateRow(old);
            InvalidateRow(idx);
        }

        public void ActivateSelected()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _list.Items.Count) return;
            ResultItem item = (ResultItem)_list.Items[_list.SelectedIndex];
            Action<ResultItem> handler = ItemChosen;
            if (handler != null) handler(item);
        }

        public void ScrollBy(int rows)
        {
            if (_list.Items.Count == 0) return;
            int visibleRows = Math.Max(1, _list.ClientSize.Height / RowHeight);
            int maxTop = Math.Max(0, _list.Items.Count - visibleRows);
            int top = _list.TopIndex + rows;
            if (top < 0) top = 0;
            if (top > maxTop) top = maxTop;
            _list.TopIndex = top;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Width, Height), CardRadius))
            {
                Region = new Region(path);
            }
            if (_list != null)
            {
                int listH = Math.Max(0, Height - HeaderHeight - BottomPad);
                _list.Location = new Point(SidePad, HeaderHeight);
                _list.Size = new Size(Math.Max(0, Width - SidePad * 2), listH);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath border = RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), CardRadius))
            using (Pen pen = new Pen(Color.FromArgb(0xE0, 0xE4, 0xEA), 1f))
            {
                g.DrawPath(pen, border);
            }
            string left = _query.Length > 0 ? "搜索 “" + Truncate(_query, 26) + "”" : "搜索结果";
            TextRenderer.DrawText(g, left, _headerFont, new Rectangle(20, 8, Math.Max(80, Width - 180), 26), Color.FromArgb(0x5F, 0x6B, 0x7A),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            string countText = (SearchEngine.LastFileResultsTruncated
                ? "前 " + SearchEngine.MaxFileResults + " 条文件结果"
                : "共 " + _list.Items.Count + " 条结果");
            if (string.IsNullOrEmpty(_toast) == false)
            {
                TextRenderer.DrawText(g, _toast, _countFont, new Rectangle(Width - 170, 8, 150, 26), Color.FromArgb(0x1E, 0x7A, 0x4D),
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, countText, _countFont, new Rectangle(Width - 150, 8, 130, 26), Color.FromArgb(0x9A, 0xA1, 0xAB),
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            using (Pen divider = new Pen(Color.FromArgb(0xF0, 0xF1, 0xF4), 1f))
            {
                g.DrawLine(divider, 16, HeaderHeight - 1, Width - 17, HeaderHeight - 1);
            }
            g.SmoothingMode = SmoothingMode.Default;
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        private void List_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ActivateSelected();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                Action handler = FocusLost;
                if (handler != null) handler();
            }
        }

        private void List_MouseDown(object sender, MouseEventArgs e)
        {
            TraceLog.Write("List_MouseDown btn=" + e.Button + " loc=" + e.Location + " " + TraceLog.FgInfo());
            int idx = _list.IndexFromPoint(e.Location);
            if (idx < 0) return;
            int oldSelected = _list.SelectedIndex;
            _list.SelectedIndex = idx;
            InvalidateRow(oldSelected);
            InvalidateRow(idx);
            if (e.Button == MouseButtons.Left) ActivateSelected();
        }

        private void List_MouseUp(object sender, MouseEventArgs e)
        {
            TraceLog.Write("List_MouseUp btn=" + e.Button + " loc=" + e.Location + " " + TraceLog.FgInfo());
            if (e.Button != MouseButtons.Right) return;
            int idx = _list.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= _list.Items.Count) return;
            if (_list.SelectedIndex != idx)
            {
                int oldSelected = _list.SelectedIndex;
                _list.SelectedIndex = idx;
                InvalidateRow(oldSelected);
                InvalidateRow(idx);
            }
            ResultItem item = (ResultItem)_list.Items[idx];
            bool valid = item.Kind != "info" && item.Kind != "error" && !string.IsNullOrEmpty(item.Target);
            _miLocate.Enabled = valid && SearchEngine.ResolveLocalPath(item.Target) != null;
            _miOpen.Enabled = valid;
            _miCopy.Enabled = valid;
            if (_miLocate.Enabled == false && _miOpen.Enabled == false && _miCopy.Enabled == false) return;
            TraceLog.Write("List_MouseUp before menu.Show popupVisible=" + Visible + " " + TraceLog.FgInfo());
            _menu.Show(_list, e.Location);
            TraceLog.Write("List_MouseUp after menu.Show menuVisible=" + _menu.Visible + " popupVisible=" + Visible + " " + TraceLog.FgInfo());
        }

        // Ctrl+Enter: jump straight to the selected item's folder.
        public void LocateSelected()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _list.Items.Count) return;
            ResultItem item = (ResultItem)_list.Items[_list.SelectedIndex];
            if (SearchEngine.OpenFileLocation(item))
            {
                Action<ResultItem> handler = ItemLocated;
                if (handler != null) handler(item);
            }
            else
            {
                ShowToast("此结果没有本地文件位置");
            }
        }

        private void CopySelectedPath()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _list.Items.Count) return;
            ResultItem item = (ResultItem)_list.Items[_list.SelectedIndex];
            if (string.IsNullOrEmpty(item.Target)) return;
            try
            {
                Clipboard.SetText(item.Target);
                ShowToast("已复制完整路径");
            }
            catch
            {
                ShowToast("复制失败，请重试");
            }
        }

        private void ShowToast(string text)
        {
            _toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
            Invalidate();
        }

        private void List_MouseMove(object sender, MouseEventArgs e)
        {
            int idx = _list.IndexFromPoint(e.Location);
            if (idx != _hoverIndex)
            {
                int old = _hoverIndex;
                _hoverIndex = idx;
                InvalidateRow(old);
                InvalidateRow(idx);
            }
        }

        private void List_MouseLeave(object sender, EventArgs e)
        {
            if (_hoverIndex != -1)
            {
                int old = _hoverIndex;
                _hoverIndex = -1;
                InvalidateRow(old);
            }
        }

        // Repaint only the two rows that actually changed. Repainting the whole
        // owner-drawn ListBox on every mouse-move made the results flicker.
        private void InvalidateRow(int index)
        {
            if (index < 0 || index >= _list.Items.Count) return;
            try
            {
                Rectangle r = _list.GetItemRectangle(index);
                if (r.Width > 0 && r.Height > 0) _list.Invalidate(r);
            }
            catch { }
        }

        private void Popup_Deactivate(object sender, EventArgs e)
        {
            TraceLog.Write("Popup_Deactivate popupVisible=" + Visible + " " + TraceLog.FgInfo());
            Action handler = FocusLost;
            if (handler != null) handler();
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            ResultItem item = (ResultItem)_list.Items[e.Index];
            bool selected = ((e.State & DrawItemState.Selected) == DrawItemState.Selected) || (e.Index == _list.SelectedIndex);
            bool hover = (e.Index == _hoverIndex);
            using (SolidBrush clear = new SolidBrush(Color.White))
            {
                e.Graphics.FillRectangle(clear, e.Bounds);
            }
            if (selected || hover)
            {
                Rectangle row = new Rectangle(6, e.Bounds.Top + 4, e.Bounds.Width - 12, 44);
                using (GraphicsPath path = RoundRect(row, 8))
                {
                    using (SolidBrush fill = new SolidBrush(selected ? Color.FromArgb(0xEA, 0xF3, 0xFC) : Color.FromArgb(0xF6, 0xF8, 0xFB)))
                    {
                        e.Graphics.FillPath(fill, path);
                    }
                    if (selected)
                    {
                        using (Pen edge = new Pen(Color.FromArgb(0xD5, 0xE5, 0xF7), 1f))
                        {
                            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                            e.Graphics.DrawPath(edge, path);
                            e.Graphics.SmoothingMode = SmoothingMode.Default;
                        }
                    }
                }
            }
            DrawIconTile(e.Graphics, e.Bounds, item);
            const int textLeft = 64;
            string tag = KindLabel(item.Kind);
            bool showTag = tag.Length > 0;
            int tagWidth = 46;
            int textWidth = e.Bounds.Width - textLeft - 14 - (showTag ? tagWidth + 14 : 0);
            if (textWidth < 80) textWidth = 80;
            Color titleColor = Color.FromArgb(0x1F, 0x23, 0x29);
            Color subColor = Color.FromArgb(0x84, 0x8C, 0x98);
            if (selected)
            {
                titleColor = Color.FromArgb(0x14, 0x3D, 0x6B);
                subColor = Color.FromArgb(0x5E, 0x70, 0x86);
            }
            TextRenderer.DrawText(e.Graphics, item.Title, _titleFont, new Rectangle(textLeft, e.Bounds.Top + 6, textWidth, 22), titleColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, item.Subtitle, _subFont, new Rectangle(textLeft, e.Bounds.Top + 27, textWidth, 18), subColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            if (showTag)
            {
                Rectangle pill = new Rectangle(e.Bounds.Width - 18 - tagWidth, e.Bounds.Top + 15, tagWidth, 22);
                using (GraphicsPath path = RoundRect(pill, 11))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (SolidBrush fill = new SolidBrush(selected ? Color.White : Color.FromArgb(0xF2, 0xF4, 0xF7)))
                    {
                        e.Graphics.FillPath(fill, path);
                    }
                    using (Pen edge = new Pen(selected ? Color.FromArgb(0xD8, 0xE6, 0xF8) : Color.FromArgb(0xEB, 0xEE, 0xF2), 1f))
                    {
                        e.Graphics.DrawPath(edge, path);
                    }
                    e.Graphics.SmoothingMode = SmoothingMode.Default;
                }
                TextRenderer.DrawText(e.Graphics, tag, _tagFont, pill, Color.FromArgb(0x6B, 0x72, 0x80),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        private void DrawIconTile(Graphics g, Rectangle bounds, ResultItem item)
        {
            string kind = item.Kind;
            string ext = "";
            if (kind == "file")
            {
                try { ext = Path.GetExtension(item.Title ?? "").ToLowerInvariant(); }
                catch { ext = ""; }
            }
            Color light;
            Color deep;
            Color ink;
            if (kind == "app")
            {
                light = Color.FromArgb(0xEA, 0xF3, 0xFF);
                deep = Color.FromArgb(0xD4, 0xE6, 0xFF);
                ink = Color.FromArgb(0x1E, 0x63, 0xC6);
            }
            else if (kind == "setting")
            {
                light = Color.FromArgb(0xF3, 0xEE, 0xFF);
                deep = Color.FromArgb(0xE1, 0xD8, 0xFF);
                ink = Color.FromArgb(0x6A, 0x46, 0xD6);
            }
            else if (kind == "folder")
            {
                light = Color.FromArgb(0xFF, 0xF8, 0xE3);
                deep = Color.FromArgb(0xFF, 0xEA, 0xB5);
                ink = Color.FromArgb(0xB8, 0x79, 0x00);
            }
            else if (kind == "file" && (ext == ".xlsx" || ext == ".xls" || ext == ".xlsm" || ext == ".csv"))
            {
                light = Color.FromArgb(0xEB, 0xF8, 0xEE);
                deep = Color.FromArgb(0xD1, 0xEE, 0xD8);
                ink = Color.FromArgb(0x1B, 0x7F, 0x3B);
            }
            else if (kind == "file" && (ext == ".doc" || ext == ".docx" || ext == ".rtf"))
            {
                light = Color.FromArgb(0xEA, 0xF1, 0xFF);
                deep = Color.FromArgb(0xD3, 0xE1, 0xFF);
                ink = Color.FromArgb(0x2B, 0x5F, 0xAE);
            }
            else if (kind == "file" && ext == ".pdf")
            {
                light = Color.FromArgb(0xFD, 0xED, 0xEA);
                deep = Color.FromArgb(0xF9, 0xD6, 0xD0);
                ink = Color.FromArgb(0xC0, 0x39, 0x2B);
            }
            else if (kind == "file" && (ext == ".ppt" || ext == ".pptx"))
            {
                light = Color.FromArgb(0xFF, 0xF2, 0xE8);
                deep = Color.FromArgb(0xFF, 0xDF, 0xC8);
                ink = Color.FromArgb(0xC9, 0x51, 0x1F);
            }
            else if (kind == "file" && (ext == ".zip" || ext == ".rar" || ext == ".7z"))
            {
                light = Color.FromArgb(0xFF, 0xF9, 0xE6);
                deep = Color.FromArgb(0xFF, 0xEB, 0xBB);
                ink = Color.FromArgb(0xA9, 0x6A, 0x00);
            }
            else if (kind == "info")
            {
                light = Color.FromArgb(0xEE, 0xF3, 0xFA);
                deep = Color.FromArgb(0xDC, 0xE8, 0xF5);
                ink = Color.FromArgb(0x4B, 0x6B, 0x9A);
            }
            else if (kind == "error")
            {
                light = Color.FromArgb(0xFD, 0xED, 0xEA);
                deep = Color.FromArgb(0xF9, 0xD6, 0xD0);
                ink = Color.FromArgb(0xC0, 0x39, 0x2B);
            }
            else
            {
                light = Color.FromArgb(0xF4, 0xF6, 0xF9);
                deep = Color.FromArgb(0xE4, 0xE9, 0xEF);
                ink = Color.FromArgb(0x5B, 0x64, 0x70);
            }

            Rectangle tile = new Rectangle(bounds.Left + 16, bounds.Top + 9, TileSize, TileSize);
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundRect(tile, 9))
            using (LinearGradientBrush grad = new LinearGradientBrush(tile, light, deep, 90f))
            {
                g.FillPath(grad, path);
                using (Pen edge = new Pen(Color.FromArgb(32, ink), 1f))
                {
                    g.DrawPath(edge, path);
                }
            }
            int x = tile.X;
            int y = tile.Y;
            if (kind == "app")
            {
                using (SolidBrush b = new SolidBrush(ink))
                {
                    FillRoundRect(g, b, x + 8, y + 8, 8, 8, 2);
                    FillRoundRect(g, b, x + 18, y + 8, 8, 8, 2);
                    FillRoundRect(g, b, x + 8, y + 18, 8, 8, 2);
                    FillRoundRect(g, b, x + 18, y + 18, 8, 8, 2);
                }
            }
            else if (kind == "setting")
            {
                float cx = x + 17f;
                float cy = y + 17f;
                using (Pen p = new Pen(ink, 3.4f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI / 4.0;
                        float dx = (float)Math.Cos(a);
                        float dy = (float)Math.Sin(a);
                        g.DrawLine(p, cx + 6.5f * dx, cy + 6.5f * dy, cx + 10.8f * dx, cy + 10.8f * dy);
                    }
                }
                using (Pen p = new Pen(ink, 3f))
                {
                    g.DrawEllipse(p, cx - 6.8f, cy - 6.8f, 13.6f, 13.6f);
                }
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    g.FillEllipse(b, cx - 3.1f, cy - 3.1f, 6.2f, 6.2f);
                }
            }
            else if (kind == "folder")
            {
                using (SolidBrush b = new SolidBrush(ink))
                {
                    FillRoundRect(g, b, x + 6, y + 9, 11, 6, 2);
                    g.FillPolygon(b, new PointF[]
                    {
                        new PointF(x + 8, y + 12),
                        new PointF(x + 14, y + 12),
                        new PointF(x + 17, y + 15),
                        new PointF(x + 28, y + 15),
                        new PointF(x + 28, y + 27),
                        new PointF(x + 6, y + 27),
                        new PointF(x + 6, y + 13)
                    });
                }
                using (Pen p = new Pen(Color.FromArgb(110, 255, 255, 255), 1.4f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, x + 9, y + 18, x + 25, y + 18);
                }
            }
            else if (kind == "info" || kind == "error")
            {
                using (Pen p = new Pen(ink, 2.2f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawEllipse(p, x + 10, y + 10, 13, 13);
                    g.DrawLine(p, x + 21.5f, y + 21.5f, x + 25.5f, y + 25.5f);
                }
            }
            else
            {
                using (GraphicsPath page = new GraphicsPath())
                {
                    page.AddPolygon(new PointF[]
                    {
                        new PointF(x + 9, y + 6),
                        new PointF(x + 20, y + 6),
                        new PointF(x + 25, y + 11),
                        new PointF(x + 25, y + 28),
                        new PointF(x + 9, y + 28)
                    });
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillPath(b, page);
                    using (Pen p = new Pen(ink, 1.8f))
                    {
                        p.LineJoin = LineJoin.Round;
                        g.DrawPath(p, page);
                    }
                }
                using (Pen p = new Pen(ink, 1.6f))
                {
                    g.DrawLine(p, x + 20, y + 6, x + 20, y + 11);
                    g.DrawLine(p, x + 20, y + 11, x + 25, y + 11);
                }
                if (ext == ".xlsx" || ext == ".xls" || ext == ".xlsm" || ext == ".csv")
                {
                    using (Pen p = new Pen(ink, 1.8f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, x + 14.5f, y + 15, x + 20.5f, y + 24);
                        g.DrawLine(p, x + 20.5f, y + 15, x + 14.5f, y + 24);
                    }
                }
                else
                {
                    using (Pen p = new Pen(Color.FromArgb(190, ink), 1.5f))
                    {
                        g.DrawLine(p, x + 13, y + 16, x + 21, y + 16);
                        g.DrawLine(p, x + 13, y + 19.5f, x + 21, y + 19.5f);
                        g.DrawLine(p, x + 13, y + 23, x + 18, y + 23);
                    }
                }
            }
            g.Restore(state);
        }

        private static void FillRoundRect(Graphics g, Brush brush, int x, int y, int w, int h, int radius)
        {
            using (GraphicsPath path = RoundRect(new Rectangle(x, y, w, h), radius))
            {
                g.FillPath(brush, path);
            }
        }

        internal static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static string KindLabel(string kind)
        {
            if (kind == "app") return "应用";
            if (kind == "setting") return "设置";
            if (kind == "file") return "文件";
            if (kind == "folder") return "文件夹";
            return "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CloseMenu();
                _toastTimer.Dispose();
                _menu.Dispose();
                _titleFont.Dispose();
                _subFont.Dispose();
                _tagFont.Dispose();
                _headerFont.Dispose();
                _countFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class ModernMenuColors : ProfessionalColorTable
        {
            private static readonly Color Hover = Color.FromArgb(0xEA, 0xF3, 0xFF);
            public override Color MenuItemSelected { get { return Hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
            public override Color MenuItemBorder { get { return Hover; } }
            public override Color MenuBorder { get { return Color.FromArgb(0xD8, 0xDE, 0xE7); } }
            public override Color ToolStripDropDownBackground { get { return Color.White; } }
            public override Color ImageMarginGradientBegin { get { return Color.White; } }
            public override Color ImageMarginGradientMiddle { get { return Color.White; } }
            public override Color ImageMarginGradientEnd { get { return Color.White; } }
            public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(0xE3, 0xEC, 0xF8); } }
            public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(0xE3, 0xEC, 0xF8); } }
            public override Color SeparatorDark { get { return Color.FromArgb(0xEC, 0xEF, 0xF3); } }
            public override Color SeparatorLight { get { return Color.White; } }
        }

        private sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
        {
            public ModernMenuRenderer() : base(new ModernMenuColors())
            {
                RoundedEdges = false;
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Color.FromArgb(0x1F, 0x23, 0x29) : Color.FromArgb(0xA2, 0xA8, 0xB0);
                base.OnRenderItemText(e);
            }
        }
    }

    public sealed class SearchForm : Form
    {
        private const int BoxWidth = 342;
        private const int BoxHeight = 34;
        private const int BoxLeftOffset = 49;
        private const int PopupWidth = 500;
        private const int GWLP_HWNDPARENT = -8;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private readonly TextBox _box;
        private readonly Label _hint;
        private readonly ResultPopup _popup;
        private readonly Timer _posTimer;
        private readonly Timer _debounce;
        private readonly Timer _focusTimer;
        private bool _fullscreenHidden;
        private int _tick;
        private IntPtr _shellHwnd = IntPtr.Zero;

        public SearchForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(46, 48, 52);
            Opacity = 0.78;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Text = "搜索";
            Bounds = new Rectangle(BoxLeftOffset, 1043, BoxWidth, BoxHeight);
            using (GraphicsPath pill = ResultPopup.RoundRect(new Rectangle(0, 0, BoxWidth, BoxHeight), BoxHeight / 2))
            {
                Region = new Region(pill);
            }

            _box = new TextBox();
            _box.BorderStyle = BorderStyle.None;
            _box.BackColor = Color.FromArgb(46, 48, 52);
            _box.ForeColor = Color.FromArgb(0xF5, 0xF6, 0xF8);
            _box.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
            _box.AutoSize = false;
            _box.Multiline = false;
            _box.MaxLength = 200;
            _box.Location = new Point(40, 4);
            _box.Size = new Size(214, 26);
            _box.TabStop = true;
            _box.TextChanged += Box_TextChanged;
            _box.KeyDown += Box_KeyDown;
            _box.Enter += Box_FocusChanged;
            _box.Leave += Box_FocusChanged;
            _box.MouseWheel += Box_MouseWheel;
            Controls.Add(_box);

            _hint = new Label();
            _hint.AutoSize = false;
            _hint.BackColor = Color.FromArgb(46, 48, 52);
            _hint.ForeColor = Color.FromArgb(0xC8, 0xCD, 0xD4);
            _hint.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            _hint.Text = "在此键入进行搜索";
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.Location = new Point(41, 5);
            _hint.Size = new Size(212, 24);
            _hint.TabStop = false;
            _hint.Cursor = Cursors.IBeam;
            _hint.MouseDown += delegate { _box.Focus(); };
            Controls.Add(_hint);
            _hint.BringToFront();

            _popup = new ResultPopup();
            _popup.ItemChosen += Popup_ItemChosen;
            _popup.ItemLocated += Popup_ItemLocated;
            _popup.FocusLost += Popup_FocusLost;
            _popup.MenuClosed += Popup_MenuClosed;

            _posTimer = new Timer();
            _posTimer.Interval = 500;
            _posTimer.Tick += PosTimer_Tick;
            _debounce = new Timer();
            _debounce.Interval = 110;
            _debounce.Tick += Debounce_Tick;
            _focusTimer = new Timer();
            _focusTimer.Interval = 130;
            _focusTimer.Tick += FocusTimer_Tick;

            Deactivate += SearchForm_Deactivate;
            Activated += SearchForm_Activated;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            EnsureEverythingRunning();
            SetupOwner();
            PositionNow();
            _posTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(46, 48, 52));
            bool focused = _box.Focused && IsOursForeground();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle field = new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            using (GraphicsPath path = ResultPopup.RoundRect(field, BoxHeight / 2))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(46, 48, 52)))
            using (Pen border = new Pen(focused ? Color.FromArgb(235, 120, 195, 255) : Color.FromArgb(90, 255, 255, 255), focused ? 1.6f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            using (Pen glass = new Pen(focused ? Color.FromArgb(255, 245, 247, 250) : Color.FromArgb(225, 225, 230, 236), 1.8f))
            {
                glass.StartCap = LineCap.Round;
                glass.EndCap = LineCap.Round;
                g.DrawEllipse(glass, 15, 9, 12, 12);
                g.DrawLine(glass, 25.5f, 19.5f, 29.5f, 23.5f);
            }
            DrawCalendar(g);
            g.SmoothingMode = SmoothingMode.Default;
        }

        private void DrawCalendar(Graphics g)
        {
            int x = 288;
            int y = 4;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Back pages / folded stack on the right.
            Point[] backPage = {
                new Point(x + 24, y + 7), new Point(x + 33, y + 11),
                new Point(x + 33, y + 31), new Point(x + 24, y + 27)
            };
            using (SolidBrush back = new SolidBrush(Color.FromArgb(0xC5, 0xC2, 0xD5)))
            {
                g.FillPolygon(back, backPage);
            }
            using (Pen backEdge = new Pen(Color.FromArgb(0x92, 0x8F, 0xA8), 1f))
            {
                g.DrawPolygon(backEdge, backPage);
                for (int i = 0; i < 4; i++)
                {
                    g.DrawLine(backEdge, x + 26, y + 12 + i * 4, x + 32, y + 14 + i * 4);
                }
            }

            // Front page.
            using (SolidBrush white = new SolidBrush(Color.White))
            using (Pen outline = new Pen(Color.FromArgb(0xAD, 0xAA, 0xC0), 1f))
            using (SolidBrush red = new SolidBrush(Color.FromArgb(0xD6, 0x30, 0x30)))
            using (Pen redLine = new Pen(Color.FromArgb(0xEE, 0x6A, 0x6A), 1f))
            {
                g.FillRectangle(white, x, y + 5, 27, 23);
                g.DrawRectangle(outline, x, y + 5, 26, 22);
                g.FillRectangle(red, x + 1, y + 6, 25, 6);
                g.DrawLine(redLine, x + 2, y + 7, x + 24, y + 7);
            }

            // Binder rings.
            using (SolidBrush ringFill = new SolidBrush(Color.FromArgb(0xD2, 0xD0, 0xDD)))
            using (Pen ringPen = new Pen(Color.FromArgb(0x75, 0x73, 0x8D), 1f))
            using (SolidBrush ringHole = new SolidBrush(Color.FromArgb(0xF0, 0xF0, 0xF5)))
            {
                for (int i = 0; i < 3; i++)
                {
                    float rx = x + 4 + i * 7;
                    g.FillEllipse(ringFill, rx, y + 1, 5, 8);
                    g.DrawEllipse(ringPen, rx, y + 1, 5, 8);
                    g.FillEllipse(ringHole, rx + 1.4f, y + 3, 2.2f, 4f);
                }
            }

            // Date grid.
            using (SolidBrush cell = new SolidBrush(Color.FromArgb(0xBA, 0xB8, 0xC8)))
            {
                for (int row = 0; row < 3; row++)
                {
                    for (int col = 0; col < 4; col++)
                    {
                        g.FillRectangle(cell, x + 4 + col * 5, y + 15 + row * 4, 3, 3);
                    }
                }
            }

            // Orange fireworks on both sides.
            DrawSparkle(g, 267f, 11f, 8f, Color.FromArgb(0xEF, 0x8A, 0x1F));
            DrawSparkle(g, 259f, 20f, 5f, Color.FromArgb(0xF5, 0xA6, 0x23));
            DrawSparkle(g, 274f, 22f, 4f, Color.FromArgb(0xEF, 0x8A, 0x1F));
            DrawSparkle(g, 329f, 11f, 7f, Color.FromArgb(0xEF, 0x8A, 0x1F));
            DrawSparkle(g, 333f, 21f, 4.5f, Color.FromArgb(0xF5, 0xA6, 0x23));
        }

        private static void DrawSparkle(Graphics g, float cx, float cy, float radius, Color color)
        {
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (int i = 0; i < 8; i++)
                {
                    double angle = Math.PI / 4.0 * i;
                    float inner = radius * (i % 2 == 0 ? 0.22f : 0.34f);
                    float outer = radius * (i % 2 == 0 ? 1.0f : 0.72f);
                    float c = (float)Math.Cos(angle);
                    float s = (float)Math.Sin(angle);
                    g.DrawLine(pen, cx + c * inner, cy + s * inner, cx + c * outer, cy + s * outer);
                }
            }
            using (SolidBrush core = new SolidBrush(Color.FromArgb(0xFF, 0xC1, 0x5A)))
            {
                g.FillEllipse(core, cx - 1.2f, cy - 1.2f, 2.4f, 2.4f);
            }
        }

        private void Box_FocusChanged(object sender, EventArgs e)
        {
            UpdateAppearance();
            if (_box.Focused && _box.Text.Trim().Length > 0) ScheduleSearch();
        }

        private void Box_TextChanged(object sender, EventArgs e)
        {
            _hint.Visible = _box.Focused == false && _box.Text.Length == 0;
            if (_box.Text.Trim().Length == 0)
            {
                _debounce.Stop();
                HidePopup();
                return;
            }
            ScheduleSearch();
        }

        private void UpdateAppearance()
        {
            Opacity = (_box.Focused && IsOursForeground()) ? 0.88 : 0.78;
            _hint.Visible = _box.Focused == false && _box.Text.Length == 0;
            Invalidate();
        }

        private void ScheduleSearch()
        {
            _debounce.Stop();
            _debounce.Start();
        }

        private void Debounce_Tick(object sender, EventArgs e)
        {
            _debounce.Stop();
            RunSearch();
        }

        private void Box_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down)
            {
                if (_popup.Visible == false && _box.Text.Trim().Length > 0) RunSearch();
                if (_popup.Visible) _popup.MoveSelection(1);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                if (_popup.Visible) _popup.MoveSelection(-1);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                if (e.Control)
                {
                    if (_popup.Visible == false && _box.Text.Trim().Length > 0)
                    {
                        _debounce.Stop();
                        RunSearch();
                    }
                    if (_popup.Visible) _popup.LocateSelected();
                    e.SuppressKeyPress = true;
                    return;
                }
                if (_popup.Visible == false && _box.Text.Trim().Length > 0)
                {
                    _debounce.Stop();
                    RunSearch();
                }
                if (_popup.Visible) _popup.ActivateSelected();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                HidePopup();
                e.SuppressKeyPress = true;
            }
        }

        private void RunSearch()
        {
            string q = _box.Text.Trim();
            if (q.Length == 0) { HidePopup(); return; }
            TraceLog.Write("RunSearch qLen=" + q.Length + " menu=" + _popup.IsMenuVisible + " popupVisible=" + _popup.Visible + " " + TraceLog.FgInfo());
            List<ResultItem> items = SearchEngine.Search(q);
            if (q != _box.Text.Trim()) return;
            int rows = Math.Min(items.Count, 8);
            if (rows < 1) rows = 1;
            int h = ResultPopup.GetHeight(rows);
            Rectangle tr;
            if (GetTaskbarRect(out tr) == false)
            {
                tr = new Rectangle(0, Screen.PrimaryScreen.Bounds.Height - BoxHeight, Screen.PrimaryScreen.Bounds.Width, BoxHeight);
            }
            int y = tr.Top - h - 8;
            if (y < 0) y = 0;
            _popup.ShowResults(items, new Rectangle(Left, y, PopupWidth, h), q);
            KeepKeyboardFocus();
        }

        // Showing the popup must not take keyboard focus away from the box;
        // otherwise every character typed after the first result is lost.
        private void KeepKeyboardFocus()
        {
            if (Visible == false) return;
            IntPtr fg = NativeMethods.GetForegroundWindow();
            TraceLog.Write("KeepKeyboardFocus fgIsPopup=" + (fg == _popup.Handle) + " " + TraceLog.FgInfo());
            if (fg == _popup.Handle)
            {
                Activate();
                TraceLog.Write("KeepKeyboardFocus Activate done " + TraceLog.FgInfo());
                if (_box.Focused == false) _box.Focus();
            }
        }

        private void Popup_ItemChosen(ResultItem item)
        {
            SearchEngine.Activate(item);
            _box.Text = "";
            HidePopup();
        }

        private void Popup_ItemLocated(ResultItem item)
        {
            _box.Text = "";
            HidePopup();
        }

        // The context menu is a separate window in our process; once it closes,
        // put keyboard focus back into the search box so typing can continue.
        private void Popup_MenuClosed()
        {
            TraceLog.Write("Popup_MenuClosed popupVisible=" + _popup.Visible + " " + TraceLog.FgInfo());
            if (_popup.Visible == false) return;
            try
            {
                BeginInvoke((Action)delegate
                {
                    TraceLog.Write("Popup_MenuClosed BeginInvoke popupVisible=" + _popup.Visible + " " + TraceLog.FgInfo());
                    if (_popup.Visible == false) return;
                    // If the menu was dismissed by clicking another application,
                    // do not steal focus back: the focus timer will hide the popup.
                    if (IsOursForeground() == false)
                    {
                        TraceLog.Write("Popup_MenuClosed other foreground -> no refocus " + TraceLog.FgInfo());
                        return;
                    }
                    Activate();
                    if (_box.Focused == false) _box.Focus();
                    TraceLog.Write("Popup_MenuClosed refocus done " + TraceLog.FgInfo());
                });
            }
            catch { }
        }

        private void Popup_FocusLost()
        {
            TraceLog.Write("Popup_FocusLost startFocusTimer " + TraceLog.FgInfo());
            _focusTimer.Stop();
            _focusTimer.Start();
        }

        private void SearchForm_Deactivate(object sender, EventArgs e)
        {
            TraceLog.Write("SearchForm_Deactivate startFocusTimer " + TraceLog.FgInfo());
            UpdateAppearance();
            _focusTimer.Stop();
            _focusTimer.Start();
        }

        private void SearchForm_Activated(object sender, EventArgs e)
        {
            TraceLog.Write("SearchForm_Activated boxFocused=" + _box.Focused + " textLen=" + _box.Text.Trim().Length + " menu=" + _popup.IsMenuVisible + " " + TraceLog.FgInfo());
            UpdateAppearance();
            if (_box.Focused && _box.Text.Trim().Length > 0) ScheduleSearch();
        }

        private void Box_MouseWheel(object sender, MouseEventArgs e)
        {
            if (_popup.Visible)
            {
                _popup.ScrollBy(e.Delta > 0 ? -1 : 1);
            }
        }

        private void FocusTimer_Tick(object sender, EventArgs e)
        {
            _focusTimer.Stop();
            TraceLog.Write("FocusTimer_Tick popupVisible=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " oursFg=" + IsOursForeground() + " " + TraceLog.FgInfo());
            if (_popup.Visible == false) return;
            // A result's right-click menu is owned by the popup itself and is not
            // a reason to dismiss the search popup.
            if (_popup.IsMenuVisible) return;
            if (IsOursForeground()) return;
            TraceLog.Write("FocusTimer_Tick -> HidePopup");
            HidePopup();
            Invalidate();
        }

        private void HidePopup()
        {
            TraceLog.Write("HidePopup enter popupVisible=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " " + TraceLog.FgInfo());
            TraceLog.WriteStack("HidePopup");
            _focusTimer.Stop();
            _popup.CloseMenu();
            if (_popup.Visible)
            {
                _popup.Hide();
            }
            TraceLog.Write("HidePopup done popupVisible=" + _popup.Visible + " " + TraceLog.FgInfo());
        }

        private bool IsOursForeground()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (fg == Handle || fg == _popup.Handle) return true;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        private void PosTimer_Tick(object sender, EventArgs e)
        {
            _tick++;
            bool tracing = _popup.Visible || _popup.IsMenuVisible || Visible;
            if (tracing) TraceLog.Write("PosTimer start popup=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " mainVisible=" + Visible + " " + TraceLog.FgInfo());
            // While a context menu is open the popup must not be moved,
            // re-activated or hidden by the periodic layout timer. Re-entering
            // the main form here would steal focus from the menu and close it.
            if (_popup.IsMenuVisible)
            {
                if (tracing) TraceLog.Write("PosTimer skip menu open " + TraceLog.FgInfo());
                return;
            }
            if (_tick % 20 == 0) EnsureEverythingRunning();
            IntPtr shell = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (shell == IntPtr.Zero) return;
            if (shell != _shellHwnd)
            {
                SetupOwner();
            }
            NativeMethods.RECT tr;
            if (NativeMethods.GetWindowRect(shell, out tr) == false) return;
            int tw = tr.Right - tr.Left;
            int th = tr.Bottom - tr.Top;
            if (tw < 600 || th > 120)
            {
                if (tracing) TraceLog.Write("PosTimer hide reason=taskbar-size tw=" + tw + " th=" + th);
                if (Visible) { HidePopup(); NativeMethods.ShowWindow(Handle, 0); _fullscreenHidden = true; }
                return;
            }
            bool fs = IsFullscreenAppActive();
            bool off = IsTaskbarOffscreen(tr);
            if (fs || off)
            {
                if (tracing) TraceLog.Write("PosTimer hide reason=" + (fs ? "fullscreen" : "taskbar-offscreen") + " popup=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " " + TraceLog.FgInfo());
                if (Visible) { HidePopup(); NativeMethods.ShowWindow(Handle, 0); _fullscreenHidden = true; }
                return;
            }
            if (_fullscreenHidden || Visible == false)
            {
                NativeMethods.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
                _fullscreenHidden = false;
            }
            PositionNow();
            if (_popup.Visible && _box.Text.Trim().Length > 0)
            {
                int h = _popup.Height;
                int y = tr.Top - h - 8;
                if (y < 0) y = 0;
                NativeMethods.SetWindowPos(_popup.Handle, IntPtr.Zero, Left, y, _popup.Width, h, SWP_NOACTIVATE | SWP_NOZORDER);
            }
            if (tracing) TraceLog.Write("PosTimer before EnsureOnTop popup=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " " + TraceLog.FgInfo());
            EnsureOnTop();
            if (tracing) TraceLog.Write("PosTimer end popup=" + _popup.Visible + " menu=" + _popup.IsMenuVisible + " " + TraceLog.FgInfo());
        }

        // Explorer restarts recreate the taskbar above our window.  A visible
        // window that is covered by the taskbar still looks right but cannot
        // receive the mouse, so nudge ourselves back to the front whenever the
        // point in the middle of the search box does not belong to us.
        private void EnsureOnTop()
        {
            if (Visible == false || IsHandleCreated == false) return;
            if (_popup.IsMenuVisible) return;
            NativeMethods.POINT pt;
            pt.X = Left + BoxWidth / 2;
            pt.Y = Top + BoxHeight / 2;
            IntPtr hit = NativeMethods.WindowFromPoint(pt);
            bool ours = false;
            if (hit != IntPtr.Zero)
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hit, out pid);
                ours = pid == (uint)Process.GetCurrentProcess().Id;
            }
            if (ours == false)
            {
                TraceLog.Write("EnsureOnTop raiseMain hit=" + hit + " " + TraceLog.FgInfo());
                NativeMethods.SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            }
            if (_popup.Visible)
            {
                IntPtr hitPopup = NativeMethods.WindowFromPoint(new NativeMethods.POINT
                {
                    X = _popup.Left + _popup.Width / 2,
                    Y = _popup.Top + _popup.Height / 2
                });
                bool popupOurs = false;
                if (hitPopup != IntPtr.Zero)
                {
                    uint ppid;
                    NativeMethods.GetWindowThreadProcessId(hitPopup, out ppid);
                    popupOurs = ppid == (uint)Process.GetCurrentProcess().Id;
                }
                if (popupOurs == false)
                {
                    TraceLog.Write("EnsureOnTop raisePopup hit=" + hitPopup + " " + TraceLog.FgInfo());
                    NativeMethods.SetWindowPos(_popup.Handle, HWND_TOPMOST, 0, 0, 0, 0,
                        SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
                }
                if (IsOursForeground() && NativeMethods.GetForegroundWindow() == _popup.Handle)
                {
                    TraceLog.Write("EnsureOnTop popupIsForeground -> Activate");
                    Activate();
                    if (_box.Focused == false) _box.Focus();
                }
            }
        }

        private bool IsTaskbarOffscreen(NativeMethods.RECT tr)
        {
            Rectangle s = Screen.PrimaryScreen.Bounds;
            return tr.Top >= s.Bottom - 4;
        }

        private bool IsFullscreenAppActive()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (fg == Handle || fg == _popup.Handle) return false;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id) return false;
            StringBuilder cls = new StringBuilder(128);
            NativeMethods.GetClassName(fg, cls, cls.Capacity);
            string c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;
            NativeMethods.RECT r;
            if (NativeMethods.GetWindowRect(fg, out r) == false) return false;
            Rectangle s = Screen.PrimaryScreen.Bounds;
            return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
        }

        private void PositionNow()
        {
            IntPtr shell = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (shell == IntPtr.Zero) return;
            NativeMethods.RECT tr;
            if (NativeMethods.GetWindowRect(shell, out tr) == false) return;
            int x = tr.Left + BoxLeftOffset;
            int y = tr.Top + (tr.Bottom - tr.Top - BoxHeight) / 2;
            if (Left != x || Top != y) Bounds = new Rectangle(x, y, BoxWidth, BoxHeight);
        }

        private bool GetTaskbarRect(out Rectangle rect)
        {
            rect = Rectangle.Empty;
            IntPtr shell = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (shell == IntPtr.Zero) return false;
            NativeMethods.RECT tr;
            if (NativeMethods.GetWindowRect(shell, out tr) == false) return false;
            rect = new Rectangle(tr.Left, tr.Top, tr.Right - tr.Left, tr.Bottom - tr.Top);
            return true;
        }

        private void SetupOwner()
        {
            if (IsHandleCreated == false) return;
            IntPtr shell = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (shell != IntPtr.Zero)
            {
                _shellHwnd = shell;
                NativeMethods.SetWindowLongPtr(Handle, GWLP_HWNDPARENT, shell);
            }
        }

        public static void EnsureEverythingRunning()
        {
            try
            {
                string exe = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "everything.exe");
                if (File.Exists(exe) == false)
                {
                    exe = @"D:\Tools\Everything\everything.exe";
                }
                Process[] procs = Process.GetProcessesByName("everything");
                int mySession = Process.GetCurrentProcess().SessionId;
                bool hasClient = false;
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (procs[i].SessionId == mySession) { hasClient = true; break; }
                    }
                    catch { }
                }
                if (hasClient == false && File.Exists(exe))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = exe;
                    psi.Arguments = "-startup";
                    psi.WorkingDirectory = Path.GetDirectoryName(exe);
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _posTimer.Stop();
            _debounce.Stop();
            _focusTimer.Stop();
            if (_popup.Visible) _popup.Hide();
            base.OnFormClosed(e);
        }
    }
}
