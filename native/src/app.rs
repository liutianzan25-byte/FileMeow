use std::collections::{HashMap, HashSet};
use std::path::{Path, PathBuf};

use eframe::egui;
use egui::{Align2, Color32, CornerRadius, FontId, Rect, Sense, Stroke, StrokeKind};
use serde::{Deserialize, Serialize};

use crate::icons::IconCache;
use crate::theme::{self, Palette};
use crate::util::{self, FileKind};
use crate::viewer;

pub struct ImgData {
    pub bytes: Vec<u8>,
    pub texture: Option<egui::TextureHandle>,
    pub size: Option<[usize; 2]>,
    pub error: Option<String>,
}

pub struct Tab {
    pub id: u64,
    pub path: PathBuf,
    pub title: String,
    pub ext: String,
    pub kind: FileKind,
    pub size: u64,
    pub encoding: String,
    pub md: Option<Vec<viewer::MdBlock>>,
    pub json: Option<serde_json::Value>,
    pub rows: Option<Vec<Vec<String>>>,
    pub archive: Option<Vec<String>>,
    pub img: Option<ImgData>,
    pub styled: Option<Vec<Vec<(String, Color32)>>>,
    pub note: Option<String>,
    pub line_count: usize,
    pub word_count: usize,
    pub md_images: HashMap<String, Option<(egui::TextureHandle, egui::Vec2)>>,
    pub pdf: Option<Box<crate::pdf::PdfState>>,
    pub office: Option<Box<crate::office::OfficeState>>,
    pub jump_line: Option<usize>,
    pub mode: ViewMode,
    pub editable: bool,
    pub buffer: Option<String>,
    pub dirty: bool,
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum ViewMode {
    Preview,
    Source,
    Split,
}

impl Tab {
    fn load(id: u64, path: PathBuf) -> Self {
        let size = std::fs::metadata(&path).map(|m| m.len()).unwrap_or(0);
        let ext = util::ext_of(&path);
        let kind = util::kind_of(&ext);
        let title = path
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("untitled")
            .to_owned();
        let mut tab = Tab {
            id,
            path,
            title,
            ext,
            kind,
            size,
            encoding: "—".to_owned(),
            md: None,
            json: None,
            rows: None,
            archive: None,
            img: None,
            styled: None,
            note: None,
            line_count: 0,
            word_count: 0,
            md_images: HashMap::new(),
            pdf: None,
            office: None,
            jump_line: None,
            mode: ViewMode::Preview,
            editable: matches!(kind, FileKind::Code | FileKind::Markdown | FileKind::Json),
            buffer: None,
            dirty: false,
        };
        match kind {
            FileKind::Image => match std::fs::read(&tab.path) {
                Ok(bytes) => {
                    tab.img = Some(ImgData {
                        bytes,
                        texture: None,
                        size: None,
                        error: None,
                    })
                }
                Err(e) => tab.note = Some(format!("无法读取图片：{e}")),
            },
            FileKind::Archive => {
                if tab.ext == "zip" {
                    tab.archive = Some(read_zip(&tab.path));
                } else {
                    tab.note = Some("压缩包预览在 2.0 早期版本仅支持 zip 条目列表。".to_owned());
                }
            }
            FileKind::Pdf => match std::fs::read(&tab.path) {
                Ok(bytes) => match crate::pdf::PdfState::load(bytes) {
                    Ok(state) => tab.pdf = Some(Box::new(state)),
                    Err(e) => tab.note = Some(e),
                },
                Err(e) => tab.note = Some(format!("无法读取 PDF：{e}")),
            },
            FileKind::Office => match crate::office::OfficeState::load(&tab.path) {
                Ok(state) => tab.office = Some(Box::new(state)),
                Err(e) => tab.note = Some(e),
            },
            FileKind::Unsupported => tab.note = Some("该格式暂不支持预览。".to_owned()),
            FileKind::Markdown => match util::read_text(&tab.path) {
                Ok((text, enc)) => {
                    tab.encoding = enc.to_owned();
                    tab.line_count = text.lines().count();
                    tab.word_count = text.split_whitespace().count();
                    tab.md = Some(viewer::parse_markdown(&text));
                }
                Err(e) => tab.note = Some(e),
            },
            FileKind::Json => match util::read_text(&tab.path) {
                Ok((text, enc)) => {
                    tab.encoding = enc.to_owned();
                    tab.line_count = text.lines().count();
                    tab.word_count = text.split_whitespace().count();
                    match serde_json::from_str(&text) {
                        Ok(value) => tab.json = Some(value),
                        Err(e) => tab.note = Some(format!("JSON 解析失败：{e}")),
                    }
                }
                Err(e) => tab.note = Some(e),
            },
            FileKind::Csv => match util::read_text(&tab.path) {
                Ok((text, enc)) => {
                    tab.encoding = enc.to_owned();
                    tab.line_count = text.lines().count();
                    tab.word_count = text.split_whitespace().count();
                    tab.rows = Some(viewer::parse_csv(&text));
                }
                Err(e) => tab.note = Some(e),
            },
            FileKind::Code => match util::read_text(&tab.path) {
                Ok((text, enc)) => {
                    tab.encoding = enc.to_owned();
                    tab.line_count = text.lines().count();
                    tab.word_count = text.split_whitespace().count();
                    tab.styled = Some(viewer::highlight(&text, &tab.ext));
                }
                Err(e) => tab.note = Some(e),
            },
        }
        tab
    }

    fn ensure_buffer(&mut self) {
        if !self.editable || self.buffer.is_some() {
            return;
        }
        if let Ok((text, enc)) = util::read_text(&self.path) {
            self.encoding = enc.to_owned();
            self.buffer = Some(text);
        }
    }

    fn save(&mut self) -> Result<(), String> {
        let Some(buf) = &self.buffer else {
            return Ok(());
        };
        let bytes: Vec<u8> = if self.encoding == "gb18030" {
            encoding_rs::GB18030.encode(buf).0.into_owned()
        } else if self.encoding == "utf-8 bom" {
            let mut v = vec![0xEF, 0xBB, 0xBF];
            v.extend_from_slice(buf.as_bytes());
            v
        } else if self.encoding.starts_with("utf-16") {
            return Err("暂不支持保存 UTF-16 文件".to_owned());
        } else {
            buf.as_bytes().to_vec()
        };
        let tmp = self.path.with_extension("filemeow-tmp");
        std::fs::write(&tmp, &bytes).map_err(|e| format!("写入失败：{e}"))?;
        std::fs::copy(&tmp, &self.path).map_err(|e| format!("保存失败：{e}"))?;
        let _ = std::fs::remove_file(&tmp);
        self.size = bytes.len() as u64;
        self.line_count = buf.lines().count();
        self.word_count = buf.split_whitespace().count();
        self.dirty = false;
        self.reload_preview();
        Ok(())
    }

    fn reload_preview(&mut self) {
        let fresh = Tab::load(self.id, self.path.clone());
        self.md = fresh.md;
        self.json = fresh.json;
        self.rows = fresh.rows;
        self.styled = fresh.styled;
        self.archive = fresh.archive;
        self.img = fresh.img;
        self.note = fresh.note;
        self.encoding = fresh.encoding;
        self.size = fresh.size;
        self.line_count = fresh.line_count;
        self.word_count = fresh.word_count;
        self.md_images.clear();
    }
}

#[derive(Clone, Copy, PartialEq, Eq)]
enum Activity {
    Explorer,
    Search,
    Recent,
    Bookmarks,
    Outline,
    Settings,
}

#[derive(Clone)]
struct DirItem {
    path: PathBuf,
    name: String,
    is_dir: bool,
}

#[derive(Clone)]
struct TabView {
    title: String,
    ext: String,
    kind: FileKind,
    dirty: bool,
}

pub struct FileMeowApp {
    pub tabs: Vec<Tab>,
    pub active: Option<usize>,
    next_id: u64,
    root: Option<PathBuf>,
    dir_cache: HashMap<PathBuf, Vec<DirItem>>,
    expanded: HashSet<PathBuf>,
    recents: Vec<PathBuf>,
    bookmarks: Vec<PathBuf>,
    files_index: Vec<PathBuf>,
    show_palette: bool,
    palette_query: String,
    viewport_ready: bool,
    shot_path: Option<PathBuf>,
    shot_after: u32,
    shot_frame: u32,
    shot_requested: bool,
    pub dark: bool,
    pub font_size: f32,
    pub mono_size: f32,
    split_ratio: f32,
    icons: IconCache,
    activity: Activity,
    sidebar_visible: bool,
    pending_close: Option<usize>,
    show_new_menu: bool,
    status: Option<String>,
    test_edit: bool,
    test_source: bool,
    search_query: String,
    search_results: Vec<(PathBuf, usize, String)>,
    search_error: Option<String>,
    test_search: bool,
    test_search_query: String,
    test_office_edit: bool,
    test_present: bool,
    update_msg: Option<String>,
    update_url: Option<String>,
    update_has: bool,
    update_rx: Option<std::sync::mpsc::Receiver<(String, Option<String>, bool)>>,
}

impl FileMeowApp {
    pub fn new(cc: &eframe::CreationContext<'_>) -> Self {
        install_fonts(&cc.egui_ctx);
        let mut app = FileMeowApp {
            tabs: Vec::new(),
            active: None,
            next_id: 1,
            root: None,
            dir_cache: HashMap::new(),
            expanded: HashSet::new(),
            recents: Vec::new(),
            bookmarks: Vec::new(),
            files_index: Vec::new(),
            show_palette: false,
            palette_query: String::new(),
            viewport_ready: false,
            shot_path: std::env::var_os("FILEMEOW_SHOT").map(PathBuf::from),
            shot_after: std::env::var("FILEMEOW_SHOT_AFTER")
                .ok()
                .and_then(|v| v.parse().ok())
                .unwrap_or(40),
            shot_frame: 0,
            shot_requested: false,
            dark: true,
            font_size: 13.0,
            mono_size: 12.5,
            split_ratio: 0.56,
            icons: IconCache::default(),
            activity: Activity::Explorer,
            sidebar_visible: false,
            pending_close: None,
            show_new_menu: false,
            status: None,
            test_edit: std::env::var_os("FILEMEOW_TEST_EDIT").is_some(),
            test_source: std::env::var_os("FILEMEOW_TEST_SOURCE").is_some(),
            search_query: String::new(),
            search_results: Vec::new(),
            search_error: None,
            test_search: std::env::var_os("FILEMEOW_TEST_SEARCH").is_some(),
            test_search_query: std::env::var("FILEMEOW_TEST_SEARCH").unwrap_or_default(),
            test_office_edit: std::env::var_os("FILEMEOW_TEST_OFFICE_EDIT").is_some(),
            test_present: std::env::var_os("FILEMEOW_TEST_PRESENT").is_some(),
            update_msg: None,
            update_url: None,
            update_has: false,
            update_rx: None,
        };
        if let Some(cfg) = load_config() {
            app.bookmarks = cfg.bookmarks.iter().map(PathBuf::from).collect();
            app.recents = cfg.recents.iter().map(PathBuf::from).collect();
            if let Some(dark) = cfg.dark {
                app.dark = dark;
            }
            if let Some(size) = cfg.font_size {
                app.font_size = size;
            }
            if let Some(size) = cfg.mono_size {
                app.mono_size = size;
            }
            if let Some(ratio) = cfg.split_ratio {
                app.split_ratio = ratio.clamp(0.22, 0.78);
            }
            if let Some(root) = cfg.root {
                let path = PathBuf::from(root);
                if path.is_dir() {
                    app.root = Some(path);
                    app.build_index();
                }
            }
        }
        app.apply_style(&cc.egui_ctx);
        if let Ok(root) = std::env::var("FILEMEOW_TEST_ROOT") {
            let path = PathBuf::from(root);
            if path.is_dir() {
                app.root = Some(path);
                app.build_index();
            }
        }
        for arg in std::env::args().skip(1) {
            let path = PathBuf::from(arg);
            if path.exists() {
                app.open_path(path);
            }
        }
        app
    }

    fn apply_style(&self, ctx: &egui::Context) {
        let p = self.pal();
        let mut visuals = if self.dark {
            egui::Visuals::dark()
        } else {
            egui::Visuals::light()
        };
        visuals.panel_fill = p.bg;
        visuals.window_fill = p.panel;
        visuals.extreme_bg_color = p.bg_deep;
        visuals.override_text_color = Some(p.txt);
        visuals.widgets.noninteractive.bg_fill = p.panel;
        visuals.widgets.noninteractive.bg_stroke = Stroke::new(1.0, p.line);
        visuals.widgets.inactive.bg_fill = p.panel2;
        visuals.widgets.inactive.bg_stroke = Stroke::new(1.0, p.line);
        visuals.widgets.hovered.bg_fill = p.raised;
        visuals.widgets.hovered.bg_stroke = Stroke::new(1.0, p.line_hard);
        visuals.widgets.active.bg_fill = p.raised;
        visuals.selection.bg_fill = p.sel_line;
        visuals.hyperlink_color = p.accent;
        ctx.set_visuals(visuals);
        let mut style = (*ctx.style()).clone();
        style.text_styles.insert(
            egui::TextStyle::Body,
            egui::FontId::proportional(self.font_size),
        );
        style.text_styles.insert(
            egui::TextStyle::Button,
            egui::FontId::proportional(self.font_size),
        );
        style.text_styles.insert(
            egui::TextStyle::Small,
            egui::FontId::proportional((self.font_size - 2.0).max(9.0)),
        );
        style.text_styles.insert(
            egui::TextStyle::Monospace,
            egui::FontId::monospace(self.mono_size),
        );
        style.spacing.item_spacing = egui::vec2(6.0, 6.0);
        style.spacing.button_padding = egui::vec2(8.0, 4.0);
        ctx.set_style(style);
    }

