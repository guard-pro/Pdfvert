#![windows_subsystem = "windows"]

use eframe::egui::{
    self, Align, Align2, Color32, FontData, FontDefinitions, FontFamily, FontId, Frame, Margin,
    Order, Pos2, Rect, RichText, Rounding, Sense, Stroke, Vec2, ViewportBuilder, ViewportCommand,
    ViewportId, WindowLevel,
};
use md5::Md5;
use sha1::Sha1;
use sha2::{Digest, Sha256};
use std::collections::BTreeMap;
use std::fs;
use std::path::PathBuf;
use std::sync::Arc;
use std::time::{Duration, Instant};

const APP_HEADING: &str = "PDF Vert (Modified v8.2.1)";
const COMPANY_NAME: &str = "Progue V";
const TOOL_VERSION: &str = "v8.1";
const BUILD_ID: &str = "PV-821-49A7C01E";
const SIGNATURE_HASH: &str = "9F4A2C7E1B80D365A1E4C92B7";
const DURATION_SECONDS: f32 = 20.0;

const CANVAS: Color32 = Color32::from_rgb(245, 245, 245);
const CARD: Color32 = Color32::from_rgb(255, 255, 255);
const MENU_BG: Color32 = Color32::from_rgb(240, 240, 240);
const LINE: Color32 = Color32::from_rgb(210, 210, 210);
const INK: Color32 = Color32::from_rgb(20, 20, 20);
const SUB_INK: Color32 = Color32::from_rgb(95, 95, 95);
const HOVER: Color32 = Color32::from_rgb(236, 236, 236);
const GREEN: Color32 = Color32::from_rgb(22, 163, 74);

fn is_windows_dark_mode() -> bool {
    #[cfg(target_os = "windows")]
    {
        use winreg::enums::HKEY_CURRENT_USER;
        use winreg::RegKey;
        let hkcu = RegKey::predef(HKEY_CURRENT_USER);
        if let Ok(key) =
            hkcu.open_subkey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize")
        {
            let val: u32 = key
                .get_value("SystemUsesLightTheme")
                .or_else(|_| key.get_value("AppsUseLightTheme"))
                .unwrap_or(1);
            return val == 0;
        }
    }
    false
}

/// Generates a crisp 32x32 monochrome Linux penguin icon: pure white in Dark Mode, pure black in Light Mode.
fn build_penguin_icon(dark_mode: bool) -> egui::IconData {
    const W: usize = 32;
    const H: usize = 32;
    let mut rgba = vec![0u8; W * H * 4];
    let fg: u8 = if dark_mode { 255 } else { 0 };

    let mut set_px = |x: i32, y: i32, a: u8| {
        if x >= 0 && x < W as i32 && y >= 0 && y < H as i32 {
            let i = ((y as usize) * W + (x as usize)) * 4;
            rgba[i] = fg;
            rgba[i + 1] = fg;
            rgba[i + 2] = fg;
            rgba[i + 3] = a;
        }
    };

    for y in 0..H as i32 {
        for x in 0..W as i32 {
            let fx = x as f32 + 0.5;
            let fy = y as f32 + 0.5;

            let in_head = ((fx - 16.0) / 6.2).powi(2) + ((fy - 8.5) / 5.5).powi(2) <= 1.0;
            let in_body = ((fx - 16.0) / 8.8).powi(2) + ((fy - 19.5) / 9.5).powi(2) <= 1.0;
            let in_belly = ((fx - 16.0) / 5.2).powi(2) + ((fy - 20.5) / 6.6).powi(2) <= 1.0;
            let in_lwing = ((fx - 7.5) / 2.4).powi(2) + ((fy - 19.0) / 5.8).powi(2) <= 1.0;
            let in_rwing = ((fx - 24.5) / 2.4).powi(2) + ((fy - 19.0) / 5.8).powi(2) <= 1.0;
            let in_lfoot = ((fx - 12.2) / 3.2).powi(2) + ((fy - 29.0) / 1.8).powi(2) <= 1.0;
            let in_rfoot = ((fx - 19.8) / 3.2).powi(2) + ((fy - 29.0) / 1.8).powi(2) <= 1.0;
            let in_leye = ((fx - 13.8) / 1.1).powi(2) + ((fy - 7.8) / 1.1).powi(2) <= 1.0;
            let in_reye = ((fx - 18.2) / 1.1).powi(2) + ((fy - 7.8) / 1.1).powi(2) <= 1.0;

            let solid = (in_head || in_body || in_lwing || in_rwing || in_lfoot || in_rfoot)
                && !in_belly
                && !in_leye
                && !in_reye;
            if solid {
                set_px(x, y, 255);
            }
        }
    }

    egui::IconData {
        rgba,
        width: W as u32,
        height: H as u32,
    }
}

fn bold_font(size: f32) -> FontId {
    FontId::new(size, FontFamily::Name("Bold".into()))
}

fn reg_font(size: f32) -> FontId {
    FontId::new(size, FontFamily::Proportional)
}

fn mono_font(size: f32) -> FontId {
    FontId::new(size, FontFamily::Monospace)
}

fn bold_text(s: impl Into<String>, size: f32) -> RichText {
    RichText::new(s).font(bold_font(size)).color(INK)
}

fn sha256_hex(data: &[u8]) -> String {
    let mut h = Sha256::new();
    h.update(data);
    hex_upper(&h.finalize())
}

fn sha1_hex(data: &[u8]) -> String {
    let mut h = Sha1::new();
    h.update(data);
    hex_upper(&h.finalize())
}

fn md5_hex(data: &[u8]) -> String {
    let mut h = Md5::new();
    h.update(data);
    hex_upper(&h.finalize())
}

fn crc32_hex(data: &[u8]) -> String {
    let mut h = crc32fast::Hasher::new();
    h.update(data);
    format!("{:08X}", h.finalize())
}

fn hex_upper(bytes: &[u8]) -> String {
    let mut out = String::with_capacity(bytes.len() * 2);
    for b in bytes {
        out.push_str(&format!("{:02X}", b));
    }
    out
}

/// Deterministic 25-character mixed hash (`-`, UPPERCASE, lowercase, digits) in `4-4-4-4-5` format.
fn compute_mixed_25_hash(data: &[u8], name: &str, module: &str, custom_code: &str) -> String {
    let mut h = Sha256::new();
    h.update(data);
    h.update(b"|");
    h.update(name.as_bytes());
    h.update(b"|");
    h.update(module.as_bytes());
    h.update(b"|");
    h.update(custom_code.as_bytes());
    h.update(b"|");
    h.update(SIGNATURE_HASH.as_bytes());
    let digest = h.finalize();

    const UPPER: &[u8] = b"ABCDEFGHJKLMNPQRSTUVWXYZ";
    const LOWER: &[u8] = b"abcdefghijkmnopqrstuvwxyz";
    const DIGIT: &[u8] = b"0123456789";
    const ALL: &[u8] = b"ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789";

    let mut raw = Vec::with_capacity(21);
    for i in 0..21usize {
        let b = digest[i % digest.len()] as usize;
        let ch = match i % 4 {
            0 => UPPER[b % UPPER.len()],
            1 => LOWER[b % LOWER.len()],
            2 => DIGIT[b % DIGIT.len()],
            _ => ALL[b % ALL.len()],
        };
        raw.push(ch as char);
    }

    format!(
        "{}-{}-{}-{}-{}",
        raw[0..4].iter().collect::<String>(),
        raw[4..8].iter().collect::<String>(),
        raw[8..12].iter().collect::<String>(),
        raw[12..16].iter().collect::<String>(),
        raw[16..21].iter().collect::<String>(),
    )
}

