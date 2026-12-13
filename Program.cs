using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace PdfVert;

internal static class Program
{
    public const string AppHeading = "PDF Vert (Modified v8.2.1)";
    public const string CompanyName = "Progue V";
    public const string ToolVersion = "v8.1";
    public const string BuildId = "PV-821-49A7C01E";
    public const string SignatureHash = "9F4A2C7E1B80D365A1E4C92B7";

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon AppIcon { get; } = CreatePenguinIcon();

    private static Icon CreatePenguinIcon()
    {
        using var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var font = new Font("Segoe UI Emoji", 42F, FontStyle.Regular, GraphicsUnit.Pixel);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("\U0001F427", font, Brushes.Black, new RectangleF(0, 0, 64, 64), sf);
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

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class GreenProgressBar : Control
{
    private int _value;
    public int Maximum { get; set; } = 180;

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, Maximum);
            Invalidate();
        }
    }

    public GreenProgressBar()
    {
        DoubleBuffered = true;
        Height = 24;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var rect = ClientRectangle;
        using var bg = new SolidBrush(Color.FromArgb(236, 240, 236));
        using var border = new Pen(Color.FromArgb(180, 195, 180));
        e.Graphics.FillRectangle(bg, rect);

        if (Maximum > 0 && _value > 0)
        {
            int fillWidth = (int)((rect.Width - 2) * (_value / (double)Maximum));
            using var fill = new SolidBrush(Color.FromArgb(34, 168, 76));
            e.Graphics.FillRectangle(fill, 1, 1, fillWidth, rect.Height - 2);
        }

        e.Graphics.DrawRectangle(border, 0, 0, rect.Width - 1, rect.Height - 1);

        int pct = Maximum > 0 ? (int)Math.Round(_value * 100.0 / Maximum) : 0;
        string text = $"{pct}%";
        TextRenderer.DrawText(
            e.Graphics,
            text,
            Font,
            rect,
            pct > 52 ? Color.White : Color.Black,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class MainForm : Form
{
    private const int DurationSeconds = 180;

    private readonly TextBox nameBox = new() { Width = 280 };
    private readonly TextBox filePathBox = new() { Width = 340, ReadOnly = true };
    private readonly Button uploadBtn = new() { Text = "Upload PDF...", AutoSize = true };
    private readonly RadioButton[] profileButtons;
    private readonly Button startBtn = new() { Text = "Start Process", AutoSize = true };
    private readonly Button cancelBtn = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    private readonly GreenProgressBar progressBar = new() { Dock = DockStyle.Fill, Maximum = DurationSeconds };
    private readonly Label timerLabel = new() { Text = "00:00 / 03:00", AutoSize = true };

    private readonly Panel resultPanel = new()
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(249, 251, 250),
        Visible = false,
        Padding = new Padding(14)
    };

    private readonly PictureBox pdfIconBox = new()
    {
        Size = new Size(128, 156),
        SizeMode = PictureBoxSizeMode.CenterImage
    };

    private readonly Label detailsLabel = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 9.5F)
    };

    private readonly TextBox hashBox = new()
    {
        ReadOnly = true,
        Width = 300,
        Font = new Font("Consolas", 10.5F, FontStyle.Bold),
        BackColor = Color.White
    };

    private readonly Button copyHashBtn = new() { Text = "Copy Hash", AutoSize = true };
    private readonly StatusStrip statusStrip = new();
    private readonly ToolStripStatusLabel statusLabel = new() { Text = "Ready — Select a PDF document" };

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
        Icon = Program.AppIcon;
        Size = new Size(960, 560);
        MinimumSize = new Size(900, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        var profiles = new[] { "Hertex", "Quasar", "Nerdales", "Minicod", "Gv Tool" };
        profileButtons = profiles.Select((p, idx) => new RadioButton
        {
            Text = p,
            AutoSize = true,
            Checked = idx == 0,
            Margin = new Padding(4, 4, 16, 4)
        }).ToArray();

        var menu = BuildMenuStrip();
        MainMenuStrip = menu;

        var heading = new Label
        {
            Text = Program.AppHeading,
            Dock = DockStyle.Top,
            Height = 42,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 52, 38),
            BackColor = Color.FromArgb(240, 246, 242),
            Padding = new Padding(14, 8, 14, 6),
            TextAlign = ContentAlignment.MiddleLeft
        };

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

        var inputRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 8)
        };
        inputRow.Controls.Add(new Label { Text = "Name:", AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        inputRow.Controls.Add(nameBox);
        inputRow.Controls.Add(new Label { Text = "PDF File:", AutoSize = true, Margin = new Padding(18, 6, 6, 0) });
        inputRow.Controls.Add(filePathBox);
        inputRow.Controls.Add(uploadBtn);

        var optionGroup = new GroupBox
        {
            Text = "Target Module",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(10, 6, 10, 8),
            Margin = new Padding(0, 0, 0, 10)
        };
        var optionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true
        };
        optionFlow.Controls.AddRange(profileButtons);
        optionFlow.Controls.Add(startBtn);
        optionFlow.Controls.Add(cancelBtn);
        optionGroup.Controls.Add(optionFlow);

        var progressLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 12)
        };
        progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        timerLabel.Margin = new Padding(12, 4, 0, 0);
        progressLayout.Controls.Add(progressBar, 0, 0);
        progressLayout.Controls.Add(timerLabel, 1, 0);

        pdfIconBox.Image = CreatePdfIcon(120, 148);
        var resultGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        resultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        resultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        resultGrid.Controls.Add(pdfIconBox, 0, 0);
        resultGrid.SetRowSpan(pdfIconBox, 2);
        resultGrid.Controls.Add(detailsLabel, 1, 0);

        var hashRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };
        hashRow.Controls.Add(new Label { Text = "25-Digit Hash:", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        hashRow.Controls.Add(hashBox);
        hashRow.Controls.Add(copyHashBtn);
        resultGrid.Controls.Add(hashRow, 1, 1);

        resultPanel.Controls.Add(resultGrid);

        root.Controls.Add(inputRow, 0, 0);
        root.Controls.Add(optionGroup, 0, 1);
        root.Controls.Add(progressLayout, 0, 2);
        root.Controls.Add(resultPanel, 0, 3);

        statusStrip.Items.Add(statusLabel);

        Controls.Add(root);
        Controls.Add(heading);
        Controls.Add(statusStrip);
        Controls.Add(menu);

        uploadBtn.Click += (_, _) => OpenPdf();
        startBtn.Click += (_, _) => StartProcessing();
        cancelBtn.Click += (_, _) => CancelProcessing();
        copyHashBtn.Click += (_, _) => CopyHash();
        processTimer.Tick += (_, _) => OnTimerTick();
        FormClosed += (_, _) => analyzerForm?.Close();
    }

    private MenuStrip BuildMenuStrip()
    {
        var menu = new MenuStrip();

        var fileMenu = new ToolStripMenuItem("File");
        fileMenu.DropDownItems.Add(MenuItem("Upload PDF...", OpenPdf));
        fileMenu.DropDownItems.Add(MenuItem("Export Summary (.txt)...", ExportSummary));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(MenuItem("Exit", Close));

        var editMenu = new ToolStripMenuItem("Edit");
        editMenu.DropDownItems.Add(MenuItem("Copy 25-Digit Hash", CopyHash));
        editMenu.DropDownItems.Add(MenuItem("Copy Details", CopyDetails));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(MenuItem("Clear Form", ClearForm));

        var analyzeItem = MenuItem("Analyze", OpenAnalyzer);

        var toolsMenu = new ToolStripMenuItem("Tools");
        toolsMenu.DropDownItems.Add(MenuItem("Verify PDF Header", VerifyHeader));
        toolsMenu.DropDownItems.Add(MenuItem("Recalculate Hash", RecalculateHash));

        var aboutItem = MenuItem("About", ShowAbout);

        menu.Items.AddRange([fileMenu, editMenu, analyzeItem, toolsMenu, aboutItem]);
        return menu;
    }

    private static ToolStripMenuItem MenuItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private string SelectedProfile() =>
        profileButtons.First(r => r.Checked).Text;

    private void OpenPdf()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select PDF Document",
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

            statusLabel.Text = $"Loaded: {Path.GetFileName(selectedPdfPath)} ({selectedPdfBytes.Length:N0} bytes)";
            analyzerForm?.LoadPdfData(selectedPdfPath, selectedPdfBytes);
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
            MessageBox.Show(this, "Enter a project name first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        timerLabel.Text = "00:00 / 03:00";
        resultPanel.Visible = false;

        SetInputsEnabled(false);
        statusLabel.Text = $"Processing {Path.GetFileName(selectedPdfPath)} with {SelectedProfile()}...";
        processTimer.Start();
    }

    private void CancelProcessing()
    {
        processTimer.Stop();
        SetInputsEnabled(true);
        statusLabel.Text = "Process cancelled.";
    }

    private void OnTimerTick()
    {
        elapsedSeconds++;
        progressBar.Value = elapsedSeconds;
        var span = TimeSpan.FromSeconds(elapsedSeconds);
        timerLabel.Text = $"{span:mm\\:ss} / 03:00";

        if (elapsedSeconds >= DurationSeconds)
        {
            processTimer.Stop();
            SetInputsEnabled(true);
            PopulateResult();
            statusLabel.Text = $"Completed — {SelectedProfile()} hash ready.";
        }
    }

    private void SetInputsEnabled(bool enabled)
    {
        nameBox.Enabled = enabled;
        uploadBtn.Enabled = enabled;
        startBtn.Enabled = enabled;
        cancelBtn.Enabled = !enabled;
        foreach (var rb in profileButtons)
            rb.Enabled = enabled;
    }

    private void PopulateResult()
    {
        if (selectedPdfPath is null)
            return;

        string profile = SelectedProfile();
        byte[] digest = ComputeCombinedDigest(nameBox.Text.Trim(), profile, selectedPdfBytes);
        currentHash25 = Convert.ToHexString(digest)[..25];
        currentDocId = $"PV-{Convert.ToHexString(digest)[25..33]}";

        string headerText = ExtractPdfHeader(selectedPdfBytes);
        var info = new FileInfo(selectedPdfPath);

        detailsLabel.Text =
            $"Label Name:    {nameBox.Text.Trim()}\n" +
            $"PDF Document:  {info.Name}\n" +
            $"File Size:     {info.Length:N0} bytes ({info.Length / 1024.0:F1} KB)\n" +
            $"PDF Header:    {headerText}\n" +
            $"Module:        {profile}\n" +
            $"Document ID:   {currentDocId}\n" +
            $"Company:       {Program.CompanyName}  |  Tool Version: {Program.ToolVersion}\n" +
            $"Completed At:  {DateTime.Now:yyyy-MM-dd HH:mm:ss}";

        hashBox.Text = currentHash25;
        resultPanel.Visible = true;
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

    private void CopyHash()
    {
        if (string.IsNullOrEmpty(currentHash25))
        {
            MessageBox.Show(this, "No hash generated yet.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Clipboard.SetText(currentHash25);
        statusLabel.Text = "25-digit hash copied to clipboard.";
    }

    private void CopyDetails()
    {
        if (!resultPanel.Visible)
        {
            MessageBox.Show(this, "No completed details to copy.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Clipboard.SetText($"{detailsLabel.Text}\n25-Digit Hash: {currentHash25}");
        statusLabel.Text = "Document details copied to clipboard.";
    }

    private void ExportSummary()
    {
        if (!resultPanel.Visible)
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
        statusLabel.Text = $"Exported summary to {Path.GetFileName(dlg.FileName)}";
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
        timerLabel.Text = "00:00 / 03:00";
        resultPanel.Visible = false;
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
            valid ? $"Valid PDF signature detected: {hdr}" : $"Non-standard header detected: {hdr}",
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

        analyzerForm = new AnalyzerForm(selectedPdfPath, selectedPdfBytes);
        analyzerForm.Show(this);
    }

    private void ShowAbout()
    {
        MessageBox.Show(
            this,
            $"{Program.AppHeading}\n\n" +
            $"Company: {Program.CompanyName}\n" +
            $"Tool Version: {Program.ToolVersion}\n" +
            $"Build ID: {Program.BuildId}\n" +
            $"Signature Hash: {Program.SignatureHash}\n" +
            $"Runtime: .NET {Environment.Version}",
            "About " + Program.AppHeading,
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private static Bitmap CreatePdfIcon(int width, int height)
    {
        var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        int fold = 28;
        Point[] page =
        [
            new(8, 6),
            new(width - fold - 8, 6),
            new(width - 8, fold + 6),
            new(width - 8, height - 8),
            new(8, height - 8)
        ];

        using var pageBrush = new SolidBrush(Color.White);
        using var borderPen = new Pen(Color.FromArgb(185, 45, 45), 3);
        g.FillPolygon(pageBrush, page);
        g.DrawPolygon(borderPen, page);

        Point[] corner =
        [
            new(width - fold - 8, 6),
            new(width - fold - 8, fold + 6),
            new(width - 8, fold + 6)
        ];
        using var foldBrush = new SolidBrush(Color.FromArgb(242, 224, 224));
        g.FillPolygon(foldBrush, corner);
        g.DrawPolygon(borderPen, corner);

        var banner = new Rectangle(12, height / 2 - 14, width - 24, 38);
        using var redBrush = new SolidBrush(Color.FromArgb(204, 36, 36));
        g.FillRectangle(redBrush, banner);

        using var font = new Font("Segoe UI", 18F, FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("PDF", font, Brushes.White, banner, sf);

        using var linePen = new Pen(Color.FromArgb(200, 200, 200), 2);
        for (int y = banner.Bottom + 14; y < height - 18; y += 10)
            g.DrawLine(linePen, 20, y, width - 24, y);

        return bmp;
    }
}

internal sealed class AnalyzerForm : Form
{
    private readonly TextBox filterBox = new() { Width = 240, PlaceholderText = "Filter by token or hex (e.g. obj, 1F, B7)..." };
    private readonly Button pauseBtn = new() { Text = "Pause", AutoSize = true };
    private readonly Button exportBtn = new() { Text = "Export Capture...", AutoSize = true };
    private readonly DataGridView packetGrid = new();
    private readonly TreeView detailTree = new();
    private readonly RichTextBox hexPane = new();
    private readonly System.Windows.Forms.Timer streamTimer = new() { Interval = 750 };

    private readonly List<FrameRecord> allFrames = [];
    private byte[] sourceBytes = [];
    private int frameCounter;
    private int byteCursor;
    private string sourceName = "Default PDF Stream";

    private sealed record FrameRecord(
        int No,
        string Time,
        string Segment,
        string Tag,
        int Length,
        string Info,
        byte[] Payload);

    private static readonly string[] PdfTokens =
    [
        "%PDF-1.7", "obj << /Type /Catalog >>", "/Pages 2 0 R",
        "/Filter /FlateDecode", "stream", "endstream",
        "xref", "trailer << /Size 14 >>", "startxref", "%%EOF"
    ];

    public AnalyzerForm(string? pdfPath, byte[] pdfBytes)
    {
        Text = $"Analyze — {Program.AppHeading} Packet & PDF Inspector";
        Icon = Program.AppIcon;
        Size = new Size(1060, 680);
        MinimumSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 38,
            Padding = new Padding(6, 5, 6, 4),
            BackColor = SystemColors.Control
        };
        toolbar.Controls.Add(new Label { Text = "Display Filter:", AutoSize = true, Margin = new Padding(4, 6, 6, 0) });
        toolbar.Controls.Add(filterBox);
        toolbar.Controls.Add(pauseBtn);
        toolbar.Controls.Add(exportBtn);

        packetGrid.Dock = DockStyle.Fill;
        packetGrid.ReadOnly = true;
        packetGrid.AllowUserToAddRows = false;
        packetGrid.AllowUserToDeleteRows = false;
        packetGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        packetGrid.MultiSelect = false;
        packetGrid.RowHeadersVisible = false;
        packetGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        packetGrid.BackgroundColor = Color.White;
        packetGrid.Font = new Font("Consolas", 9F);
        packetGrid.Columns.Add("no", "No.");
        packetGrid.Columns.Add("time", "Time");
        packetGrid.Columns.Add("segment", "Source");
        packetGrid.Columns.Add("tag", "Protocol");
        packetGrid.Columns.Add("len", "Length");
        packetGrid.Columns.Add("info", "PDF Structure / Code");
        packetGrid.Columns[0].FillWeight = 45;
        packetGrid.Columns[1].FillWeight = 85;
        packetGrid.Columns[2].FillWeight = 110;
        packetGrid.Columns[3].FillWeight = 75;
        packetGrid.Columns[4].FillWeight = 60;
        packetGrid.Columns[5].FillWeight = 240;

        detailTree.Dock = DockStyle.Fill;
        detailTree.Font = new Font("Consolas", 9.5F);

        hexPane.Dock = DockStyle.Fill;
        hexPane.ReadOnly = true;
        hexPane.WordWrap = false;
        hexPane.Font = new Font("Consolas", 9.5F);
        hexPane.BackColor = Color.FromArgb(245, 249, 255);
        hexPane.ForeColor = Color.FromArgb(16, 36, 82);

        var bottomSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 155
        };
        bottomSplit.Panel1.Controls.Add(detailTree);
        bottomSplit.Panel2.Controls.Add(hexPane);

        var mainSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 260
        };
        mainSplit.Panel1.Controls.Add(packetGrid);
        mainSplit.Panel2.Controls.Add(bottomSplit);

        Controls.Add(mainSplit);
        Controls.Add(toolbar);

        LoadPdfData(pdfPath, pdfBytes);

        filterBox.TextChanged += (_, _) => RebuildGrid();
        packetGrid.SelectionChanged += (_, _) => ShowSelectedFrame();
        pauseBtn.Click += (_, _) => ToggleStream();
        exportBtn.Click += (_, _) => ExportCapture();
        streamTimer.Tick += (_, _) => AppendNextFrame();
        FormClosed += (_, _) =>
        {
            streamTimer.Stop();
            streamTimer.Dispose();
        };

        for (int i = 0; i < 10; i++)
            AppendNextFrame();

        streamTimer.Start();
    }

    public void LoadPdfData(string? pdfPath, byte[] pdfBytes)
    {
        sourceName = string.IsNullOrEmpty(pdfPath) ? "PDF-Core-Stream" : Path.GetFileName(pdfPath);
        sourceBytes = pdfBytes.Length > 0 ? pdfBytes : Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n");
        byteCursor = 0;
    }

    private void AppendNextFrame()
    {
        frameCounter++;
        int chunkLen = 32;
        byte[] payload = new byte[chunkLen];

        if (sourceBytes.Length > 0)
        {
            for (int i = 0; i < chunkLen; i++)
                payload[i] = sourceBytes[(byteCursor + i) % sourceBytes.Length];

            byteCursor = (byteCursor + 16) % sourceBytes.Length;
        }

        payload[0] = 0x00;
        payload[1] = 0x1F;
        payload[2] = 0xB7;
        payload[3] = (byte)(frameCounter & 0xFF);

        string token = PdfTokens[(frameCounter - 1) % PdfTokens.Length];
        string hexPreview = $"{payload[0]:X2} {payload[1]:X2} {payload[2]:X2} {payload[4]:X2} {payload[5]:X2}";

        var frame = new FrameRecord(
            frameCounter,
            DateTime.Now.ToString("HH:mm:ss.fff"),
            sourceName,
            "PDF-HEX",
            payload.Length,
            $"{token}  [{hexPreview}]",
            payload);

        allFrames.Add(frame);
        if (allFrames.Count > 500)
            allFrames.RemoveAt(0);

        if (MatchesFilter(frame))
        {
            int idx = packetGrid.Rows.Add(frame.No, frame.Time, frame.Segment, frame.Tag, frame.Length, frame.Info);
            packetGrid.Rows[idx].Tag = frame;
            if (idx % 2 == 1)
                packetGrid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(242, 248, 243);
        }

        if (packetGrid.SelectedRows.Count == 0 && packetGrid.Rows.Count > 0)
            packetGrid.Rows[0].Selected = true;
    }

    private bool MatchesFilter(FrameRecord frame)
    {
        string q = filterBox.Text.Trim();
        if (string.IsNullOrEmpty(q))
            return true;

        return frame.Info.Contains(q, StringComparison.OrdinalIgnoreCase)
            || frame.Segment.Contains(q, StringComparison.OrdinalIgnoreCase)
            || BitConverter.ToString(frame.Payload).Replace("-", " ").Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildGrid()
    {
        packetGrid.Rows.Clear();
        foreach (var frame in allFrames.Where(MatchesFilter))
        {
            int idx = packetGrid.Rows.Add(frame.No, frame.Time, frame.Segment, frame.Tag, frame.Length, frame.Info);
            packetGrid.Rows[idx].Tag = frame;
        }
    }

    private void ShowSelectedFrame()
    {
        if (packetGrid.SelectedRows.Count == 0 || packetGrid.SelectedRows[0].Tag is not FrameRecord frame)
            return;

        detailTree.BeginUpdate();
        detailTree.Nodes.Clear();

        var root = detailTree.Nodes.Add($"Frame {frame.No}: {frame.Length} bytes captured at {frame.Time}");
        root.Nodes.Add($"Source Document: {frame.Segment}");
        root.Nodes.Add($"Protocol Tag: {frame.Tag}");
        root.Nodes.Add($"Company: {Program.CompanyName} ({Program.ToolVersion})");

        var pdfNode = detailTree.Nodes.Add($"PDF Stream Segment: {frame.Info}");
        pdfNode.Nodes.Add($"Header Signature: {frame.Payload[0]:X2} {frame.Payload[1]:X2} {frame.Payload[2]:X2}");
        pdfNode.Nodes.Add($"Sequence Byte: 0x{frame.Payload[3]:X2}");
        pdfNode.Nodes.Add($"Checksum (SHA-256 prefix): {Convert.ToHexString(SHA256.HashData(frame.Payload))[..16]}");
        detailTree.ExpandAll();
        detailTree.EndUpdate();

        hexPane.Text = FormatHexDump(frame.Payload);
    }

    private static string FormatHexDump(byte[] bytes)
    {
        var sb = new StringBuilder();
        for (int offset = 0; offset < bytes.Length; offset += 16)
        {
            int count = Math.Min(16, bytes.Length - offset);
            sb.Append($"{offset:X4}   ");
            for (int i = 0; i < 16; i++)
                sb.Append(i < count ? $"{bytes[offset + i]:X2} " : "   ");

            sb.Append("  ");
            for (int i = 0; i < count; i++)
            {
                byte b = bytes[offset + i];
                sb.Append(b is >= 32 and <= 126 ? (char)b : '.');
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private void ToggleStream()
    {
        if (streamTimer.Enabled)
        {
            streamTimer.Stop();
            pauseBtn.Text = "Resume";
        }
        else
        {
            streamTimer.Start();
            pauseBtn.Text = "Pause";
        }
    }

    private void ExportCapture()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Log file (*.txt)|*.txt",
            FileName = "pdfvert_analysis.txt"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var lines = allFrames.Select(f =>
            $"#{f.No} [{f.Time}] {f.Segment} | {f.Tag} | {f.Info} | {BitConverter.ToString(f.Payload).Replace("-", " ")}");
        File.WriteAllLines(dlg.FileName, lines, Encoding.UTF8);
        MessageBox.Show(this, "Analysis capture exported.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