    fn pal(&self) -> Palette {
        theme::palette(self.dark)
    }

    fn pick_file(&mut self) {
        if let Some(path) = rfd::FileDialog::new().pick_file() {
            self.open_path(path);
        }
    }

    fn pick_folder(&mut self) {
        if let Some(dir) = rfd::FileDialog::new().pick_folder() {
            self.root = Some(dir.clone());
            self.dir_cache.clear();
            self.expanded.clear();
            self.build_index();
            self.save_config();
        }
    }

    fn build_index(&mut self) {
        self.files_index.clear();
        if let Some(root) = &self.root {
            for entry in walkdir::WalkDir::new(root)
                .max_depth(10)
                .into_iter()
                .filter_map(Result::ok)
            {
                if entry.file_type().is_file() {
                    self.files_index.push(entry.path().to_path_buf());
                    if self.files_index.len() >= 20000 {
                        break;
                    }
                }
            }
        }
    }

    fn new_office_file(&mut self, kind: &str) {
        let (name, label, ext, bytes): (&str, &str, &str, &[u8]) = match kind {
            "docx" => (
                "未命名.docx",
                "Word 文档",
                "docx",
                include_bytes!("../assets/templates/blank.docx"),
            ),
            "xlsx" => (
                "未命名.xlsx",
                "Excel 工作簿",
                "xlsx",
                include_bytes!("../assets/templates/blank.xlsx"),
            ),
            _ => (
                "未命名.pptx",
                "PowerPoint 演示文稿",
                "pptx",
                include_bytes!("../assets/templates/blank.pptx"),
            ),
        };
        let Some(path) = rfd::FileDialog::new()
            .add_filter(label, &[ext])
            .set_file_name(name)
            .save_file()
        else {
            return;
        };
        if let Err(error) = std::fs::write(&path, bytes) {
            self.status = Some(format!("新建失败：{error}"));
            return;
        }
        self.show_new_menu = false;
        self.open_path(path);
    }

    pub fn open_path(&mut self, path: PathBuf) {
        let canon = clean_path(std::fs::canonicalize(&path).unwrap_or(path));
        if let Some(idx) = self.tabs.iter().position(|t| same_path(&t.path, &canon)) {
            self.active = Some(idx);
            return;
        }
        let tab = Tab::load(self.next_id, canon.clone());
        self.next_id += 1;
        self.tabs.push(tab);
        self.active = Some(self.tabs.len() - 1);
        self.recents.retain(|p| !same_path(p, &canon));
        self.recents.insert(0, canon);
        self.recents.truncate(30);
        self.save_config();
    }

    fn close_tab(&mut self, index: usize) {
        if index >= self.tabs.len() {
            return;
        }
        self.tabs.remove(index);
        if self.tabs.is_empty() {
            self.active = None;
            return;
        }
        self.active = match self.active {
            Some(a) if a > index => Some(a - 1),
            Some(a) if a == index => Some(a.min(self.tabs.len() - 1)),
            other => other,
        };
    }

    fn active_tab(&self) -> Option<&Tab> {
        self.active.and_then(|i| self.tabs.get(i))
    }

    fn check_update(&mut self) {
        if self.update_rx.is_some() {
            return;
        }
        let (tx, rx) = std::sync::mpsc::channel();
        self.update_rx = Some(rx);
        self.update_msg = Some("正在检查更新…".to_owned());
        self.update_url = None;
        self.update_has = false;
        let current = env!("CARGO_PKG_VERSION").to_owned();
        std::thread::spawn(move || {
            let output = std::process::Command::new("curl")
                .args([
                    "-s",
                    "-L",
                    "--max-time",
                    "8",
                    "-H",
                    "User-Agent: FileMeow",
                    "https://api.github.com/repos/liutianzan25-byte/FileMeow/releases/latest",
                ])
                .output();
            let result = match output {
                Ok(o) if o.status.success() => {
                    let text = String::from_utf8_lossy(&o.stdout);
                    match serde_json::from_str::<serde_json::Value>(&text) {
                        Ok(v) => {
                            let tag = v["tag_name"].as_str().unwrap_or("").to_owned();
                            let url = v["html_url"].as_str().map(|s| s.to_owned());
                            if tag.is_empty() {
                                ("检查失败：更新接口返回异常".to_owned(), None, false)
                            } else if version_greater(&tag, &current) {
                                (format!("发现新版本 {tag}（当前 {current}）"), url, true)
                            } else {
                                (format!("已是最新版本（{current}）"), None, false)
                            }
                        }
                        Err(_) => ("检查失败：无法解析更新信息".to_owned(), None, false),
                    }
                }
                _ => ("检查失败：无法连接更新服务器".to_owned(), None, false),
            };
            let _ = tx.send(result);
        });
    }

    fn save_config(&self) {
        let cfg = StoredConfig {
            bookmarks: self
                .bookmarks
                .iter()
                .map(|p| p.display().to_string())
                .collect(),
            recents: self.recents.iter().map(|p| p.display().to_string()).collect(),
            dark: Some(self.dark),
            font_size: Some(self.font_size),
            mono_size: Some(self.mono_size),
            split_ratio: Some(self.split_ratio),
            root: self.root.as_ref().map(|p| p.display().to_string()),
        };
        let path = config_path();
        if let Some(dir) = path.parent() {
            let _ = std::fs::create_dir_all(dir);
        }
        if let Ok(text) = serde_json::to_string_pretty(&cfg) {
            let _ = std::fs::write(&path, text);
        }
    }

    fn request_close(&mut self, index: usize) {
        if index >= self.tabs.len() {
            return;
        }
        if self.tabs[index].dirty {
            self.pending_close = Some(index);
        } else {
            self.close_tab(index);
        }
    }

    fn save_active(&mut self) {
        let Some(i) = self.active else {
            return;
        };
        if i >= self.tabs.len() {
            return;
        }
        if self.tabs[i].office.is_some() {
            let path = self.tabs[i].path.clone();
            if let Some(office) = self.tabs[i].office.as_mut() {
                match office.save(&path) {
                    Ok(()) => {
                        self.tabs[i].dirty = false;
                        self.status = None;
                    }
                    Err(e) => self.status = Some(e),
                }
            }
            return;
        }
        if self.tabs[i].buffer.is_none() {
            self.tabs[i].ensure_buffer();
        }
        match self.tabs[i].save() {
            Ok(()) => self.status = None,
            Err(e) => self.status = Some(e),
        }
    }

    fn set_mode(&mut self, mode: ViewMode) {
        let Some(i) = self.active else {
            return;
        };
        if i >= self.tabs.len() {
            return;
        }
        if mode != ViewMode::Preview && !self.tabs[i].editable {
            return;
        }
        if mode != ViewMode::Preview {
            self.tabs[i].ensure_buffer();
        }
        self.tabs[i].mode = mode;
        if mode == ViewMode::Preview && !self.tabs[i].dirty {
            self.tabs[i].buffer = None;
        }
    }

    fn handle_input(&mut self, ctx: &egui::Context) {
        let (ctrl, shift) = ctx.input(|i| (i.modifiers.ctrl, i.modifiers.shift));
        if ctrl && shift && ctx.input(|i| i.key_pressed(egui::Key::O)) {
            self.pick_folder();
        } else if ctrl && ctx.input(|i| i.key_pressed(egui::Key::O)) {
            self.pick_file();
        }
        if ctrl && ctx.input(|i| i.key_pressed(egui::Key::W)) {
            if let Some(a) = self.active {
                self.request_close(a);
            }
        }
        if ctrl && ctx.input(|i| i.key_pressed(egui::Key::S)) {
            if shift {
                self.set_mode(ViewMode::Source);
            } else {
                self.save_active();
            }
        }
        if ctrl && shift && ctx.input(|i| i.key_pressed(egui::Key::V)) {
            self.set_mode(ViewMode::Preview);
        }
        if ctrl && shift && ctx.input(|i| i.key_pressed(egui::Key::D)) {
            self.set_mode(ViewMode::Split);
        }
        if ctrl && ctx.input(|i| i.key_pressed(egui::Key::Tab)) && !self.tabs.is_empty() {
            let next = match self.active {
                Some(a) => (a + 1) % self.tabs.len(),
                None => 0,
            };
            self.active = Some(next);
        }
        if ctrl && ctx.input(|i| i.key_pressed(egui::Key::P)) {
            self.show_palette = true;
        }
        if ctx.input(|i| i.key_pressed(egui::Key::Escape)) {
            self.show_palette = false;
        }
        let dropped: Vec<PathBuf> = ctx.input(|i| {
            i.raw
                .dropped_files
                .iter()
                .filter_map(|f| f.path.clone())
                .collect()
        });
        for path in dropped {
            self.open_path(path);
        }
    }

    fn put_icon(&mut self, ui: &egui::Ui, rect: Rect, name: &str, color: Color32) {
        let px = (rect.width().max(rect.height()) * 2.0).round().max(8.0) as u32;
        if let Some(id) = self.icons.get(ui.ctx(), name, px, color) {
            let mut mesh = egui::Mesh::with_texture(id);
            let uv = Rect::from_min_max(egui::pos2(0.0, 0.0), egui::pos2(1.0, 1.0));
            mesh.add_rect_with_uv(rect, uv, Color32::WHITE);
            ui.painter().add(egui::Shape::mesh(mesh));
        }
    }