fn format_size(len: usize) -> String {
    if len < 1024 {
        format!("{} B", len)
    } else if len < 1024 * 1024 {
        format!("{:.2} KB ({} bytes)", len as f64 / 1024.0, len)
    } else {
        format!("{:.2} MB ({} bytes)", len as f64 / (1024.0 * 1024.0), len)
    }
}

fn pdf_header_str(bytes: &[u8]) -> String {
    if bytes.starts_with(b"%PDF-") {
        let end = bytes
            .iter()
            .take(16)
            .position(|&b| b == b'\r' || b == b'\n')
            .unwrap_or_else(|| bytes.len().min(10));
        String::from_utf8_lossy(&bytes[..end]).to_string()
    } else {
        "Non-standard header".to_string()
    }
}

fn build_output_pdf(original: &[u8], module: &str, custom_code: &str, hash25: &str) -> Vec<u8> {
    let mut out = original.to_vec();
    let mut footer = format!(
        "\n% PDFVert-Module: {}\n% PDFVert-Build: {}\n% PDFVert-Hash: {}\n",
        module, BUILD_ID, hash25
    );
    if !custom_code.trim().is_empty() {
        for line in custom_code.lines() {
            footer.push_str("% ");
            footer.push_str(line);
            footer.push('\n');
        }
    }
    out.extend_from_slice(footer.as_bytes());
    out
}

fn copy_to_clipboard(text: &str) {
    if let Ok(mut cb) = arboard::Clipboard::new() {
        let _ = cb.set_text(text.to_string());
    }
}

#[derive(Clone)]
struct PacketFrame {
    no: usize,
    source: String,
    destination: String,
    protocol: String,
    length: usize,
    sha256_prefix: String,
    info: String,
    sha256_full: String,
    sha1_full: String,
    md5_full: String,
    crc32: String,
    payload: Vec<u8>,
}

fn protocol_pastel(proto: &str) -> Color32 {
    match proto {
        "PDF-OBJ" => Color32::from_rgb(232, 244, 253),
        "SHA256" => Color32::from_rgb(234, 248, 238),
        "STREAM" => Color32::from_rgb(254, 245, 231),
        "XREF" => Color32::from_rgb(243, 236, 253),
        "MD5" => Color32::from_rgb(253, 237, 236),
        "CRC32" => Color32::from_rgb(235, 247, 247),
        _ => CARD,
    }
}

fn build_analyzer_frames(data: &[u8], module: &str, custom_code: &str) -> Vec<PacketFrame> {
    let protocols = ["PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5", "CRC32"];
    let mut frames = Vec::new();
    let chunk_size = 64usize;

    let mut offset = 0usize;
    let mut no = 1usize;
    while offset < data.len() && no <= 250 {
        let end = (offset + chunk_size).min(data.len());
        let slice = &data[offset..end];

        let mut payload = Vec::with_capacity(3 + slice.len());
        payload.extend_from_slice(&[0x00, 0x1F, 0xB7]);
        payload.extend_from_slice(slice);

        let proto = protocols[(no - 1) % protocols.len()].to_string();
        let s256 = sha256_hex(&payload);
        let s1 = sha1_hex(&payload);
        let m5 = md5_hex(&payload);
        let crc = crc32_hex(&payload);

        let info = match proto.as_str() {
            "PDF-OBJ" => format!("Object @0x{:06X} [{}] sig=00 1F B7", offset, module),
            "SHA256" => format!("SHA-256 Digest Block #{} ({} bytes)", no, slice.len()),
            "STREAM" => format!("PDF Stream Segment 0x{:06X}..0x{:06X}", offset, end),
            "XREF" => format!("XRef Table Index Offset 0x{:06X}", offset),
            "MD5" => format!("MD5 Checksum {} [{}]", &m5[..12], module),
            _ => format!("CRC-32 {} Frame #{}", crc, no),
        };

        frames.push(PacketFrame {
            no,
            source: format!("PDF:0x{:04X}", offset & 0xFFFF),
            destination: format!("VERT:{}", module),
            protocol: proto,
            length: payload.len(),
            sha256_prefix: s256[..16].to_string(),
            info,
            sha256_full: s256,
            sha1_full: s1,
            md5_full: m5,
            crc32: crc,
            payload,
        });

        offset = end;
        no += 1;
    }

    if !custom_code.trim().is_empty() {
        let mut payload = vec![0x00, 0x1F, 0xB7];
        payload.extend_from_slice(custom_code.as_bytes());
        let s256 = sha256_hex(&payload);
        let s1 = sha1_hex(&payload);
        let m5 = md5_hex(&payload);
        let crc = crc32_hex(&payload);
        frames.push(PacketFrame {
            no,
            source: "CUSTOM:MOD".to_string(),
            destination: format!("VERT:{}", module),
            protocol: "PDF-OBJ".to_string(),
            length: payload.len(),
            sha256_prefix: s256[..16].to_string(),
            info: format!(
                "Custom Module Code [{}] ({} bytes)",
                module,
                custom_code.len()
            ),
            sha256_full: s256,
            sha1_full: s1,
            md5_full: m5,
            crc32: crc,
            payload,
        });
    }

    frames
}

fn format_hex_dump(bytes: &[u8]) -> String {
    let mut out = String::new();
    for (row, chunk) in bytes.chunks(16).enumerate() {
        out.push_str(&format!("{:04X}  ", row * 16));
        for i in 0..16 {
            if let Some(b) = chunk.get(i) {
                out.push_str(&format!("{:02X} ", b));
            } else {
                out.push_str("   ");
            }
            if i == 7 {
                out.push(' ');
            }
        }
        out.push_str(" |");
        for &b in chunk {
            let c = if (0x20..=0x7E).contains(&b) {
                b as char
            } else {
                '.'
            };
            out.push(c);
        }
        out.push_str("|\n");
    }
    out
}

#[derive(PartialEq, Eq)]
enum RunState {
    Idle,
    Ready,
    Running,
    Completed,
}

struct AnalyzerState {
    open: bool,
    paused: bool,
    auto_scroll: bool,
    always_on_top: bool,
    search: String,
    protocol_filter: String,
    frames: Vec<PacketFrame>,
    selected_idx: Option<usize>,
    status_note: String,
}

impl Default for AnalyzerState {
    fn default() -> Self {
        Self {
            open: false,
            paused: false,
            auto_scroll: true,
            always_on_top: false,
            search: String::new(),
            protocol_filter: "All".to_string(),
            frames: Vec::new(),
            selected_idx: None,
            status_note: "Ready".to_string(),
        }
    }
}

struct CustomDialogState {
    open: bool,
    name: String,
    code: String,
    error: String,
}

impl Default for CustomDialogState {
    fn default() -> Self {
        Self {
            open: false,
            name: String::new(),
            code: String::new(),
            error: String::new(),
        }
    }
}

struct PdfVertApp {
    dark_mode: bool,
    name_input: String,
    pdf_path: Option<PathBuf>,
    pdf_file_name: String,
    pdf_bytes: Vec<u8>,
    modules: Vec<String>,
    custom_modules: BTreeMap<String, String>,
    selected_module: String,
    module_menu_open: bool,
    state: RunState,
    started_at: Option<Instant>,
    progress: f32,
    hash_25: String,
    output_pdf: Vec<u8>,
    status_message: String,
    show_about: bool,
    custom_dialog: CustomDialogState,
    analyzer: AnalyzerState,
}

