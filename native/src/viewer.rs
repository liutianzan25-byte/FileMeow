use std::collections::HashMap;
use std::sync::{Arc, Mutex, OnceLock};

use eframe::egui;
use eframe::egui::text::{LayoutJob, TextFormat};
use eframe::egui::{Align2, Color32, CornerRadius, FontId, Rect, RichText, Sense, Stroke};

use crate::app::Tab;
use crate::theme::{self, Palette};
use crate::util::{self, FileKind};

pub enum MdBlock {
    Heading(usize, String),
    Para(String),
    Code(String, String),
    Quote(String),
    List(Vec<(String, String)>),
    Rule,
    Table(Vec<Vec<String>>),
    Callout { kind: String, lines: Vec<String> },
    Image { src: String, width: f32, alt: String },
    Center(bool),
}

pub fn show(
    ui: &mut egui::Ui,
    tab: &mut Tab,
    ctx: &egui::Context,
    body_size: f32,
    mono_size: f32,
    dark: bool,
) {
    let p = theme::palette(dark);
    match tab.kind {
        FileKind::Code => code_view(ui, tab, &p, mono_size, dark),        FileKind::Json => json_view(ui, tab, &p, mono_size),
        FileKind::Markdown => markdown_view(ui, tab, ctx, &p, body_size, mono_size, dark),
        FileKind::Csv => csv_view(ui, tab, &p, mono_size),
        FileKind::Image => image_view(ui, tab, ctx, &p),
        FileKind::Pdf => pdf_view(ui, tab, ctx, &p),
        FileKind::Archive => archive_view(ui, tab, &p, mono_size),
        FileKind::Office => {
            let path = tab.path.clone();
            let id = tab.id;
            let saved_as;
            if let Some(state) = tab.office.as_mut() {
                state.ui(ui, ctx, &p, &path, id);
                let dirty = state.dirty;
                tab.dirty = dirty;
                saved_as = state.take_saved_as();
            } else {
                office_view(ui, tab, &p, body_size);
                saved_as = None;
            }
            if let Some(path) = saved_as {
                tab.title = path
                    .file_name()
                    .and_then(|name| name.to_str())
                    .unwrap_or("Office")
                    .to_owned();
                tab.ext = path
                    .extension()
                    .and_then(|ext| ext.to_str())
                    .unwrap_or_default()
                    .to_ascii_lowercase();
                tab.path = path;
            }
        }
        _ => note_view(ui, tab, &p, body_size),
    }
}

/* ------------------------------------------------------------------ text */

fn code_view(ui: &mut egui::Ui, tab: &mut Tab, p: &Palette, mono_size: f32, dark: bool) {
    let jump = tab.jump_line.take();
    if tab.note.is_some() {
        note_view(ui, tab, p, mono_size);
        return;
    }
    let Some(styled) = &tab.styled else {
        note_view(ui, tab, p, mono_size);
        return;
    };
    let row_h = (mono_size + 3.0).max(10.0);
    let total = styled.len();
    let mut area = egui::ScrollArea::both()
        .id_salt(("code", tab.id))
        .auto_shrink([false, false]);
    if let Some(line) = jump {
        area = area.vertical_scroll_offset((line.saturating_sub(1)) as f32 * row_h);
    }
    area.show_rows(ui, row_h, total, |ui, range| {
            let font = FontId::monospace(mono_size);
            let num_font = FontId::monospace(mono_size - 1.0);
            ui.spacing_mut().item_spacing.y = 0.0;
            for idx in range {
                let segments = &styled[idx];
                let mut job = LayoutJob::default();
                let number = format!("{:>5}  ", idx + 1);
                job.append(
                    &number,
                    0.0,
                    TextFormat {
                        font_id: num_font.clone(),
                        color: p.muted,
                        ..Default::default()
                    },
                );
                let mut wrote = false;
                for (text, color) in segments {
                    let text = text.trim_end_matches(['\r', '\n']);
                    if text.is_empty() {
                        continue;
                    }
                    wrote = true;
                    job.append(
                        text,
                        0.0,
                        TextFormat {
                            font_id: font.clone(),
                            color: if dark { *color } else { p.txt },
                            ..Default::default()
                        },
                    );
                }
                if !wrote {
                    job.append(
                        " ",
                        0.0,
                        TextFormat {
                            font_id: font.clone(),
                            color: p.txt,
                            ..Default::default()
                        },
                    );
                }
                ui.label(job);
            }
        });
}

pub fn editor(ui: &mut egui::Ui, tab: &mut Tab, mono_size: f32, dark: bool) {
    let width = ui.available_width() - 24.0;
    let ext = tab.ext.clone();
    let tab_id = tab.id;
    let mut changed = false;
    if let Some(buf) = tab.buffer.as_mut() {
        changed = editor_buffer(ui, buf, tab_id, &ext, mono_size, dark, width);
    }
    if changed {
        tab.dirty = true;
    }
}

pub fn editor_buffer(
    ui: &mut egui::Ui,
    buffer: &mut String,
    tab_id: u64,
    ext: &str,
    mono_size: f32,
    dark: bool,
    width: f32,
) -> bool {
    let p = theme::palette(dark);
    let ext = ext.to_owned();
    let mut changed = false;
    let mut layouter = |ui: &egui::Ui, text: &dyn egui::TextBuffer, wrap_width: f32| {
        use std::hash::{Hash, Hasher};
        let source = text.as_str();
        let mut hasher = std::hash::DefaultHasher::new();
        source.hash(&mut hasher);
        let hash = hasher.finish();
        let cache = editor_cache();
        if let Ok(guard) = cache.lock() {
            if let Some((cached_hash, cached_wrap, galley)) = guard.get(&tab_id) {
                if *cached_hash == hash && (*cached_wrap - wrap_width).abs() < 0.5 {
                    return galley.clone();
                }
            }
        }
        let mut job = editor_job(source, &ext, mono_size, dark);
        job.wrap.max_width = wrap_width;
        let galley = ui.fonts(|f| f.layout_job(job));
        if let Ok(mut guard) = cache.lock() {
            guard.insert(tab_id, (hash, wrap_width, galley.clone()));
        }
        galley
    };
    egui::ScrollArea::both()
        .id_salt(("editor", tab_id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            ui.add_space(8.0);
            ui.horizontal(|ui| {
                ui.add_space(12.0);
                let resp = ui.add(
                    egui::TextEdit::multiline(buffer)
                        .font(egui::TextStyle::Monospace)
                        .desired_width(width)
                        .desired_rows(30)
                        .background_color(p.bg_deep)
                        .text_color(p.txt)
                        .layouter(&mut layouter),
                );
                changed = resp.changed();
            });
        });
    changed
}