    fn titlebar(&mut self, ctx: &egui::Context) {
        let p = self.pal();
        egui::TopBottomPanel::top("titlebar")
            .exact_height(44.0)
            .frame(egui::Frame::default().fill(p.panel))
            .show(ctx, |ui| {
                let rect = ui.max_rect();
                let painter = ui.painter().clone();
                painter.line_segment(
                    [rect.left_bottom(), rect.right_bottom()],
                    Stroke::new(1.0, p.line),
                );
                let mark = Rect::from_min_size(
                    rect.min + egui::vec2(12.0, 9.0),
                    egui::vec2(26.0, 26.0),
                );
                painter.rect_filled(mark, CornerRadius::same(7), p.sel);
                painter.rect_stroke(
                    mark,
                    CornerRadius::same(7),
                    Stroke::new(1.0, p.sel_line),
                    StrokeKind::Inside,
                );
                self.put_icon(
                    ui,
                    Rect::from_center_size(mark.center(), egui::vec2(16.0, 16.0)),
                    "file",
                    p.accent,
                );
                painter.text(
                    egui::pos2(mark.right() + 8.0, rect.center().y),
                    Align2::LEFT_CENTER,
                    "FileMeow",
                    FontId::proportional(13.5),
                    p.txt,
                );

                let chip = Rect::from_min_size(
                    egui::pos2(mark.right() + 82.0, rect.center().y - 13.5),
                    egui::vec2(150.0, 27.0),
                );
                let chip_resp = ui.interact(chip, egui::Id::new("root-chip"), Sense::click());
                painter.rect_filled(chip, CornerRadius::same(8), p.raised);
                painter.rect_stroke(
                    chip,
                    CornerRadius::same(8),
                    Stroke::new(
                        1.0,
                        if chip_resp.hovered() { p.line_hard } else { p.line },
                    ),
                    StrokeKind::Inside,
                );
                self.put_icon(
                    ui,
                    Rect::from_center_size(
                        egui::pos2(chip.left() + 15.0, chip.center().y),
                        egui::vec2(14.0, 14.0),
                    ),
                    "folder",
                    p.amber,
                );
                let root_label = self
                    .root
                    .as_ref()
                    .and_then(|r| r.file_name())
                    .and_then(|n| n.to_str())
                    .unwrap_or("打开文件夹");
                painter.text(
                    egui::pos2(chip.left() + 27.0, chip.center().y),
                    Align2::LEFT_CENTER,
                    fit_text(ui, root_label, 12.0, 100.0),
                    FontId::proportional(12.0),
                    p.txt2,
                );
                if chip_resp.clicked() {
                    self.pick_folder();
                }
                let plus = Rect::from_min_size(
                    egui::pos2(chip.right() + 8.0, chip.top()),
                    egui::vec2(27.0, 27.0),
                );
                let plus_resp = ui.interact(plus, egui::Id::new("new-file"), Sense::click());
                painter.rect_filled(
                    plus,
                    CornerRadius::same(8),
                    if plus_resp.hovered() { p.hover } else { p.raised },
                );
                painter.rect_stroke(
                    plus,
                    CornerRadius::same(8),
                    Stroke::new(1.0, p.line),
                    StrokeKind::Inside,
                );
                let pc = plus.center();
                let stroke = Stroke::new(1.6, if plus_resp.hovered() { p.txt } else { p.txt2 });
                painter.line_segment(
                    [egui::pos2(pc.x - 6.0, pc.y), egui::pos2(pc.x + 6.0, pc.y)],
                    stroke,
                );
                painter.line_segment(
                    [egui::pos2(pc.x, pc.y - 6.0), egui::pos2(pc.x, pc.y + 6.0)],
                    stroke,
                );
                if plus_resp.clicked() {
                    self.show_new_menu = !self.show_new_menu;
                }

                let omni_w = (rect.width() * 0.36).clamp(180.0, 420.0);
                let omni = Rect::from_center_size(
                    egui::pos2(rect.center().x, rect.center().y),
                    egui::vec2(omni_w, 27.0),
                );
                let omni_resp = ui.interact(omni, egui::Id::new("omnibox"), Sense::click());
                painter.rect_filled(omni, CornerRadius::same(8), p.bg_deep);
                painter.rect_stroke(
                    omni,
                    CornerRadius::same(8),
                    Stroke::new(1.0, if omni_resp.hovered() { p.sel_line } else { p.line }),
                    StrokeKind::Inside,
                );
                self.put_icon(
                    ui,
                    Rect::from_center_size(
                        egui::pos2(omni.left() + 20.0, omni.center().y),
                        egui::vec2(14.0, 14.0),
                    ),
                    "search",
                    p.muted,
                );
                painter.text(
                    egui::pos2(omni.left() + 32.0, omni.center().y),
                    Align2::LEFT_CENTER,
                    "搜索文件…",
                    FontId::proportional(12.0),
                    p.muted,
                );
                if omni_resp.clicked() {
                    self.show_palette = true;
                }

                let win_y = rect.top() + 7.0;
                let bw = 40.0;
                let close = Rect::from_min_size(
                    egui::pos2(rect.right() - 4.0 - bw, win_y),
                    egui::vec2(bw, 30.0),
                );
                let maxr = Rect::from_min_size(
                    egui::pos2(close.left() - bw, win_y),
                    egui::vec2(bw, 30.0),
                );
                let minr = Rect::from_min_size(
                    egui::pos2(maxr.left() - bw, win_y),
                    egui::vec2(bw, 30.0),
                );
                let close_resp = ui.interact(close, egui::Id::new("win-close"), Sense::click());
                let max_resp = ui.interact(maxr, egui::Id::new("win-max"), Sense::click());
                let min_resp = ui.interact(minr, egui::Id::new("win-min"), Sense::click());
                if close_resp.hovered() {
                    painter.rect_filled(
                        close,
                        CornerRadius::same(5),
                        Color32::from_rgb(0xe0, 0x48, 0x3d),
                    );
                }
                if max_resp.hovered() {
                    painter.rect_filled(maxr, CornerRadius::same(5), p.active);
                }
                if min_resp.hovered() {
                    painter.rect_filled(minr, CornerRadius::same(5), p.active);
                }
                let cc = close.center();
                let icol = if close_resp.hovered() { Color32::WHITE } else { p.txt2 };
                painter.line_segment(
                    [cc + egui::vec2(-4.0, -4.0), cc + egui::vec2(4.0, 4.0)],
                    Stroke::new(1.2, icol),
                );
                painter.line_segment(
                    [cc + egui::vec2(-4.0, 4.0), cc + egui::vec2(4.0, -4.0)],
                    Stroke::new(1.2, icol),
                );
                painter.rect_stroke(
                    Rect::from_center_size(maxr.center(), egui::vec2(9.0, 9.0)),
                    CornerRadius::ZERO,
                    Stroke::new(1.2, p.txt2),
                    StrokeKind::Inside,
                );
                painter.line_segment(
                    [
                        minr.center() + egui::vec2(-5.0, 0.0),
                        minr.center() + egui::vec2(5.0, 0.0),
                    ],
                    Stroke::new(1.2, p.txt2),
                );
                if close_resp.clicked() {
                    ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                }
                if min_resp.clicked() {
                    ctx.send_viewport_cmd(egui::ViewportCommand::Minimized(true));
                }
                if max_resp.clicked() {
                    let is_max = ctx.input(|i| i.viewport().maximized.unwrap_or(false));
                    ctx.send_viewport_cmd(egui::ViewportCommand::Maximized(!is_max));
                }

                let actions = [
                    ("settings", "设置"),
                    ("keyboard", "快捷键"),
                    ("moon", "切换主题"),
                    ("folder-open", "打开文件夹"),
                ];
                let mut ax = minr.left() - 6.0;
                for (name, tip) in actions {
                    let r = Rect::from_min_size(
                        egui::pos2(ax - 27.0, rect.center().y - 13.5),
                        egui::vec2(27.0, 27.0),
                    );
                    let resp = ui.interact(r, egui::Id::new(("tb-act", name)), Sense::click());
                    if resp.hovered() {
                        painter.rect_filled(r, CornerRadius::same(5), p.active);
                    }
                    let color = if resp.hovered() { p.txt } else { p.txt2 };
                    let icon_name = if name == "moon" && !self.dark {
                        "sun"
                    } else {
                        name
                    };
                    self.put_icon(
                        ui,
                        Rect::from_center_size(r.center(), egui::vec2(15.0, 15.0)),
                        icon_name,
                        color,
                    );
                    let resp = resp.on_hover_text(tip);
                    if resp.clicked() {
                        match name {
                            "settings" => {
                                self.activity = Activity::Settings;
                                self.sidebar_visible = true;
                            }
                            "keyboard" => self.show_palette = true,
                            "moon" => {
                                self.dark = !self.dark;
                                self.apply_style(ctx);
                                self.save_config();
                            }
                            _ => self.pick_folder(),
                        }
                    }
                    ax -= 29.0;
                }

                let drag = Rect::from_min_max(
                    rect.min,
                    egui::pos2((omni.left() - 10.0).max(mark.right() + 240.0), rect.bottom()),
                );
                let drag =
                    ui.interact(drag, egui::Id::new("titlebar-drag"), Sense::click_and_drag());
                if drag.drag_started() {
                    ctx.send_viewport_cmd(egui::ViewportCommand::StartDrag);
                }
                if drag.double_clicked() {
                    let is_max = ctx.input(|i| i.viewport().maximized.unwrap_or(false));
                    ctx.send_viewport_cmd(egui::ViewportCommand::Maximized(!is_max));
                }
            });
        if self.show_new_menu {
            let mut choice: Option<&'static str> = None;
            egui::Window::new("新建文件")
                .collapsible(false)
                .resizable(false)
                .anchor(egui::Align2::CENTER_CENTER, egui::vec2(0.0, -40.0))
                .show(ctx, |ui| {
                    ui.label(
                        egui::RichText::new("选择要创建的空白文档")
                            .size(12.0)
                            .color(self.pal().muted),
                    );
                    ui.add_space(8.0);
                    if ui.button("Word 文档 (.docx)").clicked() {
                        choice = Some("docx");
                    }
                    if ui.button("Excel 工作簿 (.xlsx)").clicked() {
                        choice = Some("xlsx");
                    }
                    if ui.button("PowerPoint 演示文稿 (.pptx)").clicked() {
                        choice = Some("pptx");
                    }
                    ui.add_space(6.0);
                    if ui.button("取消").clicked() {
                        self.show_new_menu = false;
                    }
                });
            if let Some(kind) = choice {
                self.new_office_file(kind);
            }
        }
    }

    fn activity_bar(&mut self, ctx: &egui::Context) {
        let p = self.pal();
        egui::SidePanel::left("activity")
            .exact_width(56.0)
            .resizable(false)
            .frame(egui::Frame::default().fill(p.panel))
            .show(ctx, |ui| {
                let rect = ui.max_rect();
                ui.painter().line_segment(
                    [rect.right_top(), rect.right_bottom()],
                    Stroke::new(1.0, p.line),
                );
                let items = [
                    (Activity::Explorer, "files", "资源管理器"),
                    (Activity::Search, "search", "全文搜索"),
                    (Activity::Recent, "history", "最近打开"),
                    (Activity::Bookmarks, "star", "收藏夹"),
                    (Activity::Outline, "outline", "大纲"),
                ];
                let mut y = rect.top() + 10.0;
                for (act, icon, tip) in items {
                    let r = Rect::from_min_size(
                        egui::pos2(rect.center().x - 20.0, y),
                        egui::vec2(40.0, 40.0),
                    );
                    let resp = ui.interact(r, egui::Id::new(("act", icon)), Sense::click());
                    let active = self.activity == act && self.sidebar_visible;
                    if active {
                        ui.painter()
                            .rect_filled(r, CornerRadius::same(8), p.sel);
                        ui.painter().rect_filled(
                            Rect::from_min_size(
                                egui::pos2(rect.left(), r.top() + 7.0),
                                egui::vec2(2.5, 20.0),
                            ),
                            CornerRadius::same(2),
                            p.accent,
                        );
                    } else if resp.hovered() {
                        ui.painter()
                            .rect_filled(r, CornerRadius::same(8), p.hover);
                    }
                    let color = if active {
                        p.accent
                    } else if resp.hovered() {
                        p.txt
                    } else {
                        p.muted
                    };
                    self.put_icon(
                        ui,
                        Rect::from_center_size(r.center(), egui::vec2(22.0, 22.0)),
                        icon,
                        color,
                    );
                    let resp = resp.on_hover_text(tip);
                    if resp.clicked() {
                        if self.activity == act {
                            self.sidebar_visible = !self.sidebar_visible;
                        } else {
                            self.activity = act;
                            self.sidebar_visible = true;
                        }
                    }
                    y += 44.0;
                }
                let r = Rect::from_min_size(
                    egui::pos2(rect.center().x - 20.0, rect.bottom() - 50.0),
                    egui::vec2(40.0, 40.0),
                );
                let resp = ui.interact(r, egui::Id::new("act-settings"), Sense::click());
                let active = self.activity == Activity::Settings && self.sidebar_visible;
                if active {
                    ui.painter()
                        .rect_filled(r, CornerRadius::same(8), p.sel);
                } else if resp.hovered() {
                    ui.painter()
                        .rect_filled(r, CornerRadius::same(8), p.hover);
                }
                self.put_icon(
                    ui,
                    Rect::from_center_size(r.center(), egui::vec2(22.0, 22.0)),
                    "settings",
                    if active { p.accent } else { p.muted },
                );
                let resp = resp.on_hover_text("设置");
                if resp.clicked() {
                    if self.activity == Activity::Settings {
                        self.sidebar_visible = !self.sidebar_visible;
                    } else {
                        self.activity = Activity::Settings;
                        self.sidebar_visible = true;
                    }
                }
            });
    }

    fn sidebar(&mut self, ctx: &egui::Context) {
        let p = self.pal();
        egui::SidePanel::left("sidebar")
            .default_width(280.0)
            .width_range(200.0..=460.0)
            .frame(egui::Frame::default().fill(p.panel))
            .show(ctx, |ui| {
                let rect = ui.max_rect();
                ui.painter().line_segment(
                    [rect.right_top(), rect.right_bottom()],
                    Stroke::new(1.0, p.line),
                );
                let head = Rect::from_min_size(rect.min, egui::vec2(rect.width(), 34.0));
                ui.painter().line_segment(
                    [head.left_bottom(), head.right_bottom()],
                    Stroke::new(1.0, p.line_soft),
                );
                let title = match self.activity {
                    Activity::Explorer => "资源管理器",
                    Activity::Search => "搜索",
                    Activity::Recent => "最近打开",
                    Activity::Bookmarks => "收藏夹",
                    Activity::Outline => "大纲",
                    Activity::Settings => "设置",
                };
                ui.painter().text(
                    egui::pos2(head.left() + 12.0, head.center().y),
                    Align2::LEFT_CENTER,
                    title,
                    FontId::proportional(11.0),
                    p.txt2,
                );
                let add = Rect::from_center_size(
                    egui::pos2(head.right() - 42.0, head.center().y),
                    egui::vec2(24.0, 24.0),
                );
                let refresh = Rect::from_center_size(
                    egui::pos2(head.right() - 16.0, head.center().y),
                    egui::vec2(24.0, 24.0),
                );
                let add_resp = ui.interact(add, egui::Id::new("side-add"), Sense::click());
                let refresh_resp =
                    ui.interact(refresh, egui::Id::new("side-refresh"), Sense::click());
                if add_resp.hovered() {
                    ui.painter().rect_filled(add, CornerRadius::same(5), p.active);
                }
                if refresh_resp.hovered() {
                    ui.painter().rect_filled(refresh, CornerRadius::same(5), p.active);
                }
                self.put_icon(
                    ui,
                    Rect::from_center_size(add.center(), egui::vec2(14.0, 14.0)),
                    "plus",
                    p.txt2,
                );
                self.put_icon(
                    ui,
                    Rect::from_center_size(refresh.center(), egui::vec2(14.0, 14.0)),
                    "refresh",
                    p.txt2,
                );
                if add_resp.on_hover_text("打开文件夹").clicked() {
                    self.pick_folder();
                }
                if refresh_resp.clicked() {
                    self.dir_cache.clear();
                }

                ui.add_space(38.0);
                egui::ScrollArea::vertical()
                    .id_salt("sidebar-scroll")
                    .auto_shrink([false, false])
                    .show(ui, |ui| match self.activity {
                        Activity::Explorer => {
                            if let Some(root) = self.root.clone() {
                                self.tree(ui, &root, 0);
                            } else {
                                self.empty_side(ui, "还没有打开文件夹", "按 Ctrl+Shift+O 选择文件夹");
                            }
                        }
                        Activity::Recent => self.recent_list(ui),
                        Activity::Bookmarks => self.bookmarks_view(ui),
                        Activity::Search => self.search_view(ui),
                        Activity::Outline => self.outline_view(ui),
                        Activity::Settings => self.settings_view(ui),
                    });
            });
    }