impl PdfVertApp {
    fn new(cc: &eframe::CreationContext<'_>, dark_mode: bool) -> Self {
        install_fonts(&cc.egui_ctx);
        apply_visuals(&cc.egui_ctx);

        Self {
            dark_mode,
            name_input: String::new(),
            pdf_path: None,
            pdf_file_name: String::new(),
            pdf_bytes: Vec::new(),
            modules: vec![
                "Hertex".into(),
                "Quasar".into(),
                "Nerdales".into(),
                "Minicod".into(),
                "Gv Tool".into(),
            ],
            custom_modules: BTreeMap::new(),
            selected_module: "Hertex".into(),
            module_menu_open: false,
            state: RunState::Idle,
            started_at: None,
            progress: 0.0,
            hash_25: String::new(),
            output_pdf: Vec::new(),
            status_message: "Upload a PDF file to begin".into(),
            show_about: false,
            custom_dialog: CustomDialogState::default(),
            analyzer: AnalyzerState::default(),
        }
    }

    fn current_custom_code(&self) -> String {
        self.custom_modules
            .get(&self.selected_module)
            .cloned()
            .unwrap_or_default()
    }

    fn upload_pdf(&mut self) {
        if let Some(path) = rfd::FileDialog::new()
            .add_filter("PDF Files", &["pdf"])
            .pick_file()
        {
            match fs::read(&path) {
                Ok(bytes) => {
                    let fname = path
                        .file_name()
                        .map(|n| n.to_string_lossy().to_string())
                        .unwrap_or_else(|| "document.pdf".to_string());
                    self.pdf_path = Some(path);
                    self.pdf_file_name = fname;
                    self.pdf_bytes = bytes;
                    self.state = RunState::Ready;
                    self.progress = 0.0;
                    self.started_at = None;
                    self.hash_25.clear();
                    self.output_pdf.clear();
                    self.status_message = "PDF loaded. Click Start to process.".into();
                    self.refresh_analyzer_frames();
                }
                Err(e) => {
                    self.status_message = format!("Failed to read PDF: {}", e);
                }
            }
        }
    }

    fn start_processing(&mut self) {
        if self.pdf_bytes.is_empty() {
            self.status_message = "Please upload a PDF file first.".into();
            return;
        }
        self.state = RunState::Running;
        self.started_at = Some(Instant::now());
        self.progress = 0.0;
        self.status_message = "Processing PDF...".into();
    }

    fn cancel_processing(&mut self) {
        if self.state == RunState::Running {
            self.state = RunState::Ready;
            self.started_at = None;
            self.progress = 0.0;
            self.status_message = "Processing cancelled.".into();
        }
    }

    fn finish_processing(&mut self) {
        let code = self.current_custom_code();
        let name = if self.name_input.trim().is_empty() {
            "Untitled"
        } else {
            self.name_input.trim()
        };
        let hash = compute_mixed_25_hash(&self.pdf_bytes, name, &self.selected_module, &code);
        let out = build_output_pdf(&self.pdf_bytes, &self.selected_module, &code, &hash);
        self.hash_25 = hash;
        self.output_pdf = out;
        self.progress = 1.0;
        self.started_at = None;
        self.state = RunState::Completed;
        self.status_message = "Completed".into();
        self.refresh_analyzer_frames();
    }

    fn refresh_analyzer_frames(&mut self) {
        if self.analyzer.paused {
            return;
        }
        let source = if !self.output_pdf.is_empty() {
            &self.output_pdf
        } else {
            &self.pdf_bytes
        };
        if source.is_empty() {
            self.analyzer.frames.clear();
            self.analyzer.selected_idx = None;
            return;
        }
        let code = self.current_custom_code();
        self.analyzer.frames = build_analyzer_frames(source, &self.selected_module, &code);
        if !self.analyzer.frames.is_empty() {
            self.analyzer.selected_idx = Some(0);
        }
    }

    fn save_output_pdf(&mut self) {
        let data = if !self.output_pdf.is_empty() {
            &self.output_pdf
        } else if !self.pdf_bytes.is_empty() {
            &self.pdf_bytes
        } else {
            self.status_message = "No PDF available to save.".into();
            return;
        };

        let suggested = if self.pdf_file_name.is_empty() {
            "output_vert.pdf".to_string()
        } else {
            format!("vert_{}", self.pdf_file_name)
        };

        if let Some(path) = rfd::FileDialog::new()
            .set_file_name(&suggested)
            .add_filter("PDF Files", &["pdf"])
            .save_file()
        {
            match fs::write(&path, data) {
                Ok(_) => self.status_message = "Output PDF saved.".into(),
                Err(e) => self.status_message = format!("Save failed: {}", e),
            }
        }
    }

    fn build_summary_text(&self) -> String {
        let name = if self.name_input.trim().is_empty() {
            "-"
        } else {
            self.name_input.trim()
        };
        let code_len = self.current_custom_code().len();
        let mut s = format!(
            "{}\nName: {}\nFile: {}\nSize: {}\nHeader: {}\nModule: {}\n",
            APP_HEADING,
            name,
            if self.pdf_file_name.is_empty() {
                "-"
            } else {
                &self.pdf_file_name
            },
            format_size(self.pdf_bytes.len()),
            pdf_header_str(&self.pdf_bytes),
            self.selected_module,
        );
        if code_len > 0 {
            s.push_str(&format!("Code: {} bytes\n", code_len));
        }
        s.push_str(&format!(
            "ID: {}\nCompany: {}\nVersion: {}\n25-Digit Hash: {}\n",
            BUILD_ID, COMPANY_NAME, TOOL_VERSION, self.hash_25
        ));
        s
    }

    fn export_summary(&mut self) {
        if let Some(path) = rfd::FileDialog::new()
            .set_file_name("pdf_vert_summary.txt")
            .add_filter("Text Files", &["txt"])
            .save_file()
        {
            let _ = fs::write(path, self.build_summary_text());
        }
    }

    fn clear_all(&mut self) {
        self.name_input.clear();
        self.pdf_path = None;
        self.pdf_file_name.clear();
        self.pdf_bytes.clear();
        self.output_pdf.clear();
        self.hash_25.clear();
        self.progress = 0.0;
        self.started_at = None;
        self.state = RunState::Idle;
        self.status_message = "Upload a PDF file to begin".into();
        self.analyzer.frames.clear();
        self.analyzer.selected_idx = None;
    }

    fn open_analyzer(&mut self) {
        self.refresh_analyzer_frames();
        self.analyzer.open = true;
    }
}

fn install_fonts(ctx: &egui::Context) {
    let mut fonts = FontDefinitions::default();

    let load = |path: &str| fs::read(path).ok();

    if let Some(bytes) = load("C:\\Windows\\Fonts\\segoeui.ttf") {
        fonts
            .font_data
            .insert("segoe".into(), FontData::from_owned(bytes));
        fonts
            .families
            .entry(FontFamily::Proportional)
            .or_default()
            .insert(0, "segoe".into());
    }

    let mut bold_list = Vec::new();
    if let Some(bytes) = load("C:\\Windows\\Fonts\\segoeuib.ttf") {
        fonts
            .font_data
            .insert("segoe_bold".into(), FontData::from_owned(bytes));
        bold_list.push("segoe_bold".into());
    }
    if let Some(prop) = fonts.families.get(&FontFamily::Proportional) {
        bold_list.extend(prop.iter().cloned());
    }
    fonts
        .families
        .insert(FontFamily::Name("Bold".into()), bold_list);

    if let Some(bytes) = load("C:\\Windows\\Fonts\\consola.ttf") {
        fonts
            .font_data
            .insert("consolas".into(), FontData::from_owned(bytes));
        fonts
            .families
            .entry(FontFamily::Monospace)
            .or_default()
            .insert(0, "consolas".into());
    }

    if let Some(bytes) = load("C:\\Windows\\Fonts\\seguiemj.ttf") {
        fonts
            .font_data
            .insert("emoji".into(), FontData::from_owned(bytes));
        fonts
            .families
            .entry(FontFamily::Proportional)
            .or_default()
            .push("emoji".into());
        fonts
            .families
            .entry(FontFamily::Name("Bold".into()))
            .or_default()
            .push("emoji".into());
    }

    ctx.set_fonts(fonts);
}

