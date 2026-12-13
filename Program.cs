using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PdfVert;

internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(245, 245, 245);
    public static readonly Color Card = Color.White;
    public static readonly Color MenuBar = SystemColors.Control;
    public static readonly Color Line = Color.FromArgb(210, 210, 210);
    public static readonly Color Ink = Color.FromArgb(20, 20, 20);
    public static readonly Color SubInk = Color.FromArgb(95, 95, 95);
    public static readonly Color Hover = Color.FromArgb(236, 236, 236);
    public static readonly Color Green = Color.FromArgb(22, 163, 74);

    public static readonly Font HeadingFont = new("Segoe UI", 12F, FontStyle.Bold);
    public static readonly Font LabelBoldFont = new("Segoe UI", 9F, FontStyle.Bold);
    public static readonly Font ButtonBoldFont = new("Segoe UI", 9F, FontStyle.Bold);
    public static readonly Font InputFont = new("Segoe UI", 9.5F, FontStyle.Regular);
}

internal static class Program
{
    public const string AppHeading = "PDF Vert (Modified v8.2.1)";
    public const string CompanyName = "Progue V";
    public const string ToolVersion = "v8.1";
    public const string BuildId = "PV-821-49A7C01E";
    public const string SignatureHash = "9F4A2C7E1B80D365A1E4C92B7";

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? sys = key?.GetValue("SystemUsesLightTheme") ?? key?.GetValue("AppsUseLightTheme");
            return sys is int v && v == 0;
        }
        catch
        {
            return false;
        }
    }

    public static Icon CreateAdaptiveLinuxIcon()
    {
        Color iconColor = IsWindowsDarkMode() ? Color.White : Color.Black;

        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var font = new Font("Segoe UI Emoji", 46F, FontStyle.Regular, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(iconColor);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("\U0001F427", font, brush, new RectangleF(0, 0, 64, 64), sf);
        }

        for (int y = 0; y < bmp.Height; y++)
        {
            for (int x = 0; x < bmp.Width; x++)
            {
                Color c = bmp.GetPixel(x, y);
                if (c.A == 0) continue;
                bmp.SetPixel(x, y, Color.FromArgb(c.A, iconColor.R, iconColor.G, iconColor.B));
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static Button OutlineButton(string text, int width = 96)
    {
        var btn = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Width = width,
            Height = 30,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            Cursor = Cursors.Hand,
            Font = Theme.ButtonBoldFont,
            TextAlign = ContentAlignment.MiddleCenter
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Theme.Line;
        btn.FlatAppearance.MouseOverBackColor = Theme.Hover;
        btn.FlatAppearance.MouseDownBackColor = Theme.Line;
        return btn;
    }

    public static (Panel Container, TextBox Box) CleanEntry(
        bool readOnly = false,
        string placeholder = "",
        Font? customFont = null)
    {
        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            ReadOnly = readOnly,
            Font = customFont ?? Theme.InputFont,
            BackColor = readOnly ? Theme.Canvas : Theme.Card,
            ForeColor = Theme.Ink,
            PlaceholderText = placeholder
        };

        var panel = new Panel
        {
            Height = 30,
            Dock = DockStyle.Fill,
            BackColor = box.BackColor,
            Padding = new Padding(8, 6, 8, 5)
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        panel.Controls.Add(box);
        panel.Click += (_, _) => box.Focus();
        return (panel, box);
    }

    public static Label BoldHeading(string text) =>
        new()
        {
            Text = text,
            Font = Theme.LabelBoldFont,
            ForeColor = Theme.Ink,
            AutoSize = true
        };

    public static Panel CardPanel(Padding padding)
    {
        var panel = new Panel
        {
            BackColor = Theme.Card,
            Padding = padding,
            Dock = DockStyle.Fill
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        return panel;
    }

    public static void ShowAboutDialog(IWin32Window owner)
    {
        MessageBox.Show(
            owner,
            $"{AppHeading}\n\n" +
            $"Company: {CompanyName}\n" +
            $"Tool Version: {ToolVersion}\n" +
            $"Build ID: {BuildId}\n" +
            $"Signature Hash: {SignatureHash}",
            "About",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class ChevronOutlineButton : Button
{
    public ChevronOutlineButton(string text)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        Height = 30;
        BackColor = Theme.Card;
        ForeColor = Theme.Ink;
        Cursor = Cursors.Hand;
        Font = Theme.ButtonBoldFont;
        TextAlign = ContentAlignment.MiddleLeft;
        Padding = new Padding(8, 0, 24, 0);
        FlatAppearance.BorderSize = 1;
        FlatAppearance.BorderColor = Theme.Line;
        FlatAppearance.MouseOverBackColor = Theme.Hover;
        FlatAppearance.MouseDownBackColor = Theme.Line;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = Width - 14;
        int cy = Height / 2;
        using var pen = new Pen(Enabled ? Theme.Ink : Theme.SubInk, 1.6F)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        e.Graphics.DrawLines(pen,
        [
            new PointF(cx - 4.5F, cy - 2F),
            new PointF(cx, cy + 2.5F),
            new PointF(cx + 4.5F, cy - 2F)
        ]);
    }
}

internal sealed class SlimGreenProgress : Control
{
    private int _value;
    public int Maximum { get; set; } = 20;

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, Maximum);
            Invalidate();
        }
    }

    public SlimGreenProgress()
    {
        DoubleBuffered = true;
        Height = 20;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var rect = ClientRectangle;
        using var bg = new SolidBrush(Theme.Card);
        using var border = new Pen(Theme.Line);
        e.Graphics.FillRectangle(bg, rect);

        if (Maximum > 0 && _value > 0)
        {
            int fillWidth = (int)((rect.Width - 2) * (_value / (double)Maximum));
            using var fill = new SolidBrush(Theme.Green);
            e.Graphics.FillRectangle(fill, 1, 1, fillWidth, rect.Height - 2);
        }

        e.Graphics.DrawRectangle(border, 0, 0, rect.Width - 1, rect.Height - 1);
    }
}

internal sealed class UnicodePdfView : Control
{
    public string Caption { get; set; } = "Upload a PDF to begin";
    public float GlyphSize { get; set; } = 92F;
    public bool ShowCaption { get; set; } = true;

    public UnicodePdfView()
    {
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        BackColor = Theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        int cy = ShowCaption ? Height / 2 - 14 : Height / 2;

        using var docFont = new Font("Segoe UI Emoji", GlyphSize, FontStyle.Regular, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        e.Graphics.DrawString(
            "\U0001F4C4",
            docFont,
            Brushes.Black,
            new RectangleF(0, ShowCaption ? cy - GlyphSize * 0.78F : 0, Width, ShowCaption ? GlyphSize * 1.4F : Height),
            sf);

        if (ShowCaption)
        {
            using var subBrush = new SolidBrush(Theme.SubInk);
            e.Graphics.DrawString(
                Caption,
                Theme.LabelBoldFont,
                subBrush,
                new RectangleF(12, cy + GlyphSize * 0.72F, Width - 24, 28),
                sf);
        }
    }
}

internal sealed class CompletedBadge : Control
{
    public CompletedBadge()
    {
        DoubleBuffered = true;
        Height = 26;
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        int d = 18;
        int x = 2;
        int y = (Height - d) / 2;

        using var circleBrush = new SolidBrush(Theme.Green);
        e.Graphics.FillEllipse(circleBrush, x, y, d, d);

        using var tickPen = new Pen(Color.White, 2F)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        e.Graphics.DrawLines(tickPen,
        [
            new PointF(x + 4.5F, y + 9.2F),
            new PointF(x + 8F, y + 12.6F),
            new PointF(x + 13.5F, y + 6F)
        ]);

        using var textFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var textBrush = new SolidBrush(Theme.Ink);
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString("Completed", textFont, textBrush, new RectangleF(x + d + 6, 0, Width - (x + d + 8), Height), sf);
    }
}

internal sealed class CustomModuleForm : Form
{
    private readonly TextBox nameBox;
    private readonly RichTextBox codeBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9.5F),
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Theme.Canvas,
        ForeColor = Theme.Ink,
        AcceptsTab = true,
        WordWrap = false
    };

    public string ModuleName => nameBox.Text.Trim();
    public string ModuleCode => codeBox.Text;

    public CustomModuleForm()
    {
        Text = "Custom +";
        Icon = Program.CreateAdaptiveLinuxIcon();
        Size = new Size(440, 410);
        MinimumSize = Size;
        MaximumSize = Size;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);
        BackColor = Theme.Card;
        ForeColor = Theme.Ink;

        var (nameEntry, nb) = Program.CleanEntry(placeholder: "Enter module name");
        nameBox = nb;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var nameLbl = Program.BoldHeading("Name");
        nameLbl.Margin = new Padding(0, 0, 0, 5);
        layout.Controls.Add(nameLbl, 0, 0);
        layout.Controls.Add(nameEntry, 0, 1);

        var codeLbl = Program.BoldHeading("Code");
        codeLbl.Margin = new Padding(0, 12, 0, 5);
        layout.Controls.Add(codeLbl, 0, 2);
        layout.Controls.Add(codeBox, 0, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        var saveBtn = Program.OutlineButton("Save", 90);
        var cancelBtn = Program.OutlineButton("Cancel", 90);
        cancelBtn.DialogResult = DialogResult.Cancel;

        saveBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                MessageBox.Show(this, "Enter a name.", "Custom +", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                nameBox.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(codeBox.Text))
            {
                MessageBox.Show(this, "Enter code before saving.", "Custom +", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                codeBox.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        buttons.Controls.Add(cancelBtn);
        buttons.Controls.Add(saveBtn);
        layout.Controls.Add(buttons, 0, 4);

        Controls.Add(layout);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;
    }
}

internal sealed class MainForm : Form
{
    private const int DurationSeconds = 20;

    private readonly TextBox nameBox;
    private readonly TextBox filePathBox;
    private readonly TextBox hashBox;
    private readonly Button uploadBtn = Program.OutlineButton("Upload PDF", 104);
    private readonly ChevronOutlineButton moduleSelectBtn = new("Hertex");
    private readonly Button startBtn = Program.OutlineButton("Start", 80);
    private readonly Button cancelBtn = Program.OutlineButton("Cancel", 80);

    private readonly ContextMenuStrip moduleMenu = new() { ShowImageMargin = false };
    private readonly Dictionary<string, string> customModules = new(StringComparer.OrdinalIgnoreCase);
    private string selectedModule = "Hertex";

    private readonly Panel statusSlot = new() { Dock = DockStyle.Fill, Height = 26, Visible = false, Margin = new Padding(0, 0, 0, 8) };
    private readonly TableLayoutPanel progressRow = new() { Dock = DockStyle.Fill, ColumnCount = 2, Visible = false, Margin = new Padding(0) };
    private readonly SlimGreenProgress progressBar = new() { Dock = DockStyle.Fill, Maximum = DurationSeconds };
    private readonly Label percentLabel = new()
    {
        Text = "0%",
        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
        ForeColor = Theme.Ink,
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleRight,
        Margin = new Padding(0)
    };
    private readonly CompletedBadge completedBadge = new() { Visible = false };

    private readonly Panel centerCard = Program.CardPanel(new Padding(14));
    private readonly UnicodePdfView idleView = new();
    private readonly TableLayoutPanel completedView = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Visible = false };
    private readonly Label detailsLabel = new()
    {
        AutoSize = true,
        MaximumSize = new Size(256, 0),
        Font = new Font("Segoe UI", 8.8F),
        ForeColor = Theme.Ink,
        Padding = new Padding(4, 2, 0, 2)
    };

    private readonly Button copyHashBtn = Program.OutlineButton("Copy Hash", 104);
    private readonly Button savePdfBtn = Program.OutlineButton("Save PDF", 104);

    private readonly StatusStrip statusStrip = new() { BackColor = Theme.MenuBar, SizingGrip = false };
    private readonly ToolStripStatusLabel statusLabel = new() { Text = "Ready", ForeColor = Theme.SubInk };

    private readonly System.Windows.Forms.Timer processTimer = new() { Interval = 1000 };
    private int elapsedSeconds;
    private string? selectedPdfPath;
    private byte[] selectedPdfBytes = [];
    private string currentHash25 = "";
    private string currentDocId = "";
    private AnalyzerForm? analyzerForm;

    public MainForm()
    {
        Text = Program.AppHeading;
        Icon = Program.CreateAdaptiveLinuxIcon();
        Size = new Size(440, 720);
        MinimumSize = Size;
        MaximumSize = Size;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        Font = new Font("Segoe UI", 9F);

        var (nameEntry, nb) = Program.CleanEntry(placeholder: "Document name");
        var (fileEntry, fb) = Program.CleanEntry(readOnly: true, placeholder: "No PDF selected");
        var (hashEntry, hb) = Program.CleanEntry(readOnly: true, customFont: new Font("Consolas", 9.5F, FontStyle.Bold));
        nameBox = nb;
        filePathBox = fb;
        hashBox = hb;

        var menu = BuildMenuStrip();
        MainMenuStrip = menu;
        RebuildModuleMenu();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titleBlock = new Label
        {
            Text = Program.AppHeading,
            AutoSize = true,
            Font = Theme.HeadingFont,
            ForeColor = Theme.Ink,
            Margin = new Padding(2, 2, 0, 8)
        };
        root.Controls.Add(titleBlock, 0, 0);

        // Input Card (tight fit, zero trailing gap, exact 30px rows)
        var inputCard = Program.CardPanel(new Padding(12, 10, 12, 12));
        inputCard.Margin = new Padding(0, 0, 0, 10);
        inputCard.AutoSize = true;
        inputCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var formGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 6,
            Margin = new Padding(0)
        };
        formGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        formGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        formGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var nameLbl = Program.BoldHeading("Name");
        nameLbl.Margin = new Padding(0, 0, 0, 3);
        nameEntry.Margin = new Padding(0);
        formGrid.Controls.Add(nameLbl, 0, 0);
        formGrid.Controls.Add(nameEntry, 0, 1);

        var fileLbl = Program.BoldHeading("PDF File");
        fileLbl.Margin = new Padding(0, 7, 0, 3);
        formGrid.Controls.Add(fileLbl, 0, 2);

        fileEntry.Margin = new Padding(0, 0, 6, 0);
        uploadBtn.Dock = DockStyle.Fill;
        uploadBtn.Margin = new Padding(0);
        var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        fileRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
        fileRow.Controls.Add(fileEntry, 0, 0);
        fileRow.Controls.Add(uploadBtn, 1, 0);
        formGrid.Controls.Add(fileRow, 0, 3);

        var modLbl = Program.BoldHeading("Module");
        modLbl.Margin = new Padding(0, 7, 0, 3);
        formGrid.Controls.Add(modLbl, 0, 4);

        moduleSelectBtn.Dock = DockStyle.Fill;
        moduleSelectBtn.Margin = new Padding(0, 0, 6, 0);
        startBtn.Dock = DockStyle.Fill;
        startBtn.Margin = new Padding(0, 0, 6, 0);
        cancelBtn.Dock = DockStyle.Fill;
        cancelBtn.Margin = new Padding(0);
        cancelBtn.Enabled = false;

        var ctrlRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        ctrlRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        ctrlRow.Controls.Add(moduleSelectBtn, 0, 0);
        ctrlRow.Controls.Add(startBtn, 1, 0);
        ctrlRow.Controls.Add(cancelBtn, 2, 0);
        formGrid.Controls.Add(ctrlRow, 0, 5);

        inputCard.Controls.Add(formGrid);
        root.Controls.Add(inputCard, 0, 1);

        // Status Slot: hidden before upload -> Progress Bar while running -> Compact Green Tick + "Completed" when done
        progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        progressBar.Margin = new Padding(0, 3, 6, 3);
        progressRow.Controls.Add(progressBar, 0, 0);
        progressRow.Controls.Add(percentLabel, 1, 0);

        statusSlot.Controls.Add(completedBadge);
        statusSlot.Controls.Add(progressRow);
        root.Controls.Add(statusSlot, 0, 2);

        // Center Card: Big Unicode PDF before completion; PDF icon on left + full details on right + Hash cleanly below
        completedView.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        completedView.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        completedView.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        completedView.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        completedView.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var infoRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        infoRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        infoRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var resultPdfIcon = new UnicodePdfView { GlyphSize = 72F, ShowCaption = false, Dock = DockStyle.Fill, MinimumSize = new Size(92, 120) };
        infoRow.Controls.Add(resultPdfIcon, 0, 0);
        infoRow.Controls.Add(detailsLabel, 1, 0);

        completedView.Controls.Add(infoRow, 0, 0);

        var hashTitle = Program.BoldHeading("25-Digit Hash");
        hashTitle.Margin = new Padding(0, 12, 0, 4);
        hashEntry.Margin = new Padding(0);
        completedView.Controls.Add(hashTitle, 0, 1);
        completedView.Controls.Add(hashEntry, 0, 2);

        var footerStack = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 2, AutoSize = true, Margin = new Padding(0) };
        var hashWarning = new Label
        {
            Text = "Save the Hash, you may can't save it later",
            ForeColor = Theme.SubInk,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(0, 5, 0, 8)
        };
        var hashButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
        hashButtons.Controls.Add(copyHashBtn);
        hashButtons.Controls.Add(savePdfBtn);
        footerStack.Controls.Add(hashWarning, 0, 0);
        footerStack.Controls.Add(hashButtons, 0, 1);
        completedView.Controls.Add(footerStack, 0, 3);

        centerCard.Controls.Add(completedView);
        centerCard.Controls.Add(idleView);
        root.Controls.Add(centerCard, 0, 3);

        statusStrip.Items.Add(statusLabel);

        Controls.Add(root);
        Controls.Add(statusStrip);
        Controls.Add(menu);

        uploadBtn.Click += (_, _) => OpenPdf();
        moduleSelectBtn.Click += (_, _) => moduleMenu.Show(moduleSelectBtn, new Point(0, moduleSelectBtn.Height));
        startBtn.Click += (_, _) => StartProcessing();
        cancelBtn.Click += (_, _) => CancelProcessing();
        copyHashBtn.Click += (_, _) => CopyHash();
        savePdfBtn.Click += (_, _) => SaveOutputPdf();
        processTimer.Tick += (_, _) => OnTimerTick();

        SystemEvents.UserPreferenceChanged += OnThemeChanged;
        FormClosed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnThemeChanged;
            analyzerForm?.Close();
        };
    }

    private void OnThemeChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (IsDisposed) return;
        BeginInvoke(() =>
        {
            var refreshed = Program.CreateAdaptiveLinuxIcon();
            Icon = refreshed;
            if (analyzerForm is { IsDisposed: false })
                analyzerForm.Icon = refreshed;
        });
    }

    private MenuStrip BuildMenuStrip()
    {
        var menu = new MenuStrip
        {
            BackColor = Theme.MenuBar,
            ForeColor = Theme.Ink,
            Font = Theme.LabelBoldFont,
            RenderMode = ToolStripRenderMode.System
        };
        menu.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawLine(pen, 0, menu.Height - 1, menu.Width, menu.Height - 1);
        };

        var fileMenu = new ToolStripMenuItem("File");
        fileMenu.DropDownItems.Add(MenuItem("Upload PDF", OpenPdf));
        fileMenu.DropDownItems.Add(MenuItem("Save Output PDF", SaveOutputPdf));
        fileMenu.DropDownItems.Add(MenuItem("Export Summary", ExportSummary));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(MenuItem("Exit", Close));

        var editMenu = new ToolStripMenuItem("Edit");
        editMenu.DropDownItems.Add(MenuItem("Copy 25-Digit Hash", CopyHash));
        editMenu.DropDownItems.Add(MenuItem("Copy Details", CopyDetails));
        editMenu.DropDownItems.Add(MenuItem("Custom + Module", OpenCustomModuleDialog));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(MenuItem("Clear", ClearForm));

        var analyzeItem = MenuItem("Analyze", OpenAnalyzer);

        var toolsMenu = new ToolStripMenuItem("Tools");
        toolsMenu.DropDownItems.Add(MenuItem("Verify PDF Header", VerifyHeader));
        toolsMenu.DropDownItems.Add(MenuItem("Recalculate Hash", RecalculateHash));

        var aboutItem = MenuItem("About", () => Program.ShowAboutDialog(this));

        menu.Items.AddRange([fileMenu, editMenu, analyzeItem, toolsMenu, aboutItem]);
        return menu;
    }

    private static ToolStripMenuItem MenuItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private void RebuildModuleMenu()
    {
        moduleMenu.Items.Clear();
        string[] builtIn = ["Hertex", "Quasar", "Nerdales", "Minicod", "Gv Tool"];

        foreach (string mod in builtIn)
            moduleMenu.Items.Add(CreateModuleMenuItem(mod));

        if (customModules.Count > 0)
        {
            moduleMenu.Items.Add(new ToolStripSeparator());
            foreach (string customName in customModules.Keys)
                moduleMenu.Items.Add(CreateModuleMenuItem(customName));
        }

        moduleMenu.Items.Add(new ToolStripSeparator());
        moduleMenu.Items.Add(MenuItem("Custom +", OpenCustomModuleDialog));
    }

    private ToolStripMenuItem CreateModuleMenuItem(string name)
    {
        var item = new ToolStripMenuItem(name)
        {
            Checked = string.Equals(selectedModule, name, StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) => SelectModule(name);
        return item;
    }

    private void SelectModule(string name)
    {
        selectedModule = name;
        moduleSelectBtn.Text = selectedModule;
        RebuildModuleMenu();
        statusLabel.Text = $"Selected: {selectedModule}";
    }

    private void OpenCustomModuleDialog()
    {
        using var dlg = new CustomModuleForm();
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        customModules[dlg.ModuleName] = dlg.ModuleCode;
        SelectModule(dlg.ModuleName);

        if (selectedPdfBytes.Length > 0)
        {
            analyzerForm?.LoadPdfData(selectedPdfPath, BuildTaggedPdfBytes());
            statusLabel.Text = $"Added '{dlg.ModuleName}' to PDF.";
        }
    }

    private byte[] BuildTaggedPdfBytes()
    {
        if (selectedPdfBytes.Length == 0)
            return [];

        if (!customModules.TryGetValue(selectedModule, out string? code) || string.IsNullOrWhiteSpace(code))
            return selectedPdfBytes;

        var comment = new StringBuilder();
        comment.AppendLine();
        comment.AppendLine($"% PDFVert-Module: {selectedModule}");
        foreach (string line in code.Replace("\r\n", "\n").Split('\n'))
            comment.AppendLine($"% {line}");

        byte[] extra = Encoding.UTF8.GetBytes(comment.ToString());
        byte[] merged = new byte[selectedPdfBytes.Length + extra.Length];
        Buffer.BlockCopy(selectedPdfBytes, 0, merged, 0, selectedPdfBytes.Length);
        Buffer.BlockCopy(extra, 0, merged, selectedPdfBytes.Length, extra.Length);
        return merged;
    }

    private void OpenPdf()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select PDF",
            Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            selectedPdfPath = dlg.FileName;
            selectedPdfBytes = File.ReadAllBytes(selectedPdfPath);
            filePathBox.Text = Path.GetFileName(selectedPdfPath);

            if (string.IsNullOrWhiteSpace(nameBox.Text))
                nameBox.Text = Path.GetFileNameWithoutExtension(selectedPdfPath);

            progressBar.Value = 0;
            percentLabel.Text = "0%";
            completedBadge.Visible = false;
            progressRow.Visible = true;
            statusSlot.Visible = true;
            completedView.Visible = false;
            idleView.Visible = true;
            idleView.Caption = $"Loaded: {Path.GetFileName(selectedPdfPath)}";
            idleView.Invalidate();

            statusLabel.Text = $"Loaded {Path.GetFileName(selectedPdfPath)}";
            analyzerForm?.LoadPdfData(selectedPdfPath, BuildTaggedPdfBytes());
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Read Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void StartProcessing()
    {
        if (string.IsNullOrWhiteSpace(nameBox.Text))
        {
            MessageBox.Show(this, "Enter a name first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            nameBox.Focus();
            return;
        }

        if (string.IsNullOrEmpty(selectedPdfPath) || selectedPdfBytes.Length == 0)
        {
            MessageBox.Show(this, "Upload a PDF file first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        elapsedSeconds = 0;
        progressBar.Value = 0;
        percentLabel.Text = "0%";
        completedBadge.Visible = false;
        progressRow.Visible = true;
        statusSlot.Visible = true;
        completedView.Visible = false;
        idleView.Visible = true;
        idleView.Caption = $"Processing ({selectedModule})...";
        idleView.Invalidate();

        SetInputsEnabled(false);
        statusLabel.Text = $"Processing ({selectedModule})...";
        processTimer.Start();
    }

    private void CancelProcessing()
    {
        processTimer.Stop();
        progressBar.Value = 0;
        percentLabel.Text = "0%";
        completedBadge.Visible = false;
        progressRow.Visible = true;
        SetInputsEnabled(true);
        idleView.Caption = "Cancelled";
        idleView.Invalidate();
        statusLabel.Text = "Cancelled.";
    }

    private void OnTimerTick()
    {
        elapsedSeconds++;
        progressBar.Value = elapsedSeconds;
        int pct = (int)Math.Round(elapsedSeconds * 100.0 / DurationSeconds);
        percentLabel.Text = $"{pct}%";

        if (elapsedSeconds >= DurationSeconds)
        {
            processTimer.Stop();
            SetInputsEnabled(true);
            PopulateResult();
            statusLabel.Text = $"Completed — {selectedModule}";
        }
    }

    private void SetInputsEnabled(bool enabled)
    {
        nameBox.Enabled = enabled;
        uploadBtn.Enabled = enabled;
        moduleSelectBtn.Enabled = enabled;
        startBtn.Enabled = enabled;
        cancelBtn.Enabled = !enabled;
    }

    private void PopulateResult()
    {
        if (selectedPdfPath is null)
            return;

        byte[] outputBytes = BuildTaggedPdfBytes();
        byte[] digest = ComputeCombinedDigest(nameBox.Text.Trim(), selectedModule, outputBytes);
        currentHash25 = FormatMixedHash25(digest);
        currentDocId = $"PV-{Convert.ToHexString(digest)[24..32]}";

        string headerText = ExtractPdfHeader(outputBytes);
        string customInfo = customModules.TryGetValue(selectedModule, out string? code)
            ? $"Code:     {code.Length} chars\n"
            : "";

        detailsLabel.Text =
            $"Name:     {nameBox.Text.Trim()}\n" +
            $"File:     {Path.GetFileName(selectedPdfPath)}\n" +
            $"Size:     {outputBytes.Length:N0} bytes\n" +
            $"Header:   {headerText}\n" +
            $"Module:   {selectedModule}\n" +
            customInfo +
            $"ID:       {currentDocId}\n" +
            $"Company:  {Program.CompanyName}\n" +
            $"Version:  {Program.ToolVersion}";

        hashBox.Text = currentHash25;

        progressRow.Visible = false;
        completedBadge.Visible = true;
        statusSlot.Visible = true;

        idleView.Visible = false;
        completedView.Visible = true;
        analyzerForm?.LoadPdfData(selectedPdfPath, outputBytes);
    }

    private static string FormatMixedHash25(byte[] digest)
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string mixed = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789";

        char[] raw = new char[21];
        for (int i = 0; i < raw.Length; i++)
        {
            byte b = digest[i % digest.Length];
            raw[i] = (i % 3) switch
            {
                0 => upper[b % upper.Length],
                1 => lower[b % lower.Length],
                _ => mixed[b % mixed.Length]
            };
        }

        return $"{new string(raw, 0, 4)}-{new string(raw, 4, 4)}-{new string(raw, 8, 4)}-{new string(raw, 12, 4)}-{new string(raw, 16, 5)}";
    }

    private static byte[] ComputeCombinedDigest(string label, string profile, byte[] pdfBytes)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes($"{label}|{profile}|{Program.ToolVersion}|"));
        sha.AppendData(pdfBytes);
        return sha.GetHashAndReset();
    }

    private static string ExtractPdfHeader(byte[] data)
    {
        int len = Math.Min(data.Length, 16);
        string raw = Encoding.ASCII.GetString(data, 0, len);
        int nl = raw.IndexOfAny(['\r', '\n']);
        return nl > 0 ? raw[..nl] : raw;
    }

    private void SaveOutputPdf()
    {
        if (selectedPdfBytes.Length == 0)
        {
            MessageBox.Show(this, "Upload a PDF file first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "PDF file (*.pdf)|*.pdf",
            FileName = $"{(string.IsNullOrWhiteSpace(nameBox.Text) ? "output" : nameBox.Text.Trim())}_{selectedModule}.pdf"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        File.WriteAllBytes(dlg.FileName, BuildTaggedPdfBytes());
        statusLabel.Text = $"Saved {Path.GetFileName(dlg.FileName)}";
    }

    private void CopyHash()
    {
        if (string.IsNullOrEmpty(currentHash25))
        {
            MessageBox.Show(this, "No hash generated yet.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Clipboard.SetText(currentHash25);
        statusLabel.Text = "Hash copied.";
    }

    private void CopyDetails()
    {
        if (!completedView.Visible)
        {
            MessageBox.Show(this, "No completed details to copy.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Clipboard.SetText($"{detailsLabel.Text}\n25-Digit Hash: {currentHash25}");
        statusLabel.Text = "Details copied.";
    }

    private void ExportSummary()
    {
        if (!completedView.Visible)
        {
            MessageBox.Show(this, "Complete a run before exporting.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "Text file (*.txt)|*.txt",
            FileName = $"{nameBox.Text.Trim()}_report.txt"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        File.WriteAllText(
            dlg.FileName,
            $"{Program.AppHeading}\n{detailsLabel.Text}\n25-Digit Hash: {currentHash25}\n",
            Encoding.UTF8);
        statusLabel.Text = $"Exported {Path.GetFileName(dlg.FileName)}";
    }

    private void ClearForm()
    {
        processTimer.Stop();
        SetInputsEnabled(true);
        nameBox.Clear();
        filePathBox.Clear();
        selectedPdfPath = null;
        selectedPdfBytes = [];
        currentHash25 = "";
        currentDocId = "";
        progressBar.Value = 0;
        percentLabel.Text = "0%";
        progressRow.Visible = false;
        completedBadge.Visible = false;
        statusSlot.Visible = false;
        completedView.Visible = false;
        idleView.Visible = true;
        idleView.Caption = "Upload a PDF to begin";
        idleView.Invalidate();
        statusLabel.Text = "Cleared.";
    }

    private void VerifyHeader()
    {
        if (selectedPdfBytes.Length < 5)
        {
            MessageBox.Show(this, "Upload a PDF file first.", "Verify Header", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string hdr = ExtractPdfHeader(selectedPdfBytes);
        bool valid = hdr.StartsWith("%PDF-", StringComparison.Ordinal);
        MessageBox.Show(
            this,
            valid ? $"Valid PDF signature: {hdr}" : $"Header detected: {hdr}",
            "PDF Header Check",
            MessageBoxButtons.OK,
            valid ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void RecalculateHash()
    {
        if (selectedPdfPath is null || selectedPdfBytes.Length == 0)
        {
            MessageBox.Show(this, "Upload a PDF file first.", "Recalculate Hash", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        PopulateResult();
        statusLabel.Text = "Hash recalculated.";
    }

    private void OpenAnalyzer()
    {
        if (analyzerForm is { IsDisposed: false })
        {
            analyzerForm.Activate();
            return;
        }

        analyzerForm = new AnalyzerForm(selectedPdfPath, BuildTaggedPdfBytes());
        analyzerForm.Show(this);
    }
}

internal sealed class AnalyzerForm : Form
{
    private readonly TextBox filterBox;
    private readonly ComboBox protoBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 110,
        Font = Theme.LabelBoldFont
    };

    private ToolStripMenuItem actionPauseItem = null!;
    private ToolStripMenuItem actionResumeItem = null!;
    private bool autoScrollEnabled = true;

    private readonly DataGridView packetGrid = new();
    private readonly TreeView detailTree = new();
    private readonly RichTextBox hexPane = new();
    private readonly StatusStrip statusBar = new() { BackColor = Theme.MenuBar, SizingGrip = false };
    private readonly ToolStripStatusLabel statusLabel = new() { ForeColor = Theme.SubInk };
    private readonly System.Windows.Forms.Timer streamTimer = new() { Interval = 650 };

    private readonly List<FrameRecord> allFrames = [];
    private byte[] sourceBytes = [];
    private int frameCounter;
    private int byteCursor;
    private string sourceName = "PDF-Core-Stream";

    private sealed record FrameRecord(
        int No,
        string Source,
        string Destination,
        string Protocol,
        int Length,
        string Sha256,
        string Sha1,
        string Md5,
        string Crc32,
        string Info,
        byte[] Payload);

    private static readonly (string Protocol, string Token, Color LightColor)[] StreamStages =
    [
        ("PDF-OBJ", "%PDF-1.7 Header & Catalog",          Color.FromArgb(238, 249, 241)),
        ("SHA256",  "SHA-256 Digest Verification Block",  Color.FromArgb(244, 241, 250)),
        ("STREAM",  "/Filter /FlateDecode Stream Chunk",  Color.FromArgb(238, 245, 252)),
        ("XREF",    "xref Table Offset Alignment",        Color.FromArgb(252, 248, 232)),
        ("MD5",     "MD5 Frame Checksum Segment",         Color.FromArgb(253, 242, 236)),
        ("CRC32",   "CRC-32 Integrity Trailer %%EOF",     Color.FromArgb(244, 245, 246))
    ];

    public AnalyzerForm(string? pdfPath, byte[] pdfBytes)
    {
        Text = $"Analyze — {Program.AppHeading}";
        Icon = Program.CreateAdaptiveLinuxIcon();
        Size = new Size(1040, 660);
        MinimumSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var menu = BuildAnalyzerMenuStrip();
        MainMenuStrip = menu;

        var (searchEntry, fb) = Program.CleanEntry(placeholder: "Search SHA256, 1F, B7, xref...");
        searchEntry.Dock = DockStyle.None;
        searchEntry.Width = 280;
        searchEntry.Height = 30;
        filterBox = fb;

        protoBox.Items.AddRange(["All", "PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5", "CRC32"]);
        protoBox.SelectedIndex = 0;

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            Padding = new Padding(10, 6, 10, 4),
            BackColor = Theme.Card,
            WrapContents = false
        };
        toolbar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawLine(pen, 0, toolbar.Height - 1, toolbar.Width, toolbar.Height - 1);
        };

        var filterLbl = Program.BoldHeading("Search");
        filterLbl.Margin = new Padding(0, 6, 8, 0);
        searchEntry.Margin = new Padding(0, 0, 10, 0);
        protoBox.Margin = new Padding(0, 3, 0, 0);
        toolbar.Controls.AddRange([filterLbl, searchEntry, protoBox]);

        packetGrid.Dock = DockStyle.Fill;
        packetGrid.ReadOnly = true;
        packetGrid.AllowUserToAddRows = false;
        packetGrid.AllowUserToDeleteRows = false;
        packetGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        packetGrid.MultiSelect = false;
        packetGrid.RowHeadersVisible = false;
        packetGrid.BorderStyle = BorderStyle.None;
        packetGrid.GridColor = Theme.Line;
        packetGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        packetGrid.BackgroundColor = Theme.Card;
        packetGrid.EnableHeadersVisualStyles = false;
        packetGrid.ColumnHeadersDefaultCellStyle.Font = Theme.LabelBoldFont;
        packetGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(242, 245, 248);
        packetGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Ink;
        packetGrid.ColumnHeadersHeight = 30;
        packetGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(216, 232, 246);
        packetGrid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
        packetGrid.Font = new Font("Consolas", 8.8F);
        packetGrid.Columns.Add("no", "No.");
        packetGrid.Columns.Add("src", "Source");
        packetGrid.Columns.Add("dst", "Destination");
        packetGrid.Columns.Add("proto", "Protocol");
        packetGrid.Columns.Add("len", "Length");
        packetGrid.Columns.Add("hash", "SHA-256 Prefix");
        packetGrid.Columns.Add("info", "PDF Code / Hash Info");
        packetGrid.Columns[0].FillWeight = 42;
        packetGrid.Columns[1].FillWeight = 115;
        packetGrid.Columns[2].FillWeight = 95;
        packetGrid.Columns[3].FillWeight = 72;
        packetGrid.Columns[4].FillWeight = 55;
        packetGrid.Columns[5].FillWeight = 130;
        packetGrid.Columns[6].FillWeight = 240;

        detailTree.Dock = DockStyle.Fill;
        detailTree.BorderStyle = BorderStyle.None;
        detailTree.BackColor = Color.FromArgb(250, 252, 250);
        detailTree.ForeColor = Theme.Ink;
        detailTree.Font = new Font("Consolas", 9.2F);

        hexPane.Dock = DockStyle.Fill;
        hexPane.ReadOnly = true;
        hexPane.WordWrap = false;
        hexPane.BorderStyle = BorderStyle.None;
        hexPane.Font = new Font("Consolas", 9.2F);
        hexPane.BackColor = Color.FromArgb(245, 248, 253);
        hexPane.ForeColor = Theme.Ink;

        var bottomSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 175,
            BackColor = Theme.Line
        };
        bottomSplit.Panel1.Controls.Add(detailTree);
        bottomSplit.Panel2.Controls.Add(hexPane);

        var mainSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 255,
            BackColor = Theme.Line
        };
        mainSplit.Panel1.Controls.Add(packetGrid);
        mainSplit.Panel2.Controls.Add(bottomSplit);

        statusBar.Items.Add(statusLabel);

        Controls.Add(mainSplit);
        Controls.Add(toolbar);
        Controls.Add(statusBar);
        Controls.Add(menu);

        LoadPdfData(pdfPath, pdfBytes);

        filterBox.TextChanged += (_, _) => RebuildGrid();
        protoBox.SelectedIndexChanged += (_, _) => RebuildGrid();
        packetGrid.SelectionChanged += (_, _) => ShowSelectedFrame();
        streamTimer.Tick += (_, _) => AppendNextFrame();
        FormClosed += (_, _) =>
        {
            streamTimer.Stop();
            streamTimer.Dispose();
        };

        for (int i = 0; i < 12; i++)
            AppendNextFrame();

        streamTimer.Start();
        UpdateAnalyzerActionMenu();
    }

    private MenuStrip BuildAnalyzerMenuStrip()
    {
        var menu = new MenuStrip
        {
            BackColor = Theme.MenuBar,
            ForeColor = Theme.Ink,
            Font = Theme.LabelBoldFont,
            RenderMode = ToolStripRenderMode.System
        };
        menu.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawLine(pen, 0, menu.Height - 1, menu.Width, menu.Height - 1);
        };

        var fileMenu = new ToolStripMenuItem("File");
        fileMenu.DropDownItems.Add(MenuItem("Export Capture", ExportCapture));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(MenuItem("Close", Close));

        var settingsMenu = new ToolStripMenuItem("Settings");
        var scrollItem = new ToolStripMenuItem("Auto-Scroll") { CheckOnClick = true, Checked = true };
        scrollItem.CheckedChanged += (_, _) => autoScrollEnabled = scrollItem.Checked;
        var topItem = new ToolStripMenuItem("Always on Top") { CheckOnClick = true };
        topItem.CheckedChanged += (_, _) => TopMost = topItem.Checked;
        settingsMenu.DropDownItems.AddRange([scrollItem, topItem]);

        var actionMenu = new ToolStripMenuItem("Action");
        actionPauseItem = MenuItem("Pause", PauseStream);
        actionResumeItem = MenuItem("Resume", ResumeStream);
        actionMenu.DropDownItems.AddRange(
        [
            actionPauseItem,
            actionResumeItem,
            MenuItem("Clear", ClearFrames),
            new ToolStripSeparator(),
            MenuItem("Copy Hex", CopySelectedHex),
            MenuItem("Copy Hash", CopySelectedHash),
            MenuItem("Export", ExportCapture)
        ]);

        var aboutItem = MenuItem("About", () => Program.ShowAboutDialog(this));

        menu.Items.AddRange([fileMenu, settingsMenu, actionMenu, aboutItem]);
        return menu;
    }

    private static ToolStripMenuItem MenuItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private void UpdateAnalyzerActionMenu()
    {
        actionPauseItem.Enabled = streamTimer.Enabled;
        actionResumeItem.Enabled = !streamTimer.Enabled;
    }

    public void LoadPdfData(string? pdfPath, byte[] pdfBytes)
    {
        sourceName = string.IsNullOrEmpty(pdfPath) ? "PDF-Core-Stream" : Path.GetFileName(pdfPath);
        sourceBytes = pdfBytes.Length > 0
            ? pdfBytes
            : Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\nxref\n0 1\n%%EOF\n");
        byteCursor = 0;
    }

    private void AppendNextFrame()
    {
        frameCounter++;
        const int chunkLen = 64;
        byte[] payload = new byte[chunkLen];

        for (int i = 0; i < chunkLen; i++)
            payload[i] = sourceBytes[(byteCursor + i) % sourceBytes.Length];

        byteCursor = (byteCursor + 24) % sourceBytes.Length;

        payload[0] = 0x00;
        payload[1] = 0x1F;
        payload[2] = 0xB7;
        payload[3] = (byte)(frameCounter & 0xFF);

        var stage = StreamStages[(frameCounter - 1) % StreamStages.Length];
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        string sha1 = Convert.ToHexString(SHA1.HashData(payload));
        string md5 = Convert.ToHexString(MD5.HashData(payload));
        string crc32 = ComputeCrc32(payload).ToString("X8");
        string hexTag = $"{payload[0]:X2} {payload[1]:X2} {payload[2]:X2} {payload[4]:X2} {payload[5]:X2}";

        var frame = new FrameRecord(
            frameCounter,
            sourceName,
            $"PV-Node-{((frameCounter - 1) % 4) + 1}",
            stage.Protocol,
            payload.Length,
            sha256,
            sha1,
            md5,
            crc32,
            $"{stage.Token}  [{hexTag}]  CRC:{crc32}",
            payload);

        allFrames.Add(frame);
        if (allFrames.Count > 600)
            allFrames.RemoveAt(0);

        if (MatchesFilter(frame))
        {
            AddGridRow(frame, stage.LightColor);
            if (autoScrollEnabled && packetGrid.Rows.Count > 0)
                packetGrid.FirstDisplayedScrollingRowIndex = packetGrid.Rows.Count - 1;
        }

        if (packetGrid.SelectedRows.Count == 0 && packetGrid.Rows.Count > 0)
            packetGrid.Rows[0].Selected = true;

        UpdateStatus();
    }

    private void AddGridRow(FrameRecord frame, Color rowColor)
    {
        int idx = packetGrid.Rows.Add(
            frame.No,
            frame.Source,
            frame.Destination,
            frame.Protocol,
            frame.Length,
            frame.Sha256[..16],
            frame.Info);

        packetGrid.Rows[idx].Tag = frame;
        packetGrid.Rows[idx].DefaultCellStyle.BackColor = rowColor;
    }

    private bool MatchesFilter(FrameRecord frame)
    {
        string proto = protoBox.SelectedItem?.ToString() ?? "All";
        if (proto != "All" && !string.Equals(frame.Protocol, proto, StringComparison.OrdinalIgnoreCase))
            return false;

        string q = filterBox.Text.Trim();
        if (string.IsNullOrEmpty(q))
            return true;

        return frame.Info.Contains(q, StringComparison.OrdinalIgnoreCase)
            || frame.Protocol.Contains(q, StringComparison.OrdinalIgnoreCase)
            || frame.Sha256.Contains(q, StringComparison.OrdinalIgnoreCase)
            || frame.Md5.Contains(q, StringComparison.OrdinalIgnoreCase)
            || frame.Crc32.Contains(q, StringComparison.OrdinalIgnoreCase)
            || BitConverter.ToString(frame.Payload).Replace("-", " ").Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildGrid()
    {
        packetGrid.Rows.Clear();
        foreach (var frame in allFrames.Where(MatchesFilter))
        {
            Color color = StreamStages.First(s => s.Protocol == frame.Protocol).LightColor;
            AddGridRow(frame, color);
        }
        UpdateStatus();
    }

    private FrameRecord? SelectedFrame() =>
        packetGrid.SelectedRows.Count > 0
            ? packetGrid.SelectedRows[0].Tag as FrameRecord
            : null;

    private void ShowSelectedFrame()
    {
        if (SelectedFrame() is not FrameRecord frame)
            return;

        detailTree.BeginUpdate();
        detailTree.Nodes.Clear();

        var frameNode = detailTree.Nodes.Add($"Frame {frame.No}: {frame.Length} bytes ({frame.Length * 8} bits)");
        frameNode.Nodes.Add($"Source: {frame.Source}");
        frameNode.Nodes.Add($"Destination: {frame.Destination}");
        frameNode.Nodes.Add($"Protocol: {frame.Protocol}");
        frameNode.Nodes.Add($"Company: {Program.CompanyName} ({Program.ToolVersion})");

        var pdfNode = detailTree.Nodes.Add($"PDF Protocol: {frame.Info}");
        pdfNode.Nodes.Add($"Lead Signature: {frame.Payload[0]:X2} {frame.Payload[1]:X2} {frame.Payload[2]:X2}");
        pdfNode.Nodes.Add($"Sequence Byte: 0x{frame.Payload[3]:X2}");
        pdfNode.Nodes.Add($"ASCII Preview: {ExtractAsciiPreview(frame.Payload, 28)}");

        var hashNode = detailTree.Nodes.Add("Hash & Checksum Layer");
        hashNode.Nodes.Add($"SHA-256: {frame.Sha256}");
        hashNode.Nodes.Add($"SHA-1:   {frame.Sha1}");
        hashNode.Nodes.Add($"MD5:     {frame.Md5}");
        hashNode.Nodes.Add($"CRC-32:  0x{frame.Crc32}");

        detailTree.ExpandAll();
        detailTree.EndUpdate();

        hexPane.Text = FormatHexDump(frame.Payload);
    }

    private static string ExtractAsciiPreview(byte[] bytes, int maxLen)
    {
        var sb = new StringBuilder();
        int count = Math.Min(bytes.Length, maxLen);
        for (int i = 0; i < count; i++)
            sb.Append(bytes[i] is >= 32 and <= 126 ? (char)bytes[i] : '.');
        return sb.ToString();
    }

    private static uint ComputeCrc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }

    private static string FormatHexDump(byte[] bytes)
    {
        var sb = new StringBuilder();
        for (int offset = 0; offset < bytes.Length; offset += 16)
        {
            int count = Math.Min(16, bytes.Length - offset);
            sb.Append($"{offset:X4}   ");
            for (int i = 0; i < 16; i++)
            {
                if (i == 8) sb.Append(' ');
                sb.Append(i < count ? $"{bytes[offset + i]:X2} " : "   ");
            }
            sb.Append("  |");
            for (int i = 0; i < count; i++)
            {
                byte b = bytes[offset + i];
                sb.Append(b is >= 32 and <= 126 ? (char)b : '.');
            }
            sb.AppendLine("|");
        }
        return sb.ToString();
    }

    private void PauseStream()
    {
        streamTimer.Stop();
        UpdateAnalyzerActionMenu();
        UpdateStatus();
    }

    private void ResumeStream()
    {
        streamTimer.Start();
        UpdateAnalyzerActionMenu();
        UpdateStatus();
    }

    private void ClearFrames()
    {
        allFrames.Clear();
        packetGrid.Rows.Clear();
        detailTree.Nodes.Clear();
        hexPane.Clear();
        frameCounter = 0;
        UpdateStatus();
    }

    private void CopySelectedHex()
    {
        if (SelectedFrame() is not FrameRecord frame)
            return;

        Clipboard.SetText(BitConverter.ToString(frame.Payload).Replace("-", " "));
        statusLabel.Text = $"Frame #{frame.No} hex copied.";
    }

    private void CopySelectedHash()
    {
        if (SelectedFrame() is not FrameRecord frame)
            return;

        Clipboard.SetText(frame.Sha256);
        statusLabel.Text = $"Frame #{frame.No} SHA-256 copied.";
    }

    private void UpdateStatus()
    {
        string state = streamTimer.Enabled ? "Capturing" : "Paused";
        statusLabel.Text = $"State: {state}  |  Packets: {allFrames.Count}  |  Displayed: {packetGrid.Rows.Count}  |  Source: {sourceName}";
    }

    private void ExportCapture()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Text capture (*.txt)|*.txt|CSV capture (*.csv)|*.csv",
            FileName = "pdfvert_capture.txt"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var lines = allFrames.Select(f =>
            $"#{f.No},{f.Source},{f.Destination},{f.Protocol},{f.Length},{f.Sha256},{f.Md5},{f.Crc32},\"{f.Info}\"");
        File.WriteAllLines(dlg.FileName, lines, Encoding.UTF8);
        MessageBox.Show(this, "Capture exported.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