    fn empty_side(&mut self, ui: &mut egui::Ui, title: &str, sub: &str) {
        let p = self.pal();
        ui.add_space(26.0);
        ui.vertical_centered(|ui| {
            ui.label(egui::RichText::new(title).size(12.5).color(p.txt2));
            ui.add_space(5.0);
            ui.label(egui::RichText::new(sub).size(11.5).color(p.muted));
        });
    }

    fn recent_list(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let items = self.recents.clone();
        if items.is_empty() {
            self.empty_side(ui, "还没有最近记录", "打开任意文件后会出现在这里");
            return;
        }
        for path in items {
            let name = path
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_owned();
            let ext = util::ext_of(&path);
            let (icon, color, _) = kind_meta(&ext, util::kind_of(&ext), &p);
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 38.0), Sense::click());
            if resp.hovered() {
                ui.painter().rect_filled(rect, CornerRadius::ZERO, p.hover);
            }
            self.put_icon(
                ui,
                Rect::from_center_size(
                    egui::pos2(rect.left() + 18.0, rect.center().y),
                    egui::vec2(16.0, 16.0),
                ),
                icon,
                color,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 32.0, rect.top() + 12.0),
                Align2::LEFT_CENTER,
                fit_text(ui, &name, 12.0, rect.width() - 44.0),
                FontId::proportional(12.0),
                p.txt,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 32.0, rect.top() + 26.0),
                Align2::LEFT_CENTER,
                fit_text(
                    ui,
                    &path
                        .parent()
                        .map(|d| d.display().to_string())
                        .unwrap_or_default(),
                    10.5,
                    rect.width() - 44.0,
                ),
                FontId::proportional(10.5),
                p.muted,
            );
            if resp.clicked() {
                self.open_path(path);
            }
        }
    }

    fn tree(&mut self, ui: &mut egui::Ui, dir: &Path, depth: usize) {
        let p = self.pal();
        let items = match self.dir_cache.get(dir) {
            Some(v) => v.clone(),
            None => {
                let v = read_dir(dir);
                self.dir_cache.insert(dir.to_path_buf(), v.clone());
                v
            }
        };
        for it in items {
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 24.0), Sense::click());
            let selected = self
                .active_tab()
                .map(|t| same_path(&t.path, &it.path))
                .unwrap_or(false);
            if selected {
                ui.painter()
                    .rect_filled(rect, CornerRadius::ZERO, p.sel);
                ui.painter().rect_filled(
                    Rect::from_min_size(rect.left_top(), egui::vec2(2.0, rect.height())),
                    CornerRadius::ZERO,
                    p.accent,
                );
            } else if resp.hovered() {
                ui.painter()
                    .rect_filled(rect, CornerRadius::ZERO, p.hover);
            }
            let indent = 8.0 + depth as f32 * 14.0;
            if it.is_dir {
                let open = self.expanded.contains(&it.path);
                self.put_icon(
                    ui,
                    Rect::from_center_size(
                        egui::pos2(rect.left() + indent + 5.0, rect.center().y),
                        egui::vec2(11.0, 11.0),
                    ),
                    if open { "chevron-down" } else { "chevron-right" },
                    p.muted,
                );
                self.put_icon(
                    ui,
                    Rect::from_center_size(
                        egui::pos2(rect.left() + indent + 22.0, rect.center().y),
                        egui::vec2(16.0, 16.0),
                    ),
                    if open { "folder-open" } else { "folder" },
                    p.amber,
                );
                ui.painter().text(
                    egui::pos2(rect.left() + indent + 34.0, rect.center().y),
                    Align2::LEFT_CENTER,
                    fit_text(ui, &it.name, 12.5, rect.width() - indent - 40.0),
                    FontId::proportional(12.5),
                    if open { p.txt } else { p.txt2 },
                );
                if resp.clicked() {
                    if open {
                        self.expanded.remove(&it.path);
                    } else {
                        self.expanded.insert(it.path.clone());
                    }
                }
                if open {
                    self.tree(ui, &it.path, depth + 1);
                }
            } else {
                let ext = util::ext_of(&it.path);
                let (icon, color, _) = kind_meta(&ext, util::kind_of(&ext), &p);
                self.put_icon(
                    ui,
                    Rect::from_center_size(
                        egui::pos2(rect.left() + indent + 22.0, rect.center().y),
                        egui::vec2(15.0, 15.0),
                    ),
                    icon,
                    color,
                );
                ui.painter().text(
                    egui::pos2(rect.left() + indent + 34.0, rect.center().y),
                    Align2::LEFT_CENTER,
                    fit_text(ui, &it.name, 12.5, rect.width() - indent - 38.0),
                    FontId::proportional(12.5),
                    if selected { p.txt } else { p.txt2 },
                );
                let clicked = resp.clicked();
                let mut bookmark: Option<PathBuf> = None;
                resp.context_menu(|ui| {
                    if ui.button("添加到收藏").clicked() {
                        bookmark = Some(it.path.clone());
                        ui.close_menu();
                    }
                });
                if clicked {
                    self.open_path(it.path.clone());
                }
                if let Some(path) = bookmark {
                    if !self.bookmarks.iter().any(|p| same_path(p, &path)) {
                        self.bookmarks.push(path);
                        self.save_config();
                    }
                }
            }
        }
    }

    fn settings_view(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        ui.add_space(12.0);
        let mut dark = self.dark;
        let mut font = self.font_size;
        let mut mono = self.mono_size;
        ui.horizontal(|ui| {
            ui.add_space(12.0);
            ui.label(egui::RichText::new("深色主题").size(12.0).color(p.txt2));
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                ui.add_space(12.0);
                ui.checkbox(&mut dark, "");
            });
        });
        ui.horizontal(|ui| {
            ui.add_space(12.0);
            ui.label(egui::RichText::new("正文字号").size(12.0).color(p.txt2));
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                ui.add_space(12.0);
                ui.add(egui::Slider::new(&mut font, 11.0..=20.0));
            });
        });
        ui.horizontal(|ui| {
            ui.add_space(12.0);
            ui.label(egui::RichText::new("代码字号").size(12.0).color(p.txt2));
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                ui.add_space(12.0);
                ui.add(egui::Slider::new(&mut mono, 9.0..=18.0));
            });
        });
        ui.add_space(18.0);
        ui.separator();
        ui.add_space(10.0);
        ui.horizontal(|ui| {
            ui.add_space(12.0);
            ui.vertical(|ui| {
                ui.label(
                    egui::RichText::new(format!("FileMeow {}", env!("CARGO_PKG_VERSION")))
                        .size(12.0)
                        .color(p.txt),
                );
                ui.label(
                    egui::RichText::new("Rust 原生界面 · 不使用 WebView")
                        .size(11.0)
                        .color(p.muted),
                );
                ui.add_space(10.0);
                let update = egui::Button::new(
                    egui::RichText::new("检查更新").size(11.5).color(p.txt2),
                )
                .fill(p.panel2)
                .stroke(Stroke::new(1.0, p.line));
                if ui.add(update).clicked() {
                    self.check_update();
                }
                if let Some(msg) = &self.update_msg {
                    ui.add_space(6.0);
                    ui.label(
                        egui::RichText::new(msg)
                            .size(11.0)
                            .color(if self.update_has { p.green } else { p.muted }),
                    );
                }
                if self.update_has {
                    if let Some(url) = &self.update_url {
                        let link = egui::Button::new(
                            egui::RichText::new("打开下载页").size(11.0).color(p.blue),
                        )
                        .fill(p.bg)
                        .stroke(Stroke::new(1.0, p.line_soft));
                        if ui.add(link).clicked() {
                            util::open_external(Path::new(url));
                        }
                    }
                }
            });
        });
        let changed = dark != self.dark || font != self.font_size || mono != self.mono_size;
        self.dark = dark;
        self.font_size = font;
        self.mono_size = mono;
        if changed {
            let ctx = ui.ctx().clone();
            self.apply_style(&ctx);
            self.save_config();
        }
    }

    fn tabbar(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let (bar, _) =
            ui.allocate_exact_size(egui::vec2(ui.available_width(), 38.0), Sense::hover());
        ui.painter().rect_filled(bar, CornerRadius::ZERO, p.panel);
        ui.painter().line_segment(
            [bar.left_bottom(), bar.right_bottom()],
            Stroke::new(1.0, p.line),
        );
        let views: Vec<TabView> = self
            .tabs
            .iter()
            .map(|t| TabView {
                title: t.title.clone(),
                ext: t.ext.clone(),
                kind: t.kind,
                dirty: t.dirty,
            })
            .collect();
        let mut clicked = None;
        let mut close = None;
        let mut x = bar.left();
        for (i, v) in views.iter().enumerate() {
            let name_w = text_width(ui, &v.title, 13.0);
            let w = (name_w + 70.0).clamp(100.0, 230.0);
            if x + w > bar.right() - 150.0 {
                break;
            }
            let r = Rect::from_min_size(egui::pos2(x, bar.top()), egui::vec2(w, bar.height()));
            let resp = ui.interact(r, egui::Id::new(("tab", i)), Sense::click());
            let active = self.active == Some(i);
            if active {
                ui.painter().rect_filled(r, CornerRadius::ZERO, p.bg);
                ui.painter()
                    .line_segment([r.left_top(), r.right_top()], Stroke::new(1.5, p.accent));
                ui.painter().line_segment(
                    [r.left_bottom(), r.right_bottom()],
                    Stroke::new(1.0, p.bg),
                );
            } else if resp.hovered() {
                ui.painter().rect_filled(r, CornerRadius::ZERO, p.hover);
            }
            ui.painter().line_segment(
                [r.right_top(), r.right_bottom()],
                Stroke::new(1.0, p.line_soft),
            );
            let (icon, color, _) = kind_meta(&v.ext, v.kind, &p);
            self.put_icon(
                ui,
                Rect::from_center_size(
                    egui::pos2(r.left() + 18.0, r.center().y),
                    egui::vec2(15.0, 15.0),
                ),
                icon,
                color,
            );
            let close_w = if active || resp.hovered() || v.dirty { 24.0 } else { 10.0 };
            let name_rect = Rect::from_min_max(
                egui::pos2(r.left() + 29.0, r.top()),
                egui::pos2(r.right() - close_w, r.bottom()),
            );
            let painter = ui.painter().with_clip_rect(name_rect);
            painter.text(
                egui::pos2(name_rect.left(), r.center().y),
                Align2::LEFT_CENTER,
                fit_text(ui, &v.title, 13.0, name_rect.width()),
                FontId::proportional(13.0),
                if active { p.txt } else { p.muted },
            );
            let show_close = resp.hovered() || (active && !v.dirty);
            if show_close {
                let cr = Rect::from_center_size(
                    egui::pos2(r.right() - 14.0, r.center().y),
                    egui::vec2(18.0, 18.0),
                );
                let cresp = ui.interact(cr, egui::Id::new(("tab-close", i)), Sense::click());
                if cresp.hovered() {
                    ui.painter()
                        .rect_filled(cr, CornerRadius::same(4), p.active);
                }
                self.put_icon(
                    ui,
                    Rect::from_center_size(cr.center(), egui::vec2(12.0, 12.0)),
                    "close",
                    if cresp.hovered() { p.txt } else { p.muted },
                );
                if cresp.clicked() {
                    close = Some(i);
                }
            } else if v.dirty {
                ui.painter().circle_filled(
                    egui::pos2(r.right() - 14.0, r.center().y),
                    3.5,
                    p.amber,
                );
            }
            if resp.clicked() {
                clicked = Some(i);
            }
            x += w;
        }
        if let Some(i) = clicked {
            self.active = Some(i);
        }
        if let Some(i) = close {
            self.request_close(i);
        }

        let seg = Rect::from_min_size(
            egui::pos2(bar.right() - 142.0, bar.center().y - 11.0),
            egui::vec2(104.0, 22.0),
        );
        ui.painter()
            .rect_filled(seg, CornerRadius::same(7), p.bg_deep);
        ui.painter().rect_stroke(
            seg,
            CornerRadius::same(7),
            Stroke::new(1.0, p.line),
            StrokeKind::Inside,
        );
        let active_mode = self.active_tab().map(|t| t.mode).unwrap_or(ViewMode::Preview);
        let editable = self.active_tab().map(|t| t.editable).unwrap_or(false);
        let mut mode_click = None;
        for (i, icon) in ["eye", "code", "split"].iter().enumerate() {
            let r = Rect::from_min_size(
                egui::pos2(seg.left() + 2.0 + i as f32 * 33.5, seg.top() + 2.0),
                egui::vec2(32.0, 18.0),
            );
            let resp = ui.interact(r, egui::Id::new(("mode", i)), Sense::click());
            let mode = match i {
                1 => ViewMode::Source,
                2 => ViewMode::Split,
                _ => ViewMode::Preview,
            };
            let enabled = i == 0 || editable;
            let on = active_mode == mode;
            if on {
                ui.painter()
                    .rect_filled(r, CornerRadius::same(5), p.sel);
            } else if resp.hovered() && enabled {
                ui.painter()
                    .rect_filled(r, CornerRadius::same(5), p.hover);
            }
            let color = if !enabled {
                p.txt4
            } else if on {
                p.accent
            } else {
                p.muted
            };
            self.put_icon(
                ui,
                Rect::from_center_size(r.center(), egui::vec2(13.0, 13.0)),
                icon,
                color,
            );
            if enabled {
                let resp = resp.on_hover_text(match mode {
                    ViewMode::Preview => "预览 (Ctrl+Shift+V)",
                    ViewMode::Source => "源码 (Ctrl+Shift+S)",
                    ViewMode::Split => "分屏 (Ctrl+Shift+D)",
                });
                if resp.clicked() {
                    mode_click = Some(mode);
                }
            }
        }
        if let Some(mode) = mode_click {
            self.set_mode(mode);
        }
        let plus = Rect::from_center_size(
            egui::pos2(bar.right() - 18.0, bar.center().y),
            egui::vec2(26.0, 26.0),
        );
        let resp = ui.interact(plus, egui::Id::new("new-tab"), Sense::click());
        if resp.hovered() {
            ui.painter()
                .rect_filled(plus, CornerRadius::same(5), p.active);
        }
        self.put_icon(
            ui,
            Rect::from_center_size(plus.center(), egui::vec2(14.0, 14.0)),
            "plus",
            p.txt2,
        );
        if resp.on_hover_text("打开文件 (Ctrl+O)").clicked() {
            self.pick_file();
        }
    }

    fn pathbar(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let (bar, _) =
            ui.allocate_exact_size(egui::vec2(ui.available_width(), 33.0), Sense::hover());
        ui.painter()
            .rect_filled(bar, CornerRadius::ZERO, p.panel2);
        ui.painter().line_segment(
            [bar.left_bottom(), bar.right_bottom()],
            Stroke::new(1.0, p.line),
        );
        let active_info = self
            .active_tab()
            .map(|t| (t.path.clone(), t.ext.clone(), t.kind));
        if let Some((path, ext, kind)) = active_info {
            let comps: Vec<String> = path
                .components()
                .map(|c| c.as_os_str().to_string_lossy().to_string())
                .filter(|c| c != "\\" && c != "/")
                .collect();
            let mut x = bar.left() + 11.0;
            for (i, comp) in comps.iter().enumerate() {
                if i > 0 {
                    self.put_icon(
                        ui,
                        Rect::from_center_size(
                            egui::pos2(x + 5.0, bar.center().y),
                            egui::vec2(11.0, 11.0),
                        ),
                        "chevron-right",
                        p.txt4,
                    );
                    x += 12.0;
                }
                let last = i == comps.len() - 1;
                if last {
                    let (icon, color, _) = kind_meta(&ext, kind, &p);
                    self.put_icon(
                        ui,
                        Rect::from_center_size(
                            egui::pos2(x + 7.0, bar.center().y),
                            egui::vec2(13.0, 13.0),
                        ),
                        icon,
                        color,
                    );
                    x += 15.0;
                }
                let text = fit_text(ui, comp, 11.5, 200.0);
                let tw = text_width(ui, &text, 11.5);
                ui.painter().text(
                    egui::pos2(x, bar.center().y),
                    Align2::LEFT_CENTER,
                    text,
                    FontId::proportional(11.5),
                    if last { p.txt2 } else { p.muted },
                );
                x += tw + 8.0;
                if x > bar.right() - 120.0 {
                    break;
                }
            }
        }
        let mut x = bar.right() - 8.0;
        for tool in ["close", "refresh", "printer"] {
            let r = Rect::from_center_size(
                egui::pos2(x - 12.5, bar.center().y),
                egui::vec2(25.0, 25.0),
            );
            let resp = ui.interact(r, egui::Id::new(("path", tool)), Sense::click());
            if resp.hovered() {
                ui.painter()
                    .rect_filled(r, CornerRadius::same(5), p.active);
            }
            self.put_icon(
                ui,
                Rect::from_center_size(r.center(), egui::vec2(14.0, 14.0)),
                tool,
                if resp.hovered() { p.txt } else { p.txt2 },
            );
            if resp.clicked() && tool == "close" {
                if let Some(a) = self.active {
                    self.close_tab(a);
                }
            }
            x -= 27.0;
        }
    }

    fn statusbar(&mut self, ctx: &egui::Context) {
        let p = self.pal();
        egui::TopBottomPanel::bottom("statusbar")
            .exact_height(25.0)
            .frame(egui::Frame::default().fill(p.panel))
            .show(ctx, |ui| {
                let rect = ui.max_rect();
                ui.painter().line_segment(
                    [rect.left_top(), rect.right_top()],
                    Stroke::new(1.0, p.line),
                );
                let mut x = rect.left() + 10.0;
                ui.painter()
                    .circle_filled(egui::pos2(x + 3.0, rect.center().y), 3.0, p.green);
                x += 12.0;
                ui.painter().text(
                    egui::pos2(x, rect.center().y),
                    Align2::LEFT_CENTER,
                    "已同步",
                    FontId::proportional(11.0),
                    p.muted,
                );
                x += text_width(ui, "已同步", 11.0) + 16.0;
                if self.active_tab().map(|t| t.dirty).unwrap_or(false) {
                    ui.painter()
                        .circle_filled(egui::pos2(x + 3.0, rect.center().y), 3.0, p.amber);
                    x += 12.0;
                    ui.painter().text(
                        egui::pos2(x, rect.center().y),
                        Align2::LEFT_CENTER,
                        "未保存",
                        FontId::proportional(11.0),
                        p.amber,
                    );
                    x += text_width(ui, "未保存", 11.0) + 14.0;
                }
                if let Some(status) = self.status.clone() {
                    ui.painter().text(
                        egui::pos2(x, rect.center().y),
                        Align2::LEFT_CENTER,
                        fit_text(ui, &status, 11.0, 420.0),
                        FontId::proportional(11.0),
                        p.red,
                    );
                }
                if let Some(tab) = self.active_tab() {
                    let (_, color, label) = kind_meta(&tab.ext, tab.kind, &p);
                    ui.painter()
                        .circle_filled(egui::pos2(x + 3.0, rect.center().y), 2.5, color);
                    x += 10.0;
                    ui.painter().text(
                        egui::pos2(x, rect.center().y),
                        Align2::LEFT_CENTER,
                        label,
                        FontId::proportional(11.0),
                        p.muted,
                    );
                    x += text_width(ui, label, 11.0) + 14.0;
                    if tab.encoding != "—" {
                        let enc = tab.encoding.to_uppercase();
                        ui.painter().text(
                            egui::pos2(x, rect.center().y),
                            Align2::LEFT_CENTER,
                            &enc,
                            FontId::proportional(11.0),
                            p.muted,
                        );
                        x += text_width(ui, &enc, 11.0) + 14.0;
                    }
                    let size = util::human_size(tab.size);
                    ui.painter().text(
                        egui::pos2(x, rect.center().y),
                        Align2::LEFT_CENTER,
                        &size,
                        FontId::proportional(11.0),
                        p.muted,
                    );
                    x += text_width(ui, &size, 11.0) + 14.0;
                    if tab.line_count > 0 {
                        let label = format!("{} 行 · {} 字", tab.line_count, tab.word_count);
                        ui.painter().text(
                            egui::pos2(x, rect.center().y),
                            Align2::LEFT_CENTER,
                            &label,
                            FontId::proportional(11.0),
                            p.muted,
                        );
                    }
                }
                let mut rx = rect.right() - 10.0;
                let tabs_label = format!("{} 个标签", self.tabs.len());
                ui.painter().text(
                    egui::pos2(rx, rect.center().y),
                    Align2::RIGHT_CENTER,
                    &tabs_label,
                    FontId::proportional(11.0),
                    p.muted,
                );
                rx -= text_width(ui, &tabs_label, 11.0) + 16.0;
                ui.painter().text(
                    egui::pos2(rx, rect.center().y),
                    Align2::RIGHT_CENTER,
                    "预览",
                    FontId::proportional(11.0),
                    p.muted,
                );
                rx -= text_width(ui, "预览", 11.0) + 16.0;
                ui.painter().text(
                    egui::pos2(rx, rect.center().y),
                    Align2::RIGHT_CENTER,
                    format!("FileMeow {}", env!("CARGO_PKG_VERSION")),
                    FontId::proportional(11.0),
                    p.muted,
                );
            });
    }

    fn welcome(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let avail = ui.available_width();
        let content = (avail - 80.0).min(900.0).max(400.0);
        let pad = ((avail - content) / 2.0).max(40.0);
        egui::ScrollArea::vertical()
            .id_salt("welcome-scroll")
            .auto_shrink([false, false])
            .show(ui, |ui| {
                ui.add_space(52.0);
                ui.horizontal(|ui| {
                    ui.add_space(pad);
                    ui.vertical(|ui| {
                        ui.set_max_width(content);
                        let (gr, _) =
                            ui.allocate_exact_size(egui::vec2(62.0, 62.0), Sense::hover());
                        ui.painter()
                            .rect_filled(gr, CornerRadius::same(17), p.sel);
                        ui.painter().rect_stroke(
                            gr,
                            CornerRadius::same(17),
                            Stroke::new(1.0, p.sel_line),
                            StrokeKind::Inside,
                        );
                        self.put_icon(
                            ui,
                            Rect::from_center_size(gr.center(), egui::vec2(32.0, 32.0)),
                            "files",
                            p.accent,
                        );
                        ui.add_space(24.0);
                        ui.horizontal(|ui| {
                            if self.welcome_button(
                                ui,
                                "打开文件夹",
                                "folder-plus",
                                112.0,
                                true,
                            ) {
                                self.pick_folder();
                            }
                            ui.add_space(2.0);
                            if self.welcome_button(ui, "打开文件", "file", 112.0, false) {
                                self.pick_file();
                            }
                            ui.add_space(2.0);
                            if self.welcome_button(
                                ui,
                                "快速打开文件",
                                "search",
                                132.0,
                                false,
                            ) {
                                self.show_palette = true;
                            }
                        });
                        ui.add_space(36.0);
                        section_title(ui, "支持的格式", &p);
                        ui.add_space(10.0);
                        let formats: [(&str, &str, &str, Color32); 10] = [
                            ("markdown", "Markdown", "实时渲染 · 可编辑", p.blue),
                            ("code", "源代码", "60+ 语言高亮", p.accent),
                            ("json", "JSON", "折叠树 · 格式化", p.amber),
                            ("table", "CSV / TSV", "排序 · 筛选 · 编辑", p.green),
                            ("table", "Excel", "多工作表", p.green),
                            ("pdf", "PDF", "分页 · 文本层", p.red),
                            ("doc", "Word", "docx 正文", p.blue),
                            ("ppt", "PowerPoint", "pptx 幻灯片", p.orange),
                            ("zip", "压缩包", "zip / tar / gz", p.violet),
                            ("code", "Notebook", "单元与输出", p.orange),
                        ];
                        let gap = 9.0;
                        let mut cols = 4usize;
                        let mut card_w = (content - gap * 3.0) / 4.0;
                        if card_w < 150.0 {
                            cols = 3;
                            card_w = (content - gap * 2.0) / 3.0;
                        }
                        for chunk in formats.chunks(cols) {
                            ui.horizontal(|ui| {
                                for (icon, title, sub, color) in chunk {
                                    format_card(
                                        ui,
                                        &mut self.icons,
                                        icon,
                                        title,
                                        sub,
                                        *color,
                                        &p,
                                        card_w,
                                    );
                                }
                            });
                            ui.add_space(gap);
                        }                        ui.add_space(30.0);
                        let cols_w = (content - 26.0).max(300.0);
                        let left_w = cols_w * 0.55;
                        ui.horizontal(|ui| {
                            ui.vertical(|ui| {
                                ui.set_width(left_w);
                                section_title(ui, "最近打开（3 天内）", &p);
                                ui.add_space(8.0);
                                self.welcome_recents(ui);
                            });
                            ui.add_space(26.0);
                            ui.vertical(|ui| {
                                ui.set_width(cols_w - left_w - 26.0);
                                section_title(ui, "常用快捷键", &p);
                                ui.add_space(8.0);
                                self.welcome_shortcuts(ui);
                            });
                        });
                        ui.add_space(50.0);
                    });
                });
            });
    }

    fn search_view(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        ui.add_space(8.0);
        ui.horizontal(|ui| {
            ui.add_space(10.0);
            let resp = ui.add(
                egui::TextEdit::singleline(&mut self.search_query)
                    .hint_text("搜索内容…")
                    .background_color(p.bg_deep)
                    .text_color(p.txt)
                    .desired_width((ui.available_width() - 70.0).max(80.0)),
            );
            if resp.lost_focus() && ui.input(|i| i.key_pressed(egui::Key::Enter)) {
                self.run_search();
            }
            let btn = egui::Button::new(
                egui::RichText::new("搜索").size(11.5).color(p.txt),
            )
            .fill(p.panel2)
            .stroke(Stroke::new(1.0, p.line));
            if ui.add(btn).clicked() {
                self.run_search();
            }
        });
        if let Some(err) = &self.search_error {
            ui.add_space(8.0);
            ui.horizontal(|ui| {
                ui.add_space(12.0);
                ui.label(egui::RichText::new(err).size(11.5).color(p.red));
            });
            return;
        }
        if self.search_results.is_empty() {
            self.empty_side(ui, "全文搜索", "输入关键词后按回车，扫描当前文件夹");
            return;
        }
        let results = self.search_results.clone();
        for (path, line, snippet) in results {
            let name = path
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_owned();
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 36.0), Sense::click());
            if resp.hovered() {
                ui.painter().rect_filled(rect, CornerRadius::ZERO, p.hover);
            }
            ui.painter().text(
                egui::pos2(rect.left() + 12.0, rect.top() + 12.0),
                Align2::LEFT_CENTER,
                fit_text(ui, &format!("{name}:{line}"), 12.0, rect.width() - 24.0),
                FontId::proportional(12.0),
                p.txt,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 12.0, rect.top() + 26.0),
                Align2::LEFT_CENTER,
                fit_text(ui, &snippet, 10.5, rect.width() - 24.0),
                FontId::proportional(10.5),
                p.muted,
            );
            if resp.clicked() {
                self.open_path(path);
                if let Some(i) = self.active {
                    self.tabs[i].jump_line = Some(line);
                }
            }
        }
    }

    fn run_search(&mut self) {
        self.search_results.clear();
        let q = self.search_query.trim().to_lowercase();
        if q.is_empty() {
            return;
        }
        if self.root.is_none() {
            self.search_error = Some("先打开一个文件夹，再全文搜索".to_owned());
            return;
        }
        self.search_error = None;
        let mut count = 0usize;
        for path in &self.files_index {
            if count >= 200 {
                break;
            }
            let Ok(meta) = std::fs::metadata(path) else {
                continue;
            };
            if meta.len() > 2 * 1024 * 1024 {
                continue;
            }
            let Ok((text, _)) = util::read_text(path) else {
                continue;
            };
            for (i, line) in text.lines().enumerate() {
                if line.to_lowercase().contains(&q) {
                    let snippet: String = line.trim().chars().take(120).collect();
                    self.search_results.push((path.clone(), i + 1, snippet));
                    count += 1;
                    if count >= 200 {
                        break;
                    }
                }
            }
        }
    }

    fn outline_view(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let heads: Vec<(usize, String)> = self
            .active_tab()
            .and_then(|t| t.md.as_ref())
            .map(|blocks| {
                blocks
                    .iter()
                    .filter_map(|b| match b {
                        viewer::MdBlock::Heading(level, text) => Some((*level, text.clone())),
                        _ => None,
                    })
                    .collect()
            })
            .unwrap_or_default();
        if heads.is_empty() {
            self.empty_side(ui, "大纲", "打开 Markdown 后显示标题结构");
            return;
        }
        for (level, text) in heads {
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 24.0), Sense::click());
            if resp.hovered() {
                ui.painter().rect_filled(rect, CornerRadius::ZERO, p.hover);
            }
            let indent = 10.0 + (level.saturating_sub(1) as f32) * 12.0;
            ui.painter().text(
                egui::pos2(rect.left() + indent, rect.center().y),
                Align2::LEFT_CENTER,
                fit_text(ui, &text, 12.0, rect.width() - indent - 10.0),
                FontId::proportional(12.0),
                if level <= 2 { p.txt2 } else { p.muted },
            );
        }
    }

    fn bookmarks_view(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        if self.bookmarks.is_empty() {
            self.empty_side(ui, "收藏夹为空", "在资源管理器里右键文件即可收藏");
            return;
        }
        let items = self.bookmarks.clone();
        let mut remove: Option<PathBuf> = None;
        for path in items {
            let name = path
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_owned();
            let ext = util::ext_of(&path);
            let (icon, color, _) = kind_meta(&ext, util::kind_of(&ext), &p);
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 38.0), Sense::click());
            if resp.hovered() {
                ui.painter().rect_filled(rect, CornerRadius::ZERO, p.hover);
            }
            self.put_icon(
                ui,
                Rect::from_center_size(
                    egui::pos2(rect.left() + 18.0, rect.center().y),
                    egui::vec2(16.0, 16.0),
                ),
                icon,
                color,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 32.0, rect.top() + 12.0),
                Align2::LEFT_CENTER,
                fit_text(ui, &name, 12.0, rect.width() - 44.0),
                FontId::proportional(12.0),
                p.txt,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 32.0, rect.top() + 26.0),
                Align2::LEFT_CENTER,
                fit_text(
                    ui,
                    &path
                        .parent()
                        .map(|d| d.display().to_string())
                        .unwrap_or_default(),
                    10.5,
                    rect.width() - 44.0,
                ),
                FontId::proportional(10.5),
                p.muted,
            );
            let menu_path = path.clone();
            let clicked = resp.clicked();
            resp.context_menu(|ui| {
                if ui.button("从收藏移除").clicked() {
                    remove = Some(menu_path.clone());
                    ui.close_menu();
                }
            });
            if clicked {
                self.open_path(path);
            }
        }
        if let Some(path) = remove {
            self.bookmarks.retain(|p| !same_path(p, &path));
            self.save_config();
        }
    }

    fn welcome_shortcuts(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let items = [
            ("快速打开", "Ctrl P"),
            ("命令面板", "Ctrl Shift P"),
            ("保存", "Ctrl S"),
            ("全文搜索", "Ctrl Shift F"),
            ("查找替换", "Ctrl H"),
            ("预览 / 源码", "Ctrl Shift V"),
            ("分屏编辑", "Ctrl Shift D"),
        ];
        for (label, combo) in items {
            ui.horizontal(|ui| {
                ui.label(egui::RichText::new(label).size(11.5).color(p.txt2));
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    for key in combo.split(' ').rev() {
                        egui::Frame::default()
                            .fill(p.raised)
                            .corner_radius(CornerRadius::same(4))
                            .inner_margin(egui::Margin::symmetric(5, 2))
                            .show(ui, |ui| {
                                ui.label(
                                    egui::RichText::new(key).size(10.0).color(p.muted),
                                );
                            });
                    }
                });
            });
            ui.add_space(3.0);
        }
    }

    fn welcome_button(
        &mut self,
        ui: &mut egui::Ui,
        label: &str,
        icon: &str,
        w: f32,
        primary: bool,
    ) -> bool {
        let p = self.pal();
        let (rect, resp) = ui.allocate_exact_size(egui::vec2(w, 34.0), Sense::click());
        let bg = if primary {
            if resp.hovered() {
                p.accent.gamma_multiply(0.92)
            } else {
                p.accent
            }
        } else if resp.hovered() {
            p.raised
        } else {
            p.panel
        };
        ui.painter().rect_filled(rect, CornerRadius::same(8), bg);
        if !primary {
            ui.painter().rect_stroke(
                rect,
                CornerRadius::same(8),
                Stroke::new(1.0, p.line),
                StrokeKind::Inside,
            );
        }
        let fg = if primary { p.accent_ink } else { p.txt2 };
        let tw = text_width(ui, label, 12.5);
        let total = 23.0 + tw;
        let start = rect.center().x - total / 2.0;
        self.put_icon(
            ui,
            Rect::from_center_size(
                egui::pos2(start + 8.5, rect.center().y),
                egui::vec2(17.0, 17.0),
            ),
            icon,
            fg,
        );
        ui.painter().text(
            egui::pos2(start + 23.0, rect.center().y),
            Align2::LEFT_CENTER,
            label,
            FontId::proportional(12.5),
            fg,
        );
        resp.clicked()
    }

    fn welcome_recents(&mut self, ui: &mut egui::Ui) {
        let p = self.pal();
        let items = self.recents.clone();
        if items.is_empty() {
            ui.label(
                egui::RichText::new("还没有最近记录，打开任意文件后会出现在这里。")
                    .size(11.5)
                    .color(p.muted),
            );
            return;
        }
        for path in items.into_iter().take(6) {
            let name = path
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_owned();
            let ext = util::ext_of(&path);
            let (icon, color, _) = kind_meta(&ext, util::kind_of(&ext), &p);
            let (rect, resp) =
                ui.allocate_exact_size(egui::vec2(ui.available_width(), 36.0), Sense::click());
            if resp.hovered() {
                ui.painter()
                    .rect_filled(rect, CornerRadius::same(6), p.hover);
            }
            self.put_icon(
                ui,
                Rect::from_center_size(
                    egui::pos2(rect.left() + 16.0, rect.center().y),
                    egui::vec2(16.0, 16.0),
                ),
                icon,
                color,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 30.0, rect.top() + 11.0),
                Align2::LEFT_CENTER,
                fit_text(ui, &name, 12.0, rect.width() - 42.0),
                FontId::proportional(12.0),
                p.txt,
            );
            ui.painter().text(
                egui::pos2(rect.left() + 30.0, rect.top() + 25.0),
                Align2::LEFT_CENTER,
                fit_text(
                    ui,
                    &path
                        .parent()
                        .map(|d| d.display().to_string())
                        .unwrap_or_default(),
                    10.5,
                    rect.width() - 42.0,
                ),
                FontId::proportional(10.5),
                p.muted,
            );
            if resp.clicked() {
                self.open_path(path);
            }
        }
    }

    fn palette_window(&mut self, ctx: &egui::Context) {
        if !self.show_palette {
            return;
        }
        let p = self.pal();
        let mut open = self.show_palette;
        egui::Window::new("快速打开")
            .open(&mut open)
            .resizable(false)
            .collapsible(false)
            .default_width(560.0)
            .show(ctx, |ui| {
                ui.add(
                    egui::TextEdit::singleline(&mut self.palette_query)
                        .hint_text("输入文件名筛选…")
                        .desired_width(f32::INFINITY),
                );
                ui.separator();
                let q = self.palette_query.to_lowercase();
                let mut picked: Option<PathBuf> = None;
                let list: Vec<PathBuf> = self
                    .files_index
                    .iter()
                    .filter(|path| {
                        q.is_empty()
                            || path
                                .file_name()
                                .and_then(|n| n.to_str())
                                .map(|n| n.to_lowercase().contains(&q))
                                .unwrap_or(false)
                    })
                    .take(40)
                    .cloned()
                    .collect();
                if list.is_empty() {
                    ui.label(
                        egui::RichText::new(if self.root.is_some() {
                            "没有匹配的文件"
                        } else {
                            "先打开一个文件夹，才能在全库中搜索"
                        })
                        .size(11.5)
                        .color(p.muted),
                    );
                }
                egui::ScrollArea::vertical()
                    .id_salt("palette-list")
                    .max_height(320.0)
                    .show(ui, |ui| {
                        for path in list {
                            let name = path
                                .file_name()
                                .and_then(|n| n.to_str())
                                .unwrap_or("")
                                .to_owned();
                            let sub = path
                                .parent()
                                .map(|d| d.display().to_string())
                                .unwrap_or_default();
                            if ui
                                .selectable_label(false, format!("{name}    {sub}"))
                                .clicked()
                            {
                                picked = Some(path);
                            }
                        }
                    });
                if let Some(path) = picked {
                    self.open_path(path);
                    self.show_palette = false;
                    self.palette_query.clear();
                }
            });
        self.show_palette = open;
    }

    fn resize_edges(&mut self, ctx: &egui::Context) {
        if ctx.input(|i| i.viewport().maximized.unwrap_or(false)) {
            return;
        }
        let Some(pos) = ctx.input(|i| i.pointer.hover_pos()) else {
            return;
        };
        let rect = ctx.screen_rect();
        let edge = 6.0;
        let n = pos.y <= rect.top() + edge;
        let s = pos.y >= rect.bottom() - edge;
        let w = pos.x <= rect.left() + edge;
        let e = pos.x >= rect.right() - edge;
        let dir = match (n, s, w, e) {
            (true, _, true, _) => Some(egui::viewport::ResizeDirection::NorthWest),
            (true, _, _, true) => Some(egui::viewport::ResizeDirection::NorthEast),
            (_, true, true, _) => Some(egui::viewport::ResizeDirection::SouthWest),
            (_, true, _, true) => Some(egui::viewport::ResizeDirection::SouthEast),
            (true, _, _, _) => Some(egui::viewport::ResizeDirection::North),
            (_, true, _, _) => Some(egui::viewport::ResizeDirection::South),
            (_, _, true, _) => Some(egui::viewport::ResizeDirection::West),
            (_, _, _, true) => Some(egui::viewport::ResizeDirection::East),
            _ => None,
        };
        let Some(dir) = dir else {
            return;
        };
        let cursor = match dir {
            egui::viewport::ResizeDirection::NorthWest
            | egui::viewport::ResizeDirection::SouthEast => egui::CursorIcon::ResizeNwSe,
            egui::viewport::ResizeDirection::NorthEast
            | egui::viewport::ResizeDirection::SouthWest => egui::CursorIcon::ResizeNeSw,
            egui::viewport::ResizeDirection::North
            | egui::viewport::ResizeDirection::South => egui::CursorIcon::ResizeVertical,
            _ => egui::CursorIcon::ResizeHorizontal,
        };
        ctx.set_cursor_icon(cursor);
        if ctx.input(|i| i.pointer.primary_pressed()) {
            ctx.send_viewport_cmd(egui::ViewportCommand::BeginResize(dir));
        }
    }

    fn close_confirm(&mut self, ctx: &egui::Context) {
        let Some(index) = self.pending_close else {
            return;
        };
        if index >= self.tabs.len() {
            self.pending_close = None;
            return;
        }
        let name = self.tabs[index].title.clone();
        let mut choice = 0u8;
        egui::Window::new("未保存的更改")
            .collapsible(false)
            .resizable(false)
            .anchor(egui::Align2::CENTER_CENTER, egui::vec2(0.0, 0.0))
            .show(ctx, |ui| {
                ui.label(format!("“{name}”有未保存的更改，是否保存？"));
                ui.add_space(12.0);
                ui.horizontal(|ui| {
                    if ui.button("保存并关闭").clicked() {
                        choice = 1;
                    }
                    if ui.button("不保存").clicked() {
                        choice = 2;
                    }
                    if ui.button("取消").clicked() {
                        choice = 3;
                    }
                });
            });
        match choice {
            1 => {
                if self.tabs[index].save().is_ok() {
                    self.close_tab(index);
                    self.pending_close = None;
                } else {
                    self.status = Some("保存失败".to_owned());
                    self.pending_close = None;
                }
            }
            2 => {
                self.close_tab(index);
                self.pending_close = None;
            }
            3 => self.pending_close = None,
            _ => {}
        }
    }

    fn central(&mut self, ctx: &egui::Context) {
        let p = self.pal();
        egui::CentralPanel::default()
            .frame(egui::Frame::default().fill(p.bg))
            .show(ctx, |ui| {
                self.tabbar(ui);
                self.pathbar(ui);
                if self.tabs.is_empty() {
                    self.welcome(ui);
                    return;
                }
                let idx = self.active.unwrap_or(0);
                if idx >= self.tabs.len() {
                    return;
                }
                let body = self.font_size;
                let mono = self.mono_size;
                let dark = self.dark;
                match self.tabs[idx].mode {
                    ViewMode::Preview => {
                        viewer::show(ui, &mut self.tabs[idx], ctx, body, mono, dark)
                    }
                    ViewMode::Source => {
                        viewer::editor(ui, &mut self.tabs[idx], mono, dark)
                    }
                    ViewMode::Split => {
                        let area = ui.available_rect_before_wrap();
                        let handle_x = area.min.x + area.width() * self.split_ratio;
                        let handle = egui::Rect::from_min_max(
                            egui::pos2(handle_x - 4.0, area.min.y),
                            egui::pos2(handle_x + 4.0, area.max.y),
                        );
                        let drag = ui.interact(handle, ui.id().with("splitter"), Sense::drag());
                        if drag.hovered() || drag.dragged() {
                            ui.ctx().set_cursor_icon(egui::CursorIcon::ResizeHorizontal);
                        }
                        if drag.dragged() {
                            self.split_ratio = (self.split_ratio
                                + drag.drag_delta().x / area.width().max(1.0))
                            .clamp(0.22, 0.78);
                        }
                        if drag.drag_stopped() {
                            self.save_config();
                        }
                        let dx = area.min.x + area.width() * self.split_ratio;
                        let left_w = (dx - area.min.x).max(200.0);
                        let left_rect = egui::Rect::from_min_size(
                            area.min,
                            egui::vec2(left_w, area.height()),
                        );
                        let right_rect = egui::Rect::from_min_max(
                            egui::pos2(dx + 6.0, area.min.y),
                            area.max,
                        );
                        {
                            let tab = &mut self.tabs[idx];
                            ui.scope_builder(
                                egui::UiBuilder::new().max_rect(left_rect),
                                |ui| {
                                    ui.set_clip_rect(left_rect);
                                    viewer::show(ui, tab, ctx, body, mono, dark);
                                },
                            );
                        }
                        let p = self.pal();
                        ui.painter().line_segment(
                            [
                                egui::pos2(dx, area.min.y),
                                egui::pos2(dx, area.max.y),
                            ],
                            Stroke::new(
                                if drag.hovered() || drag.dragged() { 2.0 } else { 1.0 },
                                if drag.hovered() || drag.dragged() { p.accent } else { p.line },
                            ),
                        );
                        {
                            let tab = &mut self.tabs[idx];
                            let ext = tab.ext.clone();
                            let id = tab.id;
                            let w = (right_rect.width() - 20.0).max(160.0);
                            let mut changed = false;
                            ui.scope_builder(
                                egui::UiBuilder::new().max_rect(right_rect),
                                |ui| {
                                    ui.set_clip_rect(right_rect);
                                    if let Some(buf) = tab.buffer.as_mut() {
                                        changed = viewer::editor_buffer(
                                            ui, buf, id, &ext, mono, dark, w,
                                        );
                                    }
                                },
                            );
                            if changed {
                                tab.dirty = true;
                            }
                        }
                        ui.allocate_rect(area, Sense::hover());
                    }
                }
            });
    }
}