fn apply_visuals(ctx: &egui::Context) {
    let mut visuals = egui::Visuals::light();
    visuals.panel_fill = CANVAS;
    visuals.window_fill = CARD;
    visuals.extreme_bg_color = CARD;
    visuals.override_text_color = Some(INK);
    visuals.widgets.noninteractive.bg_fill = CARD;
    visuals.widgets.noninteractive.bg_stroke = Stroke::new(1.0, LINE);
    visuals.widgets.inactive.bg_fill = CARD;
    visuals.widgets.inactive.bg_stroke = Stroke::new(1.0, LINE);
    visuals.widgets.hovered.bg_fill = HOVER;
    visuals.widgets.hovered.bg_stroke = Stroke::new(1.0, INK);
    visuals.widgets.active.bg_fill = HOVER;
    visuals.widgets.active.bg_stroke = Stroke::new(1.0, INK);
    ctx.set_visuals(visuals);
}

fn outline_button(ui: &mut egui::Ui, label: &str, width: f32, height: f32) -> egui::Response {
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, height), Sense::click());
    if ui.is_rect_visible(rect) {
        let bg = if resp.hovered() { HOVER } else { CARD };
        let border = if resp.hovered() { INK } else { LINE };
        let painter = ui.painter();
        painter.rect(rect, Rounding::same(2.0), bg, Stroke::new(1.0, border));
        painter.text(
            rect.center(),
            Align2::CENTER_CENTER,
            label,
            bold_font(12.5),
            INK,
        );
    }
    resp
}

fn chevron_outline_button(
    ui: &mut egui::Ui,
    label: &str,
    width: f32,
    height: f32,
) -> egui::Response {
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, height), Sense::click());
    if ui.is_rect_visible(rect) {
        let bg = if resp.hovered() { HOVER } else { CARD };
        let border = if resp.hovered() { INK } else { LINE };
        let painter = ui.painter();
        painter.rect(rect, Rounding::same(2.0), bg, Stroke::new(1.0, border));
        painter.text(
            Pos2::new(rect.left() + 9.0, rect.center().y),
            Align2::LEFT_CENTER,
            label,
            bold_font(12.5),
            INK,
        );
        // Thin anti-aliased vector chevron down-arrow
        let cx = rect.right() - 14.0;
        let cy = rect.center().y;
        let stroke = Stroke::new(1.5, INK);
        painter.line_segment(
            [Pos2::new(cx - 4.0, cy - 2.0), Pos2::new(cx, cy + 2.5)],
            stroke,
        );
        painter.line_segment(
            [Pos2::new(cx, cy + 2.5), Pos2::new(cx + 4.0, cy - 2.0)],
            stroke,
        );
    }
    resp
}

fn clean_entry(
    ui: &mut egui::Ui,
    text: &mut String,
    width: f32,
    height: f32,
    read_only: bool,
    mono: bool,
    hint: &str,
) {
    Frame::none()
        .fill(CARD)
        .stroke(Stroke::new(1.0, LINE))
        .rounding(Rounding::same(2.0))
        .inner_margin(Margin::symmetric(8.0, 5.0))
        .show(ui, |ui| {
            ui.set_min_size(Vec2::new(width - 16.0, height - 10.0));
            ui.set_max_size(Vec2::new(width - 16.0, height - 10.0));
            let font = if mono { mono_font(12.5) } else { reg_font(12.5) };
            let mut edit = egui::TextEdit::singleline(text)
                .frame(false)
                .font(font)
                .hint_text(hint)
                .desired_width(width - 18.0);
            if read_only {
                edit = edit.interactive(false);
            }
            ui.add(edit);
        });
}

fn draw_slim_green_progress(ui: &mut egui::Ui, progress: f32) {
    let total_w = ui.available_width();
    let pct_w = 46.0;
    let gap = 8.0;
    let bar_w = (total_w - pct_w - gap).max(80.0);
    let h = 20.0;

    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = gap;
        let (bar_rect, _) = ui.allocate_exact_size(Vec2::new(bar_w, h), Sense::hover());
        let (pct_rect, _) = ui.allocate_exact_size(Vec2::new(pct_w, h), Sense::hover());
        let painter = ui.painter();

        painter.rect(bar_rect, Rounding::same(2.0), CARD, Stroke::new(1.0, LINE));
        let fill_w = ((bar_rect.width() - 2.0) * progress.clamp(0.0, 1.0)).max(0.0);
        if fill_w > 0.5 {
            let fill_rect = Rect::from_min_size(
                Pos2::new(bar_rect.left() + 1.0, bar_rect.top() + 1.0),
                Vec2::new(fill_w, bar_rect.height() - 2.0),
            );
            painter.rect_filled(fill_rect, Rounding::same(1.0), GREEN);
        }

        let pct_str = format!("{}%", (progress.clamp(0.0, 1.0) * 100.0).round() as i32);
        painter.text(
            Pos2::new(pct_rect.right(), pct_rect.center().y),
            Align2::RIGHT_CENTER,
            pct_str,
            bold_font(13.0),
            INK,
        );
    });
}

fn draw_completed_badge(ui: &mut egui::Ui) {
    let (rect, _) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 22.0), Sense::hover());
    let painter = ui.painter();
    let r = 9.0; // 18px compact circle
    let center = Pos2::new(rect.left() + r + 2.0, rect.center().y);
    painter.circle_filled(center, r, GREEN);

    let tick_stroke = Stroke::new(2.0, Color32::WHITE);
    painter.line_segment(
        [
            Pos2::new(center.x - 4.0, center.y + 0.3),
            Pos2::new(center.x - 1.0, center.y + 3.5),
        ],
        tick_stroke,
    );
    painter.line_segment(
        [
            Pos2::new(center.x - 1.0, center.y + 3.5),
            Pos2::new(center.x + 4.5, center.y - 3.2),
        ],
        tick_stroke,
    );

    painter.text(
        Pos2::new(center.x + r + 8.0, rect.center().y),
        Align2::LEFT_CENTER,
        "Completed",
        bold_font(12.5),
        INK,
    );
}

impl eframe::App for PdfVertApp {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        // Tick 20-second processing timer
        if self.state == RunState::Running {
            if let Some(start) = self.started_at {
                let elapsed = start.elapsed().as_secs_f32();
                self.progress = (elapsed / DURATION_SECONDS).clamp(0.0, 1.0);
                if elapsed >= DURATION_SECONDS {
                    self.finish_processing();
                } else {
                    ctx.request_repaint_after(Duration::from_millis(80));
                }
            }
        }