type EditorCache = Mutex<HashMap<u64, (u64, f32, Arc<egui::Galley>)>>;

fn markdown_editor_job(text: &str, mono_size: f32, dark: bool) -> LayoutJob {
    let p = theme::palette(dark);
    let font = FontId::monospace(mono_size);
    let mut job = LayoutJob::default();
    let push = |job: &mut LayoutJob, text: &str, color: Color32| {
        job.append(
            text,
            0.0,
            TextFormat {
                font_id: font.clone(),
                color,
                ..Default::default()
            },
        );
    };
    let mut in_code = false;
    for line in text.split_inclusive('\n') {
        let trimmed = line.trim_start();
        let indent = &line[..line.len() - trimmed.len()];
        if trimmed.starts_with("```") {
            in_code = !in_code;
            push(&mut job, line, p.violet);
            continue;
        }
        if in_code {
            push(&mut job, line, p.green);
            continue;
        }
        if trimmed.starts_with('#') {
            push(&mut job, line, p.blue);
            continue;
        }
        if trimmed.starts_with('>') {
            push(&mut job, line, p.muted);
            continue;
        }
        let marker_len = if trimmed.starts_with("- ")
            || trimmed.starts_with("* ")
            || trimmed.starts_with("+ ")
        {
            2
        } else {
            let digits = trimmed.chars().take_while(|c| c.is_ascii_digit()).count();
            if digits > 0 && trimmed[digits..].starts_with(". ") {
                digits + 2
            } else {
                0
            }
        };
        if marker_len > 0 {
            push(&mut job, indent, p.txt);
            push(&mut job, &trimmed[..marker_len], p.accent);
            push(&mut job, &trimmed[marker_len..], p.txt);
        } else {
            push(&mut job, line, p.txt);
        }
    }
    job
}

fn code_lang_ext(lang: &str) -> String {
    match lang.to_ascii_lowercase().as_str() {
        "javascript" | "js" | "mjs" | "cjs" => "js",
        "typescript" | "ts" | "tsx" => "ts",
        "python" | "py" => "py",
        "rust" | "rs" => "rs",
        "bash" | "shell" | "sh" | "zsh" => "sh",
        "html" | "htm" => "html",
        "css" => "css",
        "json" | "jsonc" => "json",
        "yaml" | "yml" => "yaml",
        "sql" => "sql",
        "java" => "java",
        "go" => "go",
        "c" => "c",
        "cpp" | "c++" => "cpp",
        "csharp" | "cs" => "cs",
        "xml" => "xml",
        "markdown" | "md" => "md",
        "" => "txt",
        other => other,
    }
    .to_owned()
}

fn editor_cache() -> &'static EditorCache {
    static CACHE: OnceLock<EditorCache> = OnceLock::new();
    CACHE.get_or_init(|| Mutex::new(HashMap::new()))
}

fn editor_job(text: &str, ext: &str, mono_size: f32, dark: bool) -> LayoutJob {
    if matches!(ext, "md" | "markdown" | "mdx" | "mdown") {
        return markdown_editor_job(text, mono_size, dark);
    }
    use syntect::easy::HighlightLines;
    use syntect::util::LinesWithEndings;

    let mut job = LayoutJob::default();
    let font = FontId::monospace(mono_size);
    let plain = |text: &str, job: &mut LayoutJob| {
        job.append(
            text,
            0.0,
            TextFormat {
                font_id: font.clone(),
                color: if dark {
                    Color32::from_rgb(0xe8, 0xec, 0xf2)
                } else {
                    Color32::from_rgb(0x16, 0x20, 0x2b)
                },
                ..Default::default()
            },
        );
    };
    let syntaxes = SYNTAX.get_or_init(syntect::parsing::SyntaxSet::load_defaults_newlines);
    let themes = THEMES.get_or_init(syntect::highlighting::ThemeSet::load_defaults);
    let Some(theme) = themes.themes.get("base16-ocean.dark") else {
        plain(text, &mut job);
        return job;
    };
    let syntax = syntaxes
        .find_syntax_by_extension(ext)
        .unwrap_or_else(|| syntaxes.find_syntax_plain_text());
    let mut highlighter = HighlightLines::new(syntax, theme);
    for line in LinesWithEndings::from(text).take(40000) {
        match highlighter.highlight_line(line, syntaxes) {
            Ok(ranges) => {
                for (style, piece) in ranges {
                    let c = style.foreground;
                    job.append(
                        piece,
                        0.0,
                        TextFormat {
                            font_id: font.clone(),
                            color: if dark {
                                Color32::from_rgb(c.r, c.g, c.b)
                            } else {
                                Color32::from_rgb(0x16, 0x20, 0x2b)
                            },
                            ..Default::default()
                        },
                    );
                }
            }
            Err(_) => plain(line, &mut job),
        }
    }
    job
}