impl eframe::App for FileMeowApp {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        if let Some(result) = self.update_rx.as_ref().and_then(|rx| rx.try_recv().ok()) {
            self.update_msg = Some(result.0);
            self.update_url = result.1;
            self.update_has = result.2;
            self.update_rx = None;
        }
        if !self.viewport_ready {
            let monitor = ctx.input(|i| i.viewport().monitor_size);
            let ppp = ctx.pixels_per_point().max(1.0);
            let target = monitor.map(|size| {
                egui::vec2(
                    (size.x * 0.94).max(700.0),
                    (size.y * 0.92).max(460.0),
                )
            });
            let late = ctx.cumulative_frame_nr() > 40;
            if let Some(target) = target.or(if late {
                Some(egui::vec2(760.0, 470.0))
            } else {
                None
            }) {
                ctx.send_viewport_cmd(egui::ViewportCommand::InnerSize(target));
                ctx.send_viewport_cmd(egui::ViewportCommand::OuterPosition(egui::pos2(
                    0.0, 0.0,
                )));
                self.viewport_ready = true;
            }
        }
        if std::env::var("FILEMEOW_TEST_MODE").map(|m| m == "split").unwrap_or(false) {
            if self.active.map(|i| self.tabs[i].mode) != Some(ViewMode::Split) {
                self.set_mode(ViewMode::Split);
            }
        }
        if self.test_office_edit {
            self.test_office_edit = false;
            let mode = std::env::var("FILEMEOW_TEST_OFFICE_EDIT").unwrap_or_default();
            if let Some(i) = self.active {
                let path = self.tabs[i].path.clone();
                if let Some(office) = self.tabs[i].office.as_mut() {
                    if mode == "write" {
                        office.test_write(&path);
                    } else if mode == "format" {
                        office.test_format(&path);
                    } else if mode == "cell" {
                        office.test_cell(&path);
                    } else if mode == "sheet" {
                        office.test_sheet(&path);
                    } else if mode == "merge" {
                        office.test_merge(&path);
                    } else if mode == "layout" {
                        office.test_layout(&path);
                    } else if mode == "page" {
                        office.test_page(&path);
                    } else if mode == "formula" {
                        office.test_formula(&path);
                    } else if mode == "formula2" {
                        office.test_formula2(&path);
                    } else if mode == "formula3" {
                        office.test_formula3(&path);
                    } else if mode == "formula4" {
                        office.test_formula4(&path);
                    } else if mode == "toc" {
                        office.test_toc(&path);
                    } else if mode == "insert" {
                        office.test_insert(&path);
                    } else if mode == "link" {
                        office.test_link(&path);
                    } else if mode == "image" {
                        office.test_image(&path);
                    } else if mode == "list" {
                        office.test_list(&path);
                    } else if mode == "pagenum" {
                        office.test_page_number(&path);
                    } else if mode == "comment" {
                        office.test_comment(&path);
                    } else if mode == "commentdel" {
                        office.test_comment_delete(&path);
                    } else if mode == "header" {
                        office.test_header(&path);
                    } else if mode == "header2" {
                        office.test_header_update(&path);
                    } else if mode == "footer" {
                        office.test_footer(&path);
                    } else if mode == "blank" {
                        office.test_blank(&path);
                    } else if mode == "section" {
                        office.test_section(&path);
                    } else if mode == "sectionpage" {
                        office.test_section_page(&path);
                    } else if mode == "hfflags" {
                        office.test_hf_flags(&path);
                    } else if mode == "hfflagsoff" {
                        office.test_hf_flags_off(&path);
                    } else if mode == "headerfirst" {
                        office.test_header_first(&path);
                    } else if mode == "headersection" {
                        office.test_header_section(&path);
                    } else if mode == "table" {
                        office.test_table(&path);
                    } else if mode == "table2" {
                        office.test_table_delete(&path);
                    } else if mode == "wordmerge" {
                        office.test_word_merge(&path);
                    } else if mode == "wordmerge2" {
                        office.test_word_merge_down(&path);
                    } else if mode == "wordmerge3" {
                        office.test_word_split_down(&path);
                    } else if mode == "range" {
                        office.test_range(&path);
                    } else if mode == "painter" {
                        office.test_painter(&path);
                    } else if mode == "clearlist" {
                        office.test_clear_list(&path);
                    } else if mode == "ppt" {
                        office.test_ppt(&path);
                    } else if mode == "ppttext" {
                        office.test_ppt_text(&path);
                    } else if mode == "pptstyle" {
                        office.test_ppt_style(&path);
                    } else if mode == "pptnotes" {
                        office.test_ppt_notes(&path);
                    } else if mode == "pptalign" {
                        office.test_ppt_align(&path);
                    } else if mode == "pptdeco" {
                        office.test_ppt_deco(&path);
                    } else if mode == "pptbg" {
                        office.test_ppt_background(&path);
                    } else if mode == "pptcomment" {
                        office.test_ppt_comment(&path);
                    } else if mode == "ppttable" {
                        office.test_ppt_table(&path);
                    } else if mode == "ppttabletext" {
                        office.test_ppt_table_text(&path);
                    } else if mode == "ppttablerow" {
                        office.test_ppt_table_row(&path);
                    } else if mode == "ppttablecol" {
                        office.test_ppt_table_col(&path);
                    } else if mode == "pptlink" {
                        office.test_ppt_link(&path);
                    } else if mode == "pptsize" {
                        office.test_ppt_size(&path);
                    } else if mode == "ppthighlight" {
                        office.test_ppt_highlight(&path);
                    } else if mode == "pptlinespacing" {
                        office.test_ppt_line_spacing(&path);
                    } else if mode == "pptfont" {
                        office.test_ppt_font(&path);
                    } else if mode == "pptfooter" {
                        office.test_ppt_footer(&path);
                    } else if mode == "pptfooterall" {
                        office.test_ppt_footer_all(&path);
                    } else if mode == "ppttheme" {
                        office.test_ppt_theme(&path);
                    } else if mode == "pptbgimage" {
                        office.test_ppt_bg_image(&path);
                    } else if mode == "pptsizecustom" {
                        office.test_ppt_custom_size(&path);
                    } else if mode == "animpreserve" {
                        office.test_anim_preserve(&path);
                    } else if mode == "wordfind" {
                        office.test_word_find(&path);
                    } else if mode == "docximg" {
                        office.test_docx_image(&path);
                    } else if mode == "docxwrap" {
                        office.test_docx_wrap(&path);
                    } else if mode == "bookmark" {
                        office.test_bookmark(&path);
                    } else if mode == "bookmarkdel" {
                        office.test_bookmark_delete(&path);
                    } else if mode == "footnote" {
                        office.test_footnote(&path);
                    } else if mode == "pptfind" {
                        office.test_ppt_find(&path);
                    } else if mode == "pptcrop" {
                        office.test_ppt_crop(&path);
                    } else if mode == "pptaudio" {
                        office.test_ppt_audio(&path);
                    } else if mode == "pptvideo" {
                        office.test_ppt_video(&path);
                    } else if mode == "pptshape" {
                        office.test_ppt_shape(&path);
                    } else if mode == "pptpic" {
                        office.test_ppt_picture(&path);
                    } else if mode == "pptshape2" {
                        office.test_ppt_preset(&path);
                    } else if mode == "pptmove" {
                        office.test_ppt_move(&path);
                    } else if mode == "pptreorder" {
                        office.test_ppt_reorder(&path);
                    } else if mode == "pptslide" {
                        office.test_ppt_slide(&path);
                    } else if mode == "exportpdf" {
                        office.test_export_pdf();
                    } else if mode == "saveas" {
                        office.test_save_as(Path::new(
                            "../artifacts/research/saveas-test.docx",
                        ));
                    } else if mode == "autosave" {
                        office.test_autosave(&path);
                    } else if mode == "pptresize" {
                        office.test_ppt_resize(&path);
                    } else if mode == "pptcorner" {
                        office.test_ppt_corner(&path);
                    } else if mode == "pptundo" {
                        office.test_ppt_undo(&path);
                    } else if mode == "pptedge" {
                        office.test_ppt_edge(&path);
                    } else if mode == "copypaste" {
                        office.test_copy_paste(&path);
                    } else if mode == "pastetext" {
                        office.test_paste_text(&path);
                    } else if mode == "sort" {
                        office.test_sort(&path);
                    } else if mode == "condfmt" {
                        office.test_cond_format(&path);
                    } else if mode == "replace" {
                        office.test_replace(&path);
                    } else if mode == "hide" {
                        office.test_hide(&path);
                    } else if mode == "filter" {
                        office.test_filter(&path);
                    } else if mode == "dedup" {
                        office.test_dedup(&path);
                    } else if mode == "fill" {
                        office.test_fill(&path);
                    } else if mode == "autosum" {
                        office.test_autosum(&path);
                    } else if mode == "sheetmove" {
                        office.test_sheet_move(&path);
                    } else if mode == "xlsxformat" {
                        office.test_format_painter(&path);
                    } else if mode == "tabcolor" {
                        office.test_tab_color(&path);
                    } else if mode == "sheethide" {
                        office.test_sheet_hide(&path);
                    } else if mode == "border" {
                        office.test_border(&path);
                    } else if mode == "valign" {
                        office.test_vertical_align(&path);
                    } else if mode == "chart" {
                        office.test_chart(&path);
                    } else if mode == "chartline" {
                        office.test_chart_line(&path);
                    } else if mode == "chartpie" {
                        office.test_chart_pie(&path);
                    } else if mode == "charthbar" {
                        office.test_chart_hbar(&path);
                    } else if mode == "chartscatter" {
                        office.test_chart_scatter(&path);
                    } else if mode == "xlsxpic" {
                        office.test_excel_picture(&path);
                    } else if mode == "xlsxshape" {
                        office.test_excel_shape(&path);
                    } else if mode == "xlsxundo" {
                        office.test_xlsx_undo(&path);
                    } else if mode == "chartundo" {
                        office.test_chart_undo(&path);
                    } else if mode == "chartmulti" {
                        office.test_chart_multi(&path);
                    } else if mode == "validation" {
                        office.test_validation(&path);
                    } else if mode == "autofilter" {
                        office.test_auto_filter(&path);
                    } else if mode == "sheetcopy" {
                        office.test_sheet_copy(&path);
                    } else if mode == "condtext" {
                        office.test_cond_text(&path);
                    } else {
                        office.open_editor();
                    }
                }
            }
        }
        if self.test_present {
            self.test_present = false;
            if let Some(i) = self.active {
                if let Some(office) = self.tabs[i].office.as_mut() {
                    office.start_slideshow();
                    if let Ok(step) = std::env::var("FILEMEOW_TEST_PRESENT_STEP") {
                        if let Ok(step) = step.parse::<usize>() {
                            office.set_present_step(step);
                        }
                    }
                    if std::env::var_os("FILEMEOW_TEST_PRESENTER").is_some() {
                        office.start_presenter();
                    }
                    ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(true));
                }
            }
        }
        if self.test_search {
            self.test_search = false;
            self.activity = Activity::Search;
            self.sidebar_visible = true;
            self.search_query = self.test_search_query.clone();
            self.run_search();
            if std::env::var_os("FILEMEOW_TEST_SEARCH_OPEN").is_some() {
                if let Some((path, line, _)) = self.search_results.first().cloned() {
                    self.open_path(path);
                    if let Some(i) = self.active {
                        self.tabs[i].jump_line = Some(line);
                    }
                }
            }
        }
        if self.test_source {
            if self.active.map(|i| self.tabs[i].mode != ViewMode::Source) == Some(true) {
                self.set_mode(ViewMode::Source);
            }
        }
        if self.test_edit {
            self.test_edit = false;
            let dirty_only = std::env::var("FILEMEOW_TEST_EDIT")
                .map(|v| v == "dirty")
                .unwrap_or(false);
            if let Some(i) = self.active {
                self.tabs[i].ensure_buffer();
                if let Some(buf) = self.tabs[i].buffer.as_mut() {
                    buf.push_str("\n<!-- filemeow-save-test -->\n");
                }
                if dirty_only {
                    self.tabs[i].dirty = true;
                } else {
                    match self.tabs[i].save() {
                        Ok(()) => self.status = Some("已保存（测试）".to_owned()),
                        Err(e) => self.status = Some(e),
                    }
                }
                self.tabs[i].mode = ViewMode::Source;
            }
        }
        self.handle_input(ctx);
        self.resize_edges(ctx);
        self.titlebar(ctx);
        self.statusbar(ctx);
        self.activity_bar(ctx);
        if self.sidebar_visible {
            self.sidebar(ctx);
        }
        self.central(ctx);
        self.palette_window(ctx);
        self.close_confirm(ctx);
        self.maybe_screenshot(ctx);
    }
}