        // Classic Windows grey Menu Bar
        egui::TopBottomPanel::top("main_menu_bar")
            .exact_height(26.0)
            .frame(
                Frame::none()
                    .fill(MENU_BG)
                    .stroke(Stroke::new(1.0, LINE))
                    .inner_margin(Margin::symmetric(6.0, 2.0)),
            )
            .show(ctx, |ui| {
                egui::menu::bar(ui, |ui| {
                    ui.menu_button(bold_text("File", 12.0), |ui| {
                        if ui.button("Upload PDF").clicked() {
                            ui.close_menu();
                            self.upload_pdf();
                        }
                        if ui.button("Save Output PDF").clicked() {
                            ui.close_menu();
                            self.save_output_pdf();
                        }
                        if ui.button("Export Summary").clicked() {
                            ui.close_menu();
                            self.export_summary();
                        }
                        ui.separator();
                        if ui.button("Exit").clicked() {
                            ctx.send_viewport_cmd(ViewportCommand::Close);
                        }
                    });

                    ui.menu_button(bold_text("Edit", 12.0), |ui| {
                        if ui.button("Copy 25-Digit Hash").clicked() {
                            ui.close_menu();
                            if !self.hash_25.is_empty() {
                                copy_to_clipboard(&self.hash_25);
                            }
                        }
                        if ui.button("Copy Details").clicked() {
                            ui.close_menu();
                            copy_to_clipboard(&self.build_summary_text());
                        }
                        if ui.button("Custom + Module").clicked() {
                            ui.close_menu();
                            self.custom_dialog.open = true;
                        }
                        ui.separator();
                        if ui.button("Clear").clicked() {
                            ui.close_menu();
                            self.clear_all();
                        }
                    });

                    if ui.button(bold_text("Analyze", 12.0)).clicked() {
                        self.open_analyzer();
                    }

                    ui.menu_button(bold_text("Tools", 12.0), |ui| {
                        if ui.button("Verify PDF Header").clicked() {
                            ui.close_menu();
                            if self.pdf_bytes.is_empty() {
                                self.status_message = "No PDF loaded.".into();
                            } else {
                                self.status_message =
                                    format!("Header: {}", pdf_header_str(&self.pdf_bytes));
                            }
                        }
                        if ui.button("Recalculate Hash").clicked() {
                            ui.close_menu();
                            if !self.pdf_bytes.is_empty() {
                                self.finish_processing();
                            }
                        }
                    });

                    if ui.button(bold_text("About", 12.0)).clicked() {
                        self.show_about = true;
                    }
                });
            });

        // Main Vertical Locked Content
        egui::CentralPanel::default()
            .frame(Frame::none().fill(CANVAS).inner_margin(Margin::same(12.0)))
            .show(ctx, |ui| {
                // Bold heading (no icon)
                ui.label(bold_text(APP_HEADING, 16.5));
                ui.add_space(8.0);

                // Input Card — explicit widths so Hertex, Start, Cancel are always visible
                Frame::none()
                    .fill(CARD)
                    .stroke(Stroke::new(1.0, LINE))
                    .rounding(Rounding::same(2.0))
                    .inner_margin(Margin::same(10.0))
                    .show(ui, |ui| {
                        ui.set_width(396.0);

                        // Row 1: Name
                        ui.horizontal(|ui| {
                            ui.spacing_mut().item_spacing.x = 6.0;
                            ui.add_sized([54.0, 30.0], egui::Label::new(bold_text("Name", 12.0)));
                            clean_entry(
                                ui,
                                &mut self.name_input,
                                336.0,
                                30.0,
                                false,
                                false,
                                "Enter name",
                            );
                        });

                        ui.add_space(8.0);

                        // Row 2: PDF File + Upload PDF
                        ui.horizontal(|ui| {
                            ui.spacing_mut().item_spacing.x = 6.0;
                            ui.add_sized(
                                [54.0, 30.0],
                                egui::Label::new(bold_text("PDF File", 12.0)),
                            );
                            let mut display_name = self.pdf_file_name.clone();
                            clean_entry(
                                ui,
                                &mut display_name,
                                234.0,
                                30.0,
                                true,
                                false,
                                "No PDF selected",
                            );
                            if outline_button(ui, "Upload PDF", 96.0, 30.0).clicked() {
                                self.upload_pdf();
                            }
                        });

                        ui.add_space(8.0);

                        // Row 3: Module dropdown + Start + Cancel (all 30px tall, fully visible)
                        ui.horizontal(|ui| {
                            ui.spacing_mut().item_spacing.x = 6.0;
                            ui.add_sized([54.0, 30.0], egui::Label::new(bold_text("Module", 12.0)));

                            let mod_resp =
                                chevron_outline_button(ui, &self.selected_module, 174.0, 30.0);
                            if mod_resp.clicked() {
                                self.module_menu_open = !self.module_menu_open;
                            }

                            if outline_button(ui, "Start", 75.0, 30.0).clicked() {
                                self.start_processing();
                            }

                            if outline_button(ui, "Cancel", 75.0, 30.0).clicked() {
                                self.cancel_processing();
                            }

                            if self.module_menu_open {
                                let anchor = mod_resp.rect.left_bottom() + Vec2::new(0.0, 2.0);
                                let area_resp = egui::Area::new(egui::Id::new("module_dropdown"))
                                    .order(Order::Foreground)
                                    .fixed_pos(anchor)
                                    .show(ctx, |ui| {
                                        Frame::none()
                                            .fill(CARD)
                                            .stroke(Stroke::new(1.0, LINE))
                                            .rounding(Rounding::same(2.0))
                                            .inner_margin(Margin::same(4.0))
                                            .show(ui, |ui| {
                                                ui.set_width(166.0);
                                                let mut chosen: Option<String> = None;
                                                let mut open_custom = false;

                                                for m in &self.modules {
                                                    if outline_button(ui, m, 166.0, 26.0).clicked()
                                                    {
                                                        chosen = Some(m.clone());
                                                    }
                                                    ui.add_space(2.0);
                                                }
                                                for k in self.custom_modules.keys() {
                                                    if outline_button(ui, k, 166.0, 26.0).clicked()
                                                    {
                                                        chosen = Some(k.clone());
                                                    }
                                                    ui.add_space(2.0);
                                                }
                                                ui.separator();
                                                if outline_button(ui, "Custom +", 166.0, 26.0)
                                                    .clicked()
                                                {
                                                    open_custom = true;
                                                }

                                                if let Some(m) = chosen {
                                                    self.selected_module = m;
                                                    self.module_menu_open = false;
                                                    self.refresh_analyzer_frames();
                                                }
                                                if open_custom {
                                                    self.module_menu_open = false;
                                                    self.custom_dialog.error.clear();
                                                    self.custom_dialog.open = true;
                                                }
                                            });
                                    });

                                if ctx.input(|i| i.pointer.any_click())
                                    && !mod_resp.hovered()
                                    && !area_resp.response.hovered()
                                {
                                    self.module_menu_open = false;
                                }
                            }
                        });
                    });

                ui.add_space(8.0);

                // Status Slot: hidden before upload; shows progress bar during ready/run; swaps to compact Completed badge on finish
                if self.state != RunState::Idle {
                    ui.allocate_ui(Vec2::new(416.0, 24.0), |ui| match self.state {
                        RunState::Ready | RunState::Running => {
                            draw_slim_green_progress(ui, self.progress);
                        }
                        RunState::Completed => {
                            draw_completed_badge(ui);
                        }
                        RunState::Idle => {}
                    });
                    ui.add_space(8.0);
                }

                // Center Card
                let remaining_h = ui.available_height().max(260.0);
                Frame::none()
                    .fill(CARD)
                    .stroke(Stroke::new(1.0, LINE))
                    .rounding(Rounding::same(2.0))
                    .inner_margin(Margin::same(14.0))
                    .show(ui, |ui| {
                        ui.set_min_size(Vec2::new(388.0, remaining_h - 28.0));

                        if self.state != RunState::Completed {
                            // Centered pure Unicode PDF icon (no pen)
                            ui.with_layout(egui::Layout::top_down(Align::Center), |ui| {
                                ui.add_space((remaining_h - 190.0).max(20.0) * 0.5);
                                ui.label(RichText::new("📄").size(92.0).color(INK));
                                ui.add_space(10.0);
                                ui.label(
                                    RichText::new(&self.status_message)
                                        .font(reg_font(12.5))
                                        .color(SUB_INK),
                                );
                            });
                        } else {
                            // Completed view: PDF icon on left, all file details on right, hash + buttons below
                            ui.horizontal_top(|ui| {
                                ui.allocate_ui(Vec2::new(82.0, 185.0), |ui| {
                                    ui.with_layout(egui::Layout::top_down(Align::Center), |ui| {
                                        ui.add_space(28.0);
                                        ui.label(RichText::new("📄").size(68.0).color(INK));
                                    });
                                });

                                ui.add_space(8.0);

                                ui.vertical(|ui| {
                                    ui.spacing_mut().item_spacing.y = 3.0;
                                    let display_name = if self.name_input.trim().is_empty() {
                                        "Untitled"
                                    } else {
                                        self.name_input.trim()
                                    };
                                    let code_len = self.current_custom_code().len();

                                    let mut rows: Vec<(&str, String)> = vec![
                                        ("Name", display_name.to_string()),
                                        ("File", self.pdf_file_name.clone()),
                                        ("Size", format_size(self.pdf_bytes.len())),
                                        ("Header", pdf_header_str(&self.pdf_bytes)),
                                        ("Module", self.selected_module.clone()),
                                    ];
                                    if code_len > 0 {
                                        rows.push(("Code", format!("{} bytes", code_len)));
                                    }
                                    rows.push(("ID", BUILD_ID.to_string()));
                                    rows.push(("Company", COMPANY_NAME.to_string()));
                                    rows.push(("Version", TOOL_VERSION.to_string()));

                                    for (k, v) in rows {
                                        ui.horizontal(|ui| {
                                            ui.spacing_mut().item_spacing.x = 6.0;
                                            ui.add_sized(
                                                [58.0, 17.0],
                                                egui::Label::new(bold_text(k, 11.5)),
                                            );
                                            ui.add(
                                                egui::Label::new(
                                                    RichText::new(v)
                                                        .font(reg_font(11.5))
                                                        .color(INK),
                                                )
                                                .truncate(),
                                            );
                                        });
                                    }
                                });
                            });

                            ui.add_space(12.0);
                            ui.separator();
                            ui.add_space(10.0);

                            ui.label(bold_text("25-Digit Hash", 12.5));
                            ui.add_space(6.0);

                            let mut hash_ro = self.hash_25.clone();
                            clean_entry(ui, &mut hash_ro, 388.0, 30.0, true, true, "");

                            ui.add_space(6.0);
                            ui.label(
                                RichText::new("Save the Hash, you may can't save it later")
                                    .font(reg_font(11.5))
                                    .color(SUB_INK),
                            );

                            ui.add_space(12.0);
                            ui.horizontal(|ui| {
                                ui.spacing_mut().item_spacing.x = 8.0;
                                if outline_button(ui, "Copy Hash", 110.0, 30.0).clicked() {
                                    copy_to_clipboard(&self.hash_25);
                                }
                                if outline_button(ui, "Save PDF", 110.0, 30.0).clicked() {
                                    self.save_output_pdf();
                                }
                            });
                        }
                    });
            });