fn markdown_view(
    ui: &mut egui::Ui,
    tab: &mut Tab,
    ctx: &egui::Context,
    p: &Palette,
    body_size: f32,
    mono_size: f32,
    dark: bool,
) {
    let Some(blocks) = tab.md.take() else {
        return;
    };
    let jump = tab.jump_line.take();
    let mut area = egui::ScrollArea::vertical()
        .id_salt(("md", tab.id))
        .auto_shrink([false, false]);
    if let Some(line) = jump {
        area = area.vertical_scroll_offset(
            ((line.saturating_sub(1)) as f32 * 21.0 - 90.0).max(0.0),
        );
    }
    area.show(ui, |ui| {
            let avail = ui.available_width();
            let width = (avail - 64.0).min(1020.0).max(220.0);
            let pad = ((avail - width) / 2.0).max(28.0);
            ui.horizontal(|ui| {
                ui.add_space(pad);
                ui.vertical(|ui| {
                    ui.set_width(width);
                    ui.add_space(18.0);
                    let mut centered = false;
                    for block in &blocks {
                        match block {
                            MdBlock::Center(on) => centered = *on,
                            MdBlock::Heading(level, text) => {
                                let size = match level {
                                    1 => 30.0,
                                    2 => 23.0,
                                    3 => 18.0,
                                    _ => 15.5,
                                };
                                if centered {
                                    ui.add_space(if *level <= 2 { 12.0 } else { 6.0 });
                                    ui.vertical_centered(|ui| {
                                        ui.label(
                                            RichText::new(text)
                                                .size(size)
                                                .strong()
                                                .color(p.txt),
                                        );
                                    });
                                    ui.add_space(4.0);
                                } else {
                                    ui.add_space(if *level <= 2 { 16.0 } else { 9.0 });
                                    ui.label(
                                        RichText::new(text).size(size).strong().color(p.txt),
                                    );
                                    if *level == 2 {
                                        ui.add_space(3.0);
                                        let rect = ui.available_rect_before_wrap();
                                        ui.painter().line_segment(
                                            [
                                                rect.left_top(),
                                                egui::pos2(rect.left() + width, rect.left_top().y),
                                            ],
                                            egui::Stroke::new(1.0_f32, p.line),
                                        );
                                        ui.add_space(2.0);
                                    }
                                    ui.add_space(6.0);
                                }
                            }
                            MdBlock::Para(text) => {
                                let mut job = inline_job(text, body_size, mono_size, p);
                                job.wrap.max_width = width;
                                if centered {
                                    ui.vertical_centered(|ui| {
                                        ui.label(job);
                                    });
                                } else {
                                    ui.label(job);
                                }
                                ui.add_space(9.0);
                            }
                            MdBlock::Code(text, lang) => {
                                let mut job =
                                    editor_job(text, &code_lang_ext(lang), mono_size, dark);
                                job.wrap.max_width = width - 30.0;
                                egui::Frame::default()
                                    .fill(p.code_bg)
                                    .stroke(egui::Stroke::new(1.0, p.line))
                                    .corner_radius(CornerRadius::same(8))
                                    .inner_margin(egui::Margin::symmetric(12, 10))
                                    .show(ui, |ui| {
                                        ui.label(job);
                                    });
                                ui.add_space(10.0);
                            }
                            MdBlock::Quote(text) => {
                                let resp = egui::Frame::default()
                                    .fill(p.panel2)
                                    .inner_margin(egui::Margin::symmetric(12, 9))
                                    .show(ui, |ui| {
                                        ui.label(
                                            RichText::new(text)
                                                .size(body_size - 0.5)
                                                .color(p.muted),
                                        );
                                    });
                                let r = resp.response.rect;
                                ui.painter().rect_filled(
                                    Rect::from_min_size(
                                        egui::pos2(r.left() - 10.0, r.top() - 2.0),
                                        egui::vec2(2.0, r.height() + 4.0),
                                    ),
                                    CornerRadius::ZERO,
                                    p.line_hard,
                                );
                                ui.add_space(10.0);
                            }
                            MdBlock::List(items) => {
                                ui.add_space(2.0);
                                for (marker, item) in items {
                                    ui.horizontal(|ui| {
                                        ui.add_space(4.0);
                                        ui.label(
                                            RichText::new(marker)
                                                .size(body_size)
                                                .color(p.accent),
                                        );
                                        let mut job = inline_job(item, body_size, mono_size, p);
                                        job.wrap.max_width = width - 28.0;
                                        ui.label(job);
                                    });
                                    ui.add_space(2.0);
                                }
                                ui.add_space(8.0);
                            }
                            MdBlock::Rule => {
                                ui.add_space(8.0);
                                let rect = ui.available_rect_before_wrap();
                                ui.painter().line_segment(
                                    [
                                        rect.left_top(),
                                        egui::pos2(rect.left() + width, rect.left_top().y),
                                    ],
                                    egui::Stroke::new(1.0_f32, p.line),
                                );
                                ui.add_space(10.0);
                            }
                            MdBlock::Table(rows) => {
                                egui::ScrollArea::horizontal()
                                    .id_salt(("md-table", tab.id))
                                    .show(ui, |ui| {
                                        egui::Frame::default()
                                            .fill(p.panel)
                                            .stroke(egui::Stroke::new(1.0, p.line))
                                            .corner_radius(CornerRadius::same(8))
                                            .inner_margin(egui::Margin::symmetric(8, 4))
                                            .show(ui, |ui| {
                                                egui::Grid::new(("md-grid", tab.id, rows.len()))
                                                    .striped(true)
                                                    .spacing(egui::vec2(22.0, 7.0))
                                                    .show(ui, |ui| {
                                                        for (r, row) in rows.iter().enumerate() {
                                                            for cell in row {
                                                                let text = if r == 0 {
                                                                    RichText::new(cell)
                                                                        .strong()
                                                                        .size(body_size - 1.0)
                                                                        .color(p.txt)
                                                                } else {
                                                                    RichText::new(cell)
                                                                        .size(body_size - 1.0)
                                                                        .color(p.txt2)
                                                                };
                                                                ui.label(text);
                                                            }
                                                            ui.end_row();
                                                        }
                                                    });
                                            });
                                    });
                                ui.add_space(10.0);
                            }
                            MdBlock::Callout { kind, lines } => {
                                callout(ui, kind, lines, p, body_size, mono_size, width);
                                ui.add_space(10.0);
                            }
                            MdBlock::Image { src, width: iw, alt } => {
                                image_block(ui, tab, ctx, src, *iw, alt, p, centered, width);
                                ui.add_space(10.0);
                            }
                        }
                    }
                    ui.add_space(48.0);
                });
            });
        });
    tab.md = Some(blocks);
}