impl FileMeowApp {
    fn maybe_screenshot(&mut self, ctx: &egui::Context) {
        let Some(path) = self.shot_path.clone() else {
            return;
        };
        ctx.request_repaint();
        self.shot_frame += 1;
        for event in ctx.input(|i| i.events.clone()) {
            if let egui::Event::Screenshot { image, .. } = event {
                let [w, h] = image.size;
                let mut rgba = Vec::with_capacity(w * h * 4);
                for pixel in &image.pixels {
                    rgba.extend_from_slice(&[pixel.r(), pixel.g(), pixel.b(), pixel.a()]);
                }
                let _ = image::save_buffer(
                    &path,
                    &rgba,
                    w as u32,
                    h as u32,
                    image::ExtendedColorType::Rgba8,
                );
                ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                return;
            }
        }
        if !self.shot_requested && self.shot_frame >= self.shot_after {
            self.shot_requested = true;
            ctx.send_viewport_cmd(egui::ViewportCommand::Screenshot(
                egui::UserData::default(),
            ));
        }
    }
}

fn kind_meta(ext: &str, kind: FileKind, p: &Palette) -> (&'static str, Color32, &'static str) {
    match kind {
        FileKind::Markdown => ("markdown", p.blue, "Markdown"),
        FileKind::Code => match ext {
            "js" | "mjs" | "cjs" => ("code", p.amber, "JavaScript"),
            "ts" | "tsx" => ("code", p.blue, "TypeScript"),
            "py" => ("code", p.green, "Python"),
            "html" | "htm" => ("code", p.orange, "HTML"),
            "css" => ("code", p.violet, "CSS"),
            _ => ("code", p.accent, "源代码"),
        },
        FileKind::Json => ("json", p.amber, "JSON"),
        FileKind::Csv => ("table", p.green, "CSV"),
        FileKind::Image => ("image", p.violet, "图片"),
        FileKind::Archive => ("zip", p.orange, "压缩包"),
        FileKind::Pdf => ("pdf", p.red, "PDF"),
        FileKind::Office => match ext {
            "doc" | "docx" => ("doc", p.blue, "Word"),
            "xls" | "xlsx" | "xlsm" => ("table", p.green, "Excel"),
            _ => ("ppt", p.orange, "PowerPoint"),
        },
        FileKind::Unsupported => ("file", p.muted, "文件"),
    }
}