        // About Dialog
        if self.show_about {
            let mut open = self.show_about;
            egui::Window::new("About")
                .open(&mut open)
                .collapsible(false)
                .resizable(false)
                .fixed_size([320.0, 170.0])
                .show(ctx, |ui| {
                    ui.label(bold_text(APP_HEADING, 14.0));
                    ui.add_space(6.0);
                    ui.label(format!("Company: {}", COMPANY_NAME));
                    ui.label(format!("Version: {}", TOOL_VERSION));
                    ui.label(format!("Build ID: {}", BUILD_ID));
                    ui.label(format!("Signature: {}", SIGNATURE_HASH));
                });
            self.show_about = open;
        }

        // Custom + Module Viewport (440 x 410)
        if self.custom_dialog.open {
            let icon = Arc::new(build_penguin_icon(self.dark_mode));
            ctx.show_viewport_immediate(
                ViewportId::from_hash_of("custom_module_window"),
                ViewportBuilder::default()
                    .with_title("Custom + Module")
                    .with_inner_size([440.0, 410.0])
                    .with_min_inner_size([440.0, 410.0])
                    .with_max_inner_size([440.0, 410.0])
                    .with_resizable(false)
                    .with_maximize_button(false)
                    .with_icon(icon),
                |ctx, _class| {
                    if ctx.input(|i| i.viewport().close_requested()) {
                        self.custom_dialog.open = false;
                    }
                    egui::CentralPanel::default()
                        .frame(Frame::none().fill(CANVAS).inner_margin(Margin::same(12.0)))
                        .show(ctx, |ui| {
                            ui.label(bold_text("Custom Module", 15.0));
                            ui.add_space(8.0);

                            ui.horizontal(|ui| {
                                ui.add_sized(
                                    [54.0, 30.0],
                                    egui::Label::new(bold_text("Name", 12.0)),
                                );
                                clean_entry(
                                    ui,
                                    &mut self.custom_dialog.name,
                                    356.0,
                                    30.0,
                                    false,
                                    false,
                                    "Module name",
                                );
                            });

                            ui.add_space(8.0);
                            ui.label(bold_text("Code", 12.0));
                            ui.add_space(4.0);

                            Frame::none()
                                .fill(CARD)
                                .stroke(Stroke::new(1.0, LINE))
                                .rounding(Rounding::same(2.0))
                                .inner_margin(Margin::same(6.0))
                                .show(ui, |ui| {
                                    egui::ScrollArea::vertical()
                                        .max_height(235.0)
                                        .show(ui, |ui| {
                                            ui.add_sized(
                                                [400.0, 230.0],
                                                egui::TextEdit::multiline(
                                                    &mut self.custom_dialog.code,
                                                )
                                                .frame(false)
                                                .font(mono_font(12.0))
                                                .hint_text("Write module code to embed into PDF"),
                                            );
                                        });
                                });

                            if !self.custom_dialog.error.is_empty() {
                                ui.add_space(4.0);
                                ui.label(
                                    RichText::new(&self.custom_dialog.error)
                                        .font(reg_font(11.5))
                                        .color(Color32::from_rgb(185, 28, 28)),
                                );
                            }

                            ui.add_space(10.0);
                            ui.horizontal(|ui| {
                                if outline_button(ui, "Save & Attach", 120.0, 30.0).clicked() {
                                    let name = self.custom_dialog.name.trim().to_string();
                                    if name.is_empty() {
                                        self.custom_dialog.error =
                                            "Enter a module name.".to_string();
                                    } else {
                                        let code = self.custom_dialog.code.clone();
                                        self.custom_modules.insert(name.clone(), code);
                                        self.selected_module = name;
                                        self.custom_dialog.name.clear();
                                        self.custom_dialog.code.clear();
                                        self.custom_dialog.error.clear();
                                        self.custom_dialog.open = false;
                                        if self.state == RunState::Completed {
                                            self.finish_processing();
                                        } else {
                                            self.refresh_analyzer_frames();
                                        }
                                    }
                                }
                                if outline_button(ui, "Cancel", 90.0, 30.0).clicked() {
                                    self.custom_dialog.open = false;
                                }
                            });
                        });
                },
            );
        }