fn callout(
    ui: &mut egui::Ui,
    kind: &str,
    lines: &[String],
    p: &Palette,
    body_size: f32,
    mono_size: f32,
    width: f32,
) {
    let (color, title) = match kind {
        "TIP" => (p.green, "提示"),
        "WARNING" => (p.amber, "警告"),
        "CAUTION" => (p.red, "小心"),
        "IMPORTANT" => (p.blue, "重要"),
        _ => (p.blue, "注意"),
    };
    let fill = Color32::from_rgba_unmultiplied(color.r(), color.g(), color.b(), 18);
    let resp = egui::Frame::default()
        .fill(fill)
        .stroke(egui::Stroke::new(1.0, color.gamma_multiply(0.35)))
        .corner_radius(CornerRadius::same(8))
        .inner_margin(egui::Margin::symmetric(13, 10))
        .show(ui, |ui| {
            ui.set_width(width - 32.0);
            ui.label(
                RichText::new(title)
                    .size(11.5)
                    .strong()
                    .color(color),
            );
            ui.add_space(3.0);
            for (i, line) in lines.iter().enumerate() {
                let mut job = inline_job(line, body_size - 0.5, mono_size, p);
                job.wrap.max_width = width - 34.0;
                if i > 0 {
                    ui.add_space(2.0);
                }
                ui.label(job);
            }
        });
    let r = resp.response.rect;
    ui.painter().rect_filled(
        Rect::from_min_size(r.left_top(), egui::vec2(3.0, r.height())),
        CornerRadius::ZERO,
        color,
    );
}

fn image_block(
    ui: &mut egui::Ui,
    tab: &mut Tab,
    ctx: &egui::Context,
    src: &str,
    wanted_w: f32,
    alt: &str,
    p: &Palette,
    centered: bool,
    width: f32,
) {
    if !tab.md_images.contains_key(src) {
        let loaded = load_md_image(tab, ctx, src);
        tab.md_images.insert(src.to_owned(), loaded);
    }
    let cached = tab.md_images.get(src).and_then(|v| v.clone());
    match cached {
        Some((tex, natural)) => {
            let max_w = if wanted_w > 0.0 { wanted_w } else { width.min(640.0) };
            let scale = (max_w / natural.x).min(1.0);
            let size = natural * scale;
            if centered {
                ui.vertical_centered(|ui| {
                    ui.add(egui::Image::new(egui::load::SizedTexture::new(
                        tex.id(),
                        size,
                    )));
                });
            } else {
                ui.add(egui::Image::new(egui::load::SizedTexture::new(
                    tex.id(),
                    size,
                )));
            }
        }
        None => {
            ui.label(
                RichText::new(format!("[图片] {alt}"))
                    .size(11.0)
                    .color(p.muted),
            );
        }
    }
}

fn load_md_image(
    tab: &Tab,
    ctx: &egui::Context,
    src: &str,
) -> Option<(egui::TextureHandle, egui::Vec2)> {
    let base = tab.path.parent()?;
    let path = base.join(src.trim_start_matches("./"));
    let bytes = std::fs::read(path).ok()?;
    let decoded = image::load_from_memory(&bytes).ok()?;
    let rgba = decoded.to_rgba8();
    let size = [rgba.width() as usize, rgba.height() as usize];
    let color = egui::ColorImage::from_rgba_unmultiplied(size, rgba.as_raw());
    let tex = ctx.load_texture(
        format!("md-img-{}-{src}", tab.id),
        color,
        egui::TextureOptions::LINEAR,
    );
    Some((tex, egui::vec2(size[0] as f32, size[1] as f32)))
}

fn json_view(ui: &mut egui::Ui, tab: &Tab, p: &Palette, mono_size: f32) {
    let Some(value) = &tab.json else {
        note_view(ui, tab, p, mono_size);
        return;
    };
    egui::ScrollArea::vertical()
        .id_salt(("json", tab.id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            ui.add_space(8.0);
            let mut counter = 0usize;
            json_node(ui, None, value, 0, p, mono_size, &mut counter);
            ui.add_space(36.0);
        });
}

fn json_node(
    ui: &mut egui::Ui,
    key: Option<&str>,
    value: &serde_json::Value,
    depth: usize,
    p: &Palette,
    mono: f32,
    counter: &mut usize,
) {
    *counter += 1;
    if *counter > 8000 {
        return;
    }
    let key_prefix = key.map(|k| format!("{k}: ")).unwrap_or_default();
    match value {
        serde_json::Value::Object(map) => {
            let title = format!("{key_prefix}{{{} 项}}", map.len());
            egui::CollapsingHeader::new(
                RichText::new(title).monospace().size(mono).color(p.txt),
            )
            .id_salt((*counter, depth))
            .default_open(depth < 2)
            .show(ui, |ui| {
                for (k, v) in map {
                    json_node(ui, Some(k), v, depth + 1, p, mono, counter);
                }
            });
        }
        serde_json::Value::Array(items) => {
            let title = format!("{key_prefix}[{} 项]", items.len());
            egui::CollapsingHeader::new(
                RichText::new(title).monospace().size(mono).color(p.txt),
            )
            .id_salt((*counter, depth))
            .default_open(depth < 2)
            .show(ui, |ui| {
                for (i, v) in items.iter().enumerate() {
                    let k = i.to_string();
                    json_node(ui, Some(k.as_str()), v, depth + 1, p, mono, counter);
                }
            });
        }
        serde_json::Value::String(s) => {
            json_row(ui, key, &format!("\"{s}\""), p.green, mono, p);
        }
        serde_json::Value::Number(n) => {
            json_row(ui, key, &n.to_string(), p.amber, mono, p);
        }
        serde_json::Value::Bool(b) => {
            json_row(ui, key, if *b { "true" } else { "false" }, p.blue, mono, p);
        }
        serde_json::Value::Null => {
            json_row(ui, key, "null", p.muted, mono, p);
        }
    }
}

fn json_row(
    ui: &mut egui::Ui,
    key: Option<&str>,
    value: &str,
    color: Color32,
    mono: f32,
    p: &Palette,
) {
    ui.horizontal(|ui| {
        ui.add_space(4.0);
        if let Some(key) = key {
            ui.label(
                RichText::new(format!("{key}:"))
                    .monospace()
                    .size(mono)
                    .color(p.blue),
            );
        }
        let clipped = if value.chars().count() > 400 {
            format!("{}…", value.chars().take(400).collect::<String>())
        } else {
            value.to_owned()
        };
        ui.label(RichText::new(clipped).monospace().size(mono).color(color));
    });
}