fn section_title(ui: &mut egui::Ui, text: &str, p: &Palette) {
    let (rect, _) =
        ui.allocate_exact_size(egui::vec2(ui.available_width(), 16.0), Sense::hover());
    ui.painter().text(
        rect.left_center(),
        Align2::LEFT_CENTER,
        text,
        FontId::proportional(11.0),
        p.muted,
    );
    let start = rect.left() + text_width(ui, text, 11.0) + 8.0;
    ui.painter().line_segment(
        [egui::pos2(start, rect.center().y), rect.right_center()],
        Stroke::new(1.0, p.line),
    );
}

fn format_card(
    ui: &mut egui::Ui,
    icons: &mut IconCache,
    icon: &str,
    title: &str,
    sub: &str,
    color: Color32,
    p: &Palette,
    w: f32,
) {
    let (rect, _) = ui.allocate_exact_size(egui::vec2(w, 54.0), Sense::hover());
    ui.painter().rect_filled(rect, CornerRadius::same(8), p.panel);
    ui.painter().rect_stroke(
        rect,
        CornerRadius::same(8),
        Stroke::new(1.0, p.line),
        StrokeKind::Inside,
    );
    if let Some(id) = icons.get(ui.ctx(), icon, 38, color) {
        let irect = Rect::from_center_size(
            egui::pos2(rect.left() + 22.0, rect.center().y),
            egui::vec2(22.0, 22.0),
        );
        let mut mesh = egui::Mesh::with_texture(id);
        let uv = Rect::from_min_max(egui::pos2(0.0, 0.0), egui::pos2(1.0, 1.0));
        mesh.add_rect_with_uv(irect, uv, Color32::WHITE);
        ui.painter().add(egui::Shape::mesh(mesh));
    }
    ui.painter().text(
        egui::pos2(rect.left() + 40.0, rect.top() + 20.0),
        Align2::LEFT_CENTER,
        title,
        FontId::proportional(12.0),
        p.txt,
    );
    ui.painter().text(
        egui::pos2(rect.left() + 40.0, rect.top() + 37.0),
        Align2::LEFT_CENTER,
        sub,
        FontId::proportional(10.5),
        p.muted,
    );
}

