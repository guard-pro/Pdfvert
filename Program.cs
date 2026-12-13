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

    public static Image SmallIcon(Icon icon) =>
        new Bitmap(icon.ToBitmap(), new Size(16, 16));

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
        Height = 26;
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
        TextRenderer.DrawText(
            e.Graphics,
            $"{pct}%",
            Font,
            rect,
            pct > 52 ? Color.White : Color.Black,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class CustomModuleForm : Form
{
    private readonly TextBox nameBox = new() { Dock = DockStyle.Fill };
    private readonly RichTextBox codeBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 10F),
        AcceptsTab = true,
        WordWrap = false
    };

    public string ModuleName => nameBox.Text.Trim();
    public string ModuleCode => codeBox.Text;

    public CustomModuleForm()
    {
        Text = "Custom + — Add Module Code";
        Icon = Program.AppIcon;
        Size = new Size(520, 440);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9.5F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 5
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label { Text = "Custom Module Name:", AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
        layout.Controls.Add(nameBox, 0, 1);
        layout.Controls.Add(new Label { Text = "Module Code (attached to PDF record):", AutoSize = true, Margin = new Padding(0, 8, 0, 4) }, 0, 2);
        layout.Controls.Add(codeBox, 0, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        var saveBtn = new Button
        {
            Text = "Save & Add",
            AutoSize = true,
            Image = Program.SmallIcon(SystemIcons.Information),
            TextImageRelation = TextImageRelation.ImageBeforeText
        };
        var cancelBtn = new Button
        {
            Text = "Cancel",
            AutoSize = true,
            DialogResult = DialogResult.Cancel
        };

        saveBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                MessageBox.Show(this, "Enter a name for the custom module.", "Custom +", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                nameBox.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(codeBox.Text))
            {
                MessageBox.Show(this, "Write code before saving.", "Custom +", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
    private const int DurationSeconds = 180;

    private readonly TextBox nameBox = new() { Dock = DockStyle.Fill };
    private readonly TextBox filePathBox = new() { Dock = DockStyle.Fill, ReadOnly = true };
    private readonly Button uploadBtn = new()
    {
        Text = "Upload PDF",
        AutoSize = true,
        Image = Program.SmallIcon(SystemIcons.Application),
        TextImageRelation = TextImageRelation.ImageBeforeText
    };

    private readonly Button moduleSelectBtn = new()
    {
        Text = "Module: Hertex  ▼",
        Dock = DockStyle.Fill,
        Height = 32,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(8, 0, 8, 0),
        Image = Program.SmallIcon(SystemIcons.Shield),
        TextImageRelation = TextImageRelation.ImageBeforeText
    };

    private readonly ContextMenuStrip moduleMenu = new();
    private readonly Dictionary<string, string> customModules = new(StringComparer.OrdinalIgnoreCase);
    private string selectedModule = "Hertex";

    private readonly Button startBtn = new()
    {
        Text = "Start",
        Width = 86,
        Height = 32,
        Image = Program.SmallIcon(SystemIcons.WinLogo),
        TextImageRelation = TextImageRelation.ImageBeforeText
    };
    private readonly Button cancelBtn = new()
    {
        Text = "Cancel",
        Width = 76,
        Height = 32,
        Enabled = false
    };

    private readonly GreenProgressBar progressBar = new() { Dock = DockStyle.Fill, Maximum = DurationSeconds };
    private readonly Label timerLabel = new() { Text = "00:00 / 03:00", AutoSize = true };

    private readonly Panel resultPanel = new()
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(249, 251, 250),
        Visible = false,
        Padding = new Padding(12)
    };

    private readonly PictureBox pdfIconBox = new()
    {
        Size = new Size(108, 136),
        SizeMode = PictureBoxSizeMode.CenterImage
    };

    private readonly Label detailsLabel = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 8.8F)
    };

    private readonly TextBox hashBox = new()
    {
        ReadOnly = true,
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9.5F, FontStyle.Bold),
        BackColor = Color.White
    };

    private readonly Button copyHashBtn = new()
    {
        Text = "Copy Hash",
        AutoSize = true,
        Image = Program.SmallIcon(SystemIcons.Information),
        TextImageRelation = TextImageRelation.ImageBeforeText
    };

    private readonly Button saveTaggedPdfBtn = new()
    {
        Text = "Save Output PDF",
        AutoSize = true,
        Image = Program.SmallIcon(SystemIcons.Application),
        TextImageRelation = TextImageRelation.ImageBeforeText
    };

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
        Size = new Size(500, 720);
        MinimumSize = Size;
        MaximumSize = Size;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        var menu = BuildMenuStrip();
        MainMenuStrip = menu;

        RebuildModuleMenu();

        var heading = new Label
        {
            Text = Program.AppHeading,
            Dock = DockStyle.Top,
            Height = 42,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 52, 38),
            BackColor = Color.FromArgb(240, 246, 242),
            Padding = new Padding(12, 8, 12, 6),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 7
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Row 0-1: Name
        root.Controls.Add(new Label { Text = "Document Name:", AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
        root.Controls.Add(nameBox, 0, 1);

        // Row 2-3: Upload PDF
        root.Controls.Add(new Label { Text = "Upload PDF:", AutoSize = true, Margin = new Padding(0, 8, 0, 4) }, 0, 2);
        var uploadRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        uploadRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        uploadRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        uploadRow.Controls.Add(filePathBox, 0, 0);
        uploadRow.Controls.Add(uploadBtn, 1, 0);
        root.Controls.Add(uploadRow, 0, 3);

        // Row 4: Single Module Selector Button + Start + Cancel
        var actionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = new Padding(0, 8, 0, 4) };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.Controls.Add(moduleSelectBtn, 0, 0);
        actionRow.Controls.Add(startBtn, 1, 0);
        actionRow.Controls.Add(cancelBtn, 2, 0);
        root.Controls.Add(actionRow, 0, 4);

        // Row 5: Green 3-minute progress bar + timer
        var progressLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 4, 0, 6) };
        progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        progressLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        progressLayout.Controls.Add(progressBar, 0, 0);
        progressLayout.Controls.Add(timerLabel, 0, 1);
        root.Controls.Add(progressLayout, 0, 5);

        // Row 6: Result card (big PDF icon on left, details on right, 25-digit hash below)
        pdfIconBox.Image = CreatePdfIcon(100, 128);
        var resultGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3
        };
        resultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
        resultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        resultGrid.Controls.Add(pdfIconBox, 0, 0);
        resultGrid.Controls.Add(detailsLabel, 1, 0);

        var hashLabel = new Label { Text = "25-Digit Hash:", AutoSize = true, Margin = new Padding(0, 8, 0, 4) };
        resultGrid.Controls.Add(hashLabel, 0, 1);
        resultGrid.SetColumnSpan(hashLabel, 2);

        var hashBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, AutoSize = true };
        hashBar.Controls.Add(hashBox, 0, 0);
        var hashActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        hashActions.Controls.Add(copyHashBtn);
        hashActions.Controls.Add(saveTaggedPdfBtn);
        hashBar.Controls.Add(hashActions, 0, 1);

        resultGrid.Controls.Add(hashBar, 0, 2);
        resultGrid.SetColumnSpan(hashBar, 2);

        resultPanel.Controls.Add(resultGrid);
        root.Controls.Add(resultPanel, 0, 6);

        statusStrip.Items.Add(statusLabel);

        Controls.Add(root);
        Controls.Add(heading);
        Controls.Add(statusStrip);
        Controls.Add(menu);

        uploadBtn.Click += (_, _) => OpenPdf();
        moduleSelectBtn.Click += (_, _) => moduleMenu.Show(moduleSelectBtn, new Point(0, moduleSelectBtn.Height));
        startBtn.Click += (_, _) => StartProcessing();
        cancelBtn.Click += (_, _) => CancelProcessing();
        copyHashBtn.Click += (_, _) => CopyHash();
        saveTaggedPdfBtn.Click += (_, _) => SaveOutputPdf();
        processTimer.Tick += (_, _) => OnTimerTick();
        FormClosed += (_, _) => analyzerForm?.Close();
    }

    private MenuStrip BuildMenuStrip()
    {
        var menu = new MenuStrip();

        var fileMenu = new ToolStripMenuItem("File");
        fileMenu.DropDownItems.Add(MenuItem("Upload PDF...", OpenPdf, SystemIcons.Application));
        fileMenu.DropDownItems.Add(MenuItem("Save Output PDF...", SaveOutputPdf, SystemIcons.Information));
        fileMenu.DropDownItems.Add(MenuItem("Export Summary (.txt)...", ExportSummary, SystemIcons.Information));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(MenuItem("Exit", Close, SystemIcons.Error));

        var editMenu = new ToolStripMenuItem("Edit");
        editMenu.DropDownItems.Add(MenuItem("Copy 25-Digit Hash", CopyHash, SystemIcons.Information));
        editMenu.DropDownItems.Add(MenuItem("Copy Details", CopyDetails, SystemIcons.Information));
        editMenu.DropDownItems.Add(MenuItem("Add Custom + Code...", OpenCustomModuleDialog, SystemIcons.Shield));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(MenuItem("Clear Form", ClearForm, SystemIcons.Warning));

        var analyzeItem = MenuItem("Analyze", OpenAnalyzer, SystemIcons.Shield);

        var toolsMenu = new ToolStripMenuItem("Tools");
        toolsMenu.DropDownItems.Add(MenuItem("Verify PDF Header", VerifyHeader, SystemIcons.Information));
        toolsMenu.DropDownItems.Add(MenuItem("Recalculate Hash", RecalculateHash, SystemIcons.WinLogo));

        var aboutItem = MenuItem("About", ShowAbout, SystemIcons.Information);

        menu.Items.AddRange([fileMenu, editMenu, analyzeItem, toolsMenu, aboutItem]);
        return menu;
    }

    private static ToolStripMenuItem MenuItem(string text, Action action, Icon? icon = null)
    {
        var item = new ToolStripMenuItem(text);
        if (icon is not null)
            item.Image = Program.SmallIcon(icon);
        item.Click += (_, _) => action();
        return item;
    }

    private void RebuildModuleMenu()
    {
        moduleMenu.Items.Clear();
        string[] builtIn = ["Hertex", "Quasar", "Nerdales", "Minicod", "Gv Tool"];

        foreach (string mod in builtIn)
            moduleMenu.Items.Add(CreateModuleMenuItem(mod, SystemIcons.Application));

        if (customModules.Count > 0)
        {
            moduleMenu.Items.Add(new ToolStripSeparator());
            foreach (string customName in customModules.Keys)
                moduleMenu.Items.Add(CreateModuleMenuItem(customName, SystemIcons.Shield));
        }

        moduleMenu.Items.Add(new ToolStripSeparator());
        moduleMenu.Items.Add(MenuItem("Custom +", OpenCustomModuleDialog, SystemIcons.WinLogo));
    }

    private ToolStripMenuItem CreateModuleMenuItem(string name, Icon icon)
    {
        var item = new ToolStripMenuItem(name)
        {
            Image = Program.SmallIcon(icon),
            Checked = string.Equals(selectedModule, name, StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) => SelectModule(name);
        return item;
    }

    private void SelectModule(string name)
    {
        selectedModule = name;
        moduleSelectBtn.Text = $"Module: {selectedModule}  ▼";
        RebuildModuleMenu();
        statusLabel.Text = $"Selected module: {selectedModule}";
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
            statusLabel.Text = $"Custom module '{dlg.ModuleName}' added to PDF.";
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
            MessageBox.Show(this, "Enter a document name first.", Program.AppHeading, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        statusLabel.Text = $"Processing with {selectedModule}...";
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
            statusLabel.Text = $"Completed — {selectedModule} hash ready.";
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
        currentHash25 = Convert.ToHexString(digest)[..25];
        currentDocId = $"PV-{Convert.ToHexString(digest)[25..33]}";

        string headerText = ExtractPdfHeader(outputBytes);
        string customInfo = customModules.TryGetValue(selectedModule, out string? code)
            ? $"Custom Code:   {code.Length} chars attached\n"
            : "";

        detailsLabel.Text =
            $"Name:          {nameBox.Text.Trim()}\n" +
            $"PDF File:      {Path.GetFileName(selectedPdfPath)}\n" +
            $"Size:          {outputBytes.Length:N0} bytes\n" +
            $"Header:        {headerText}\n" +
            $"Module:        {selectedModule}\n" +
            customInfo +
            $"Document ID:   {currentDocId}\n" +
            $"Company:       {Program.CompanyName} ({Program.ToolVersion})\n" +
            $"Timestamp:     {DateTime.Now:yyyy-MM-dd HH:mm:ss}";

        hashBox.Text = currentHash25;
        resultPanel.Visible = true;
        analyzerForm?.LoadPdfData(selectedPdfPath, outputBytes);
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
        statusLabel.Text = $"Saved PDF: {Path.GetFileName(dlg.FileName)}";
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

        analyzerForm = new AnalyzerForm(selectedPdfPath, BuildTaggedPdfBytes());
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

        int fold = 24;
        Point[] page =
        [
            new(6, 4),
            new(width - fold - 6, 4),
            new(width - 6, fold + 4),
            new(width - 6, height - 6),
            new(6, height - 6)
        ];

        using var pageBrush = new SolidBrush(Color.White);
        using var borderPen = new Pen(Color.FromArgb(185, 45, 45), 3);
        g.FillPolygon(pageBrush, page);
        g.DrawPolygon(borderPen, page);

        Point[] corner =
        [
            new(width - fold - 6, 4),
            new(width - fold - 6, fold + 4),
            new(width - 6, fold + 4)
        ];
        using var foldBrush = new SolidBrush(Color.FromArgb(242, 224, 224));
        g.FillPolygon(foldBrush, corner);
        g.DrawPolygon(borderPen, corner);

        var banner = new Rectangle(10, height / 2 - 14, width - 20, 34);
        using var redBrush = new SolidBrush(Color.FromArgb(204, 36, 36));
        g.FillRectangle(redBrush, banner);

        using var font = new Font("Segoe UI", 16F, FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("PDF", font, Brushes.White, banner, sf);

        using var linePen = new Pen(Color.FromArgb(200, 200, 200), 2);
        for (int y = banner.Bottom + 12; y < height - 14; y += 9)
            g.DrawLine(linePen, 16, y, width - 20, y);

        return bmp;
    }
}

internal sealed class AnalyzerForm : Form
{
    private readonly TextBox filterBox = new() { Width = 220, PlaceholderText = "Display filter (e.g. SHA256, 1F, B7, xref)..." };
    private readonly ComboBox protoBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 105 };
    private readonly Button captureBtn = new() { Text = "Pause", AutoSize = true };
    private readonly Button clearBtn = new() { Text = "Clear", AutoSize = true };
    private readonly Button copyHexBtn = new() { Text = "Copy Hex", AutoSize = true };
    private readonly Button copyHashBtn = new() { Text = "Copy Hash", AutoSize = true };
    private readonly Button exportBtn = new() { Text = "Export...", AutoSize = true };

    private readonly DataGridView packetGrid = new();
    private readonly TreeView detailTree = new();
    private readonly RichTextBox hexPane = new();
    private readonly StatusStrip statusBar = new();
    private readonly ToolStripStatusLabel statusLabel = new();
    private readonly System.Windows.Forms.Timer streamTimer = new() { Interval = 650 };

    private readonly List<FrameRecord> allFrames = [];
    private byte[] sourceBytes = [];
    private int frameCounter;
    private int byteCursor;
    private string sourceName = "PDF-Core-Stream";

    private sealed record FrameRecord(
        int No,
        string Time,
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

    private static readonly (string Protocol, string Token, Color RowColor)[] StreamStages =
    [
        ("PDF-OBJ", "%PDF-1.7 Header & Catalog", Color.FromArgb(232, 248, 232)),
        ("SHA256",  "SHA-256 Digest Verification Block", Color.FromArgb(236, 234, 252)),
        ("STREAM",  "/Filter /FlateDecode Stream Chunk", Color.FromArgb(230, 242, 255)),
        ("XREF",    "xref Table Offset Alignment", Color.FromArgb(255, 249, 224)),
        ("MD5",     "MD5 Frame Checksum Segment", Color.FromArgb(245, 240, 250)),
        ("CRC32",   "CRC-32 Integrity Trailer %%EOF", Color.FromArgb(242, 242, 242))
    ];

    public AnalyzerForm(string? pdfPath, byte[] pdfBytes)
    {
        Text = $"Analyze — {Program.AppHeading} Packet & Hash Inspector";
        Icon = Program.AppIcon;
        Size = new Size(1120, 700);
        MinimumSize = new Size(900, 540);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);

        protoBox.Items.AddRange(["All", "PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5", "CRC32"]);
        protoBox.SelectedIndex = 0;

        captureBtn.Image = Program.SmallIcon(SystemIcons.Information);
        captureBtn.TextImageRelation = TextImageRelation.ImageBeforeText;
        clearBtn.Image = Program.SmallIcon(SystemIcons.Warning);
        clearBtn.TextImageRelation = TextImageRelation.ImageBeforeText;
        copyHashBtn.Image = Program.SmallIcon(SystemIcons.Shield);
        copyHashBtn.TextImageRelation = TextImageRelation.ImageBeforeText;
        exportBtn.Image = Program.SmallIcon(SystemIcons.Application);
        exportBtn.TextImageRelation = TextImageRelation.ImageBeforeText;

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            Padding = new Padding(6, 5, 6, 4),
            BackColor = SystemColors.Control
        };
        toolbar.Controls.Add(new Label { Text = "Filter:", AutoSize = true, Margin = new Padding(4, 6, 4, 0) });
        toolbar.Controls.Add(filterBox);
        toolbar.Controls.Add(protoBox);
        toolbar.Controls.Add(captureBtn);
        toolbar.Controls.Add(clearBtn);
        toolbar.Controls.Add(copyHexBtn);
        toolbar.Controls.Add(copyHashBtn);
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
        packetGrid.Font = new Font("Consolas", 8.8F);
        packetGrid.Columns.Add("no", "No.");
        packetGrid.Columns.Add("time", "Time");
        packetGrid.Columns.Add("src", "Source");
        packetGrid.Columns.Add("dst", "Destination");
        packetGrid.Columns.Add("proto", "Protocol");
        packetGrid.Columns.Add("len", "Length");
        packetGrid.Columns.Add("hash", "SHA-256 Prefix");
        packetGrid.Columns.Add("info", "PDF Code / Hash Info");
        packetGrid.Columns[0].FillWeight = 42;
        packetGrid.Columns[1].FillWeight = 82;
        packetGrid.Columns[2].FillWeight = 110;
        packetGrid.Columns[3].FillWeight = 95;
        packetGrid.Columns[4].FillWeight = 72;
        packetGrid.Columns[5].FillWeight = 52;
        packetGrid.Columns[6].FillWeight = 125;
        packetGrid.Columns[7].FillWeight = 220;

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
            SplitterDistance = 180
        };
        bottomSplit.Panel1.Controls.Add(detailTree);
        bottomSplit.Panel2.Controls.Add(hexPane);

        var mainSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 265
        };
        mainSplit.Panel1.Controls.Add(packetGrid);
        mainSplit.Panel2.Controls.Add(bottomSplit);

        statusBar.Items.Add(statusLabel);

        Controls.Add(mainSplit);
        Controls.Add(statusBar);
        Controls.Add(toolbar);

        LoadPdfData(pdfPath, pdfBytes);

        filterBox.TextChanged += (_, _) => RebuildGrid();
        protoBox.SelectedIndexChanged += (_, _) => RebuildGrid();
        packetGrid.SelectionChanged += (_, _) => ShowSelectedFrame();
        captureBtn.Click += (_, _) => ToggleStream();
        clearBtn.Click += (_, _) => ClearFrames();
        copyHexBtn.Click += (_, _) => CopySelectedHex();
        copyHashBtn.Click += (_, _) => CopySelectedHash();
        exportBtn.Click += (_, _) => ExportCapture();
        streamTimer.Tick += (_, _) => AppendNextFrame();
        FormClosed += (_, _) =>
        {
            streamTimer.Stop();
            streamTimer.Dispose();
        };

        for (int i = 0; i < 12; i++)
            AppendNextFrame();

        streamTimer.Start();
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
            DateTime.Now.ToString("HH:mm:ss.fff"),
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
            AddGridRow(frame, stage.RowColor);

        if (packetGrid.SelectedRows.Count == 0 && packetGrid.Rows.Count > 0)
            packetGrid.Rows[0].Selected = true;

        UpdateStatus();
    }

    private void AddGridRow(FrameRecord frame, Color rowColor)
    {
        int idx = packetGrid.Rows.Add(
            frame.No,
            frame.Time,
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
            Color color = StreamStages.First(s => s.Protocol == frame.Protocol).RowColor;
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

        var frameNode = detailTree.Nodes.Add($"Frame {frame.No}: {frame.Length} bytes on wire ({frame.Length * 8} bits) — {frame.Time}");
        frameNode.Nodes.Add($"Source Document: {frame.Source}");
        frameNode.Nodes.Add($"Destination Endpoint: {frame.Destination}");
        frameNode.Nodes.Add($"Protocol Layer: {frame.Protocol}");
        frameNode.Nodes.Add($"Company: {Program.CompanyName}  |  Tool Version: {Program.ToolVersion}");

        var pdfNode = detailTree.Nodes.Add($"PDF Protocol Dissection: {frame.Info}");
        pdfNode.Nodes.Add($"Lead Signature Bytes: {frame.Payload[0]:X2} {frame.Payload[1]:X2} {frame.Payload[2]:X2}");
        pdfNode.Nodes.Add($"Sequence Counter: 0x{frame.Payload[3]:X2}");
        pdfNode.Nodes.Add($"ASCII Preview: {ExtractAsciiPreview(frame.Payload, 28)}");

        var hashNode = detailTree.Nodes.Add("Cryptographic Hash & Checksum Layer");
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

    private void ToggleStream()
    {
        if (streamTimer.Enabled)
        {
            streamTimer.Stop();
            captureBtn.Text = "Resume";
        }
        else
        {
            streamTimer.Start();
            captureBtn.Text = "Pause";
        }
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
            $"#{f.No},{f.Time},{f.Source},{f.Destination},{f.Protocol},{f.Length},{f.Sha256},{f.Md5},{f.Crc32},\"{f.Info}\"");
        File.WriteAllLines(dlg.FileName, lines, Encoding.UTF8);
        MessageBox.Show(this, "Capture exported.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