fn csv_view(ui: &mut egui::Ui, tab: &Tab, p: &Palette, mono_size: f32) {
    let Some(rows) = &tab.rows else {
        return;
    };
    egui::ScrollArea::both()
        .id_salt(("csv", tab.id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            egui::Grid::new(("csv-grid", tab.id))
                .striped(true)
                .spacing(egui::vec2(20.0, 5.0))
                .show(ui, |ui| {
                    for row in rows.iter().take(2000) {
                        for cell in row.iter().take(64) {
                            ui.label(RichText::new(cell).monospace().size(mono_size - 1.0));
                        }
                        ui.end_row();
                    }
                });
            if rows.len() > 2000 {
                ui.label(RichText::new("仅显示前 2000 行").size(11.0).color(p.muted));
            }
        });
}

/* ----------------------------------------------------------------- image */

fn image_view(ui: &mut egui::Ui, tab: &mut Tab, ctx: &egui::Context, p: &Palette) {
    let Some(img) = &mut tab.img else {
        return;
    };
    if img.texture.is_none() && img.error.is_none() {
        match image::load_from_memory(&img.bytes) {
            Ok(decoded) => {
                let rgba = decoded.to_rgba8();
                let size = [rgba.width() as usize, rgba.height() as usize];
                let color = egui::ColorImage::from_rgba_unmultiplied(size, rgba.as_raw());
                let texture = ctx.load_texture(
                    format!("image-{}", tab.id),
                    color,
                    egui::TextureOptions::LINEAR,
                );
                img.texture = Some(texture);
                img.size = Some(size);
            }
            Err(err) => img.error = Some(err.to_string()),
        }
    }
    if let Some(err) = &img.error {
        ui.centered_and_justified(|ui| {
            ui.label(RichText::new(format!("无法解码图片：{err}")).color(p.muted));
        });
        return;
    }
    let Some(texture) = &img.texture else {
        return;
    };
    let [w, h] = img.size.unwrap_or([1, 1]);
    let avail = ui.available_size();
    let scale = (avail.x / w as f32)
        .min(avail.y / h as f32)
        .min(1.0)
        .max(0.05);
    let size = egui::vec2(w as f32 * scale, h as f32 * scale);
    egui::ScrollArea::both()
        .id_salt(("image", tab.id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            ui.centered_and_justified(|ui| {
                ui.add(egui::Image::new(egui::load::SizedTexture::new(
                    texture.id(),
                    size,
                )));
            });
        });
}

/* --------------------------------------------------------------- archive */

fn pdf_view(ui: &mut egui::Ui, tab: &mut Tab, ctx: &egui::Context, p: &Palette) {
    let Some(state) = tab.pdf.as_mut() else {
        note_view(ui, tab, p, 13.0);
        return;
    };
    let count = state.pages.len();
    let avail = ui.available_width();
    let page_w = (avail - 80.0).clamp(280.0, 1000.0);
    let key = format!("pdf-{}", tab.id);
    egui::ScrollArea::vertical()
        .id_salt(("pdf", tab.id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            ui.add_space(14.0);
            for i in 0..count {
                let [pw, ph] = state.pages[i];
                let height = page_w * (ph / pw.max(1.0));
                let pad = ((ui.available_width() - page_w) / 2.0).max(10.0);
                ui.horizontal(|ui| {
                    ui.add_space(pad);
                    let (rect, _) = ui.allocate_exact_size(
                        egui::vec2(page_w, height),
                        Sense::hover(),
                    );
                    let visible = ui.is_rect_visible(rect);
                    if visible {
                        let target =
                            (page_w * ctx.pixels_per_point()).min(1500.0) as i32;
                        if let Some((tex, _)) =
                            state.page_texture(i, target, ctx, &key)
                        {
                            ui.painter().image(
                                tex,
                                rect,
                                Rect::from_min_max(
                                    egui::pos2(0.0, 0.0),
                                    egui::pos2(1.0, 1.0),
                                ),
                                Color32::WHITE,
                            );
                        } else {
                            ui.painter().rect_filled(rect, CornerRadius::ZERO, p.panel);
                            ui.painter().rect_stroke(
                                rect,
                                CornerRadius::ZERO,
                                Stroke::new(1.0_f32, p.line),
                                egui::StrokeKind::Inside,
                            );
                            ui.painter().text(
                                rect.center(),
                                Align2::CENTER_CENTER,
                                format!("第 {} 页渲染失败", i + 1),
                                FontId::proportional(12.0),
                                p.muted,
                            );
                        }
                    } else {
                        ui.painter().rect_filled(rect, CornerRadius::ZERO, p.panel);
                    }
                    let pill = Rect::from_min_size(
                        egui::pos2(rect.right() - 78.0, rect.bottom() - 28.0),
                        egui::vec2(66.0, 18.0),
                    );
                    ui.painter().rect_filled(
                        pill,
                        CornerRadius::same(5),
                        Color32::from_black_alpha(150),
                    );
                    ui.painter().text(
                        pill.center(),
                        Align2::CENTER_CENTER,
                        format!("{} / {}", i + 1, count),
                        FontId::proportional(10.5),
                        Color32::WHITE,
                    );
                });
                ui.add_space(16.0);
            }
            ui.add_space(30.0);
        });
}

fn archive_view(ui: &mut egui::Ui, tab: &Tab, p: &Palette, mono_size: f32) {
    if tab.note.is_some() {
        note_view(ui, tab, p, mono_size);
        return;
    }
    let Some(entries) = &tab.archive else {
        return;
    };
    egui::ScrollArea::vertical()
        .id_salt(("archive", tab.id))
        .auto_shrink([false, false])
        .show(ui, |ui| {
            for entry in entries {
                ui.label(RichText::new(entry).monospace().size(mono_size - 1.0));
            }
        });
}

/* ------------------------------------------------------------------ note */