fn text_width(ui: &egui::Ui, text: &str, size: f32) -> f32 {
    ui.fonts(|f| {
        f.layout_no_wrap(text.to_owned(), FontId::proportional(size), Color32::WHITE)
            .size()
            .x
    })
}

fn fit_text(ui: &egui::Ui, text: &str, size: f32, max: f32) -> String {
    if max <= 6.0 {
        return String::new();
    }
    if text_width(ui, text, size) <= max {
        return text.to_owned();
    }
    let mut chars: Vec<char> = text.chars().collect();
    while !chars.is_empty() {
        chars.pop();
        let candidate: String = chars.iter().collect::<String>() + "…";
        if text_width(ui, &candidate, size) <= max {
            return candidate;
        }
    }
    "…".to_owned()
}

fn install_fonts(ctx: &egui::Context) {
    let mut fonts = egui::FontDefinitions::default();
    if let Ok(bytes) = std::fs::read(r"C:\Windows\Fonts\segoeui.ttf") {
        fonts
            .font_data
            .insert("segoe".to_owned(), egui::FontData::from_owned(bytes).into());
        fonts
            .families
            .entry(egui::FontFamily::Proportional)
            .or_default()
            .insert(0, "segoe".to_owned());
    }
    if let Ok(bytes) = std::fs::read(r"C:\Windows\Fonts\simhei.ttf") {
        fonts
            .font_data
            .insert("simhei".to_owned(), egui::FontData::from_owned(bytes).into());
        for family in [egui::FontFamily::Proportional, egui::FontFamily::Monospace] {
            fonts
                .families
                .entry(family)
                .or_default()
                .push("simhei".to_owned());
        }
    }
    if let Ok(bytes) = std::fs::read(r"C:\Windows\Fonts\consola.ttf") {
        fonts.font_data.insert(
            "consola".to_owned(),
            egui::FontData::from_owned(bytes).into(),
        );
        fonts
            .families
            .entry(egui::FontFamily::Monospace)
            .or_default()
            .insert(0, "consola".to_owned());
    }
    ctx.set_fonts(fonts);
}

#[derive(Serialize, Deserialize, Default)]
struct StoredConfig {
    #[serde(default)]
    bookmarks: Vec<String>,
    #[serde(default)]
    recents: Vec<String>,
    #[serde(default)]
    dark: Option<bool>,
    #[serde(default)]
    font_size: Option<f32>,
    #[serde(default)]
    mono_size: Option<f32>,
    #[serde(default)]
    split_ratio: Option<f32>,
    #[serde(default)]
    root: Option<String>,
}

fn version_greater(remote: &str, current: &str) -> bool {
    fn parts(v: &str) -> Vec<u32> {
        v.trim_start_matches('v')
            .split('.')
            .map(|p| {
                p.chars()
                    .take_while(|c| c.is_ascii_digit())
                    .collect::<String>()
                    .parse()
                    .unwrap_or(0)
            })
            .collect()
    }
    parts(remote) > parts(current)
}

fn config_path() -> PathBuf {
    if let Some(dir) = std::env::var_os("FILEMEOW_CONFIG_DIR") {
        return PathBuf::from(dir).join("native-2.json");
    }
    let base = std::env::var_os("APPDATA")
        .map(PathBuf::from)
        .unwrap_or_else(std::env::temp_dir);
    base.join("FileMeow2").join("native-2.json")
}

fn load_config() -> Option<StoredConfig> {
    let text = std::fs::read_to_string(config_path()).ok()?;
    serde_json::from_str(&text).ok()
}

fn same_path(a: &Path, b: &Path) -> bool {
    a == b || a.to_string_lossy().eq_ignore_ascii_case(&b.to_string_lossy())
}

/// `canonicalize` on Windows returns extended-length paths (`\\?\D:\...`), which
/// are ugly in breadcrumbs and break the usual separator look. Strip the prefix
/// while keeping a path the OS can still open.
fn clean_path(path: PathBuf) -> PathBuf {
    let s = path.to_string_lossy();
    if let Some(rest) = s.strip_prefix(r"\\?\UNC\") {
        return PathBuf::from(format!(r"\\{rest}"));
    }
    if let Some(rest) = s.strip_prefix(r"\\?\") {
        return PathBuf::from(rest);
    }
    path
}

fn read_dir(dir: &Path) -> Vec<DirItem> {
    let mut items = Vec::new();
    if let Ok(rd) = std::fs::read_dir(dir) {
        for entry in rd.flatten() {
            let path = entry.path();
            let name = entry.file_name().to_string_lossy().to_string();
            if matches!(name.as_str(), "__pycache__" | "node_modules" | ".git" | "target") {
                continue;
            }
            let is_dir = entry.file_type().map(|t| t.is_dir()).unwrap_or(false);
            items.push(DirItem { path, name, is_dir });
        }
    }
    items.sort_by(|a, b| {
        b.is_dir
            .cmp(&a.is_dir)
            .then_with(|| a.name.to_lowercase().cmp(&b.name.to_lowercase()))
    });
    items
}

fn read_zip(path: &Path) -> Vec<String> {
    match std::fs::File::open(path) {
        Ok(file) => match zip::ZipArchive::new(file) {
            Ok(mut archive) => {
                let mut out = Vec::new();
                for i in 0..archive.len() {
                    if let Ok(entry) = archive.by_index(i) {
                        out.push(format!("{}    {}", entry.name(), util::human_size(entry.size())));
                    }
                }
                out
            }
            Err(e) => vec![format!("无法读取 zip 目录：{e}")],
        },
        Err(e) => vec![format!("无法打开文件：{e}")],
    }
}