        // Analyzer Viewport (1040 x 660) — Menu bar: File, Settings, Action, About (no Window)
        if self.analyzer.open {
            let icon = Arc::new(build_penguin_icon(self.dark_mode));
            ctx.show_viewport_immediate(
                ViewportId::from_hash_of("analyzer_window"),
                ViewportBuilder::default()
                    .with_title("PDF Vert Analyzer")
                    .with_inner_size([1040.0, 660.0])
                    .with_min_inner_size([860.0, 520.0])
                    .with_icon(icon),
                |ctx, _class| {
                    if ctx.input(|i| i.viewport().close_requested()) {
                        self.analyzer.open = false;
                    }

                    // Classic grey bold menu bar: File, Settings, Action, About
                    egui::TopBottomPanel::top("analyzer_menu_bar")
                        .exact_height(26.0)
                        .frame(
                            Frame::none()
                                .fill(MENU_BG)
                                .stroke(Stroke::new(1.0, LINE))
                                .inner_margin(Margin::symmetric(6.0, 2.0)),
                        )
                        .show(ctx, |ui| {
                            egui::menu::bar(ui, |ui| {
                                ui.menu_button(bold_text("File", 12.0), |ui| {
                                    if ui.button("Export Capture").clicked() {
                                        ui.close_menu();
                                        export_analyzer_capture(&self.analyzer.frames);
                                    }
                                    ui.separator();
                                    if ui.button("Close").clicked() {
                                        ui.close_menu();
                                        self.analyzer.open = false;
                                    }
                                });

                                ui.menu_button(bold_text("Settings", 12.0), |ui| {
                                    ui.checkbox(&mut self.analyzer.auto_scroll, "Auto-Scroll");
                                    if ui
                                        .checkbox(&mut self.analyzer.always_on_top, "Always on Top")
                                        .changed()
                                    {
                                        let lvl = if self.analyzer.always_on_top {
                                            WindowLevel::AlwaysOnTop
                                        } else {
                                            WindowLevel::Normal
                                        };
                                        ctx.send_viewport_cmd(ViewportCommand::WindowLevel(lvl));
                                    }
                                });

                                ui.menu_button(bold_text("Action", 12.0), |ui| {
                                    if ui.button("Pause").clicked() {
                                        ui.close_menu();
                                        self.analyzer.paused = true;
                                        self.analyzer.status_note = "Paused".into();
                                    }
                                    if ui.button("Resume").clicked() {
                                        ui.close_menu();
                                        self.analyzer.paused = false;
                                        self.analyzer.status_note = "Active".into();
                                        self.refresh_analyzer_frames();
                                    }
                                    if ui.button("Clear").clicked() {
                                        ui.close_menu();
                                        self.analyzer.frames.clear();
                                        self.analyzer.selected_idx = None;
                                        self.analyzer.status_note = "Cleared".into();
                                    }
                                    ui.separator();
                                    if ui.button("Copy Hex").clicked() {
                                        ui.close_menu();
                                        if let Some(f) = self
                                            .analyzer
                                            .selected_idx
                                            .and_then(|i| self.analyzer.frames.get(i))
                                        {
                                            copy_to_clipboard(&format_hex_dump(&f.payload));
                                        }
                                    }
                                    if ui.button("Copy Hash").clicked() {
                                        ui.close_menu();
                                        if let Some(f) = self
                                            .analyzer
                                            .selected_idx
                                            .and_then(|i| self.analyzer.frames.get(i))
                                        {
                                            copy_to_clipboard(&f.sha256_full);
                                        }
                                    }
                                    if ui.button("Export").clicked() {
                                        ui.close_menu();
                                        export_analyzer_capture(&self.analyzer.frames);
                                    }
                                });

                                if ui.button(bold_text("About", 12.0)).clicked() {
                                    self.show_about = true;
                                }
                            });
                        });

                    egui::CentralPanel::default()
                        .frame(Frame::none().fill(CANVAS).inner_margin(Margin::same(10.0)))
                        .show(ctx, |ui| {
                            // Toolbar: Search + Protocol filter
                            ui.horizontal(|ui| {
                                ui.spacing_mut().item_spacing.x = 8.0;
                                ui.label(bold_text("Search", 12.0));
                                clean_entry(
                                    ui,
                                    &mut self.analyzer.search,
                                    280.0,
                                    30.0,
                                    false,
                                    false,
                                    "Filter by protocol, hash, info...",
                                );

                                ui.label(bold_text("Protocol", 12.0));
                                egui::ComboBox::from_id_salt("proto_filter")
                                    .selected_text(bold_text(&self.analyzer.protocol_filter, 12.0))
                                    .width(120.0)
                                    .show_ui(ui, |ui| {
                                        for p in [
                                            "All", "PDF-OBJ", "SHA256", "STREAM", "XREF", "MD5",
                                            "CRC32",
                                        ] {
                                            ui.selectable_value(
                                                &mut self.analyzer.protocol_filter,
                                                p.to_string(),
                                                p,
                                            );
                                        }
                                    });

                                ui.with_layout(egui::Layout::right_to_left(Align::Center), |ui| {
                                    ui.label(
                                        RichText::new(format!(
                                            "{} | {} frames",
                                            self.analyzer.status_note,
                                            self.analyzer.frames.len()
                                        ))
                                        .font(reg_font(11.5))
                                        .color(SUB_INK),
                                    );
                                });
                            });

                            ui.add_space(8.0);

                            // Pane 1: Wireshark-style Packet Table (No Time column, pastel rows)
                            let q = self.analyzer.search.to_lowercase();
                            let pfilter = self.analyzer.protocol_filter.clone();
                            let filtered: Vec<usize> = self
                                .analyzer
                                .frames
                                .iter()
                                .enumerate()
                                .filter(|(_, f)| {
                                    let proto_ok = pfilter == "All" || f.protocol == pfilter;
                                    let q_ok = q.is_empty()
                                        || f.protocol.to_lowercase().contains(&q)
                                        || f.info.to_lowercase().contains(&q)
                                        || f.sha256_full.to_lowercase().contains(&q)
                                        || f.source.to_lowercase().contains(&q);
                                    proto_ok && q_ok
                                })
                                .map(|(i, _)| i)
                                .collect();

                            Frame::none()
                                .fill(CARD)
                                .stroke(Stroke::new(1.0, LINE))
                                .show(ui, |ui| {
                                    Frame::none()
                                        .fill(MENU_BG)
                                        .inner_margin(Margin::symmetric(6.0, 4.0))
                                        .show(ui, |ui| {
                                            ui.horizontal(|ui| {
                                                ui.add_sized(
                                                    [44.0, 18.0],
                                                    egui::Label::new(bold_text("No.", 11.5)),
                                                );
                                                ui.add_sized(
                                                    [100.0, 18.0],
                                                    egui::Label::new(bold_text("Source", 11.5)),
                                                );
                                                ui.add_sized(
                                                    [110.0, 18.0],
                                                    egui::Label::new(bold_text(
                                                        "Destination",
                                                        11.5,
                                                    )),
                                                );
                                                ui.add_sized(
                                                    [76.0, 18.0],
                                                    egui::Label::new(bold_text("Protocol", 11.5)),
                                                );
                                                ui.add_sized(
                                                    [58.0, 18.0],
                                                    egui::Label::new(bold_text("Length", 11.5)),
                                                );
                                                ui.add_sized(
                                                    [150.0, 18.0],
                                                    egui::Label::new(bold_text(
                                                        "SHA-256 Prefix",
                                                        11.5,
                                                    )),
                                                );
                                                ui.label(bold_text("PDF Code / Hash Info", 11.5));
                                            });
                                        });

                                    egui::ScrollArea::vertical()
                                        .id_salt("pkt_table_scroll")
                                        .max_height(210.0)
                                        .stick_to_bottom(self.analyzer.auto_scroll)
                                        .show(ui, |ui| {
                                            for idx in filtered {
                                                let f = &self.analyzer.frames[idx];
                                                let selected =
                                                    self.analyzer.selected_idx == Some(idx);
                                                let bg = if selected {
                                                    Color32::from_rgb(219, 234, 254)
                                                } else {
                                                    protocol_pastel(&f.protocol)
                                                };

                                                let resp = Frame::none()
                                                    .fill(bg)
                                                    .inner_margin(Margin::symmetric(6.0, 3.0))
                                                    .show(ui, |ui| {
                                                        ui.horizontal(|ui| {
                                                            ui.add_sized(
                                                                [44.0, 18.0],
                                                                egui::Label::new(reg_font_text(
                                                                    f.no.to_string(),
                                                                )),
                                                            );
                                                            ui.add_sized(
                                                                [100.0, 18.0],
                                                                egui::Label::new(reg_font_text(
                                                                    f.source.clone(),
                                                                )),
                                                            );
                                                            ui.add_sized(
                                                                [110.0, 18.0],
                                                                egui::Label::new(reg_font_text(
                                                                    f.destination.clone(),
                                                                )),
                                                            );
                                                            ui.add_sized(
                                                                [76.0, 18.0],
                                                                egui::Label::new(bold_text(
                                                                    &f.protocol,
                                                                    11.5,
                                                                )),
                                                            );
                                                            ui.add_sized(
                                                                [58.0, 18.0],
                                                                egui::Label::new(reg_font_text(
                                                                    f.length.to_string(),
                                                                )),
                                                            );
                                                            ui.add_sized(
                                                                [150.0, 18.0],
                                                                egui::Label::new(
                                                                    RichText::new(&f.sha256_prefix)
                                                                        .font(mono_font(11.0)),
                                                                ),
                                                            );
                                                            ui.label(reg_font_text(f.info.clone()));
                                                        });
                                                    })
                                                    .response
                                                    .interact(Sense::click());

                                                if resp.clicked() {
                                                    self.analyzer.selected_idx = Some(idx);
                                                }
                                            }
                                        });
                                });

                            ui.add_space(8.0);

                            // Pane 2: Protocol & Hash Dissection Tree
                            Frame::none()
                                .fill(CARD)
                                .stroke(Stroke::new(1.0, LINE))
                                .inner_margin(Margin::same(8.0))
                                .show(ui, |ui| {
                                    egui::ScrollArea::vertical()
                                        .id_salt("tree_scroll")
                                        .max_height(155.0)
                                        .show(ui, |ui| {
                                            ui.set_width(ui.available_width());
                                            if let Some(f) = self
                                                .analyzer
                                                .selected_idx
                                                .and_then(|i| self.analyzer.frames.get(i))
                                            {
                                                egui::CollapsingHeader::new(bold_text(
                                                    format!(
                                                        "Frame {}: {} bytes ({})",
                                                        f.no, f.length, f.protocol
                                                    ),
                                                    12.0,
                                                ))
                                                .default_open(true)
                                                .show(ui, |ui| {
                                                    ui.label(format!("Source: {}", f.source));
                                                    ui.label(format!(
                                                        "Destination: {}",
                                                        f.destination
                                                    ));
                                                    ui.label("Lead Signature: 00 1F B7");
                                                });

                                                egui::CollapsingHeader::new(bold_text(
                                                    "Cryptographic Hashes",
                                                    12.0,
                                                ))
                                                .default_open(true)
                                                .show(ui, |ui| {
                                                    ui.label(
                                                        RichText::new(format!(
                                                            "SHA-256: {}",
                                                            f.sha256_full
                                                        ))
                                                        .font(mono_font(11.5)),
                                                    );
                                                    ui.label(
                                                        RichText::new(format!(
                                                            "SHA-1:   {}",
                                                            f.sha1_full
                                                        ))
                                                        .font(mono_font(11.5)),
                                                    );
                                                    ui.label(
                                                        RichText::new(format!(
                                                            "MD5:     {}",
                                                            f.md5_full
                                                        ))
                                                        .font(mono_font(11.5)),
                                                    );
                                                    ui.label(
                                                        RichText::new(format!(
                                                            "CRC-32:  {}",
                                                            f.crc32
                                                        ))
                                                        .font(mono_font(11.5)),
                                                    );
                                                });
                                            } else {
                                                ui.label(
                                                    RichText::new("Select a frame to inspect.")
                                                        .color(SUB_INK),
                                                );
                                            }
                                        });
                                });

                            ui.add_space(8.0);

                            // Pane 3: Hex + ASCII Dump
                            Frame::none()
                                .fill(CARD)
                                .stroke(Stroke::new(1.0, LINE))
                                .inner_margin(Margin::same(8.0))
                                .show(ui, |ui| {
                                    egui::ScrollArea::vertical().id_salt("hex_scroll").show(
                                        ui,
                                        |ui| {
                                            ui.set_width(ui.available_width());
                                            let dump = self
                                                .analyzer
                                                .selected_idx
                                                .and_then(|i| self.analyzer.frames.get(i))
                                                .map(|f| format_hex_dump(&f.payload))
                                                .unwrap_or_else(|| {
                                                    "No frame selected.".to_string()
                                                });
                                            ui.label(
                                                RichText::new(dump)
                                                    .font(mono_font(11.5))
                                                    .color(INK),
                                            );
                                        },
                                    );
                                });
                        });
                },
            );
        }
    }
}