fn office_view(ui: &mut egui::Ui, tab: &Tab, p: &Palette, body_size: f32) {
    let (letter, color) = match tab.ext.as_str() {
        "xlsx" | "xls" | "xlsm" | "csv" => ("X", p.green),
        "pptx" | "ppt" => ("P", p.orange),
        _ => ("W", p.blue),
    };
    ui.vertical_centered(|ui| {
        ui.add_space(72.0);
        let (rect, _) = ui.allocate_exact_size(egui::vec2(72.0, 72.0), Sense::hover());
        ui.painter()
            .rect_filled(rect, CornerRadius::same(16), p.panel2);
        ui.painter().rect_stroke(
            rect,
            CornerRadius::same(16),
            Stroke::new(1.0, p.line),
            egui::StrokeKind::Inside,
        );
        ui.painter().text(
            rect.center(),
            Align2::CENTER_CENTER,
            letter,
            FontId::proportional(32.0),
            color,
        );
        ui.add_space(16.0);
        ui.label(RichText::new(&tab.title).size(body_size + 4.0).color(p.txt));
        ui.add_space(4.0);
        ui.label(
            RichText::new(format!(
                "{} · {}",
                tab.ext.to_uppercase(),
                util::human_size(tab.size)
            ))
            .size(body_size - 1.0)
            .color(p.muted),
        );
        ui.add_space(14.0);
        ui.label(
            RichText::new("Office 三件套将在后续用 Univer 接入；当前可先用系统默认程序打开。")
                .size(body_size - 1.0)
                .color(p.txt2),
        );
        ui.add_space(18.0);
        let open = egui::Button::new(
            RichText::new("用系统默认程序打开")
                .size(body_size)
                .color(p.txt),
        )
        .fill(p.panel2)
        .stroke(Stroke::new(1.0, p.line));
        if ui.add(open).clicked() {
            util::open_external(&tab.path);
        }
        ui.add_space(6.0);
        let reveal = egui::Button::new(
            RichText::new("在资源管理器中显示")
                .size(body_size - 1.0)
                .color(p.txt2),
        )
        .fill(p.bg)
        .stroke(Stroke::new(1.0, p.line_soft));
        if ui.add(reveal).clicked() {
            util::reveal(&tab.path);
        }
    });
}

fn note_view(ui: &mut egui::Ui, tab: &Tab, p: &Palette, body_size: f32) {
    let text = tab
        .note
        .clone()
        .unwrap_or_else(|| "没有可显示的内容".to_owned());
    ui.vertical_centered(|ui| {
        ui.add_space(90.0);
        ui.label(
            RichText::new(&tab.title)
                .size(body_size + 3.0)
                .strong()
                .color(p.txt),
        );
        ui.add_space(8.0);
        ui.label(egui::RichText::new(text).size(body_size - 1.0).color(p.muted));
        ui.add_space(6.0);
        ui.label(
            RichText::new(util::human_size(tab.size))
                .size(11.0)
                .color(p.muted),
        );
    });
}

/* --------------------------------------------------------------- parsing */

fn inline_job(text: &str, body_size: f32, mono_size: f32, p: &Palette) -> LayoutJob {
    let mut job = LayoutJob::default();
    let chars: Vec<char> = text.chars().collect();
    let mut buf = String::new();
    let mut i = 0;
    let push = |job: &mut LayoutJob, buf: &mut String, format: TextFormat| {
        if !buf.is_empty() {
            job.append(buf, 0.0, format);
            buf.clear();
        }
    };
    let plain = || TextFormat {
        font_id: FontId::proportional(body_size),
        color: p.txt,
        ..Default::default()
    };
    while i < chars.len() {
        let ch = chars[i];
        if ch == '<' {
            if let Some(end) = (i..chars.len()).find(|&j| chars[j] == '>') {
                let tag: String = chars[i + 1..end].iter().collect();
                if tag.trim().to_ascii_lowercase().starts_with("br") {
                    buf.push(' ');
                }
                i = end + 1;
                continue;
            }
        }
        if ch == '`' {
            if let Some(end) = (i + 1..chars.len()).find(|&j| chars[j] == '`') {
                push(&mut job, &mut buf, plain());
                let code: String = chars[i + 1..end].iter().collect();
                job.append(
                    &code,
                    0.0,
                    TextFormat {
                        font_id: FontId::monospace((mono_size - 1.5).max(9.0)),
                        color: p.txt2,
                        background: p.raised,
                        expand_bg: 2.0,
                        ..Default::default()
                    },
                );
                i = end + 1;
                continue;
            }
        }
        if ch == '*' && i + 1 < chars.len() && chars[i + 1] == '*' {
            if let Some(end) = (i + 2..chars.len().saturating_sub(1))
                .find(|&j| chars[j] == '*' && chars[j + 1] == '*')
            {
                push(&mut job, &mut buf, plain());
                let bold: String = chars[i + 2..end].iter().collect();
                job.append(
                    &bold,
                    0.0,
                    TextFormat {
                        font_id: FontId::proportional(body_size),
                        color: p.txt,
                        ..Default::default()
                    },
                );
                i = end + 2;
                continue;
            }
        }
        if ch == '*' && (i + 1 >= chars.len() || chars[i + 1] != '*') {
            if let Some(end) = (i + 1..chars.len()).find(|&j| chars[j] == '*') {
                if chars.get(i + 1) != Some(&' ') {
                    push(&mut job, &mut buf, plain());
                    let italic: String = chars[i + 1..end].iter().collect();
                    job.append(
                        &italic,
                        0.0,
                        TextFormat {
                            font_id: FontId::proportional(body_size),
                            color: p.txt,
                            italics: true,
                            ..Default::default()
                        },
                    );
                    i = end + 1;
                    continue;
                }
            }
        }
        if ch == '[' {
            if let Some(close) = (i + 1..chars.len()).find(|&j| chars[j] == ']') {
                if close + 1 < chars.len() && chars[close + 1] == '(' {
                    if let Some(end) = (close + 2..chars.len()).find(|&j| chars[j] == ')') {
                        push(&mut job, &mut buf, plain());
                        let label: String = chars[i + 1..close].iter().collect();
                        job.append(
                            &label,
                            0.0,
                            TextFormat {
                                font_id: FontId::proportional(body_size),
                                color: p.blue,
                                underline: egui::Stroke::new(
                                    1.0_f32,
                                    p.blue.gamma_multiply(0.35),
                                ),
                                ..Default::default()
                            },
                        );
                        i = end + 1;
                        continue;
                    }
                }
            }
        }
        buf.push(ch);
        i += 1;
    }
    if !buf.is_empty() {
        job.append(&buf, 0.0, plain());
    }
    for section in &mut job.sections {
        if section.format.font_id.family == egui::FontFamily::Proportional
            && section.format.font_id.size >= body_size - 2.0
        {
            section.format.line_height = Some(body_size * 1.72);
        }
    }
    job
}

