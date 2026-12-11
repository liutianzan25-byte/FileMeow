use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::OnceLock;

use eframe::egui;
use pdfium_render::prelude::{
    PdfBitmapFormat, PdfColor, PdfDocument, PdfRenderConfig, Pdfium,
};

static PDFIUM: OnceLock<Result<Pdfium, String>> = OnceLock::new();

fn pdfium() -> Result<&'static Pdfium, String> {
    PDFIUM
        .get_or_init(|| {
            let mut candidates: Vec<PathBuf> = Vec::new();
            if let Ok(exe) = std::env::current_exe() {
                if let Some(dir) = exe.parent() {
                    candidates.push(dir.join("pdfium.dll"));
                }
            }
            candidates.push(PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("vendor/pdfium.dll"));
            candidates.push(PathBuf::from("vendor/pdfium.dll"));
            candidates.push(PathBuf::from("pdfium.dll"));
            let mut last_error = String::new();
            for path in candidates {
                if !path.exists() {
                    last_error = format!("{} 不存在", path.display());
                    continue;
                }
                match Pdfium::bind_to_library(&path) {
                    Ok(bindings) => return Ok(Pdfium::new(bindings)),
                    Err(e) => last_error = format!("{}: {e}", path.display()),
                }
            }
            Err(format!("找不到可用的 pdfium.dll（{last_error}）"))
        })
        .as_ref()
        .map_err(|e| e.clone())
}

pub struct PdfState {
    pub doc: PdfDocument<'static>,
    pub pages: Vec<[f32; 2]>,
    textures: HashMap<usize, (egui::TextureHandle, egui::Vec2)>,
}

impl PdfState {
    pub fn load(bytes: Vec<u8>) -> Result<Self, String> {
        let pdfium = pdfium()?;
        let doc = pdfium
            .load_pdf_from_byte_vec(bytes, None)
            .map_err(|e| format!("PDF 解析失败：{e}"))?;
        let mut pages = Vec::new();
        let count = doc.pages().len();
        for i in 0..count {
            match doc.pages().get(i) {
                Ok(page) => pages.push([page.width().value, page.height().value]),
                Err(_) => pages.push([595.0, 842.0]),
            }
        }
        if pages.is_empty() {
            return Err("PDF 没有页面".to_owned());
        }
        Ok(Self {
            doc,
            pages,
            textures: HashMap::new(),
        })
    }

    pub fn page_texture(
        &mut self,
        index: usize,
        target_width: i32,
        ctx: &egui::Context,
        key: &str,
    ) -> Option<(egui::TextureId, egui::Vec2)> {
        if let Some((tex, size)) = self.textures.get(&index) {
            return Some((tex.id(), *size));
        }
        let page = self.doc.pages().get(index as i32).ok()?;
        let config = PdfRenderConfig::new()
            .set_target_width(target_width.max(200))
            .set_format(PdfBitmapFormat::BGRA)
            .set_clear_color(PdfColor::from_hex("#FFFFFF").ok()?);
        let bitmap = page.render_with_config(&config).ok()?;
        let w = bitmap.width() as usize;
        let h = bitmap.height() as usize;
        if w == 0 || h == 0 {
            return None;
        }
        let mut rgba = bitmap.as_rgba_bytes();
        for px in rgba.chunks_exact_mut(4) {
            if px[3] == 0 {
                px[0] = 255;
                px[1] = 255;
                px[2] = 255;
                px[3] = 255;
            }
        }
        let color = egui::ColorImage::from_rgba_unmultiplied([w, h], &rgba);
        let tex = ctx.load_texture(
            format!("{key}-page-{index}"),
            color,
            egui::TextureOptions::LINEAR,
        );
        let size = egui::vec2(w as f32, h as f32);
        if self.textures.len() >= 4 {
            self.textures.clear();
        }
        self.textures.insert(index, (tex, size));
        Some((self.textures.get(&index)?.0.id(), size))
    }
}