fn reg_font_text(s: String) -> RichText {
    RichText::new(s).font(reg_font(11.5)).color(INK)
}

fn export_analyzer_capture(frames: &[PacketFrame]) {
    if let Some(path) = rfd::FileDialog::new()
        .set_file_name("pdf_vert_capture.txt")
        .add_filter("Text Files", &["txt"])
        .save_file()
    {
        let mut out = String::new();
        for f in frames {
            out.push_str(&format!(
                "#{} | {} -> {} | {} | {} bytes | SHA256={} | {}\n",
                f.no, f.source, f.destination, f.protocol, f.length, f.sha256_full, f.info
            ));
        }
        let _ = fs::write(path, out);
    }
}

fn main() {
    let dark_mode = is_windows_dark_mode();
    let options = eframe::NativeOptions {
        viewport: ViewportBuilder::default()
            .with_inner_size([440.0, 720.0])
            .with_min_inner_size([440.0, 720.0])
            .with_max_inner_size([440.0, 720.0])
            .with_resizable(false)
            .with_maximize_button(false)
            .with_icon(Arc::new(build_penguin_icon(dark_mode))),
        ..Default::default()
    };

    if let Err(err) = eframe::run_native(
        APP_HEADING,
        options,
        Box::new(move |cc| Ok(Box::new(PdfVertApp::new(cc, dark_mode)))),
    ) {
        rfd::MessageDialog::new()
            .set_title("PDF Vert Startup Error")
            .set_description(format!("Failed to start PDF Vert:\n{}", err))
            .show();
    }
}