pub fn parse_markdown(text: &str) -> Vec<MdBlock> {
    let lines: Vec<&str> = text.lines().collect();
    let mut blocks = Vec::new();
    let mut i = 0;
    let mut centered = false;
    while i < lines.len() {
        let line = lines[i];
        let trimmed = line.trim();
        if trimmed.is_empty() {
            i += 1;
            continue;
        }
        if trimmed.starts_with('<') {
            let low = trimmed.to_ascii_lowercase();
            if low.starts_with("<div") || (low.starts_with("<p") && low.contains("center")) {
                if low.contains("center") && !centered {
                    blocks.push(MdBlock::Center(true));
                    centered = true;
                }
                i += 1;
                continue;
            }
            if low.starts_with("</div") || low.starts_with("</p") {
                if centered {
                    blocks.push(MdBlock::Center(false));
                    centered = false;
                }
                i += 1;
                continue;
            }
            if low.starts_with("<img") {
                if let Some(block) = parse_img_tag(trimmed) {
                    blocks.push(block);
                }
                i += 1;
                continue;
            }
            i += 1;
            continue;
        }
        if trimmed.starts_with("```") {
            let lang = trimmed.trim_start_matches('`').trim().to_owned();
            let mut code = String::new();
            i += 1;
            while i < lines.len() && !lines[i].trim_start().starts_with("```") {
                code.push_str(lines[i]);
                code.push('\n');
                i += 1;
            }
            i += 1;
            blocks.push(MdBlock::Code(code, lang));
            continue;
        }
        if trimmed.starts_with("> [!") {
            let end = trimmed.find(']').unwrap_or(trimmed.len());
            let kind = trimmed[4..end].trim().to_ascii_uppercase();
            let mut body = Vec::new();
            i += 1;
            while i < lines.len() {
                let t = lines[i].trim();
                if let Some(rest) = t.strip_prefix('>') {
                    body.push(rest.trim().to_owned());
                    i += 1;
                } else {
                    break;
                }
            }
            blocks.push(MdBlock::Callout { kind, lines: body });
            continue;
        }
        let hashes = line.chars().take_while(|c| *c == '#').count();
        if hashes > 0 && hashes <= 6 && line.chars().nth(hashes) == Some(' ') {
            let text = line[hashes + 1..].trim().to_owned();
            blocks.push(MdBlock::Heading(hashes, text));
            i += 1;
            continue;
        }
        if trimmed == "---" || trimmed == "***" || trimmed == "___" {
            blocks.push(MdBlock::Rule);
            i += 1;
            continue;
        }
        if line.contains('|') && i + 1 < lines.len() && is_table_sep(lines[i + 1]) {
            let mut rows = Vec::new();
            rows.push(split_table_row(line));
            i += 2;
            while i < lines.len() && lines[i].contains('|') {
                rows.push(split_table_row(lines[i]));
                i += 1;
            }
            blocks.push(MdBlock::Table(rows));
            continue;
        }
        if trimmed.starts_with("> ") || trimmed == ">" {
            let mut quote = String::new();
            while i < lines.len() && lines[i].trim().starts_with('>') {
                let t = lines[i].trim().trim_start_matches('>').trim();
                if !quote.is_empty() {
                    quote.push('\n');
                }
                quote.push_str(t);
                i += 1;
            }
            blocks.push(MdBlock::Quote(quote));
            continue;
        }
        // ordered list
        if ordered_marker(trimmed).is_some() {
            let mut items = Vec::new();
            while i < lines.len() {
                if let Some((n, rest)) = ordered_marker(lines[i].trim()) {
                    items.push((format!("{n}."), rest.to_owned()));
                    i += 1;
                } else {
                    break;
                }
            }
            blocks.push(MdBlock::List(items));
            continue;
        }
        // task list
        if let Some((checked, rest)) = task_marker(trimmed) {
            let mut items = Vec::new();
            let mut first = Some((checked, rest.to_owned()));
            i += 1;
            if let Some(item) = first.take() {
                items.push(task_item(item.0, &item.1));
            }
            while i < lines.len() {
                if let Some((c, rest)) = task_marker(lines[i].trim()) {
                    items.push(task_item(c, rest));
                    i += 1;
                } else {
                    break;
                }
            }
            blocks.push(MdBlock::List(items));
            continue;
        }
        // unordered list
        if bullet_marker(trimmed).is_some() {
            let mut items = Vec::new();
            while i < lines.len() {
                if let Some(rest) = bullet_marker(lines[i].trim()) {
                    items.push(("•".to_owned(), rest.to_owned()));
                    i += 1;
                } else {
                    break;
                }
            }
            blocks.push(MdBlock::List(items));
            continue;
        }
        // paragraph: gather until a blank line or a block starter
        let mut para = String::new();
        while i < lines.len() {
            let t = lines[i].trim();
            if t.is_empty() || is_block_start(lines.as_slice(), i) {
                break;
            }
            if !para.is_empty() {
                para.push(' ');
            }
            para.push_str(t);
            i += 1;
        }
        if !para.is_empty() {
            blocks.push(MdBlock::Para(para));
        } else {
            i += 1;
        }
    }
    if centered {
        blocks.push(MdBlock::Center(false));
    }
    blocks
}

fn task_item(checked: bool, text: &str) -> (String, String) {
    (
        if checked { "☑" } else { "☐" }.to_owned(),
        text.to_owned(),
    )
}

