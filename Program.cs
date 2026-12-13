using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PdfVert
{
    internal static class Theme
    {
        public static readonly Color Canvas = Color.FromArgb(245, 245, 245);
        public static readonly Color Card = Color.FromArgb(255, 255, 255);
        public static readonly Color Line = Color.FromArgb(210, 210, 210);
        public static readonly Color Ink = Color.FromArgb(20, 20, 20);
        public static readonly Color SubInk = Color.FromArgb(95, 95, 95);
        public static readonly Color Hover = Color.FromArgb(236, 236, 236);
        public static readonly Color Green = Color.FromArgb(22, 163, 74);

        public static readonly Font HeadingFont = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        public static readonly Font LabelBold = new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font BodyFont = new Font("Segoe UI", 9f, FontStyle.Regular);
        public static readonly Font SmallFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        public static readonly Font MenuFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font MonoFont = new Font("Consolas", 9.5f, FontStyle.Regular);
        public static readonly Font MonoBold = new Font("Consolas", 9.5f, FontStyle.Bold);
    }

    internal static class Program
    {
        public const string AppHeading = "PDF Vert (Modified v8.2.1)";
        public const string CompanyName = "Progue V";
        public const string ToolVersion = "v8.1";
        public const string BuildId = "PV-821-49A7C01E";
        public const string SignatureHash = "9F4A2C7E1B80D365A1E4C92B7";
        public const int DurationSeconds = 20;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        [STAThread]
        private static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        public static bool IsWindowsDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme") ?? key.GetValue("AppsUseLightTheme");
                        if (val is int i) return i == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static Icon CreateAdaptiveAppIcon()
        {
            bool dark = IsWindowsDarkMode();
            Color fg = dark ? Color.White : Color.Black;
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                using (var font = new Font("Segoe UI Symbol", 21f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(fg))
                using (var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString("\U0001F427", font, brush, new RectangleF(0, 0, 32, 32), sf);
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        public static void ShowAboutDialog(IWin32Window owner)
        {
            string info =
                AppHeading + "\n\n" +
                "Company: " + CompanyName + "\n" +
                "Version: " + ToolVersion + "\n" +
                "Build ID: " + BuildId + "\n" +
                "Signature: " + SignatureHash;
            MessageBox.Show(owner, info, "About", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static string ComputeMixed25Hash(byte[] data, string name, string module, string customCode)
        {
            using (var sha = SHA256.Create())
            {
                byte[] meta = Encoding.UTF8.GetBytes($"|{name}|{module}|{customCode}|{SignatureHash}");
                byte[] combined = new byte[data.Length + meta.Length];
                Buffer.BlockCopy(data, 0, combined, 0, data.Length);
                Buffer.BlockCopy(meta, 0, combined, data.Length, meta.Length);
                byte[] digest = sha.ComputeHash(combined);

                const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
                const string lower = "abcdefghijkmnopqrstuvwxyz";
                const string digit = "0123456789";
                const string all = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789";

                char[] raw = new char[21];
                for (int i = 0; i < 21; i++)
                {
                    int b = digest[i % digest.Length];
                    raw[i] = (i % 4) switch
                    {
                        0 => upper[b % upper.Length],
                        1 => lower[b % lower.Length],
                        2 => digit[b % digit.Length],
                        _ => all[b % all.Length]
                    };
                }

                string s = new string(raw);
                return $"{s.Substring(0, 4)}-{s.Substring(4, 4)}-{s.Substring(8, 4)}-{s.Substring(12, 4)}-{s.Substring(16, 5)}";
            }
        }

        public static string FormatSize(long len)
        {
            if (len < 1024) return $"{len} B";
            if (len < 1024 * 1024) return $"{len / 1024.0:F2} KB ({len:N0} bytes)";
            return $"{len / (1024.0 * 1024.0):F2} MB ({len:N0} bytes)";
        }

        public static string ReadPdfHeader(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 5) return "Unknown";
            if (bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F' && bytes[4] == '-')
            {
                int len = Math.Min(bytes.Length, 16);
                int end = 0;
                while (end < len && bytes[end] != '\r' && bytes[end] != '\n') end++;
                return Encoding.ASCII.GetString(bytes, 0, end);
            }
            return "Non-standard header";
        }

        public static byte[] BuildOutputPdf(byte[] original, string module, string customCode, string hash25)
        {
            var sb = new StringBuilder();
            sb.Append('\n');
            sb.Append("% PDFVert-Module: ").Append(module).Append('\n');
            sb.Append("% PDFVert-Build: ").Append(BuildId).Append('\n');
            sb.Append("% PDFVert-Hash: ").Append(hash25).Append('\n');
            if (!string.IsNullOrWhiteSpace(customCode))
            {
                foreach (string line in customCode.Replace("\r\n", "\n").Split('\n'))
                {
                    sb.Append("% ").Append(line).Append('\n');
                }
            }
            byte[] footer = Encoding.UTF8.GetBytes(sb.ToString());
            byte[] result = new byte[original.Length + footer.Length];
            Buffer.BlockCopy(original, 0, result, 0, original.Length);
            Buffer.BlockCopy(footer, 0, result, original.Length, footer.Length);
            return result;
        }

        public static string ComputeCrc32Hex(byte[] data)
        {
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                }
            }
            return (~crc).ToString("X8");
        }
    }

    internal sealed class ClassicMenuStrip : MenuStrip
    {
        public ClassicMenuStrip()
        {
            BackColor = SystemColors.Control;
            ForeColor = Theme.Ink;
            Font = Theme.MenuFont;
            Padding = new Padding(4, 2, 0, 2);
            RenderMode = ToolStripRenderMode.System;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Line, 1f))
            {
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
        }
    }

    internal sealed class CleanEntry : Panel
    {
        public TextBox Inner { get; }

        public override string Text
        {
            get => Inner.Text;
            set => Inner.Text = value;
        }

        public bool ReadOnly
        {
            get => Inner.ReadOnly;
            set
            {
                Inner.ReadOnly = value;
                Inner.BackColor = Theme.Card;
            }
        }

        public CleanEntry(bool mono = false)
        {
            Height = 30;
            BackColor = Theme.Card;
            Padding = new Padding(8, 6, 8, 5);
            Inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = Theme.Card,
                ForeColor = Theme.Ink,
                Font = mono ? Theme.MonoBold : Theme.BodyFont
            };
            Controls.Add(Inner);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Line, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    internal class OutlineButton : Button
    {
        private bool _hovered;

        public OutlineButton(string text)
        {
            Text = text;
            Height = 30;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            Font = Theme.LabelBold;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_hovered ? Theme.Hover : Theme.Card);
            using (var pen = new Pen(_hovered ? Theme.Ink : Theme.Line, 1f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height),
                Enabled ? Theme.Ink : Theme.SubInk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ChevronOutlineButton : Control
    {
        private bool _hovered;

        public ChevronOutlineButton(string text)
        {
            Text = text;
            Height = 30;
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            Font = Theme.LabelBold;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_hovered ? Theme.Hover : Theme.Card);

            using (var pen = new Pen(_hovered ? Theme.Ink : Theme.Line, 1f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            var textRect = new Rectangle(9, 0, Math.Max(10, Width - 28), Height);
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                textRect,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Thin anti-aliased vector chevron down-arrow
            float cx = Width - 14f;
            float cy = Height / 2f;
            using (var chevronPen = new Pen(Theme.Ink, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(chevronPen, cx - 4f, cy - 2f, cx, cy + 2.5f);
                g.DrawLine(chevronPen, cx, cy + 2.5f, cx + 4f, cy - 2f);
            }
        }
    }

    internal sealed class SlimGreenProgress : Control
    {
        private int _value;
        private int _maximum = Program.DurationSeconds;

        public int Maximum
        {
            get => _maximum;
            set { _maximum = Math.Max(1, value); Invalidate(); }
        }

        public int Value
        {
            get => _value;
            set { _value = Math.Clamp(value, 0, _maximum); Invalidate(); }
        }

        public SlimGreenProgress()
        {
            Height = 20;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Card);
            using (var pen = new Pen(Theme.Line, 1f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            float ratio = (float)_value / _maximum;
            int fillW = (int)Math.Round((Width - 2) * ratio);
            if (fillW > 0)
            {
                using (var brush = new SolidBrush(Theme.Green))
                {
                    g.FillRectangle(brush, 1, 1, fillW, Height - 2);
                }
            }
        }
    }

    internal sealed class CompletedBadge : Control
    {
        public CompletedBadge()
        {
            Height = 24;
            DoubleBuffered = true;
            BackColor = Theme.Canvas;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Canvas);

            int d = 18;
            int cy = (Height - d) / 2;
            using (var brush = new SolidBrush(Theme.Green))
            {
                g.FillEllipse(brush, 1, cy, d, d);
            }

            using (var tickPen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float cx = 1 + d / 2f;
                float midY = cy + d / 2f;
                g.DrawLine(tickPen, cx - 4f, midY + 0.3f, cx - 1f, midY + 3.4f);
                g.DrawLine(tickPen, cx - 1f, midY + 3.4f, cx + 4.4f, midY - 3.2f);
            }

            var textRect = new Rectangle(d + 8, 0, Width - d - 8, Height);
            TextRenderer.DrawText(
                g,
                "Completed",
                Theme.LabelBold,
                textRect,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class UnicodePdfView : Control
    {
        private string _caption = "Upload a PDF file to begin";

        public string Caption
        {
            get => _caption;
            set { _caption = value; Invalidate(); }
        }

        public UnicodePdfView()
        {
            DoubleBuffered = true;
            BackColor = Theme.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Theme.Card);

            int iconTop = Math.Max(40, (Height - 140) / 2);
            using (var iconFont = new Font("Segoe UI Emoji", 64f, FontStyle.Regular))
            using (var brush = new SolidBrush(Theme.Ink))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("\U0001F4C4", iconFont, brush, new RectangleF(0, iconTop, Width, 96), sf);
            }

            TextRenderer.DrawText(
                g,
                _caption,
                Theme.BodyFont,
                new Rectangle(16, iconTop + 102, Width - 32, 30),
                Theme.SubInk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class CustomModuleForm : Form
    {
        private readonly CleanEntry _nameEntry;
        private readonly TextBox _codeBox;

        public string ModuleName { get; private set; }
        public string ModuleCode { get; private set; }

        public CustomModuleForm()
        {
            Text = "Custom + Module";
            Size = new Size(440, 410);
            MinimumSize = Size;
            MaximumSize = Size;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Canvas;
            Icon = Program.CreateAdaptiveAppIcon();

            var heading = new Label
            {
                Text = "Custom Module",
                Font = Theme.HeadingFont,
                ForeColor = Theme.Ink,
                Location = new Point(14, 12),
                AutoSize = true
            };

            var nameLbl = new Label
            {
                Text = "Name",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(14, 52),
                Size = new Size(52, 24)
            };

            _nameEntry = new CleanEntry
            {
                Location = new Point(70, 46),
                Size = new Size(340, 30)
            };

            var codeLbl = new Label
            {
                Text = "Code",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(14, 86),
                AutoSize = true
            };

            var codeWrap = new Panel
            {
                Location = new Point(14, 108),
                Size = new Size(396, 206),
                BackColor = Theme.Card,
                Padding = new Padding(6)
            };
            codeWrap.Paint += (s, e) =>
            {
                using var p = new Pen(Theme.Line, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, codeWrap.Width - 1, codeWrap.Height - 1);
            };

            _codeBox = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = Theme.Card,
                ForeColor = Theme.Ink,
                Font = Theme.MonoFont,
                AcceptsReturn = true,
                AcceptsTab = true
            };
            codeWrap.Controls.Add(_codeBox);

            var saveBtn = new OutlineButton("Save & Attach")
            {
                Location = new Point(14, 326),
                Size = new Size(124, 30)
            };
            saveBtn.Click += (s, e) =>
            {
                string n = _nameEntry.Text.Trim();
                if (string.IsNullOrEmpty(n))
                {
                    MessageBox.Show(this, "Please enter a module name.", "Custom +", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ModuleName = n;
                ModuleCode = _codeBox.Text;
                DialogResult = DialogResult.OK;
                Close();
            };

            var cancelBtn = new OutlineButton("Cancel")
            {
                Location = new Point(146, 326),
                Size = new Size(92, 30)
            };
            cancelBtn.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { heading, nameLbl, _nameEntry, codeLbl, codeWrap, saveBtn, cancelBtn });
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly CleanEntry _nameEntry;
        private readonly CleanEntry _pdfEntry;
        private readonly ChevronOutlineButton _moduleButton;
        private readonly ContextMenuStrip _moduleMenu;
        private readonly OutlineButton _startButton;
        private readonly OutlineButton _cancelButton;

        private readonly Panel _statusSlot;
        private readonly Panel _progressRow;
        private readonly SlimGreenProgress _progressBar;
        private readonly Label _percentLabel;
        private readonly CompletedBadge _completedBadge;

        private readonly Panel _centerCard;
        private readonly UnicodePdfView _pdfView;
        private readonly Panel _completedView;
        private readonly Panel _detailsPanel;
        private readonly CleanEntry _hashEntry;

        private readonly Timer _timer;
        private int _ticks;
        private bool _isRunning;
        private bool _isCompleted;

        private readonly List<string> _builtInModules = new List<string>
        {
            "Hertex", "Quasar", "Nerdales", "Minicod", "Gv Tool"
        };
        private readonly Dictionary<string, string> _customModules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private string _selectedModule = "Hertex";
        private string _pdfFileName = string.Empty;
        private byte[] _pdfBytes = Array.Empty<byte>();
        private byte[] _outputPdfBytes = Array.Empty<byte>();
        private string _hash25 = string.Empty;
        private AnalyzerForm _analyzer;

        public MainForm()
        {
            Text = Program.AppHeading;
            Size = new Size(440, 720);
            MinimumSize = Size;
            MaximumSize = Size;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Canvas;
            Icon = Program.CreateAdaptiveAppIcon();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            // Classic grey bold Windows menu bar
            var menu = new ClassicMenuStrip();
            var fileMenu = new ToolStripMenuItem("File");
            fileMenu.DropDownItems.Add("Upload PDF", null, (s, e) => UploadPdf());
            fileMenu.DropDownItems.Add("Save Output PDF", null, (s, e) => SaveOutputPdf());
            fileMenu.DropDownItems.Add("Export Summary", null, (s, e) => ExportSummary());
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add("Exit", null, (s, e) => Close());

            var editMenu = new ToolStripMenuItem("Edit");
            editMenu.DropDownItems.Add("Copy 25-Digit Hash", null, (s, e) => CopyHash());
            editMenu.DropDownItems.Add("Copy Details", null, (s, e) => CopyDetails());
            editMenu.DropDownItems.Add("Custom + Module", null, (s, e) => OpenCustomModuleDialog());
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            editMenu.DropDownItems.Add("Clear", null, (s, e) => ClearAll());

            var analyzeItem = new ToolStripMenuItem("Analyze", null, (s, e) => OpenAnalyzer());

            var toolsMenu = new ToolStripMenuItem("Tools");
            toolsMenu.DropDownItems.Add("Verify PDF Header", null, (s, e) => VerifyHeader());
            toolsMenu.DropDownItems.Add("Recalculate Hash", null, (s, e) =>
            {
                if (_pdfBytes.Length > 0) CompleteProcessing();
            });

            var aboutItem = new ToolStripMenuItem("About", null, (s, e) => Program.ShowAboutDialog(this));

            menu.Items.AddRange(new ToolStripItem[] { fileMenu, editMenu, analyzeItem, toolsMenu, aboutItem });
            MainMenuStrip = menu;
            Controls.Add(menu);

            // Bold heading (no icon)
            var headingLabel = new Label
            {
                Text = Program.AppHeading,
                Font = Theme.HeadingFont,
                ForeColor = Theme.Ink,
                Location = new Point(12, 34),
                Size = new Size(400, 24)
            };
            Controls.Add(headingLabel);

            // Input Card — explicit coordinates so Hertex, Start, Cancel are always 100% visible
            var inputCard = new Panel
            {
                Location = new Point(12, 64),
                Size = new Size(400, 132),
                BackColor = Theme.Card
            };
            inputCard.Paint += DrawCardBorder;

            // Row 1: Name
            var nameLbl = new Label
            {
                Text = "Name",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(10, 17),
                Size = new Size(58, 20)
            };
            _nameEntry = new CleanEntry { Location = new Point(72, 12), Size = new Size(316, 30) };

            // Row 2: PDF File + Upload PDF
            var pdfLbl = new Label
            {
                Text = "PDF File",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(10, 55),
                Size = new Size(58, 20)
            };
            _pdfEntry = new CleanEntry { Location = new Point(72, 50), Size = new Size(216, 30), ReadOnly = true };
            var uploadBtn = new OutlineButton("Upload PDF") { Location = new Point(294, 50), Size = new Size(94, 30) };
            uploadBtn.Click += (s, e) => UploadPdf();

            // Row 3: Module (Hertex dropdown) + Start + Cancel
            var modLbl = new Label
            {
                Text = "Module",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(10, 93),
                Size = new Size(58, 20)
            };
            _moduleButton = new ChevronOutlineButton(_selectedModule) { Location = new Point(72, 88), Size = new Size(166, 30) };
            _moduleMenu = new ContextMenuStrip { Font = Theme.LabelBold };
            RebuildModuleMenu();
            _moduleButton.Click += (s, e) => _moduleMenu.Show(_moduleButton, new Point(0, _moduleButton.Height));

            _startButton = new OutlineButton("Start") { Location = new Point(244, 88), Size = new Size(69, 30) };
            _startButton.Click += (s, e) => StartProcessing();

            _cancelButton = new OutlineButton("Cancel") { Location = new Point(319, 88), Size = new Size(69, 30) };
            _cancelButton.Click += (s, e) => CancelProcessing();

            inputCard.Controls.AddRange(new Control[]
            {
                nameLbl, _nameEntry,
                pdfLbl, _pdfEntry, uploadBtn,
                modLbl, _moduleButton, _startButton, _cancelButton
            });
            Controls.Add(inputCard);

            // Status slot (hidden before uploading)
            _statusSlot = new Panel
            {
                Location = new Point(12, 204),
                Size = new Size(400, 24),
                BackColor = Theme.Canvas,
                Visible = false
            };

            _progressRow = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Canvas
            };

            _progressBar = new SlimGreenProgress
            {
                Location = new Point(0, 2),
                Size = new Size(346, 20),
                Maximum = Program.DurationSeconds,
                Value = 0
            };

            _percentLabel = new Label
            {
                Text = "0%",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Theme.Ink,
                BackColor = Theme.Canvas,
                AutoSize = false,
                Location = new Point(352, 2),
                Size = new Size(48, 20),
                TextAlign = ContentAlignment.MiddleRight
            };
            _progressRow.Controls.Add(_progressBar);
            _progressRow.Controls.Add(_percentLabel);

            _completedBadge = new CompletedBadge
            {
                Dock = DockStyle.Fill,
                Visible = false
            };

            _statusSlot.Controls.Add(_progressRow);
            _statusSlot.Controls.Add(_completedBadge);
            Controls.Add(_statusSlot);

            // Center Card
            _centerCard = new Panel
            {
                Location = new Point(12, 236),
                Size = new Size(400, 432),
                BackColor = Theme.Card
            };
            _centerCard.Paint += DrawCardBorder;

            _pdfView = new UnicodePdfView { Dock = DockStyle.Fill };

            _completedView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Card,
                Visible = false
            };

            var leftIcon = new Label
            {
                Text = "\U0001F4C4",
                Font = new Font("Segoe UI Emoji", 46f, FontStyle.Regular),
                ForeColor = Theme.Ink,
                BackColor = Theme.Card,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(8, 34),
                Size = new Size(84, 96)
            };

            _detailsPanel = new Panel
            {
                Location = new Point(98, 12),
                Size = new Size(290, 214),
                BackColor = Theme.Card
            };

            var divider = new Panel
            {
                Location = new Point(12, 234),
                Size = new Size(376, 1),
                BackColor = Theme.Line
            };

            var hashTitle = new Label
            {
                Text = "25-Digit Hash",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(12, 246),
                Size = new Size(376, 20)
            };

            _hashEntry = new CleanEntry(mono: true)
            {
                Location = new Point(12, 270),
                Size = new Size(376, 30),
                ReadOnly = true
            };

            var hashWarning = new Label
            {
                Text = "Save the Hash, you may can't save it later",
                Font = Theme.SmallFont,
                ForeColor = Theme.SubInk,
                Location = new Point(12, 306),
                Size = new Size(376, 20)
            };

            var copyHashBtn = new OutlineButton("Copy Hash")
            {
                Location = new Point(12, 336),
                Size = new Size(112, 30)
            };
            copyHashBtn.Click += (s, e) => CopyHash();

            var savePdfBtn = new OutlineButton("Save PDF")
            {
                Location = new Point(132, 336),
                Size = new Size(112, 30)
            };
            savePdfBtn.Click += (s, e) => SaveOutputPdf();

            _completedView.Controls.AddRange(new Control[]
            {
                leftIcon, _detailsPanel, divider, hashTitle, _hashEntry, hashWarning, copyHashBtn, savePdfBtn
            });

            _centerCard.Controls.Add(_pdfView);
            _centerCard.Controls.Add(_completedView);
            Controls.Add(_centerCard);

            _timer = new Timer { Interval = 1000 };
            _timer.Tick += OnTimerTick;
        }

        private static void DrawCardBorder(object sender, PaintEventArgs e)
        {
            if (sender is Control c)
            {
                using var pen = new Pen(Theme.Line, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                Icon?.Dispose();
                Icon = Program.CreateAdaptiveAppIcon();
                _analyzer?.RefreshAdaptiveIcon();
            }));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _timer.Stop();
            base.OnFormClosed(e);
        }

        private void RebuildModuleMenu()
        {
            _moduleMenu.Items.Clear();
            foreach (string m in _builtInModules)
            {
                string mod = m;
                _moduleMenu.Items.Add(mod, null, (s, e) => SelectModule(mod));
            }
            foreach (string m in _customModules.Keys)
            {
                string mod = m;
                _moduleMenu.Items.Add(mod, null, (s, e) => SelectModule(mod));
            }
            _moduleMenu.Items.Add(new ToolStripSeparator());
            _moduleMenu.Items.Add("Custom +", null, (s, e) => OpenCustomModuleDialog());
        }

        private void SelectModule(string mod)
        {
            _selectedModule = mod;
            _moduleButton.Text = mod;
            _moduleButton.Invalidate();
            RefreshAnalyzer();
        }

        private void OpenCustomModuleDialog()
        {
            using var dlg = new CustomModuleForm();
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _customModules[dlg.ModuleName] = dlg.ModuleCode;
                RebuildModuleMenu();
                SelectModule(dlg.ModuleName);
                if (_isCompleted && _pdfBytes.Length > 0)
                {
                    CompleteProcessing();
                }
            }
        }

        private string CurrentCustomCode()
        {
            return _customModules.TryGetValue(_selectedModule, out string code) ? code : string.Empty;
        }

        private void UploadPdf()
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                Title = "Select PDF File"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            _pdfBytes = File.ReadAllBytes(ofd.FileName);
            _pdfFileName = Path.GetFileName(ofd.FileName);
            _pdfEntry.Text = _pdfFileName;
            _outputPdfBytes = Array.Empty<byte>();
            _hash25 = string.Empty;
            _isRunning = false;
            _isCompleted = false;
            _timer.Stop();
            _ticks = 0;

            _progressBar.Value = 0;
            _percentLabel.Text = "0%";
            _completedBadge.Visible = false;
            _progressRow.Visible = true;
            _statusSlot.Visible = true;

            _completedView.Visible = false;
            _pdfView.Caption = "PDF loaded. Click Start to process.";
            _pdfView.Visible = true;

            RefreshAnalyzer();
        }

        private void StartProcessing()
        {
            if (_pdfBytes.Length == 0)
            {
                MessageBox.Show(this, "Please upload a PDF file first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_isRunning) return;

            _isRunning = true;
            _isCompleted = false;
            _ticks = 0;
            _progressBar.Value = 0;
            _percentLabel.Text = "0%";
            _completedBadge.Visible = false;
            _progressRow.Visible = true;
            _statusSlot.Visible = true;

            _completedView.Visible = false;
            _pdfView.Caption = "Processing PDF...";
            _pdfView.Visible = true;

            _timer.Start();
        }

        private void CancelProcessing()
        {
            if (!_isRunning) return;
            _timer.Stop();
            _isRunning = false;
            _ticks = 0;
            _progressBar.Value = 0;
            _percentLabel.Text = "0%";
            _pdfView.Caption = "Processing cancelled.";
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            _ticks++;
            _progressBar.Value = Math.Min(_ticks, Program.DurationSeconds);
            int pct = (int)Math.Round(100.0 * _progressBar.Value / Program.DurationSeconds);
            _percentLabel.Text = pct + "%";

            if (_ticks >= Program.DurationSeconds)
            {
                _timer.Stop();
                _isRunning = false;
                CompleteProcessing();
            }
        }

        private void CompleteProcessing()
        {
            string displayName = string.IsNullOrWhiteSpace(_nameEntry.Text) ? "Untitled" : _nameEntry.Text.Trim();
            string code = CurrentCustomCode();
            _hash25 = Program.ComputeMixed25Hash(_pdfBytes, displayName, _selectedModule, code);
            _outputPdfBytes = Program.BuildOutputPdf(_pdfBytes, _selectedModule, code, _hash25);
            _isCompleted = true;

            _progressRow.Visible = false;
            _completedBadge.Visible = true;
            _statusSlot.Visible = true;

            PopulateDetails(displayName, code);
            _hashEntry.Text = _hash25;

            _pdfView.Visible = false;
            _completedView.Visible = true;

            RefreshAnalyzer();
        }

        private void PopulateDetails(string displayName, string code)
        {
            _detailsPanel.Controls.Clear();
            var rows = new List<(string Key, string Val)>
            {
                ("Name", displayName),
                ("File", _pdfFileName),
                ("Size", Program.FormatSize(_pdfBytes.Length)),
                ("Header", Program.ReadPdfHeader(_pdfBytes)),
                ("Module", _selectedModule)
            };
            if (!string.IsNullOrEmpty(code))
            {
                rows.Add(("Code", $"{Encoding.UTF8.GetByteCount(code)} bytes"));
            }
            rows.Add(("ID", Program.BuildId));
            rows.Add(("Company", Program.CompanyName));
            rows.Add(("Version", Program.ToolVersion));

            int y = 0;
            foreach (var row in rows)
            {
                var kLbl = new Label
                {
                    Text = row.Key,
                    Font = Theme.LabelBold,
                    ForeColor = Theme.Ink,
                    Location = new Point(0, y),
                    Size = new Size(62, 20),
                    AutoEllipsis = true
                };
                var vLbl = new Label
                {
                    Text = row.Val,
                    Font = Theme.SmallFont,
                    ForeColor = Theme.Ink,
                    Location = new Point(66, y),
                    Size = new Size(222, 20),
                    AutoEllipsis = true
                };
                _detailsPanel.Controls.Add(kLbl);
                _detailsPanel.Controls.Add(vLbl);
                y += 22;
            }
        }

        private void CopyHash()
        {
            if (!string.IsNullOrEmpty(_hash25))
            {
                Clipboard.SetText(_hash25);
            }
        }

        private string BuildSummaryText()
        {
            string displayName = string.IsNullOrWhiteSpace(_nameEntry.Text) ? "-" : _nameEntry.Text.Trim();
            string code = CurrentCustomCode();
            var sb = new StringBuilder();
            sb.AppendLine(Program.AppHeading);
            sb.AppendLine("Name: " + displayName);
            sb.AppendLine("File: " + (string.IsNullOrEmpty(_pdfFileName) ? "-" : _pdfFileName));
            sb.AppendLine("Size: " + Program.FormatSize(_pdfBytes.Length));
            sb.AppendLine("Header: " + Program.ReadPdfHeader(_pdfBytes));
            sb.AppendLine("Module: " + _selectedModule);
            if (!string.IsNullOrEmpty(code)) sb.AppendLine($"Code: {Encoding.UTF8.GetByteCount(code)} bytes");
            sb.AppendLine("ID: " + Program.BuildId);
            sb.AppendLine("Company: " + Program.CompanyName);
            sb.AppendLine("Version: " + Program.ToolVersion);
            sb.AppendLine("25-Digit Hash: " + _hash25);
            return sb.ToString();
        }

        private void CopyDetails() => Clipboard.SetText(BuildSummaryText());

        private void ExportSummary()
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "Text Files (*.txt)|*.txt",
                FileName = "pdf_vert_summary.txt"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, BuildSummaryText());
            }
        }

        private void SaveOutputPdf()
        {
            byte[] data = _outputPdfBytes.Length > 0 ? _outputPdfBytes : _pdfBytes;
            if (data.Length == 0)
            {
                MessageBox.Show(this, "No PDF available to save.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = string.IsNullOrEmpty(_pdfFileName) ? "output_vert.pdf" : "vert_" + _pdfFileName
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllBytes(sfd.FileName, data);
            }
        }

        private void VerifyHeader()
        {
            string msg = _pdfBytes.Length == 0
                ? "No PDF loaded."
                : "PDF Header: " + Program.ReadPdfHeader(_pdfBytes);
            MessageBox.Show(this, msg, "Verify PDF Header", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ClearAll()
        {
            _timer.Stop();
            _isRunning = false;
            _isCompleted = false;
            _ticks = 0;
            _nameEntry.Text = string.Empty;
            _pdfEntry.Text = string.Empty;
            _pdfFileName = string.Empty;
            _pdfBytes = Array.Empty<byte>();
            _outputPdfBytes = Array.Empty<byte>();
            _hash25 = string.Empty;
            _statusSlot.Visible = false;
            _completedView.Visible = false;
            _pdfView.Caption = "Upload a PDF file to begin";
            _pdfView.Visible = true;
            RefreshAnalyzer();
        }

        private void OpenAnalyzer()
        {
            if (_analyzer == null || _analyzer.IsDisposed)
            {
                _analyzer = new AnalyzerForm();
                _analyzer.Show(this);
            }
            else
            {
                _analyzer.BringToFront();
            }
            RefreshAnalyzer();
        }

        private void RefreshAnalyzer()
        {
            if (_analyzer == null || _analyzer.IsDisposed) return;
            byte[] src = _outputPdfBytes.Length > 0 ? _outputPdfBytes : _pdfBytes;
            _analyzer.LoadData(src, _selectedModule, CurrentCustomCode());
        }
    }

    internal sealed class AnalyzerForm : Form
    {
        private sealed class FrameRecord
        {
            public int No;
            public string Source;
            public string Destination;
            public string Protocol;
            public int Length;
            public string Sha256Prefix;
            public string Info;
            public string Sha256Full;
            public string Sha1Full;
            public string Md5Full;
            public string Crc32;
            public byte[] Payload;
        }

        private readonly CleanEntry _searchEntry;
        private readonly ComboBox _protoCombo;
        private readonly DataGridView _grid;
        private readonly TreeView _tree;
        private readonly RichTextBox _hexBox;

        private readonly List<FrameRecord> _allFrames = new List<FrameRecord>();
        private readonly List<FrameRecord> _filteredFrames = new List<FrameRecord>();
        private bool _paused;
        private bool _autoScroll = true;

        public AnalyzerForm()
        {
            Text = "PDF Vert Analyzer";
            Size = new Size(1040, 660);
            MinimumSize = new Size(820, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Canvas;
            Icon = Program.CreateAdaptiveAppIcon();

            // Classic grey bold menu bar: File, Settings, Action, About (no Window)
            var menu = new ClassicMenuStrip();

            var fileMenu = new ToolStripMenuItem("File");
            fileMenu.DropDownItems.Add("Export Capture", null, (s, e) => ExportCapture());
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add("Close", null, (s, e) => Close());

            var settingsMenu = new ToolStripMenuItem("Settings");
            var autoScrollItem = new ToolStripMenuItem("Auto-Scroll") { Checked = true, CheckOnClick = true };
            autoScrollItem.CheckedChanged += (s, e) => _autoScroll = autoScrollItem.Checked;
            var topMostItem = new ToolStripMenuItem("Always on Top") { Checked = false, CheckOnClick = true };
            topMostItem.CheckedChanged += (s, e) => TopMost = topMostItem.Checked;
            settingsMenu.DropDownItems.AddRange(new ToolStripItem[] { autoScrollItem, topMostItem });

            var actionMenu = new ToolStripMenuItem("Action");
            actionMenu.DropDownItems.Add("Pause", null, (s, e) => _paused = true);
            actionMenu.DropDownItems.Add("Resume", null, (s, e) => _paused = false);
            actionMenu.DropDownItems.Add("Clear", null, (s, e) =>
            {
                _allFrames.Clear();
                ApplyFilter();
            });
            actionMenu.DropDownItems.Add(new ToolStripSeparator());
            actionMenu.DropDownItems.Add("Copy Hex", null, (s, e) =>
            {
                if (!string.IsNullOrEmpty(_hexBox.Text)) Clipboard.SetText(_hexBox.Text);
            });
            actionMenu.DropDownItems.Add("Copy Hash", null, (s, e) =>
            {
                var f = SelectedFrame();
                if (f != null) Clipboard.SetText(f.Sha256Full);
            });
            actionMenu.DropDownItems.Add("Export", null, (s, e) => ExportCapture());

            var aboutItem = new ToolStripMenuItem("About", null, (s, e) => Program.ShowAboutDialog(this));

            menu.Items.AddRange(new ToolStripItem[] { fileMenu, settingsMenu, actionMenu, aboutItem });
            MainMenuStrip = menu;

            // Toolbar: Search + Protocol filter
            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Theme.Canvas,
                Padding = new Padding(10, 7, 10, 7)
            };

            var searchLbl = new Label
            {
                Text = "Search",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(10, 12),
                AutoSize = true
            };

            _searchEntry = new CleanEntry
            {
                Location = new Point(62, 7),
                Size = new Size(280, 30)
            };
            _searchEntry.Inner.TextChanged += (s, e) => ApplyFilter();

            var protoLbl = new Label
            {
                Text = "Protocol",
                Font = Theme.LabelBold,
                ForeColor = Theme.Ink,
                Location = new Point(358, 12),
                AutoSize = true
            };

            _protoCombo = new ComboBox
            {
                Location = new Point(418, 9),
                Size = new Size(126, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.LabelBold,
                BackColor = Theme.Card,
                ForeColor = Theme.Ink
            };
            _protoCombo.Items.AddRange(new object[] { "All", "PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5", "CRC32" });
            _protoCombo.SelectedIndex = 0;
            _protoCombo.SelectedIndexChanged += (s, e) => ApplyFilter();

            toolbar.Controls.AddRange(new Control[] { searchLbl, _searchEntry, protoLbl, _protoCombo });

            // 3-pane Wireshark-style split layout
            var outerSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 250,
                BackColor = Theme.Line,
                SplitterWidth = 4
            };

            var lowerSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 165,
                BackColor = Theme.Line,
                SplitterWidth = 4
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Theme.Card,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                Font = Theme.BodyFont,
                GridColor = Color.FromArgb(230, 230, 230)
            };
            _grid.ColumnHeadersDefaultCellStyle.Font = Theme.LabelBold;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Ink;
            _grid.ColumnHeadersHeight = 26;

            _grid.Columns.Add("No", "No.");
            _grid.Columns.Add("Source", "Source");
            _grid.Columns.Add("Destination", "Destination");
            _grid.Columns.Add("Protocol", "Protocol");
            _grid.Columns.Add("Length", "Length");
            _grid.Columns.Add("Sha256Prefix", "SHA-256 Prefix");
            _grid.Columns.Add("Info", "PDF Code / Hash Info");

            _grid.Columns[0].Width = 52;
            _grid.Columns[1].Width = 104;
            _grid.Columns[2].Width = 116;
            _grid.Columns[3].Width = 84;
            _grid.Columns[4].Width = 64;
            _grid.Columns[5].Width = 154;
            _grid.Columns[6].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.SelectionChanged += (s, e) => InspectSelectedFrame();

            _tree = new TreeView
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Card,
                ForeColor = Theme.Ink,
                Font = Theme.MonoFont
            };

            _hexBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                BackColor = Theme.Card,
                ForeColor = Theme.Ink,
                Font = Theme.MonoFont,
                WordWrap = false
            };

            lowerSplit.Panel1.Controls.Add(_tree);
            lowerSplit.Panel2.Controls.Add(_hexBox);
            outerSplit.Panel1.Controls.Add(_grid);
            outerSplit.Panel2.Controls.Add(lowerSplit);

            Controls.Add(outerSplit);
            Controls.Add(toolbar);
            Controls.Add(menu);
        }

        public void RefreshAdaptiveIcon()
        {
            Icon?.Dispose();
            Icon = Program.CreateAdaptiveAppIcon();
        }

        public void LoadData(byte[] data, string module, string customCode)
        {
            if (_paused) return;
            _allFrames.Clear();
            if (data == null || data.Length == 0)
            {
                ApplyFilter();
                return;
            }

            string[] protos = { "PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5", "CRC32" };
            int chunkSize = 64;
            int offset = 0;
            int no = 1;

            using var sha256 = SHA256.Create();
            using var sha1 = SHA1.Create();
            using var md5 = MD5.Create();

            while (offset < data.Length && no <= 250)
            {
                int len = Math.Min(chunkSize, data.Length - offset);
                byte[] payload = new byte[3 + len];
                payload[0] = 0x00;
                payload[1] = 0x1F;
                payload[2] = 0xB7;
                Buffer.BlockCopy(data, offset, payload, 3, len);

                string proto = protos[(no - 1) % protos.Length];
                string s256 = Convert.ToHexString(sha256.ComputeHash(payload));
                string s1 = Convert.ToHexString(sha1.ComputeHash(payload));
                string m5 = Convert.ToHexString(md5.ComputeHash(payload));
                string crc = Program.ComputeCrc32Hex(payload);

                string info = proto switch
                {
                    "PDF-OBJ" => $"Object @0x{offset:X6} [{module}] sig=00 1F B7",
                    "SHA256" => $"SHA-256 Digest Block #{no} ({len} bytes)",
                    "STREAM" => $"PDF Stream Segment 0x{offset:X6}..0x{offset + len:X6}",
                    "XREF" => $"XRef Table Index Offset 0x{offset:X6}",
                    "MD5" => $"MD5 Checksum {m5.Substring(0, 12)} [{module}]",
                    _ => $"CRC-32 {crc} Frame #{no}"
                };

                _allFrames.Add(new FrameRecord
                {
                    No = no,
                    Source = $"PDF:0x{offset & 0xFFFF:X4}",
                    Destination = "VERT:" + module,
                    Protocol = proto,
                    Length = payload.Length,
                    Sha256Prefix = s256.Substring(0, 16),
                    Info = info,
                    Sha256Full = s256,
                    Sha1Full = s1,
                    Md5Full = m5,
                    Crc32 = crc,
                    Payload = payload
                });

                offset += len;
                no++;
            }

            if (!string.IsNullOrWhiteSpace(customCode))
            {
                byte[] codeBytes = Encoding.UTF8.GetBytes(customCode);
                byte[] payload = new byte[3 + codeBytes.Length];
                payload[0] = 0x00;
                payload[1] = 0x1F;
                payload[2] = 0xB7;
                Buffer.BlockCopy(codeBytes, 0, payload, 3, codeBytes.Length);

                string s256 = Convert.ToHexString(sha256.ComputeHash(payload));
                string s1 = Convert.ToHexString(sha1.ComputeHash(payload));
                string m5 = Convert.ToHexString(md5.ComputeHash(payload));
                string crc = Program.ComputeCrc32Hex(payload);

                _allFrames.Add(new FrameRecord
                {
                    No = no,
                    Source = "CUSTOM:MOD",
                    Destination = "VERT:" + module,
                    Protocol = "PDF-OBJ",
                    Length = payload.Length,
                    Sha256Prefix = s256.Substring(0, 16),
                    Info = $"Custom Module Code [{module}] ({codeBytes.Length} bytes)",
                    Sha256Full = s256,
                    Sha1Full = s1,
                    Md5Full = m5,
                    Crc32 = crc,
                    Payload = payload
                });
            }

            ApplyFilter();
        }

        private static Color PastelForProtocol(string proto) => proto switch
        {
            "PDF-OBJ" => Color.FromArgb(232, 244, 253),
            "SHA256" => Color.FromArgb(234, 248, 238),
            "STREAM" => Color.FromArgb(254, 245, 231),
            "XREF" => Color.FromArgb(243, 236, 253),
            "MD5" => Color.FromArgb(253, 237, 236),
            "CRC32" => Color.FromArgb(235, 247, 247),
            _ => Theme.Card
        };

        private void ApplyFilter()
        {
            string q = (_searchEntry.Text ?? string.Empty).Trim().ToLowerInvariant();
            string proto = _protoCombo.SelectedItem?.ToString() ?? "All";

            _filteredFrames.Clear();
            _grid.Rows.Clear();

            foreach (var f in _allFrames)
            {
                if (proto != "All" && f.Protocol != proto) continue;
                if (!string.IsNullOrEmpty(q) &&
                    !f.Protocol.ToLowerInvariant().Contains(q) &&
                    !f.Info.ToLowerInvariant().Contains(q) &&
                    !f.Sha256Full.ToLowerInvariant().Contains(q) &&
                    !f.Source.ToLowerInvariant().Contains(q))
                {
                    continue;
                }

                _filteredFrames.Add(f);
                int idx = _grid.Rows.Add(f.No, f.Source, f.Destination, f.Protocol, f.Length, f.Sha256Prefix, f.Info);
                _grid.Rows[idx].DefaultCellStyle.BackColor = PastelForProtocol(f.Protocol);
                _grid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Ink;
            }

            if (_grid.Rows.Count > 0)
            {
                int target = _autoScroll ? _grid.Rows.Count - 1 : 0;
                _grid.Rows[target].Selected = true;
                _grid.FirstDisplayedScrollingRowIndex = target;
            }
            InspectSelectedFrame();
        }

        private FrameRecord SelectedFrame()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            int idx = _grid.SelectedRows[0].Index;
            return idx >= 0 && idx < _filteredFrames.Count ? _filteredFrames[idx] : null;
        }

        private void InspectSelectedFrame()
        {
            _tree.Nodes.Clear();
            _hexBox.Clear();
            var f = SelectedFrame();
            if (f == null) return;

            var frameNode = _tree.Nodes.Add($"Frame {f.No}: {f.Length} bytes ({f.Protocol})");
            frameNode.Nodes.Add("Source: " + f.Source);
            frameNode.Nodes.Add("Destination: " + f.Destination);

            var protoNode = _tree.Nodes.Add("PDF Protocol: " + f.Protocol);
            protoNode.Nodes.Add("Lead Signature: 00 1F B7");
            protoNode.Nodes.Add("Info: " + f.Info);

            var hashNode = _tree.Nodes.Add("Cryptographic Hashes");
            hashNode.Nodes.Add("SHA-256: " + f.Sha256Full);
            hashNode.Nodes.Add("SHA-1:   " + f.Sha1Full);
            hashNode.Nodes.Add("MD5:     " + f.Md5Full);
            hashNode.Nodes.Add("CRC-32:  " + f.Crc32);
            _tree.ExpandAll();

            _hexBox.Text = FormatHexDump(f.Payload);
        }

        private static string FormatHexDump(byte[] bytes)
        {
            var sb = new StringBuilder();
            for (int row = 0; row < bytes.Length; row += 16)
            {
                sb.Append($"{row:X4}  ");
                for (int i = 0; i < 16; i++)
                {
                    if (row + i < bytes.Length) sb.Append($"{bytes[row + i]:X2} ");
                    else sb.Append("   ");
                    if (i == 7) sb.Append(' ');
                }
                sb.Append(" |");
                for (int i = 0; i < 16 && row + i < bytes.Length; i++)
                {
                    byte b = bytes[row + i];
                    sb.Append(b >= 0x20 && b <= 0x7E ? (char)b : '.');
                }
                sb.AppendLine("|");
            }
            return sb.ToString();
        }

        private void ExportCapture()
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "Text Files (*.txt)|*.txt",
                FileName = "pdf_vert_capture.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var sb = new StringBuilder();
            foreach (var f in _allFrames)
            {
                sb.AppendLine($"#{f.No} | {f.Source} -> {f.Destination} | {f.Protocol} | {f.Length} bytes | SHA256={f.Sha256Full} | {f.Info}");
            }
            File.WriteAllText(sfd.FileName, sb.ToString());
        }
    }
}