fn ordered_marker(t: &str) -> Option<(usize, &str)> {
    let dot = t.find(". ")?;
    let digits = &t[..dot];
    if digits.is_empty() || !digits.chars().all(|c| c.is_ascii_digit()) {
        return None;
    }
    let n: usize = digits.parse().ok()?;
    Some((n, &t[dot + 2..]))
}

fn task_marker(t: &str) -> Option<(bool, &str)> {
    let rest = t
        .strip_prefix("- ")
        .or_else(|| t.strip_prefix("* "))
        .or_else(|| t.strip_prefix("+ "))?;
    if let Some(r) = rest.strip_prefix("[x] ").or_else(|| rest.strip_prefix("[X] ")) {
        Some((true, r))
    } else {
        rest.strip_prefix("[ ] ").map(|r| (false, r))
    }
}

fn bullet_marker(t: &str) -> Option<&str> {
    t.strip_prefix("- ")
        .or_else(|| t.strip_prefix("* "))
        .or_else(|| t.strip_prefix("+ "))
}

fn parse_img_tag(tag: &str) -> Option<MdBlock> {
    let src = attr(tag, "src")?;
    let width = attr(tag, "width")
        .and_then(|w| w.trim_end_matches("px").parse::<f32>().ok())
        .unwrap_or(0.0);
    let alt = attr(tag, "alt").unwrap_or_default();
    Some(MdBlock::Image { src, width, alt })
}

fn attr(tag: &str, name: &str) -> Option<String> {
    let needle = format!("{name}=");
    let pos = tag.find(&needle)? + needle.len();
    let rest = &tag[pos..];
    let quote = rest.chars().next()?;
    if quote == '"' || quote == '\'' {
        let end = rest[1..].find(quote)? + 1;
        Some(rest[1..end].to_owned())
    } else {
        let end = rest
            .find(|c: char| c.is_whitespace() || c == '>')
            .unwrap_or(rest.len());
        Some(rest[..end].to_owned())
    }
}

fn is_block_start(lines: &[&str], i: usize) -> bool {
    let line = lines[i];
    let t = line.trim();
    if t.is_empty()
        || t.starts_with("```")
        || t.starts_with("> ")
        || t.starts_with("> [!")
        || t.starts_with('<')
        || t == "---"
        || t == "***"
        || t == "___"
    {
        return true;
    }
    if t.starts_with("- ") || t.starts_with("* ") || t.starts_with("+ ") {
        return true;
    }
    if ordered_marker(t).is_some() {
        return true;
    }
    let hashes = line.chars().take_while(|c| *c == '#').count();
    if hashes > 0 && hashes <= 6 && line.chars().nth(hashes) == Some(' ') {
        return true;
    }
    line.contains('|') && i + 1 < lines.len() && is_table_sep(lines[i + 1])
}

fn is_table_sep(line: &str) -> bool {
    let t = line.trim();
    t.contains('-') && t.chars().all(|c| matches!(c, '|' | '-' | ':' | ' '))
}

fn split_table_row(line: &str) -> Vec<String> {
    line.trim()
        .trim_start_matches('|')
        .trim_end_matches('|')
        .split('|')
        .map(|c| c.trim().to_owned())
        .collect()
}

pub fn parse_csv(text: &str) -> Vec<Vec<String>> {
    let first = text.lines().next().unwrap_or("");
    let delim = if first.matches('\t').count() > first.matches(',').count() {
        '\t'
    } else {
        ','
    };
    text.lines()
        .take(5000)
        .map(|line| parse_csv_line(line, delim))
        .collect()
}

fn parse_csv_line(line: &str, delim: char) -> Vec<String> {
    let mut cells = Vec::new();
    let mut cur = String::new();
    let mut quoted = false;
    let mut chars = line.chars().peekable();
    while let Some(ch) = chars.next() {
        if quoted {
            if ch == '"' {
                if chars.peek() == Some(&'"') {
                    chars.next();
                    cur.push('"');
                } else {
                    quoted = false;
                }
            } else {
                cur.push(ch);
            }
        } else if ch == '"' {
            quoted = true;
        } else if ch == delim {
            cells.push(std::mem::take(&mut cur));
        } else {
            cur.push(ch);
        }
    }
    cells.push(cur);
    cells
}

/* ------------------------------------------------------------ highlighting */

static SYNTAX: OnceLock<syntect::parsing::SyntaxSet> = OnceLock::new();
static THEMES: OnceLock<syntect::highlighting::ThemeSet> = OnceLock::new();

pub fn highlight(text: &str, ext: &str) -> Vec<Vec<(String, Color32)>> {
    use syntect::easy::HighlightLines;
    use syntect::util::LinesWithEndings;

    let syntaxes = SYNTAX.get_or_init(syntect::parsing::SyntaxSet::load_defaults_newlines);
    let themes = THEMES.get_or_init(syntect::highlighting::ThemeSet::load_defaults);
    let theme = themes
        .themes
        .get("base16-ocean.dark")
        .or_else(|| themes.themes.values().next());
    let Some(theme) = theme else {
        return text
            .lines()
            .take(20000)
            .map(|l| vec![(l.to_owned(), Color32::GRAY)])
            .collect();
    };
    let syntax = syntaxes
        .find_syntax_by_extension(ext)
        .unwrap_or_else(|| syntaxes.find_syntax_plain_text());
    let mut highlighter = HighlightLines::new(syntax, theme);
    let mut out = Vec::new();
    for line in LinesWithEndings::from(text).take(20000) {
        match highlighter.highlight_line(line, syntaxes) {
            Ok(ranges) => {
                let segs = ranges
                    .iter()
                    .map(|(style, piece)| {
                        let c = style.foreground;
                        ((*piece).to_owned(), Color32::from_rgb(c.r, c.g, c.b))
                    })
                    .collect();
                out.push(segs);
            }
            Err(_) => out.push(vec![(line.to_owned(), Color32::GRAY)]),
        }
    }
    if out.is_empty() {
        out.push(vec![(String::new(), Color32::GRAY)]);
    }
    out
}
