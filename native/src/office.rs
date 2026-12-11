use std::path::Path;

use eframe::egui;

use crate::theme::Palette;

pub struct OfficeState {
    kind: OfficeKind,
    doc: Doc,
    pub page: usize,
    pub count: usize,
    pub count_known: bool,
    zoom: f32,
    texture: Option<(egui::TextureHandle, egui::Vec2, usize)>,
    pending: Option<(usize, Vec<u8>)>,
    pub message: Option<String>,
    pub dirty: bool,
    edit_open: bool,
    edit_index: usize,
    edit_text: String,
    paragraphs: Vec<(u32, String)>,
    edit_status: Option<String>,
    source: Vec<u8>,
    undo: Vec<Vec<u8>>,
    redo: Vec<Vec<u8>>,
    grid: Vec<Vec<String>>,
    fill_source: Option<(usize, usize)>,
    sel_row: usize,
    sel_col: usize,
    sel_end_row: usize,
    sel_end_col: usize,
    sheet_name_input: String,
    link_url: String,
    link_text: String,
    comment_text: String,
    header_text: String,
    footer_text: String,
    selection: Option<(usize, usize)>,
    paint_rpr: Option<String>,
    ppt_stories: Vec<(String, String, String)>,
    ppt_story_index: usize,
    ppt_text_value: String,
    ppt_style: betteroffice_pptx::TextStyle,
    ppt_font_size: f32,
    ppt_font_family: String,
    ppt_color: String,
    ppt_highlight_color: String,
    ppt_paint_style: Option<betteroffice_pptx::TextStyle>,
    ppt_line_spacing: f32,
    ppt_new_text: String,
    ppt_fill_color: String,
    ppt_width_cm: f32,
    ppt_height_cm: f32,
    ppt_shapes: Vec<PptShapeInfo>,
    ppt_shape_index: usize,
    presenting: bool,
    ppt_anim_steps: Vec<Vec<String>>,
    ppt_anim_durations: Vec<f32>,
    ppt_anim_auto: Vec<bool>,
    ppt_anim_auto_delay: Vec<f32>,
    ppt_auto_deadline: Option<std::time::Instant>,
    ppt_slide_advance: Option<f32>,
    ppt_advance_deadline: Option<std::time::Instant>,
    ppt_anim_page: usize,
    ppt_reveal_step: usize,
    ppt_start_step: usize,
    anim_texture: Option<(egui::TextureHandle, egui::Vec2, usize, usize)>,
    anim_prev: Option<(egui::TextureHandle, egui::Vec2)>,
    anim_fade_start: Option<std::time::Instant>,
    anim_prev_png: Option<Vec<u8>>,
    anim_current_png: Option<Vec<u8>>,
    anim_overlay: Option<egui::TextureHandle>,
    page_transition: bool,
    ppt_anim_effect: String,
    ppt_anim_direction: String,
    presenter_mode: bool,
    present_start: Option<std::time::Instant>,
    presenter_next: Option<(egui::TextureHandle, usize)>,
    presenter_black: bool,
    ppt_notes: String,
    ppt_comment_text: String,
    ppt_table_rows: u32,
    ppt_table_cols: u32,
    ppt_link_url: String,
    ppt_find_text: String,
    ppt_find_index: usize,
    ppt_crop_l: f32,
    ppt_crop_t: f32,
    ppt_crop_r: f32,
    ppt_crop_b: f32,
    ppt_alpha: f32,
    thumbs: Vec<Option<egui::TextureHandle>>,
    thumbs_dirty: bool,
    dragging_slide: Option<usize>,
    ppt_slide_width: i64,
    ppt_slide_height: i64,
    ppt_layouts: Vec<(String, String)>,
    ppt_layout_index: usize,
    table_dims: Vec<(usize, usize)>,
    table_index: usize,
    table_row: usize,
    table_col: usize,
    cell_text: String,
    clipboard: Vec<Vec<String>>,
    find_text: String,
    replace_text: String,
    filter_text: String,
    saved_as: Option<std::path::PathBuf>,
    formula_text: String,
    autosave_enabled: bool,
    last_autosave: std::time::Instant,
    docx_advanced: bool,
    docx_font_label: String,
    docx_size_label: String,
    docx_color_hex: String,
    docx_highlight_value: String,
    docx_comments: Vec<(String, String)>,
    docx_comment_index: usize,
    docx_find_text: String,
    docx_find_index: usize,
    docx_images: Vec<String>,
    docx_bookmarks: Vec<String>,
    docx_bookmark_name: String,
    docx_footnote_text: String,
    formula_numbered: bool,
    formula_number: u32,
    docx_image_index: usize,
    docx_crop_l: f32,
    docx_crop_t: f32,
    docx_crop_r: f32,
    docx_crop_b: f32,
    docx_alpha: f32,
    docx_sections: usize,
    docx_section_index: usize,
    docx_header_type: String,
    docx_footer_type: String,
    ppt_advanced: bool,
    ppt_tab: u8,
    ppt_dialog: u8,
    ppt_editor_open: bool,
    ppt_notes_page: usize,
    ppt_drag_active: bool,
    ppt_drag_delta: egui::Vec2,
    ppt_resize_corner: Option<u8>,
    ppt_resize_delta: egui::Vec2,
    ppt_tool: u8,
    ppt_draw_start: Option<egui::Pos2>,
    ppt_inline_shape: Option<usize>,
    ppt_inline_text: String,
    ppt_inline_focus: bool,
    ppt_thumb_drag: Option<usize>,
    ppt_thumb_target: Option<usize>,
    ppt_inline_tex: Option<(egui::TextureHandle, egui::Vec2, usize, usize)>,
    ppt_inline_pt: f32,
    ppt_inline_color: egui::Color32,
    ppt_undo: Vec<Vec<u8>>,
    ppt_redo: Vec<Vec<u8>>,
    ppt_live_last: Option<std::time::Instant>,
    xlsx_advanced: bool,
    xlsx_paint: Option<betteroffice_xlsx::CapturedFormat>,
    xlsx_validation: String,
    xlsx_cond_text: String,
    xlsx_undo: Vec<Vec<u8>>,
    xlsx_redo: Vec<Vec<u8>>,
}

enum OfficeKind {
    Docx,
    Xlsx,
    Pptx,
}

#[derive(Clone, Copy)]
pub enum FormatAction {    ToggleBold,
    ToggleItalic,
    ToggleUnderline,
    ToggleStrike,
    Size(u32),
    Color(&'static str),
    Highlight(&'static str),
    Font(&'static str),
    Align(&'static str),
    LineSpacing(u32),
    SpaceBefore(i32),
    SpaceAfter(i32),
    Indent(i32),
    Clear,
}

#[derive(Clone)]
struct PptShapeInfo {
    id: String,
    label: String,
    x: i64,
    y: i64,
    width: i64,
    height: i64,
    geometry: String,
    flip_h: bool,
    flip_v: bool,
    source_id: u32,
}

#[derive(Clone, Copy)]
enum PptAction {
    New,
    Delete,
    Duplicate,
    MoveUp,
    MoveDown,
}

#[derive(Clone, Copy)]
enum ListKind {
    Bullet,
    Number,
}

#[derive(Clone, Copy)]
enum PageAction {
    A4,
    A3,
    Landscape,
    Portrait,
    Margin(i32),
}

#[derive(Clone)]
pub enum CellFormatAction {    ToggleBold,
    ToggleItalic,
    ToggleStrike,
    FontSize(f64),
    TextColor(&'static str),
    FillColor(&'static str),
    Align(betteroffice_xlsx::HorizontalAlignment),
    Wrap(bool),
    NumberFormat(betteroffice_xlsx::NumberFormatMutation),
    Clear,
}

enum Doc {
    Docx(betteroffice_docx::Document),
    Xlsx(betteroffice_xlsx::Workbook),
    Pptx(betteroffice_pptx::Presentation),
}

impl OfficeState {
    pub fn load(path: &Path) -> Result<Self, String> {
        let bytes = std::fs::read(path).map_err(|e| format!("读取失败：{e}"))?;
        let ext = path
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("")
            .to_ascii_lowercase();
        match ext.as_str() {
            "docx" | "docm" => {
                let doc = betteroffice_docx::Document::open(&bytes)
                    .map_err(|e| format!("DOCX 解析失败：{e}"))?;
                Ok(Self {
                    kind: OfficeKind::Docx,
                    doc: Doc::Docx(doc),
                    page: 0,
                    count: 1,
                    count_known: false,
                    zoom: 1.0,
                    texture: None,
                    pending: None,
                    message: None,
                    dirty: false,
                    edit_open: false,
                    edit_index: 0,
                    edit_text: String::new(),
                    paragraphs: Vec::new(),
                    edit_status: None,
                    source: bytes.clone(),
                    undo: Vec::new(),
                    redo: Vec::new(),
                    grid: Vec::new(),
                    fill_source: None,
                    sel_row: 0,
                    sel_col: 0,
                    sel_end_row: 0,
                    sel_end_col: 0,
                    sheet_name_input: String::new(),
                    link_url: String::new(),
                    link_text: String::new(),
                    comment_text: String::new(),
                    header_text: String::new(),
                    footer_text: String::new(),
                    selection: None,
                    paint_rpr: None,
                    ppt_stories: Vec::new(),
                    ppt_story_index: 0,
                    ppt_text_value: String::new(),
                    ppt_style: betteroffice_pptx::TextStyle::default(),
                    ppt_font_size: 18.0,
                    ppt_font_family: "Calibri".to_owned(),
                    ppt_color: "C00000".to_owned(),
                    ppt_highlight_color: "FFFF00".to_owned(),
                    ppt_paint_style: None,
                    ppt_line_spacing: 100.0,
                    ppt_new_text: "新文本框".to_owned(),
                    ppt_fill_color: "FFC000".to_owned(),
                    ppt_width_cm: 33.87,
                    ppt_height_cm: 19.05,
                    ppt_shapes: Vec::new(),
                    ppt_shape_index: 0,
                    presenting: false,
                    ppt_anim_steps: Vec::new(),
                    ppt_anim_durations: Vec::new(),
                    ppt_anim_auto: Vec::new(),
                    ppt_anim_auto_delay: Vec::new(),
                    ppt_auto_deadline: None,
                    ppt_slide_advance: None,
                    ppt_advance_deadline: None,
                    ppt_anim_page: usize::MAX,
                    ppt_reveal_step: 0,
                    ppt_start_step: 0,
                    anim_texture: None,
                    anim_prev: None,
                    anim_fade_start: None,
                    anim_prev_png: None,
                    anim_current_png: None,
                    anim_overlay: None,
                    page_transition: false,
                    ppt_anim_effect: "fade".to_owned(),
                    ppt_anim_direction: "left".to_owned(),
                    presenter_mode: false,
                    present_start: None,
                    presenter_next: None,
                    presenter_black: false,
                    ppt_notes: String::new(),
                    ppt_comment_text: String::new(),
                    ppt_table_rows: 3,
                    ppt_table_cols: 3,
                    ppt_link_url: String::new(),
                    ppt_find_text: String::new(),
                    ppt_find_index: 0,
                    ppt_crop_l: 0.0,
                    ppt_crop_t: 0.0,
                    ppt_crop_r: 0.0,
                    ppt_crop_b: 0.0,
                    ppt_alpha: 100.0,
                    thumbs: Vec::new(),
                    thumbs_dirty: true,
                    dragging_slide: None,
                    ppt_slide_width: 0,
                    ppt_slide_height: 0,
                    ppt_layouts: Vec::new(),
                    ppt_layout_index: 0,
                    table_dims: Vec::new(),
                    table_index: 0,
                    table_row: 0,
                    table_col: 0,
                    cell_text: String::new(),
                    clipboard: Vec::new(),
                    find_text: String::new(),
                    replace_text: String::new(),
                    filter_text: String::new(),
                    saved_as: None,
                    formula_text: "E = mc²".to_owned(),
                    autosave_enabled: std::env::var("FILEMEOW_AUTOSAVE")
                        .map(|value| value != "0")
                        .unwrap_or(true),
                    last_autosave: std::time::Instant::now(),
                    docx_advanced: false,
                    docx_font_label: "字体".to_owned(),
                    docx_size_label: "字号".to_owned(),
                    docx_color_hex: "000000".to_owned(),
                    docx_highlight_value: "yellow".to_owned(),
                    docx_comments: Vec::new(),
                    docx_comment_index: 0,
                    docx_find_text: String::new(),
                    docx_find_index: 0,
                    docx_images: Vec::new(),
                    docx_bookmarks: Vec::new(),
                    docx_bookmark_name: "书签1".to_owned(),
                    docx_footnote_text: "脚注内容".to_owned(),
                    formula_numbered: false,
                    formula_number: 0,
                    docx_image_index: 0,
                    docx_crop_l: 0.0,
                    docx_crop_t: 0.0,
                    docx_crop_r: 0.0,
                    docx_crop_b: 0.0,
                    docx_alpha: 100.0,
                    docx_sections: 1,
                    docx_section_index: 0,
                    docx_header_type: "default".to_owned(),
                    docx_footer_type: "default".to_owned(),
                    ppt_advanced: false,
                    ppt_tab: 0,
                    ppt_dialog: 0,
                    ppt_editor_open: false,
                    ppt_notes_page: usize::MAX,
                    ppt_drag_active: false,
                    ppt_drag_delta: egui::Vec2::ZERO,
                    ppt_resize_corner: None,
                    ppt_resize_delta: egui::Vec2::ZERO,
                    ppt_tool: 0,
                    ppt_draw_start: None,
                    ppt_inline_shape: None,
                    ppt_inline_text: String::new(),
                    ppt_inline_focus: false,
                    ppt_thumb_drag: None,
                    ppt_thumb_target: None,
                    ppt_inline_tex: None,
                    ppt_inline_pt: 18.0,
                    ppt_inline_color: egui::Color32::WHITE,
                    ppt_undo: Vec::new(),
                    ppt_redo: Vec::new(),
                    ppt_live_last: None,
                    xlsx_advanced: false,
                    xlsx_paint: None,
                    xlsx_validation: "低,中,高".to_owned(),
                    xlsx_cond_text: "Pro".to_owned(),
                    xlsx_undo: Vec::new(),
                    xlsx_redo: Vec::new(),
                })
            }
            "xlsx" | "xlsm" | "xls" => {
                let book = betteroffice_xlsx::Workbook::open_recalculated(
                    &bytes,
                    betteroffice_xlsx::CalculationOptions::default(),
                )
                .map_err(|e| format!("XLSX 解析失败：{e}"))?;
                let count = book.sheet_count().max(1);
                Ok(Self {
                    kind: OfficeKind::Xlsx,
                    doc: Doc::Xlsx(book),
                    page: 0,
                    count,
                    count_known: true,
                    zoom: 1.0,
                    texture: None,
                    pending: None,
                    message: None,
                    dirty: false,
                    edit_open: false,
                    edit_index: 0,
                    edit_text: String::new(),
                    paragraphs: Vec::new(),
                    edit_status: None,
                    source: Vec::new(),
                    undo: Vec::new(),
                    redo: Vec::new(),
                    grid: Vec::new(),
                    fill_source: None,
                    sel_row: 0,
                    sel_col: 0,
                    sel_end_row: 0,
                    sel_end_col: 0,
                    sheet_name_input: String::new(),
                    link_url: String::new(),
                    link_text: String::new(),
                    comment_text: String::new(),
                    header_text: String::new(),
                    footer_text: String::new(),
                    selection: None,
                    paint_rpr: None,
                    ppt_stories: Vec::new(),
                    ppt_story_index: 0,
                    ppt_text_value: String::new(),
                    ppt_style: betteroffice_pptx::TextStyle::default(),
                    ppt_font_size: 18.0,
                    ppt_font_family: "Calibri".to_owned(),
                    ppt_color: "C00000".to_owned(),
                    ppt_highlight_color: "FFFF00".to_owned(),
                    ppt_paint_style: None,
                    ppt_line_spacing: 100.0,
                    ppt_new_text: "新文本框".to_owned(),
                    ppt_fill_color: "FFC000".to_owned(),
                    ppt_width_cm: 33.87,
                    ppt_height_cm: 19.05,
                    ppt_shapes: Vec::new(),
                    ppt_shape_index: 0,
                    presenting: false,
                    ppt_anim_steps: Vec::new(),
                    ppt_anim_durations: Vec::new(),
                    ppt_anim_auto: Vec::new(),
                    ppt_anim_auto_delay: Vec::new(),
                    ppt_auto_deadline: None,
                    ppt_slide_advance: None,
                    ppt_advance_deadline: None,
                    ppt_anim_page: usize::MAX,
                    ppt_reveal_step: 0,
                    ppt_start_step: 0,
                    anim_texture: None,
                    anim_prev: None,
                    anim_fade_start: None,
                    anim_prev_png: None,
                    anim_current_png: None,
                    anim_overlay: None,
                    page_transition: false,
                    ppt_anim_effect: "fade".to_owned(),
                    ppt_anim_direction: "left".to_owned(),
                    presenter_mode: false,
                    present_start: None,
                    presenter_next: None,
                    presenter_black: false,
                    ppt_notes: String::new(),
                    ppt_comment_text: String::new(),
                    ppt_table_rows: 3,
                    ppt_table_cols: 3,
                    ppt_link_url: String::new(),
                    ppt_find_text: String::new(),
                    ppt_find_index: 0,
                    ppt_crop_l: 0.0,
                    ppt_crop_t: 0.0,
                    ppt_crop_r: 0.0,
                    ppt_crop_b: 0.0,
                    ppt_alpha: 100.0,
                    thumbs: Vec::new(),
                    thumbs_dirty: true,
                    dragging_slide: None,
                    ppt_slide_width: 0,
                    ppt_slide_height: 0,
                    ppt_layouts: Vec::new(),
                    ppt_layout_index: 0,
                    table_dims: Vec::new(),
                    table_index: 0,
                    table_row: 0,
                    table_col: 0,
                    cell_text: String::new(),
                    clipboard: Vec::new(),
                    find_text: String::new(),
                    replace_text: String::new(),
                    filter_text: String::new(),
                    saved_as: None,
                    formula_text: "E = mc²".to_owned(),
                    autosave_enabled: std::env::var("FILEMEOW_AUTOSAVE")
                        .map(|value| value != "0")
                        .unwrap_or(true),
                    last_autosave: std::time::Instant::now(),
                    docx_advanced: false,
                    docx_font_label: "字体".to_owned(),
                    docx_size_label: "字号".to_owned(),
                    docx_color_hex: "000000".to_owned(),
                    docx_highlight_value: "yellow".to_owned(),
                    docx_comments: Vec::new(),
                    docx_comment_index: 0,
                    docx_find_text: String::new(),
                    docx_find_index: 0,
                    docx_images: Vec::new(),
                    docx_bookmarks: Vec::new(),
                    docx_bookmark_name: "书签1".to_owned(),
                    docx_footnote_text: "脚注内容".to_owned(),
                    formula_numbered: false,
                    formula_number: 0,
                    docx_image_index: 0,
                    docx_crop_l: 0.0,
                    docx_crop_t: 0.0,
                    docx_crop_r: 0.0,
                    docx_crop_b: 0.0,
                    docx_alpha: 100.0,
                    docx_sections: 1,
                    docx_section_index: 0,
                    docx_header_type: "default".to_owned(),
                    docx_footer_type: "default".to_owned(),
                    ppt_advanced: false,
                    ppt_tab: 0,
                    ppt_dialog: 0,
                    ppt_editor_open: false,
                    ppt_notes_page: usize::MAX,
                    ppt_drag_active: false,
                    ppt_drag_delta: egui::Vec2::ZERO,
                    ppt_resize_corner: None,
                    ppt_resize_delta: egui::Vec2::ZERO,
                    ppt_tool: 0,
                    ppt_draw_start: None,
                    ppt_inline_shape: None,
                    ppt_inline_text: String::new(),
                    ppt_inline_focus: false,
                    ppt_thumb_drag: None,
                    ppt_thumb_target: None,
                    ppt_inline_tex: None,
                    ppt_inline_pt: 18.0,
                    ppt_inline_color: egui::Color32::WHITE,
                    ppt_undo: Vec::new(),
                    ppt_redo: Vec::new(),
                    ppt_live_last: None,
                    xlsx_advanced: false,
                    xlsx_paint: None,
                    xlsx_validation: "低,中,高".to_owned(),
                    xlsx_cond_text: "Pro".to_owned(),
                    xlsx_undo: Vec::new(),
                    xlsx_redo: Vec::new(),
                })
            }
            "pptx" | "pptm" => {
                let deck = betteroffice_pptx::Presentation::open(&bytes)
                    .map_err(|e| format!("PPTX 解析失败：{e}"))?;
                let count = deck.slides().len().max(1);
                let mut state = Self {
                    kind: OfficeKind::Pptx,
                    doc: Doc::Pptx(deck),
                    page: 0,
                    count,
                    count_known: true,
                    zoom: 1.0,
                    texture: None,
                    pending: None,
                    message: None,
                    dirty: false,
                    edit_open: false,
                    edit_index: 0,
                    edit_text: String::new(),
                    paragraphs: Vec::new(),
                    edit_status: None,
                    source: Vec::new(),
                    undo: Vec::new(),
                    redo: Vec::new(),
                    grid: Vec::new(),
                    fill_source: None,
                    sel_row: 0,
                    sel_col: 0,
                    sel_end_row: 0,
                    sel_end_col: 0,
                    sheet_name_input: String::new(),
                    link_url: String::new(),
                    link_text: String::new(),
                    comment_text: String::new(),
                    header_text: String::new(),
                    footer_text: String::new(),
                    selection: None,
                    paint_rpr: None,
                    ppt_stories: Vec::new(),
                    ppt_story_index: 0,
                    ppt_text_value: String::new(),
                    ppt_style: betteroffice_pptx::TextStyle::default(),
                    ppt_font_size: 18.0,
                    ppt_font_family: "Calibri".to_owned(),
                    ppt_color: "C00000".to_owned(),
                    ppt_highlight_color: "FFFF00".to_owned(),
                    ppt_paint_style: None,
                    ppt_line_spacing: 100.0,
                    ppt_new_text: "新文本框".to_owned(),
                    ppt_fill_color: "FFC000".to_owned(),
                    ppt_width_cm: 33.87,
                    ppt_height_cm: 19.05,
                    ppt_shapes: Vec::new(),
                    ppt_shape_index: 0,
                    presenting: false,
                    ppt_anim_steps: Vec::new(),
                    ppt_anim_durations: Vec::new(),
                    ppt_anim_auto: Vec::new(),
                    ppt_anim_auto_delay: Vec::new(),
                    ppt_auto_deadline: None,
                    ppt_slide_advance: None,
                    ppt_advance_deadline: None,
                    ppt_anim_page: usize::MAX,
                    ppt_reveal_step: 0,
                    ppt_start_step: 0,
                    anim_texture: None,
                    anim_prev: None,
                    anim_fade_start: None,
                    anim_prev_png: None,
                    anim_current_png: None,
                    anim_overlay: None,
                    page_transition: false,
                    ppt_anim_effect: "fade".to_owned(),
                    ppt_anim_direction: "left".to_owned(),
                    presenter_mode: false,
                    present_start: None,
                    presenter_next: None,
                    presenter_black: false,
                    ppt_notes: String::new(),
                    ppt_comment_text: String::new(),
                    ppt_table_rows: 3,
                    ppt_table_cols: 3,
                    ppt_link_url: String::new(),
                    ppt_find_text: String::new(),
                    ppt_find_index: 0,
                    ppt_crop_l: 0.0,
                    ppt_crop_t: 0.0,
                    ppt_crop_r: 0.0,
                    ppt_crop_b: 0.0,
                    ppt_alpha: 100.0,
                    thumbs: Vec::new(),
                    thumbs_dirty: true,
                    dragging_slide: None,
                    ppt_slide_width: 0,
                    ppt_slide_height: 0,
                    ppt_layouts: Vec::new(),
                    ppt_layout_index: 0,
                    table_dims: Vec::new(),
                    table_index: 0,
                    table_row: 0,
                    table_col: 0,
                    cell_text: String::new(),
                    clipboard: Vec::new(),
                    find_text: String::new(),
                    replace_text: String::new(),
                    filter_text: String::new(),
                    saved_as: None,
                    formula_text: "E = mc²".to_owned(),
                    autosave_enabled: std::env::var("FILEMEOW_AUTOSAVE")
                        .map(|value| value != "0")
                        .unwrap_or(true),
                    last_autosave: std::time::Instant::now(),
                    docx_advanced: false,
                    docx_font_label: "字体".to_owned(),
                    docx_size_label: "字号".to_owned(),
                    docx_color_hex: "000000".to_owned(),
                    docx_highlight_value: "yellow".to_owned(),
                    docx_comments: Vec::new(),
                    docx_comment_index: 0,
                    docx_find_text: String::new(),
                    docx_find_index: 0,
                    docx_images: Vec::new(),
                    docx_bookmarks: Vec::new(),
                    docx_bookmark_name: "书签1".to_owned(),
                    docx_footnote_text: "脚注内容".to_owned(),
                    formula_numbered: false,
                    formula_number: 0,
                    docx_image_index: 0,
                    docx_crop_l: 0.0,
                    docx_crop_t: 0.0,
                    docx_crop_r: 0.0,
                    docx_crop_b: 0.0,
                    docx_alpha: 100.0,
                    docx_sections: 1,
                    docx_section_index: 0,
                    docx_header_type: "default".to_owned(),
                    docx_footer_type: "default".to_owned(),
                    ppt_advanced: false,
                    ppt_tab: 0,
                    ppt_dialog: 0,
                    ppt_editor_open: false,
                    ppt_notes_page: usize::MAX,
                    ppt_drag_active: false,
                    ppt_drag_delta: egui::Vec2::ZERO,
                    ppt_resize_corner: None,
                    ppt_resize_delta: egui::Vec2::ZERO,
                    ppt_tool: 0,
                    ppt_draw_start: None,
                    ppt_inline_shape: None,
                    ppt_inline_text: String::new(),
                    ppt_inline_focus: false,
                    ppt_thumb_drag: None,
                    ppt_thumb_target: None,
                    ppt_inline_tex: None,
                    ppt_inline_pt: 18.0,
                    ppt_inline_color: egui::Color32::WHITE,
                    ppt_undo: Vec::new(),
                    ppt_redo: Vec::new(),
                    ppt_live_last: None,
                    xlsx_advanced: false,
                    xlsx_paint: None,
                    xlsx_validation: "低,中,高".to_owned(),
                    xlsx_cond_text: "Pro".to_owned(),
                    xlsx_undo: Vec::new(),
                    xlsx_redo: Vec::new(),
                };
                state.load_ppt_stories();
                state.load_ppt_layouts();
                Ok(state)
            }
            other => Err(format!("暂不支持的内置预览格式：{other}")),
        }
    }

    pub fn kind_label(&self) -> &'static str {
        match self.kind {
            OfficeKind::Docx => "DOCX",
            OfficeKind::Xlsx => "XLSX",
            OfficeKind::Pptx => "PPTX",
        }
    }

    pub fn supports_text_edit(&self) -> bool {
        matches!(self.kind, OfficeKind::Docx)
    }

    fn docx_format_toolbar(&mut self, ui: &mut egui::Ui, p: &Palette) {
        ui.horizontal_wrapped(|ui| {
            let mut font_choice: Option<&'static str> = None;
            egui::ComboBox::from_id_salt("office-font-family")
                .selected_text(self.docx_font_label.clone())
                .width(128.0)
                .show_ui(ui, |ui| {
                    for (name, family) in [
                        ("微软雅黑", "Microsoft YaHei"),
                        ("宋体", "SimSun"),
                        ("等线", "DengXian"),
                        ("Arial", "Arial"),
                        ("Calibri", "Calibri"),
                    ] {
                        if ui.selectable_label(false, name).clicked() {
                            font_choice = Some(family);
                        }
                    }
                });
            if let Some(family) = font_choice {
                self.docx_font_label = family.to_owned();
                self.apply_format(FormatAction::Font(family));
            }

            let mut size_choice: Option<(&'static str, f32)> = None;
            egui::ComboBox::from_id_salt("office-font-size")
                .selected_text(self.docx_size_label.clone())
                .width(64.0)
                .show_ui(ui, |ui| {
                    for (label, size) in [
                        ("小五", 9.0_f32),
                        ("五号", 10.5),
                        ("小四", 12.0),
                        ("四号", 14.0),
                        ("三号", 16.0),
                        ("小二", 18.0),
                        ("二号", 24.0),
                        ("一号", 32.0),
                    ] {
                        if ui
                            .selectable_label(self.docx_size_label == label, label)
                            .clicked()
                        {
                            size_choice = Some((label, size));
                        }
                    }
                });
            if let Some((label, size)) = size_choice {
                self.docx_size_label = label.to_owned();
                self.apply_format(FormatAction::Size((size * 2.0) as u32));
            }

            let mut color_choice: Option<&'static str> = None;
            let color_response = egui::ComboBox::from_id_salt("office-font-color")
                .selected_text(egui::RichText::new("A").size(14.0).color(p.txt))
                .width(36.0)
                .show_ui(ui, |ui| {
                    let colors = [
                        "000000", "404040", "808080", "C00000", "FF0000", "FF8C00",
                        "FFD700", "00A650", "0066CC", "7030A0", "FFFFFF", "D9D9D9",
                    ];
                    for row in colors.chunks(4) {
                        ui.horizontal(|ui| {
                            for hex in row {
                                let color = parse_hex_color(hex)
                                    .unwrap_or(egui::Color32::BLACK);
                                if color_swatch(
                                    ui,
                                    color,
                                    self.docx_color_hex.eq_ignore_ascii_case(hex),
                                ) {
                                    color_choice = Some(*hex);
                                }
                            }
                        });
                    }
                })
                .response;
            let bar_rect = color_response.rect;
            let bar_color =
                parse_hex_color(&self.docx_color_hex).unwrap_or(p.red);
            ui.painter().line_segment(
                [
                    egui::pos2(bar_rect.left() + 5.0, bar_rect.bottom() - 3.0),
                    egui::pos2(bar_rect.right() - 5.0, bar_rect.bottom() - 3.0),
                ],
                egui::Stroke::new(2.4, bar_color),
            );
            if let Some(hex) = color_choice {
                self.docx_color_hex = hex.to_owned();
                self.apply_format(FormatAction::Color(hex));
            }

            let mut highlight_choice: Option<&'static str> = None;
            let highlight_response =
                egui::ComboBox::from_id_salt("office-highlight")
                    .selected_text("高亮")
                    .width(54.0)
                    .show_ui(ui, |ui| {
                        ui.horizontal(|ui| {
                            for (value, color) in [
                                ("yellow", egui::Color32::from_rgb(0xF2, 0xD0, 0x2B)),
                                ("green", egui::Color32::from_rgb(0x39, 0xD3, 0x53)),
                                ("cyan", egui::Color32::from_rgb(0x4D, 0xD0, 0xE1)),
                            ] {
                                if color_swatch(
                                    ui,
                                    color,
                                    self.docx_highlight_value == value,
                                ) {
                                    highlight_choice = Some(value);
                                }
                            }
                            if color_swatch(
                                ui,
                                egui::Color32::TRANSPARENT,
                                self.docx_highlight_value == "none"
                                    || self.docx_highlight_value.is_empty(),
                            ) {
                                highlight_choice = Some("");
                            }
                        });
                    })
                    .response;
            let highlight_rect = highlight_response.rect;
            ui.painter().line_segment(
                [
                    egui::pos2(highlight_rect.left() + 5.0, highlight_rect.bottom() - 3.0),
                    egui::pos2(highlight_rect.right() - 5.0, highlight_rect.bottom() - 3.0),
                ],
                egui::Stroke::new(3.0, highlight_color(&self.docx_highlight_value)),
            );
            if let Some(value) = highlight_choice {
                self.docx_highlight_value = value.to_owned();
                if value.is_empty() {
                    self.apply_format(FormatAction::Highlight("none"));
                } else {
                    self.apply_format(FormatAction::Highlight(value));
                }
            }

            if FormatIconButton::new(ui, p, FormatIcon::Bold, "加粗")
                .response
                .clicked()
            {
                self.apply_format(FormatAction::ToggleBold);
            }
            if FormatIconButton::new(ui, p, FormatIcon::Italic, "斜体")
                .response
                .clicked()
            {
                self.apply_format(FormatAction::ToggleItalic);
            }
            if FormatIconButton::new(ui, p, FormatIcon::Underline, "下划线")
                .response
                .clicked()
            {
                self.apply_format(FormatAction::ToggleUnderline);
            }
            if FormatIconButton::new(ui, p, FormatIcon::Strike, "删除线")
                .response
                .clicked()
            {
                self.apply_format(FormatAction::ToggleStrike);
            }
            if FormatIconButton::new(ui, p, FormatIcon::Painter, "格式刷")
                .response
                .clicked()
            {
                self.format_painter();
            }
            if FormatIconButton::new(ui, p, FormatIcon::Clear, "清除格式")
                .response
                .clicked()
            {
                self.apply_format(FormatAction::Clear);
            }

            let mut list_choice: Option<u8> = None;
            egui::ComboBox::from_id_salt("office-list")
                .selected_text(egui::RichText::new("•").size(15.0).color(p.txt2))
                .width(38.0)
                .show_ui(ui, |ui| {
                    if ui.selectable_label(false, "项目符号").clicked() {
                        list_choice = Some(0);
                    }
                    if ui.selectable_label(false, "编号").clicked() {
                        list_choice = Some(1);
                    }
                    if ui.selectable_label(false, "取消列表").clicked() {
                        list_choice = Some(2);
                    }
                });
            match list_choice {
                Some(0) => self.apply_list(ListKind::Bullet),
                Some(1) => self.apply_list(ListKind::Number),
                Some(2) => self.clear_list(),
                _ => {}
            }

            let mut align_choice: Option<&'static str> = None;
            egui::ComboBox::from_id_salt("office-align")
                .selected_text(egui::RichText::new("≡").size(14.0).color(p.txt2))
                .width(42.0)
                .show_ui(ui, |ui| {
                    for (label, value) in [
                        ("左对齐", "left"),
                        ("居中", "center"),
                        ("右对齐", "right"),
                        ("两端对齐", "both"),
                    ] {
                        if ui.selectable_label(false, label).clicked() {
                            align_choice = Some(value);
                        }
                    }
                });
            if let Some(value) = align_choice {
                self.apply_format(FormatAction::Align(value));
            }

            let mut line_choice: Option<u32> = None;
            egui::ComboBox::from_id_salt("office-line-spacing")
                .selected_text("行距")
                .show_ui(ui, |ui| {
                    for (name, value) in
                        [("1.0", 240u32), ("1.15", 276), ("1.5", 360), ("2.0", 480)]
                    {
                        if ui.selectable_label(false, name).clicked() {
                            line_choice = Some(value);
                        }
                    }
                });
            if let Some(value) = line_choice {
                self.apply_format(FormatAction::LineSpacing(value));
            }
            for (label, delta) in [
                ("段前+", 120i32),
                ("段前-", -120),
                ("段后+", 120),
                ("段后-", -120),
                ("缩进+", 360),
                ("缩进-", -360),
            ] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    let action = match label {
                        "段前+" | "段前-" => FormatAction::SpaceBefore(delta),
                        "段后+" | "段后-" => FormatAction::SpaceAfter(delta),
                        _ => FormatAction::Indent(delta),
                    };
                    self.apply_format(action);
                }
            }

            let label = if self.docx_advanced {
                "收起工具"
            } else {
                "更多工具"
            };
            let b = egui::Button::new(
                egui::RichText::new(label).size(11.0).color(p.txt2),
            )
            .fill(p.bg);
            if ui.add(b).clicked() {
                self.docx_advanced = !self.docx_advanced;
            }
        });
    }

    pub fn open_editor(&mut self) {
        if self.supports_text_edit() {
            self.edit_open = true;
            self.load_paragraphs();
            if let Doc::Docx(doc) = &self.doc {
                self.table_dims = doc
                    .tables()
                    .iter()
                    .map(|table| {
                        (
                            table.rows.len(),
                            table
                                .rows
                                .first()
                                .map(|row| row.cells.len())
                                .unwrap_or(0),
                        )
                    })
                    .collect();
            }
        } else if self.supports_grid_edit() {
            self.open_grid();
        }
    }

    pub fn supports_grid_edit(&self) -> bool {
        matches!(self.kind, OfficeKind::Xlsx)
    }

    fn selection_bounds(&self) -> (usize, usize, usize, usize) {
        (
            self.sel_row.min(self.sel_end_row),
            self.sel_row.max(self.sel_end_row),
            self.sel_col.min(self.sel_end_col),
            self.sel_col.max(self.sel_end_col),
        )
    }

    fn selection_a1(&self) -> String {
        let (r0, r1, c0, c1) = self.selection_bounds();
        if r0 == r1 && c0 == c1 {
            cell_ref(c0, r0)
        } else {
            format!("{}:{}", cell_ref(c0, r0), cell_ref(c1, r1))
        }
    }

    pub fn open_grid(&mut self) {
        if self.supports_grid_edit() {
            self.edit_open = true;
            self.load_grid();
            if let Doc::Xlsx(book) = &self.doc {
                if let Ok(info) = book.sheet_info() {
                    self.sheet_name_input = info
                        .sheet_names
                        .get(self.page)
                        .cloned()
                        .unwrap_or_default();
                }
            }
        }
    }

    fn save_xlsx_snapshot(&mut self) {
        if let Doc::Xlsx(book) = &self.doc {
            if let Ok(bytes) = book.save() {
                self.xlsx_undo.push(bytes);
                if self.xlsx_undo.len() > 20 {
                    self.xlsx_undo.remove(0);
                }
                self.xlsx_redo.clear();
            }
        }
    }

    fn undo_xlsx(&mut self) {
        let Some(previous) = self.xlsx_undo.pop() else {
            self.edit_status = Some("没有可撤销的表格操作".to_owned());
            return;
        };
        if let Doc::Xlsx(book) = &self.doc {
            if let Ok(current) = book.save() {
                self.xlsx_redo.push(current);
            }
        }
        match betteroffice_xlsx::Workbook::open_recalculated(
            &previous,
            betteroffice_xlsx::CalculationOptions::default(),
        ) {
            Ok(book) => {
                self.doc = Doc::Xlsx(book);
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                if let Doc::Xlsx(book) = &self.doc {
                    self.count = book.sheet_count().max(1);
                }
                if self.page >= self.count {
                    self.page = self.count.saturating_sub(1);
                }
                self.load_grid();
                self.edit_status = Some("已撤销表格操作".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("撤销失败：{e}")),
        }
    }

    fn redo_xlsx(&mut self) {
        let Some(next) = self.xlsx_redo.pop() else {
            self.edit_status = Some("没有可重做的表格操作".to_owned());
            return;
        };
        if let Doc::Xlsx(book) = &self.doc {
            if let Ok(current) = book.save() {
                self.xlsx_undo.push(current);
            }
        }
        match betteroffice_xlsx::Workbook::open_recalculated(
            &next,
            betteroffice_xlsx::CalculationOptions::default(),
        ) {
            Ok(book) => {
                self.doc = Doc::Xlsx(book);
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                if let Doc::Xlsx(book) = &self.doc {
                    self.count = book.sheet_count().max(1);
                }
                if self.page >= self.count {
                    self.page = self.count.saturating_sub(1);
                }
                self.load_grid();
                self.edit_status = Some("已重做表格操作".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("重做失败：{e}")),
        }
    }

    fn run_ops(&mut self, ops: Vec<betteroffice_xlsx::Op>, status: &str) {
        self.save_xlsx_snapshot();
        let result = if let Doc::Xlsx(book) = &mut self.doc {
            book.apply_ops(ops, betteroffice_xlsx::CalculationOptions::default())
                .map(|_| ())
                .map_err(|e| e.to_string())
        } else {
            Err("当前不是 Excel 文档".to_owned())
        };
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                if let Doc::Xlsx(book) = &self.doc {
                    self.count = book.sheet_count().max(1);
                }
                if self.page >= self.count {
                    self.page = self.count.saturating_sub(1);
                }
                self.load_grid();
                self.edit_status = Some(status.to_owned());
            }
            Err(e) => self.edit_status = Some(format!("操作失败：{e}")),
        }
    }

    fn apply_auto_filter(&mut self) {
        self.save_xlsx_snapshot();
        let range = self.selection_a1();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let bytes = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&bytes, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let rels = read_zip_entry(&bytes, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start + rels[rel_start..].find('>').ok_or("关系不完整")? + 1;
            let target = attr_value(&rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let mut sheet = read_zip_entry(&bytes, &part)?
                .ok_or("工作表 XML 缺失")?;
            if let Some(start) = sheet.find("<autoFilter") {
                if let Some(gt) = sheet[start..].find('>') {
                    let end = start + gt + 1;
                    sheet.replace_range(start..end, "");
                }
            }
            let block = format!("<autoFilter ref=\"{range}\"/>");
            if let Some(pos) = sheet.find("</sheetData>") {
                let insert = pos + "</sheetData>".len();
                sheet.insert_str(insert, &block);
            } else if let Some(pos) = sheet.rfind("</worksheet>") {
                sheet.insert_str(pos, &block);
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, sheet)],
                &[],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("自动筛选已添加，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("添加自动筛选失败：{e}")),
        }
    }

    fn apply_data_validation(&mut self) {
        self.save_xlsx_snapshot();
        let items = self.xlsx_validation.trim().to_owned();
        if items.is_empty() {
            self.edit_status = Some("请输入验证列表内容".to_owned());
            return;
        }
        let range = self.selection_a1();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let bytes = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&bytes, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let rels = read_zip_entry(&bytes, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start + rels[rel_start..].find('>').ok_or("关系不完整")? + 1;
            let target = attr_value(&rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let mut sheet = read_zip_entry(&bytes, &part)?
                .ok_or("工作表 XML 缺失")?;
            let validation = format!(
                "<dataValidation type=\"list\" allowBlank=\"1\" showInputMessage=\"1\" showErrorMessage=\"1\" sqref=\"{range}\"><formula1>\"{}\"</formula1></dataValidation>",
                escape_xml(&items)
            );
            if let Some(start) = sheet.find("<dataValidations") {
                if let Some(close) = sheet[start..].find("</dataValidations>") {
                    let insert = start + close;
                    sheet.insert_str(insert, &validation);
                }
            } else if let Some(close) = sheet.rfind("</worksheet>") {
                sheet.insert_str(
                    close,
                    &format!("<dataValidations count=\"1\">{validation}</dataValidations>"),
                );
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, sheet)],
                &[],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("数据验证已添加，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("添加数据验证失败：{e}")),
        }
    }

    fn set_sheet_hidden(&mut self, hidden: bool) {
        self.save_xlsx_snapshot();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let bytes = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&bytes, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut element = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                element = Some((start, end));
                search = end;
            }
            let (start, end) = element.ok_or("找不到工作表声明")?;
            let mut tag = workbook[start..end].to_owned();
            if let Some(state) = tag.find(" state=\"") {
                let value_start = state + " state=\"".len();
                if let Some(close) = tag[value_start..].find('"') {
                    let value_end = value_start + close + 1;
                    tag.replace_range(state..value_end, "");
                }
            }
            if hidden {
                let insert_at = if let Some(slash) = tag.rfind("/>") {
                    slash
                } else {
                    tag.rfind('>').unwrap_or(tag.len())
                };
                tag.insert_str(insert_at, " state=\"hidden\"");
            }
            let patched = format!("{}{}{}", &workbook[..start], tag, &workbook[end..]);
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[("xl/workbook.xml".to_owned(), patched)],
                &[],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some(if hidden {
                    "工作表已隐藏，记得保存".to_owned()
                } else {
                    "工作表已显示，记得保存".to_owned()
                });
            }
            Err(e) => self.edit_status = Some(format!("切换工作表可见性失败：{e}")),
        }
    }

    fn set_sheet_tab_color(&mut self, hex: Option<&str>) {
        self.save_xlsx_snapshot();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let bytes = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&bytes, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let rels = read_zip_entry(&bytes, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start + rels[rel_start..].find('>').ok_or("关系不完整")? + 1;
            let target = attr_value(&rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let mut sheet = read_zip_entry(&bytes, &part)?
                .ok_or("工作表 XML 缺失")?;
            let mut cleaned = sheet.clone();
            let mut pos = 0usize;
            while let Some(rel) = cleaned[pos..].find("<tabColor") {
                let start = pos + rel;
                let Some(gt) = cleaned[start..].find('>') else {
                    break;
                };
                let end = start + gt + 1;
                cleaned.replace_range(start..end, "");
                pos = start;
            }
            sheet = cleaned;
            if let Some(hex) = hex {
                let tab = format!("<tabColor rgb=\"FF{}\"/>", hex.trim_start_matches('#'));
                let worksheet_start = sheet.find("<worksheet").ok_or("缺少 worksheet 节点")?;
                let worksheet_end = worksheet_start
                    + sheet[worksheet_start..]
                        .find('>')
                        .ok_or("worksheet 节点不完整")?
                    + 1;
                if let Some(sheet_pr) = sheet.find("<sheetPr") {
                    let pr_end = sheet[sheet_pr..]
                        .find('>')
                        .ok_or("sheetPr 不完整")?
                        + sheet_pr
                        + 1;
                    if sheet[sheet_pr..pr_end].ends_with("/>") {
                        let open = &sheet[sheet_pr..pr_end - 2];
                        sheet.replace_range(
                            sheet_pr..pr_end,
                            &format!("{open}>{tab}</sheetPr>"),
                        );
                    } else {
                        sheet.insert_str(pr_end, &tab);
                    }
                } else {
                    sheet.insert_str(
                        worksheet_end,
                        &format!("<sheetPr>{tab}</sheetPr>"),
                    );
                }
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, sheet)],
                &[],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("工作表标签颜色已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("设置标签颜色失败：{e}")),
        }
    }

    fn copy_current_sheet(&mut self) {
        self.save_xlsx_snapshot();
        let mut max_row = 0usize;
        let mut max_col = 0usize;
        for (row, cells) in self.grid.iter().enumerate() {
            for (col, value) in cells.iter().enumerate() {
                if !value.is_empty() {
                    max_row = max_row.max(row);
                    max_col = max_col.max(col);
                }
            }
        }
        let values: Vec<Vec<String>> = self
            .grid
            .iter()
            .take(max_row + 1)
            .map(|row| row.iter().take(max_col + 1).cloned().collect())
            .collect();
        let source_range = format!("A1:{}", cell_ref(max_col, max_row));
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&source_range) else {
            self.edit_status = Some("无法确定复制范围".to_owned());
            return;
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let captured = if let Doc::Xlsx(book) = &self.doc {
            match book.capture_format(sheet, range) {
                Ok(format) => format,
                Err(e) => {
                    self.edit_status = Some(format!("复制格式失败：{e}"));
                    return;
                }
            }
        } else {
            return;
        };
        let name = format!("{} 副本", self.sheet_name_input);
        let target_index = self.count;
        self.run_ops(
            vec![betteroffice_xlsx::Op::AddSheet {
                index: target_index,
                name,
            }],
            "已复制工作表，记得保存",
        );
        if self.page >= self.count {
            self.page = self.count.saturating_sub(1);
        }
        self.page = target_index.min(self.count.saturating_sub(1));
        let target = betteroffice_xlsx::SheetId(self.page as u32);
        if let Doc::Xlsx(book) = &mut self.doc {
            for (row, cells) in values.iter().enumerate() {
                for (col, value) in cells.iter().enumerate() {
                    if value.is_empty() {
                        continue;
                    }
                    let a1 = cell_ref(col, row);
                    let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
                        continue;
                    };
                    let _ = book.edit_cell(
                        target,
                        cell,
                        value,
                        betteroffice_xlsx::CalculationOptions::default(),
                    );
                }
            }
            let _ = book.apply_format(
                target,
                range,
                captured,
                betteroffice_xlsx::CalculationOptions::default(),
            );
        }
        self.dirty = true;
        self.texture = None;
        self.load_grid();
        self.edit_status = Some("工作表副本已创建，记得保存".to_owned());
    }

    fn move_current_sheet(&mut self, delta: i32) {
        let target = self.page as i32 + delta;
        if target < 0 || target >= self.count as i32 {
            return;
        }
        let target = target as usize;
        self.run_ops(
            vec![betteroffice_xlsx::Op::MoveSheet {
                from: self.page,
                to: target,
            }],
            "工作表顺序已调整，记得保存",
        );
        self.page = target;
        self.load_grid();
    }

    fn rename_current_sheet(&mut self) {
        let name = self.sheet_name_input.trim().to_owned();
        if name.is_empty() {
            self.edit_status = Some("工作表名称不能为空".to_owned());
            return;
        }
        self.run_ops(
            vec![betteroffice_xlsx::Op::RenameSheet {
                sheet: betteroffice_xlsx::SheetId(self.page as u32),
                name,
            }],
            "工作表已重命名，记得保存",
        );
    }

    fn load_grid(&mut self) {
        self.grid.clear();
        let Doc::Xlsx(book) = &self.doc else {
            return;
        };
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1("A1:J100") else {
            return;
        };
        let Ok(json) = book.range_cells_json(
            betteroffice_xlsx::SheetId(self.page as u32),
            range,
        ) else {
            self.edit_status = Some("读取单元格失败".to_owned());
            return;
        };
        let value: serde_json::Value = match serde_json::from_str(&json) {
            Ok(v) => v,
            Err(e) => {
                self.edit_status = Some(format!("单元格数据解析失败：{e}"));
                return;
            }
        };
        let mut grid: Vec<Vec<String>> = Vec::new();
        if let Some(rows) = value.as_array() {
            for (r, row) in rows.iter().enumerate() {
                let Some(cells) = row.as_array() else {
                    continue;
                };
                if grid.len() <= r {
                    grid.push(Vec::new());
                }
                for cell in cells {
                    let input = cell
                        .get("input")
                        .and_then(|v| v.as_str())
                        .unwrap_or("")
                        .to_owned();
                    grid[r].push(input);
                }
            }
        }
        let max_cols = grid.iter().map(|r| r.len()).max().unwrap_or(0).max(26);
        for row in &mut grid {
            row.resize(max_cols, String::new());
        }
        while grid.len() < 20 {
            grid.push(vec![String::new(); max_cols]);
        }
        self.grid = grid;
        self.edit_text = self
            .grid
            .get(self.sel_row)
            .and_then(|r| r.get(self.sel_col))
            .cloned()
            .unwrap_or_default();
    }

    fn commit_cell(&mut self) {
        self.save_xlsx_snapshot();
        let text = self.edit_text.clone();
        let row = self.sel_row;
        let col = self.sel_col;
        let a1 = cell_ref(col, row);
        let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let result = if let Doc::Xlsx(book) = &mut self.doc {
            book.edit_cell(
                betteroffice_xlsx::SheetId(self.page as u32),
                cell,
                &text,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map(|_| ())
            .map_err(|e| e.to_string())
        } else {
            Err("当前不是 Excel 文档".to_owned())
        };
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some(format!("{a1} 已修改，记得保存"));
                self.load_grid();
            }
            Err(e) => self.edit_status = Some(format!("修改失败：{e}")),
        }
    }

    fn copy_selection(&mut self) {
        let (r0, r1, c0, c1) = self.selection_bounds();
        let mut data = Vec::new();
        for row in r0..=r1 {
            let mut values = Vec::new();
            for col in c0..=c1 {
                values.push(
                    self.grid
                        .get(row)
                        .and_then(|cells| cells.get(col))
                        .cloned()
                        .unwrap_or_default(),
                );
            }
            data.push(values);
        }
        let size = (data.len(), data.first().map(|row| row.len()).unwrap_or(0));
        self.clipboard = data;
        self.edit_status = Some(format!("已复制 {}×{} 单元格", size.0, size.1));
    }

    fn paste_selection(&mut self) {
        if self.clipboard.is_empty() {
            self.edit_status = Some("剪贴板为空".to_owned());
            return;
        }
        let start_row = self.sel_row;
        let start_col = self.sel_col;
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let data = self.clipboard.clone();
        let mut error = None;
        let mut count = 0usize;
        if let Doc::Xlsx(book) = &mut self.doc {
            'outer: for (dr, row) in data.iter().enumerate() {
                for (dc, value) in row.iter().enumerate() {
                    let a1 = cell_ref(start_col + dc, start_row + dr);
                    let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
                        continue;
                    };
                    match book.edit_cell(
                        sheet,
                        cell,
                        value,
                        betteroffice_xlsx::CalculationOptions::default(),
                    ) {
                        Ok(_) => count += 1,
                        Err(e) => {
                            error = Some(e.to_string());
                            break 'outer;
                        }
                    }
                }
            }
        }
        if let Some(error) = error {
            self.edit_status = Some(format!("粘贴失败：{error}"));
            return;
        }
        self.dirty = true;
        self.texture = None;
        self.pending = None;
        self.load_grid();
        self.edit_status = Some(format!("已粘贴 {count} 个单元格，记得保存"));
    }

    pub fn test_cond_text(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_end_row = 8;
        self.sel_col = 1;
        self.sel_end_col = 1;
        self.xlsx_cond_text = "团队".to_owned();
        self.apply_text_highlight();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_sheet_copy(&mut self, path: &Path) {
        self.open_grid();
        self.page = 0;
        self.copy_current_sheet();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_auto_filter(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 8;
        self.sel_col = 0;
        self.sel_end_col = 5;
        self.apply_auto_filter();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_validation(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_end_row = 8;
        self.sel_col = 1;
        self.sel_end_col = 1;
        self.xlsx_validation = "低,中,高".to_owned();
        self.apply_data_validation();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_excel_shape(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_col = 1;
        self.insert_excel_shape();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_excel_picture(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_col = 2;
        self.insert_excel_picture_path(std::path::PathBuf::from(
            "../public/icon.png",
        ));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_chart_multi(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 8;
        self.sel_col = 0;
        self.sel_end_col = 3;
        self.insert_excel_chart_kind("bar");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_chart_undo(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 8;
        self.sel_col = 0;
        self.sel_end_col = 2;
        self.insert_excel_chart_kind("bar");
        self.undo_xlsx();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_xlsx_undo(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_col = 0;
        self.sel_end_row = 1;
        self.sel_end_col = 0;
        self.edit_text = "UNDO_TEST".to_owned();
        self.commit_cell();
        self.undo_xlsx();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_chart(&mut self, path: &Path) {
        self.test_chart_kind(path, "bar");
    }

    pub fn test_chart_line(&mut self, path: &Path) {
        self.test_chart_kind(path, "line");
    }

    pub fn test_chart_pie(&mut self, path: &Path) {
        self.test_chart_kind(path, "pie");
    }

    pub fn test_chart_hbar(&mut self, path: &Path) {
        self.test_chart_kind(path, "hbar");
    }

    pub fn test_chart_scatter(&mut self, path: &Path) {
        self.test_chart_kind(path, "scatter");
    }

    fn test_chart_kind(&mut self, path: &Path, kind: &str) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 8;
        self.sel_col = 0;
        self.sel_end_col = 2;
        self.insert_excel_chart_kind(kind);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_vertical_align(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_end_row = 1;
        self.sel_col = 1;
        self.sel_end_col = 1;
        self.apply_vertical_alignment("bottom");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_border(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 1;
        self.sel_col = 0;
        self.sel_end_col = 1;
        self.apply_border_preset("all");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_sheet_hide(&mut self, path: &Path) {
        self.open_grid();
        self.page = 0;
        self.set_sheet_hidden(true);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_tab_color(&mut self, path: &Path) {
        self.open_grid();
        self.set_sheet_tab_color(Some("FFD700"));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_format_painter(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 0;
        self.sel_col = 0;
        self.sel_end_col = 0;
        self.copy_cell_format();
        self.sel_row = 1;
        self.sel_end_row = 1;
        self.sel_col = 1;
        self.sel_end_col = 1;
        self.apply_copied_cell_format();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_sheet_move(&mut self, path: &Path) {
        self.open_grid();
        self.page = 0;
        self.move_current_sheet(1);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_autosum(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 2;
        self.sel_col = 0;
        self.sel_end_col = 0;
        self.auto_sum_selection();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_fill(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 3;
        self.sel_col = 0;
        self.sel_end_col = 1;
        self.fill_selection(true);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_dedup(&mut self, path: &Path) {
        self.open_grid();
        let last = self.grid.len().saturating_sub(1);
        self.sel_row = 0;
        self.sel_end_row = last;
        self.sel_col = 0;
        self.sel_end_col = 4;
        self.delete_duplicate_rows();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_filter(&mut self, path: &Path) {
        self.open_grid();
        self.sel_col = 0;
        self.filter_text = "Q1".to_owned();
        self.filter_column();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_hide(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        self.run_ops(
            vec![betteroffice_xlsx::Op::SetRowVisibility {
                sheet,
                row: 1,
                hidden: true,
            }],
            "隐藏行",
        );
        self.run_ops(
            vec![betteroffice_xlsx::Op::SetColVisibility {
                sheet,
                col: 1,
                hidden: true,
            }],
            "隐藏列",
        );
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_replace(&mut self, path: &Path) {
        self.open_grid();
        self.find_text = "Q1".to_owned();
        self.replace_text = "第一季度".to_owned();
        self.replace_all_cells();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_cond_format(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_end_row = 8;
        self.sel_col = 2;
        self.sel_end_col = 2;
        self.apply_positive_highlight();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_sort(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_end_row = 8;
        self.sel_col = 0;
        self.sel_end_col = 4;
        self.sel_col = 2;
        self.sort_selection(true);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_paste_text(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 3;
        self.sel_col = 0;
        self.sel_end_row = 3;
        self.sel_end_col = 0;
        self.paste_text("X\tY\n1\t2");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_copy_paste(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_col = 0;
        self.sel_end_row = 0;
        self.sel_end_col = 1;
        self.copy_selection();
        self.sel_row = 3;
        self.sel_col = 0;
        self.sel_end_row = 3;
        self.sel_end_col = 0;
        self.paste_selection();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    fn selection_tsv(&self) -> String {
        let (r0, r1, c0, c1) = self.selection_bounds();
        let mut lines = Vec::new();
        for row in r0..=r1 {
            let mut values = Vec::new();
            for col in c0..=c1 {
                values.push(
                    self.grid
                        .get(row)
                        .and_then(|cells| cells.get(col))
                        .cloned()
                        .unwrap_or_default(),
                );
            }
            lines.push(values.join("\t"));
        }
        lines.join("\n")
    }

    fn paste_text(&mut self, text: &str) {
        self.clipboard = text
            .lines()
            .map(|line| line.split('\t').map(|cell| cell.to_owned()).collect())
            .collect();
        self.paste_selection();
    }

    fn sort_selection(&mut self, ascending: bool) {
        let (r0, r1, c0, c1) = self.selection_bounds();
        if r1 <= r0 {
            self.edit_status = Some("排序需要至少两行（首行按标题处理）".to_owned());
            return;
        }
        let key_col = if self.sel_col >= c0 && self.sel_col <= c1 {
            self.sel_col
        } else {
            c0
        };
        let mut rows: Vec<Vec<String>> = Vec::new();
        for row in (r0 + 1)..=r1 {
            let mut values = Vec::new();
            for col in c0..=c1 {
                values.push(
                    self.grid
                        .get(row)
                        .and_then(|cells| cells.get(col))
                        .cloned()
                        .unwrap_or_default(),
                );
            }
            rows.push(values);
        }
        let key_index = key_col.saturating_sub(c0);
        rows.sort_by(|a, b| {
            let left = a.get(key_index).cloned().unwrap_or_default();
            let right = b.get(key_index).cloned().unwrap_or_default();
            let ordering = match (left.trim().parse::<f64>(), right.trim().parse::<f64>()) {
                (Ok(left), Ok(right)) => left
                    .partial_cmp(&right)
                    .unwrap_or(std::cmp::Ordering::Equal),
                _ => left.to_lowercase().cmp(&right.to_lowercase()),
            };
            if ascending {
                ordering
            } else {
                ordering.reverse()
            }
        });
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let mut error = None;
        if let Doc::Xlsx(book) = &mut self.doc {
            'outer: for (offset, row) in rows.iter().enumerate() {
                let target_row = r0 + 1 + offset;
                for (col_offset, value) in row.iter().enumerate() {
                    let a1 = cell_ref(c0 + col_offset, target_row);
                    let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
                        continue;
                    };
                    if let Err(e) = book.edit_cell(
                        sheet,
                        cell,
                        value,
                        betteroffice_xlsx::CalculationOptions::default(),
                    ) {
                        error = Some(e.to_string());
                        break 'outer;
                    }
                }
            }
        }
        if let Some(error) = error {
            self.edit_status = Some(format!("排序写入失败：{error}"));
            return;
        }
        self.dirty = true;
        self.texture = None;
        self.pending = None;
        self.load_grid();
        self.edit_status = Some(format!(
            "已按 {} 列{}排序，记得保存",
            cell_ref(key_col, 0).trim_end_matches(|c: char| c.is_ascii_digit()),
            if ascending { "升序" } else { "降序" }
        ));
    }

    fn apply_positive_highlight(&mut self) {
        self.save_xlsx_snapshot();
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            return;
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if let Doc::Xlsx(book) = &mut self.doc {
            let format = betteroffice_xlsx::DifferentialFormat {
                font_color: Some("#9C0006".to_owned()),
                bold: Some(false),
                italic: None,
                fill: Some("#FFC7CE".to_owned()),
            };
            match book.apply_ops(
                vec![betteroffice_xlsx::Op::AddConditionalFormat {
                    sheet,
                    range,
                    kind: "cellIs".to_owned(),
                    operator: Some("greaterThan".to_owned()),
                    formulas: vec!["0".to_owned()],
                    format,
                }],
                betteroffice_xlsx::CalculationOptions::default(),
            ) {
                Ok(_) => {
                    self.dirty = true;
                    self.texture = None;
                    self.pending = None;
                    self.edit_status = Some("已添加条件格式：>0 标红，记得保存".to_owned());
                }
                Err(e) => self.edit_status = Some(format!("条件格式失败：{e}")),
            }
        }
    }

    fn apply_text_highlight(&mut self) {
        self.save_xlsx_snapshot();
        let text = self.xlsx_cond_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请输入要匹配的文本".to_owned());
            return;
        }
        let (r0, _, c0, _) = self.selection_bounds();
        let top_left = cell_ref(c0, r0);
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            return;
        };
        let escaped = text.replace('"', "\"\"");
        let formula = format!("NOT(ISERROR(SEARCH(\"{escaped}\",{top_left})))");
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if let Doc::Xlsx(book) = &mut self.doc {
            let format = betteroffice_xlsx::DifferentialFormat {
                font_color: Some("#9C0006".to_owned()),
                bold: Some(true),
                italic: None,
                fill: Some("#FFC7CE".to_owned()),
            };
            match book.apply_ops(
                vec![betteroffice_xlsx::Op::AddConditionalFormat {
                    sheet,
                    range,
                    kind: "expression".to_owned(),
                    operator: None,
                    formulas: vec![formula],
                    format,
                }],
                betteroffice_xlsx::CalculationOptions::default(),
            ) {
                Ok(_) => {
                    self.dirty = true;
                    self.texture = None;
                    self.pending = None;
                    self.edit_status =
                        Some("已添加条件格式：包含文本标红，记得保存".to_owned());
                }
                Err(e) => self.edit_status = Some(format!("条件格式失败：{e}")),
            }
        }
    }

    fn filter_column(&mut self) {
        let query = self.filter_text.trim().to_lowercase();
        if query.is_empty() {
            self.edit_status = Some("请输入筛选内容".to_owned());
            return;
        }
        let rows = self.grid.len();
        if rows <= 1 {
            self.edit_status = Some("没有可筛选的数据行".to_owned());
            return;
        }
        let col = self.sel_col;
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let mut ops = Vec::new();
        let mut visible = 0usize;
        for row in 1..rows {
            let value = self
                .grid
                .get(row)
                .and_then(|cells| cells.get(col))
                .cloned()
                .unwrap_or_default();
            let matches = value.to_lowercase().contains(&query);
            if matches {
                visible += 1;
            }
            ops.push(betteroffice_xlsx::Op::SetRowVisibility {
                sheet,
                row: row as u32,
                hidden: !matches,
            });
        }
        self.run_ops(
            ops,
            &format!("已筛选，显示 {visible} 行，记得保存"),
        );
    }

    fn clear_filter(&mut self) {
        let rows = self.grid.len();
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let ops: Vec<_> = (0..rows)
            .map(|row| betteroffice_xlsx::Op::SetRowVisibility {
                sheet,
                row: row as u32,
                hidden: false,
            })
            .collect();
        self.run_ops(ops, "已清除筛选，记得保存");
    }

    fn find_next_cell(&mut self) {
        let query = self.find_text.trim().to_lowercase();
        if query.is_empty() {
            self.edit_status = Some("请输入查找内容".to_owned());
            return;
        }
        let cols = self.grid.iter().map(|row| row.len()).max().unwrap_or(0);
        let rows = self.grid.len();
        if cols == 0 || rows == 0 {
            self.edit_status = Some("表格为空".to_owned());
            return;
        }
        let start = self.sel_row.saturating_mul(cols) + self.sel_col;
        let total = rows * cols;
        for offset in 1..=total {
            let index = (start + offset) % total;
            let row = index / cols;
            let col = index % cols;
            let value = self
                .grid
                .get(row)
                .and_then(|cells| cells.get(col))
                .cloned()
                .unwrap_or_default();
            if value.to_lowercase().contains(&query) {
                self.sel_row = row;
                self.sel_col = col;
                self.sel_end_row = row;
                self.sel_end_col = col;
                self.edit_status = Some(format!(
                    "找到 {}：{}",
                    cell_ref(col, row),
                    value
                ));
                return;
            }
        }
        self.edit_status = Some(format!("未找到“{}”", self.find_text));
    }

    fn replace_all_cells(&mut self) {
        let query = self.find_text.clone();
        let replacement = self.replace_text.clone();
        if query.is_empty() {
            self.edit_status = Some("请输入查找内容".to_owned());
            return;
        }
        let cols = self.grid.iter().map(|row| row.len()).max().unwrap_or(0);
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let mut edits: Vec<(usize, usize, String)> = Vec::new();
        for (row, cells) in self.grid.iter().enumerate() {
            for col in 0..cols {
                let value = cells.get(col).cloned().unwrap_or_default();
                if value.contains(&query) {
                    edits.push((row, col, value.replace(&query, &replacement)));
                }
            }
        }
        if edits.is_empty() {
            self.edit_status = Some(format!("未找到“{query}”",));
            return;
        }
        let count = edits.len();
        if let Doc::Xlsx(book) = &mut self.doc {
            for (row, col, value) in &edits {
                let a1 = cell_ref(*col, *row);
                let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
                    continue;
                };
                if let Err(e) = book.edit_cell(
                    sheet,
                    cell,
                    value,
                    betteroffice_xlsx::CalculationOptions::default(),
                ) {
                    self.edit_status = Some(format!("替换失败：{e}"));
                    return;
                }
            }
        } else {
            self.edit_status = Some("当前不是 Excel 文档".to_owned());
            return;
        }
        self.dirty = true;
        self.texture = None;
        self.pending = None;
        self.load_grid();
        self.edit_status = Some(format!("已替换 {count} 个单元格，记得保存"));
    }

    fn export_pdf(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("PDF", &["pdf"])
            .set_file_name("FileMeow 导出.pdf")
            .save_file()
        else {
            return;
        };
        match self.export_pdf_to(&path) {
            Ok(count) => {
                self.edit_status = Some(format!("已导出 {count} 页到 {}", path.display()))
            }
            Err(e) => self.edit_status = Some(format!("导出 PDF 失败：{e}")),
        }
    }

    fn export_pdf_to(&self, path: &Path) -> Result<usize, String> {
        let mut pages = Vec::new();
        for index in 0..self.count {
            let png = self.render(index, 2.0)?;
            let image = image::load_from_memory(&png)
                .map_err(|e| e.to_string())?
                .to_rgb8();
            let (width, height) = (image.width(), image.height());
            let mut jpeg = Vec::new();
            let mut encoder = image::codecs::jpeg::JpegEncoder::new_with_quality(&mut jpeg, 88);
            encoder
                .encode_image(&image::DynamicImage::ImageRgb8(image))
                .map_err(|e| e.to_string())?;
            pages.push((jpeg, width, height));
        }
        if pages.is_empty() {
            return Err("没有可导出的页面".to_owned());
        }
        let bytes = build_pdf(&pages);
        std::fs::write(path, bytes).map_err(|e| e.to_string())?;
        Ok(pages.len())
    }

    pub fn test_autosave(&mut self, _path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.edit_text = "自动保存测试".to_owned();
        self.apply_paragraph_edit();
    }

    pub fn test_save_as(&mut self, target: &Path) {
        match self.save(target) {
            Ok(()) => {
                self.saved_as = Some(target.to_path_buf());
                self.edit_status = Some(format!("已另存为 {}", target.display()));
            }
            Err(e) => self.edit_status = Some(format!("另存为失败：{e}")),
        }
    }

    pub fn test_export_pdf(&mut self) {
        match self.export_pdf_to(Path::new("../artifacts/research/export-test.pdf")) {
            Ok(count) => self.edit_status = Some(format!("导出 {count} 页")),
            Err(e) => self.edit_status = Some(format!("导出失败：{e}")),
        }
    }

    fn insert_excel_shape(&mut self) {
        self.save_xlsx_snapshot();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let saved = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&saved, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let workbook_rels = read_zip_entry(&saved, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = workbook_rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start
                + workbook_rels[rel_start..]
                    .find('>')
                    .ok_or("关系不完整")?
                + 1;
            let target = attr_value(&workbook_rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let sheet_part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let sheet_rels_path = sheet_part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位工作表关系文件")?;
            let mut sheet_xml = read_zip_entry(&saved, &sheet_part)?
                .ok_or("工作表 XML 缺失")?;
            let mut sheet_rels = read_zip_entry(&saved, &sheet_rels_path)?
                .unwrap_or_else(|| {
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
                });
            let names = zip_entry_names(&saved)?;
            let mut drawing_number = 1usize;
            while names.contains(&format!("xl/drawings/drawing{drawing_number}.xml")) {
                drawing_number += 1;
            }
            let drawing_exists = sheet_rels.contains("relationships/drawing");
            let drawing_path = if drawing_exists {
                let start = sheet_rels.find("relationships/drawing").unwrap_or(0);
                let element_start = sheet_rels[..start].rfind("<Relationship").unwrap_or(0);
                let element_end = sheet_rels[element_start..]
                    .find('>')
                    .map(|offset| element_start + offset + 1)
                    .unwrap_or(element_start);
                let element = &sheet_rels[element_start..element_end];
                attr_value(element, "Target")
                    .map(|target| format!("xl/{}", target.trim_start_matches("../")))
                    .unwrap_or_else(|| format!("xl/drawings/drawing{drawing_number}.xml"))
            } else {
                format!("xl/drawings/drawing{drawing_number}.xml")
            };
            let mut drawing = read_zip_entry(&saved, &drawing_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"></xdr:wsDr>".to_owned()
            });
            if !drawing_exists {
                let drawing_rid = format!("rId{}", next_relationship_id(&sheet_rels));
                if let Some(pos) = sheet_rels.rfind("</Relationships>") {
                    sheet_rels.insert_str(
                        pos,
                        &format!(
                            "<Relationship Id=\"{drawing_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing{drawing_number}.xml\"/>"
                        ),
                    );
                }
                if let Some(pos) = sheet_xml.rfind("</worksheet>") {
                    sheet_xml.insert_str(pos, &format!("<drawing r:id=\"{drawing_rid}\"/>"));
                }
            }
            let (r0, _, c0, _) = self.selection_bounds();
            let id = max_shape_id(&drawing) + 1;
            let anchor = format!(
                "<xdr:twoCellAnchor><xdr:from><xdr:col>{c0}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{r0}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:to><xdr:col>{}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to><xdr:sp macro=\"\" textlink=\"\"><xdr:nvSpPr><xdr:cNvPr id=\"{id}\" name=\"Rectangle {id}\"/><xdr:cNvSpPr/></xdr:nvSpPr><xdr:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"1828800\" cy=\"914400\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"4472C4\"/></a:solidFill><a:ln w=\"12700\"><a:solidFill><a:srgbClr val=\"2F5597\"/></a:solidFill></a:ln></xdr:spPr><xdr:txBody><a:bodyPr/><a:lstStyle/><a:p/></xdr:txBody></xdr:sp><xdr:clientData/></xdr:twoCellAnchor>",
                c0 + 3,
                r0 + 6
            );
            if let Some(pos) = drawing.rfind("</xdr:wsDr>") {
                drawing.insert_str(pos, &anchor);
            }
            let drawing_rels_path = drawing_path
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位 drawing 关系")?;
            let new_bytes = rewrite_docx_with_additions(
                &saved,
                &[
                    (sheet_part, sheet_xml),
                    (drawing_path.clone(), drawing.clone()),
                    (sheet_rels_path.clone(), sheet_rels.clone()),
                ],
                &[
                    (drawing_path, drawing.into_bytes()),
                    (sheet_rels_path, sheet_rels.into_bytes()),
                ],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("形状已插入，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入形状失败：{e}")),
        }
    }

    fn insert_excel_picture(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("图片", &["png", "jpg", "jpeg", "gif", "bmp"])
            .pick_file()
        else {
            return;
        };
        self.insert_excel_picture_path(path);
    }

    fn insert_excel_picture_path(&mut self, path: std::path::PathBuf) {
        self.save_xlsx_snapshot();
        let bytes = match std::fs::read(&path) {
            Ok(bytes) => bytes,
            Err(error) => {
                self.edit_status = Some(format!("读取图片失败：{error}"));
                return;
            }
        };
        let dimensions = image::image_dimensions(&path).unwrap_or((320, 240));
        let extension = path
            .extension()
            .and_then(|ext| ext.to_str())
            .unwrap_or("png")
            .to_lowercase();
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let saved = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&saved, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let workbook_rels = read_zip_entry(&saved, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = workbook_rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start
                + workbook_rels[rel_start..]
                    .find('>')
                    .ok_or("关系不完整")?
                + 1;
            let target = attr_value(&workbook_rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let sheet_part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let sheet_rels_path = sheet_part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位工作表关系文件")?;
            let mut sheet_xml = read_zip_entry(&saved, &sheet_part)?
                .ok_or("工作表 XML 缺失")?;
            let mut sheet_rels = read_zip_entry(&saved, &sheet_rels_path)?
                .unwrap_or_else(|| {
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
                });
            let names = zip_entry_names(&saved)?;
            let mut drawing_number = 1usize;
            while names.contains(&format!("xl/drawings/drawing{drawing_number}.xml")) {
                drawing_number += 1;
            }
            let drawing_exists = sheet_rels.contains("relationships/drawing");
            let drawing_path = if drawing_exists {
                let start = sheet_rels.find("relationships/drawing").unwrap_or(0);
                let element_start = sheet_rels[..start].rfind("<Relationship").unwrap_or(0);
                let element_end = sheet_rels[element_start..]
                    .find('>')
                    .map(|offset| element_start + offset + 1)
                    .unwrap_or(element_start);
                let element = &sheet_rels[element_start..element_end];
                attr_value(element, "Target")
                    .map(|target| format!("xl/{}", target.trim_start_matches("../")))
                    .unwrap_or_else(|| format!("xl/drawings/drawing{drawing_number}.xml"))
            } else {
                format!("xl/drawings/drawing{drawing_number}.xml")
            };
            let drawing_rels_path = drawing_path
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位 drawing 关系")?;
            let mut drawing = read_zip_entry(&saved, &drawing_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"></xdr:wsDr>".to_owned()
            });
            if !drawing_exists {
                let drawing_rid = format!("rId{}", next_relationship_id(&sheet_rels));
                if let Some(pos) = sheet_rels.rfind("</Relationships>") {
                    sheet_rels.insert_str(
                        pos,
                        &format!(
                            "<Relationship Id=\"{drawing_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing{drawing_number}.xml\"/>"
                        ),
                    );
                }
                if let Some(pos) = sheet_xml.rfind("</worksheet>") {
                    sheet_xml.insert_str(pos, &format!("<drawing r:id=\"{drawing_rid}\"/>"));
                }
            }
            let mut drawing_rels = read_zip_entry(&saved, &drawing_rels_path)?
                .unwrap_or_else(|| {
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
                });
            let mut image_number = 1usize;
            while names.contains(&format!("xl/media/image{image_number}.{extension}")) {
                image_number += 1;
            }
            let image_path = format!("xl/media/image{image_number}.{extension}");
            let image_rid = format!("rId{}", next_relationship_id(&drawing_rels));
            if let Some(pos) = drawing_rels.rfind("</Relationships>") {
                drawing_rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{image_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/image{image_number}.{extension}\"/>"
                    ),
                );
            }
            let width_px = dimensions.0.min(600) as f64;
            let height_px = dimensions.1.min(600) as f64;
            let cx = (width_px * 9525.0) as i64;
            let cy = (height_px * 9525.0) as i64;
            let (r0, _, c0, _) = self.selection_bounds();
            let anchor = format!(
                "<xdr:oneCellAnchor><xdr:from><xdr:col>{c0}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{r0}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:ext cx=\"{cx}\" cy=\"{cy}\"/><xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"{image_number}\" name=\"Picture {image_number}\"/><xdr:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></xdr:cNvPicPr></xdr:nvPicPr><xdr:blipFill><a:blip r:embed=\"{image_rid}\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill><xdr:spPr><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic><xdr:clientData/></xdr:oneCellAnchor>"
            );
            if let Some(pos) = drawing.rfind("</xdr:wsDr>") {
                drawing.insert_str(pos, &anchor);
            }
            let defaults = [
                ("png", "image/png"),
                ("jpg", "image/jpeg"),
                ("jpeg", "image/jpeg"),
                ("gif", "image/gif"),
                ("bmp", "image/bmp"),
            ];
            let mut content_types = read_zip_entry(&saved, "[Content_Types].xml")?
                .unwrap_or_default();
            for (ext, kind) in defaults {
                if !content_types.contains(&format!("Extension=\"{ext}\"")) {
                    if let Some(pos) = content_types.rfind("</Types>") {
                        content_types.insert_str(
                            pos,
                            &format!("<Default Extension=\"{ext}\" ContentType=\"{kind}\"/>"),
                        );
                    }
                }
            }
            let new_bytes = rewrite_docx_with_additions(
                &saved,
                &[
                    (sheet_part, sheet_xml),
                    (drawing_path.clone(), drawing.clone()),
                    (drawing_rels_path.clone(), drawing_rels.clone()),
                    (sheet_rels_path.clone(), sheet_rels.clone()),
                    ("[Content_Types].xml".to_owned(), content_types),
                ],
                &[
                    (drawing_path, drawing.into_bytes()),
                    (drawing_rels_path, drawing_rels.into_bytes()),
                    (sheet_rels_path, sheet_rels.into_bytes()),
                ],
            )?;
            let mut new_bytes = new_bytes;
            let mut archive = zip::ZipArchive::new(std::io::Cursor::new(new_bytes))
                .map_err(|e| e.to_string())?;
            let mut files = Vec::new();
            for index in 0..archive.len() {
                let mut file = archive.by_index(index).map_err(|e| e.to_string())?;
                let mut data = Vec::new();
                std::io::Read::read_to_end(&mut file, &mut data)
                    .map_err(|e| e.to_string())?;
                files.push((file.name().to_owned(), data));
            }
            if !files.iter().any(|(name, _)| name == &image_path) {
                files.push((image_path, bytes));
            }
            let mut writer = zip::ZipWriter::new(std::io::Cursor::new(Vec::new()));
            let options = zip::write::SimpleFileOptions::default()
                .compression_method(zip::CompressionMethod::Deflated);
            for (name, data) in files {
                writer
                    .start_file(name, options)
                    .map_err(|e| e.to_string())?;
                std::io::Write::write_all(&mut writer, &data)
                    .map_err(|e| e.to_string())?;
            }
            let final_bytes = writer.finish().map_err(|e| e.to_string())?.into_inner();
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &final_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("图片已插入，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入图片失败：{e}")),
        }
    }

    fn insert_excel_chart(&mut self) {
        self.insert_excel_chart_kind("bar");
    }

    fn insert_excel_chart_kind(&mut self, kind: &str) {
        self.save_xlsx_snapshot();
        let (r0, r1, c0, c1) = self.selection_bounds();
        if r1 <= r0 {
            self.edit_status = Some("插入图表需要至少两行数据".to_owned());
            return;
        }
        let result: Result<(), String> = (|| {
            let Doc::Xlsx(book) = &self.doc else {
                return Err("当前不是 XLSX 文档".to_owned());
            };
            let bytes = book.save().map_err(|e| e.to_string())?;
            let workbook = read_zip_entry(&bytes, "xl/workbook.xml")?
                .ok_or("缺少 xl/workbook.xml")?;
            let mut search = 0usize;
            let mut rid = None;
            let mut sheet_name = String::new();
            for _ in 0..=self.page {
                let rel = workbook[search..]
                    .find("<sheet ")
                    .ok_or("找不到工作表声明")?;
                let start = search + rel;
                let end = start
                    + workbook[start..].find('>').ok_or("工作表声明不完整")?
                    + 1;
                rid = attr_value(&workbook[start..end], "r:id");
                sheet_name = attr_value(&workbook[start..end], "name")
                    .unwrap_or_else(|| "Sheet1".to_owned());
                search = end;
            }
            let rid = rid.ok_or("工作表缺少关系 id")?;
            let workbook_rels = read_zip_entry(&bytes, "xl/_rels/workbook.xml.rels")?
                .ok_or("缺少 workbook 关系文件")?;
            let marker = format!("<Relationship Id=\"{rid}\"");
            let rel_start = workbook_rels.find(&marker).ok_or("找不到工作表关系")?;
            let rel_end = rel_start
                + workbook_rels[rel_start..]
                    .find('>')
                    .ok_or("关系不完整")?
                + 1;
            let target = attr_value(&workbook_rels[rel_start..rel_end], "Target")
                .ok_or("关系缺少 Target")?;
            let sheet_part = format!(
                "xl/{}",
                target.trim_start_matches('/').trim_start_matches("xl/")
            );
            let sheet_rels_path = sheet_part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位工作表关系文件")?;
            let mut sheet_xml = read_zip_entry(&bytes, &sheet_part)?
                .ok_or("工作表 XML 缺失")?;

            let cat_col = if c1 > c0 { Some(c0) } else { None };
            let val_col = if c1 > c0 { c1 } else { c0 };
            let start_row = r0 + 1;
            let end_row = r1;
            let mut categories = Vec::new();
            let mut values = Vec::new();
            for row in start_row..=end_row {
                let value = self
                    .grid
                    .get(row)
                    .and_then(|cells| cells.get(val_col))
                    .cloned()
                    .unwrap_or_default();
                let Ok(number) = value.trim().replace(',', "").parse::<f64>() else {
                    continue;
                };
                values.push(number);
                let category = cat_col
                    .and_then(|col| self.grid.get(row).and_then(|cells| cells.get(col)))
                    .cloned()
                    .unwrap_or_else(|| format!("{}", row + 1));
                categories.push(category);
            }
            if values.is_empty() {
                return Err("选中区域没有可绘制的数值".to_owned());
            }
            let count = values.len();
            let series_name = self
                .grid
                .get(r0)
                .and_then(|cells| cells.get(val_col))
                .cloned()
                .unwrap_or_else(|| "系列 1".to_owned());
            let quoted_sheet = format!("'{}'", sheet_name.replace('\'', "''"));
            let cat_formula = cat_col.map(|col| {
                format!(
                    "{quoted_sheet}!${}${}:${}${}",
                    column_letters(col),
                    start_row + 1,
                    column_letters(col),
                    end_row + 1
                )
            });
            let val_formula = format!(
                "{quoted_sheet}!${}${}:${}${}",
                column_letters(val_col),
                start_row + 1,
                column_letters(val_col),
                end_row + 1
            );
            let mut cat_points = String::new();
            for (index, text) in categories.iter().enumerate() {
                cat_points.push_str(&format!(
                    "<c:pt idx=\"{index}\"><c:v>{}</c:v></c:pt>",
                    escape_xml(text)
                ));
            }
            let mut num_points = String::new();
            for (index, value) in values.iter().enumerate() {
                num_points.push_str(&format!(
                    "<c:pt idx=\"{index}\"><c:v>{value}</c:v></c:pt>"
                ));
            }
            let cat = if let Some(formula) = cat_formula {
                format!(
                    "<c:cat><c:strRef><c:f>{formula}</c:f><c:strCache><c:ptCount val=\"{count}\"/>{cat_points}</c:strCache></c:strRef></c:cat>"
                )
            } else {
                String::new()
            };
            let marker = if kind == "line" {
                "<c:marker><c:symbol val=\"none\"/></c:marker>"
            } else {
                ""
            };
            let ser = format!(
                "<c:ser><c:idx val=\"0\"/><c:order val=\"0\"/><c:tx><c:strRef><c:f>{quoted_sheet}!${}${}</c:f><c:strCache><c:pt idx=\"0\"><c:v>{}</c:v></c:pt></c:strCache></c:strRef></c:tx>{marker}{cat}<c:val><c:numRef><c:f>{val_formula}</c:f><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{count}\"/>{num_points}</c:numCache></c:numRef></c:val></c:ser>",
                column_letters(val_col),
                r0 + 1,
                escape_xml(&series_name)
            );
            let mut all_series = ser;
            if kind != "pie" && kind != "scatter" {
                let mut order = 1u32;
                for col in (c0 + 1)..=c1 {
                    if col == val_col {
                        continue;
                    }
                    let mut extra_values = Vec::new();
                    let mut extra_categories = Vec::new();
                    for row in start_row..=end_row {
                        let value = self
                            .grid
                            .get(row)
                            .and_then(|cells| cells.get(col))
                            .cloned()
                            .unwrap_or_default();
                        let Ok(number) =
                            value.trim().replace(',', "").parse::<f64>()
                        else {
                            continue;
                        };
                        extra_values.push(number);
                        extra_categories.push(
                            self.grid
                                .get(row)
                                .and_then(|cells| cells.get(c0))
                                .cloned()
                                .unwrap_or_else(|| format!("{}", row + 1)),
                        );
                    }
                    if extra_values.is_empty() {
                        continue;
                    }
                    let extra_count = extra_values.len();
                    let mut cat_points = String::new();
                    for (index, text) in extra_categories.iter().enumerate() {
                        cat_points.push_str(&format!(
                            "<c:pt idx=\"{index}\"><c:v>{}</c:v></c:pt>",
                            escape_xml(text)
                        ));
                    }
                    let mut value_points = String::new();
                    for (index, value) in extra_values.iter().enumerate() {
                        value_points.push_str(&format!(
                            "<c:pt idx=\"{index}\"><c:v>{value}</c:v></c:pt>"
                        ));
                    }
                    let extra_name = self
                        .grid
                        .get(r0)
                        .and_then(|cells| cells.get(col))
                        .cloned()
                        .unwrap_or_else(|| format!("系列 {}", order + 1));
                    let extra_cat = format!(
                        "<c:cat><c:strRef><c:f>{quoted_sheet}!${}${}:${}${}</c:f><c:strCache><c:ptCount val=\"{extra_count}\"/>{cat_points}</c:strCache></c:strRef></c:cat>",
                        column_letters(c0),
                        start_row + 1,
                        column_letters(c0),
                        end_row + 1
                    );
                    let extra_val = format!(
                        "<c:val><c:numRef><c:f>{quoted_sheet}!${}${}:${}${}</c:f><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{extra_count}\"/>{value_points}</c:numCache></c:numRef></c:val>",
                        column_letters(col),
                        start_row + 1,
                        column_letters(col),
                        end_row + 1
                    );
                    all_series.push_str(&format!(
                        "<c:ser><c:idx val=\"{order}\"/><c:order val=\"{order}\"/><c:tx><c:strRef><c:f>{quoted_sheet}!${}${}</c:f><c:strCache><c:pt idx=\"0\"><c:v>{}</c:v></c:pt></c:strCache></c:strRef></c:tx>{marker}{extra_cat}{extra_val}</c:ser>",
                        column_letters(col),
                        r0 + 1,
                        escape_xml(&extra_name)
                    ));
                    order += 1;
                }
            }
            let chart_body = if kind == "pie" {
                format!("<c:pieChart><c:varyColors val=\"1\"/>{all_series}</c:pieChart>")
            } else if kind == "line" {
                format!("<c:lineChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>{all_series}<c:axId val=\"1\"/><c:axId val=\"2\"/></c:lineChart>")
            } else if kind == "hbar" {
                format!("<c:barChart><c:barDir val=\"bar\"/><c:grouping val=\"clustered\"/><c:varyColors val=\"0\"/>{all_series}<c:axId val=\"1\"/><c:axId val=\"2\"/></c:barChart>")
            } else {
                format!("<c:barChart><c:barDir val=\"col\"/><c:grouping val=\"clustered\"/><c:varyColors val=\"0\"/>{all_series}<c:axId val=\"1\"/><c:axId val=\"2\"/></c:barChart>")
            };
            let (cat_pos, val_pos) = if kind == "hbar" {
                ("l", "b")
            } else {
                ("b", "l")
            };
            let axes = if kind == "pie" {
                String::new()
            } else {
                format!("<c:catAx><c:axId val=\"1\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"{cat_pos}\"/><c:crossAx val=\"2\"/><c:crosses val=\"autoZero\"/></c:catAx><c:valAx><c:axId val=\"2\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"{val_pos}\"/><c:crossAx val=\"1\"/><c:crosses val=\"autoZero\"/></c:valAx>")
            };
            let (chart_body, axes) = if kind == "scatter" {
                let mut x_points = String::new();
                for index in 0..count {
                    x_points.push_str(&format!(
                        "<c:pt idx=\"{index}\"><c:v>{}</c:v></c:pt>",
                        index + 1
                    ));
                }
                let scatter_ser = format!(
                    "<c:ser><c:idx val=\"0\"/><c:order val=\"0\"/><c:tx><c:strRef><c:f>{quoted_sheet}!${}${}</c:f><c:strCache><c:pt idx=\"0\"><c:v>{}</c:v></c:pt></c:strCache></c:strRef></c:tx><c:xVal><c:numRef><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{count}\"/>{x_points}</c:numCache></c:numRef></c:xVal><c:yVal><c:numRef><c:f>{val_formula}</c:f><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{count}\"/>{num_points}</c:numCache></c:numRef></c:yVal></c:ser>",
                    column_letters(val_col),
                    r0 + 1,
                    escape_xml(&series_name)
                );
                let body = format!(
                    "<c:scatterChart><c:scatterStyle val=\"lineMarker\"/><c:varyColors val=\"0\"/>{scatter_ser}<c:axId val=\"1\"/><c:axId val=\"2\"/></c:scatterChart>"
                );
                let axes = "<c:valAx><c:axId val=\"1\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"b\"/><c:crossAx val=\"2\"/><c:crosses val=\"autoZero\"/></c:valAx><c:valAx><c:axId val=\"2\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"l\"/><c:crossAx val=\"1\"/><c:crosses val=\"autoZero\"/></c:valAx>".to_owned();
                (body, axes)
            } else {
                (chart_body, axes)
            };
            let title_text = "数据图表".to_owned();
            let title_xml = format!(
                "<c:title><c:tx><c:rich><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"1200\" b=\"1\"/></a:pPr><a:r><a:rPr lang=\"zh-CN\" sz=\"1200\" b=\"1\"/><a:t>{}</a:t></a:r></a:p></c:rich></c:tx><c:overlay val=\"0\"/></c:title>",
                escape_xml(&title_text)
            );
            let chart_xml = format!(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><c:chartSpace xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><c:chart>{title_xml}<c:plotArea><c:layout/>{chart_body}{axes}</c:plotArea><c:legend><c:legendPos val=\"r\"/></c:legend></c:chart></c:chartSpace>"
            );
            let mut chart_number = 1usize;
            let names = zip_entry_names(&bytes)?;
            while names.contains(&format!("xl/charts/chart{chart_number}.xml")) {
                chart_number += 1;
            }
            let chart_path = format!("xl/charts/chart{chart_number}.xml");
            let mut drawing_number = 1usize;
            while names.contains(&format!("xl/drawings/drawing{drawing_number}.xml")) {
                drawing_number += 1;
            }
            let drawing_path = format!("xl/drawings/drawing{drawing_number}.xml");
            let drawing_rels_path = format!(
                "xl/drawings/_rels/drawing{drawing_number}.xml.rels"
            );
            let chart_rid = format!("rId{}", next_relationship_id(""));
            let drawing_xml = format!(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><xdr:twoCellAnchor><xdr:from><xdr:col>0</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:to><xdr:col>8</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to><xdr:graphicFrame macro=\"\"><xdr:nvGraphicFramePr><xdr:cNvPr id=\"2\" name=\"Chart {}\"/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr><xdr:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/></xdr:xfrm><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/chart\"><c:chart r:id=\"{}\"/></a:graphicData></a:graphic></xdr:graphicFrame><xdr:clientData/></xdr:twoCellAnchor></xdr:wsDr>",
                r1 + 2,
                r1 + 17,
                chart_number,
                chart_rid
            );
            let drawing_rels = format!(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"{chart_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart\" Target=\"../charts/chart{chart_number}.xml\"/></Relationships>"
            );
            let sheet_rels = read_zip_entry(&bytes, &sheet_rels_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
            });
            let drawing_rid = format!("rId{}", next_relationship_id(&sheet_rels));
            let mut new_sheet_rels = sheet_rels;
            if let Some(pos) = new_sheet_rels.rfind("</Relationships>") {
                new_sheet_rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{drawing_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing{drawing_number}.xml\"/>"
                    ),
                );
            }
            let close = sheet_xml
                .rfind("</worksheet>")
                .ok_or("工作表 XML 不完整")?;
            sheet_xml.insert_str(
                close,
                &format!("<drawing r:id=\"{drawing_rid}\"/>"),
            );
            let mut content_types = read_zip_entry(&bytes, "[Content_Types].xml")?
                .unwrap_or_default();
            for (part, kind) in [
                (
                    format!("/{chart_path}"),
                    "application/vnd.openxmlformats-officedocument.drawingml.chart+xml",
                ),
                (
                    format!("/{drawing_path}"),
                    "application/vnd.openxmlformats-officedocument.drawing+xml",
                ),
            ] {
                if !content_types.contains(&part) {
                    if let Some(pos) = content_types.rfind("</Types>") {
                        content_types.insert_str(
                            pos,
                            &format!("<Override PartName=\"{part}\" ContentType=\"{kind}\"/>"),
                        );
                    }
                }
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[
                    (sheet_part, sheet_xml),
                    ("[Content_Types].xml".to_owned(), content_types),
                ],
                &[
                    (chart_path, chart_xml.into_bytes()),
                    (drawing_path, drawing_xml.into_bytes()),
                    (drawing_rels_path, drawing_rels.into_bytes()),
                    (sheet_rels_path, new_sheet_rels.into_bytes()),
                ],
            )?;
            let new_book = betteroffice_xlsx::Workbook::open_recalculated(
                &new_bytes,
                betteroffice_xlsx::CalculationOptions::default(),
            )
            .map_err(|e| format!("重新解析 XLSX 失败：{e}"))?;
            self.doc = Doc::Xlsx(new_book);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("柱状图已插入，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入图表失败：{e}")),
        }
    }

    fn delete_duplicate_rows(&mut self) {
        let (r0, r1, c0, c1) = self.selection_bounds();
        if r1 <= r0 {
            self.edit_status = Some("删除重复值需要至少两行数据".to_owned());
            return;
        }
        let mut seen = std::collections::HashSet::new();
        let mut duplicates = Vec::new();
        for row in (r0 + 1)..=r1 {
            let mut values = Vec::new();
            for col in c0..=c1 {
                values.push(
                    self.grid
                        .get(row)
                        .and_then(|cells| cells.get(col))
                        .cloned()
                        .unwrap_or_default(),
                );
            }
            let key = values.join("\u{1f}");
            if !seen.insert(key) {
                duplicates.push(row);
            }
        }
        if duplicates.is_empty() {
            self.edit_status = Some("选中区域没有重复行".to_owned());
            return;
        }
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let count = duplicates.len();
        let mut ops = Vec::new();
        for row in duplicates.into_iter().rev() {
            ops.push(betteroffice_xlsx::Op::DeleteRows {
                sheet,
                at: row as u32,
                count: 1,
            });
        }
        self.run_ops(ops, &format!("已删除 {count} 个重复行，记得保存"));
    }

    fn auto_sum_selection(&mut self) {
        self.save_xlsx_snapshot();
        let (r0, r1, c0, c1) = self.selection_bounds();
        let (target, range) = if c0 == c1 && r1 > r0 {
            let col = column_letters(c0);
            (
                cell_ref(c0, r1 + 1),
                format!("{col}{}:{col}{}", r0 + 1, r1 + 1),
            )
        } else if r0 == r1 && c1 > c0 {
            let row = r0 + 1;
            (
                cell_ref(c1 + 1, r0),
                format!(
                    "{}{row}:{}{row}",
                    column_letters(c0),
                    column_letters(c1)
                ),
            )
        } else {
            self.edit_status = Some("自动求和需要选中单列或单行区域".to_owned());
            return;
        };
        let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&target) else {
            self.edit_status = Some("无法定位求和结果单元格".to_owned());
            return;
        };
        let formula = format!("=SUM({range})");
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if let Doc::Xlsx(book) = &mut self.doc {
            if let Err(e) = book.edit_cell(
                sheet,
                cell,
                &formula,
                betteroffice_xlsx::CalculationOptions::default(),
            ) {
                self.edit_status = Some(format!("自动求和失败：{e}"));
                return;
            }
        }
        self.dirty = true;
        self.texture = None;
        self.pending = None;
        self.load_grid();
        self.edit_status = Some(format!("已在 {target} 写入 {formula}，记得保存"));
    }

    fn fill_selection(&mut self, down: bool) {
        self.save_xlsx_snapshot();
        let (r0, r1, c0, c1) = self.selection_bounds();
        if down && r1 <= r0 || !down && c1 <= c0 {
            self.edit_status = Some("填充需要选择一个区域".to_owned());
            return;
        }
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let mut edits = Vec::new();
        if down {
            for col in c0..=c1 {
                let value = self
                    .grid
                    .get(r0)
                    .and_then(|row| row.get(col))
                    .cloned()
                    .unwrap_or_default();
                for row in (r0 + 1)..=r1 {
                    edits.push((row, col, value.clone()));
                }
            }
        } else {
            for row in r0..=r1 {
                let value = self
                    .grid
                    .get(row)
                    .and_then(|cells| cells.get(c0))
                    .cloned()
                    .unwrap_or_default();
                for col in (c0 + 1)..=c1 {
                    edits.push((row, col, value.clone()));
                }
            }
        }
        let count = edits.len();
        if let Doc::Xlsx(book) = &mut self.doc {
            for (row, col, value) in edits {
                let a1 = cell_ref(col, row);
                let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1(&a1) else {
                    continue;
                };
                if let Err(e) = book.edit_cell(
                    sheet,
                    cell,
                    &value,
                    betteroffice_xlsx::CalculationOptions::default(),
                ) {
                    self.edit_status = Some(format!("填充失败：{e}"));
                    return;
                }
            }
        }
        self.dirty = true;
        self.texture = None;
        self.pending = None;
        self.load_grid();
        self.edit_status = Some(format!(
            "已{}填充 {count} 个单元格，记得保存",
            if down { "向下" } else { "向右" }
        ));
    }

    pub fn test_write(&mut self, path: &Path) {
        self.open_editor();
        if self.paragraphs.is_empty() {
            self.edit_status = Some("测试写入：没有段落".to_owned());
            return;
        }
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.edit_text = "FileMeow BetterOffice 编辑测试".to_owned();
        self.apply_paragraph_edit();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_cell(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 1;
        self.sel_col = 1;
        self.edit_text = "FileMeow 单元格测试".to_owned();
        self.commit_cell();
        self.apply_cell_format(CellFormatAction::ToggleBold);
        self.apply_cell_format(CellFormatAction::FillColor("FFF2CC"));
        self.apply_cell_format(CellFormatAction::Align(
            betteroffice_xlsx::HorizontalAlignment::Center,
        ));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_format(&mut self, path: &Path) {
        self.open_editor();
        if self.paragraphs.is_empty() {
            self.edit_status = Some("测试格式：没有段落".to_owned());
            return;
        }
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.apply_format(FormatAction::ToggleBold);
        self.apply_format(FormatAction::Size(36));
        self.apply_format(FormatAction::Color("C00000"));
        self.apply_format(FormatAction::Font("SimSun"));
        self.apply_format(FormatAction::Highlight("yellow"));
        self.apply_format(FormatAction::Align("center"));
        self.apply_format(FormatAction::LineSpacing(360));
        self.apply_format(FormatAction::SpaceBefore(120));
        self.apply_format(FormatAction::SpaceAfter(120));
        self.apply_format(FormatAction::Indent(720));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_edge(&mut self, path: &Path) {
        self.ppt_shape_index = 0;
        self.resize_ppt_shape_corner(4, 0, -50_000);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_undo(&mut self, path: &Path) {
        self.ppt_new_text = "撤销测试文本框".to_owned();
        self.add_ppt_textbox();
        self.ppt_history(true);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_corner(&mut self, path: &Path) {
        self.ppt_shape_index = 0;
        self.resize_ppt_shape_corner(0, -91_440, -45_720);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_resize(&mut self, path: &Path) {
        self.ppt_shape_index = 0;
        if let Some(shape) = self.ppt_shapes.first().cloned() {
            self.resize_ppt_shape_to(
                shape.width * 6 / 5,
                shape.height * 6 / 5,
            );
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_slide(&mut self, path: &Path) {
        self.ppt_layout_index = self.ppt_layouts.len().saturating_sub(1);
        self.ppt_action(PptAction::New);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_reorder(&mut self, path: &Path) {
        self.move_ppt_slide_to(0, 2);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_move(&mut self, path: &Path) {
        self.ppt_shape_index = 0;
        self.move_ppt_shape(228_600, 0);
        self.resize_ppt_shape(1.1);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_preset(&mut self, path: &Path) {
        self.ppt_fill_color = "FF0000".to_owned();
        self.add_ppt_preset("rect", "矩形");
        self.ppt_shape_index = self.ppt_shapes.len().saturating_sub(1);
        self.apply_ppt_fill();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_picture(&mut self, path: &Path) {
        self.add_ppt_picture_from(Path::new("../public/icon.png"));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_shape(&mut self, path: &Path) {
        self.ppt_new_text = "FileMeow 文本框".to_owned();
        self.add_ppt_textbox();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_video(&mut self, path: &Path) {
        self.add_ppt_video_path(std::path::PathBuf::from(
            "../artifacts/research/test-video.mp4",
        ));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_audio(&mut self, path: &Path) {
        self.add_ppt_audio_path(std::path::PathBuf::from(
            "../artifacts/research/test-audio.wav",
        ));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_footnote(&mut self, path: &Path) {
        self.open_editor();
        self.docx_footnote_text = "这是一条脚注 Footnote Text".to_owned();
        self.insert_docx_footnote();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_bookmark_delete(&mut self, path: &Path) {
        self.open_editor();
        self.docx_bookmark_name = "DeleteMark".to_owned();
        self.insert_docx_bookmark();
        self.delete_docx_bookmark();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_bookmark(&mut self, path: &Path) {
        self.open_editor();
        self.docx_bookmark_name = "TargetMark".to_owned();
        self.insert_docx_bookmark();
        self.insert_cross_reference();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_docx_wrap(&mut self, path: &Path) {
        self.open_editor();
        self.docx_image_index = 0;
        self.apply_docx_image_wrap("square");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_docx_image(&mut self, path: &Path) {
        self.open_editor();
        self.docx_image_index = 0;
        self.docx_crop_l = 10.0;
        self.docx_crop_t = 5.0;
        self.docx_crop_r = 10.0;
        self.docx_crop_b = 5.0;
        self.docx_alpha = 60.0;
        self.apply_docx_image_edit();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_word_find(&mut self, path: &Path) {
        self.open_editor();
        self.docx_find_text = "Annual".to_owned();
        self.find_next_paragraph();
        let _ = path;
    }

    pub fn test_ppt_crop(&mut self, path: &Path) {
        self.add_ppt_picture_from(Path::new("../public/icon.png"));
        if let Some(index) = self
            .ppt_shapes
            .iter()
            .position(|shape| shape.label.contains("Picture"))
        {
            self.ppt_shape_index = index;
        }
        self.ppt_crop_l = 10.0;
        self.ppt_crop_t = 5.0;
        self.ppt_crop_r = 10.0;
        self.ppt_crop_b = 5.0;
        self.ppt_alpha = 60.0;
        self.apply_ppt_picture_edit();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_find(&mut self, path: &Path) {
        self.ppt_find_text = "Anand".to_owned();
        self.find_next_ppt();
        let _ = path;
    }

    pub fn test_anim_preserve(&mut self, path: &Path) {
        self.apply_ppt_theme("green");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_bg_image(&mut self, path: &Path) {
        self.set_ppt_background_image(Path::new("../public/icon.png"));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_custom_size(&mut self, path: &Path) {
        self.ppt_width_cm = 30.0;
        self.ppt_height_cm = 20.0;
        self.set_ppt_custom_size();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_theme(&mut self, path: &Path) {
        self.apply_ppt_theme("green");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_footer_all(&mut self, path: &Path) {
        self.add_ppt_footer_all("number");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_footer(&mut self, path: &Path) {
        self.add_ppt_footer_field("number");
        self.add_ppt_footer_field("footer");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_font(&mut self, path: &Path) {
        self.ppt_font_family = "Arial".to_owned();
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                font_family: Some("Arial".to_owned()),
                ..Default::default()
            },
            "字体已更新",
        );
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_line_spacing(&mut self, path: &Path) {
        self.ppt_line_spacing = 150.0;
        self.apply_ppt_line_spacing();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_highlight(&mut self, path: &Path) {
        self.ppt_highlight_color = "00FF00".to_owned();
        self.apply_ppt_highlight();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_size(&mut self, path: &Path) {
        self.set_ppt_slide_size(false);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_link(&mut self, path: &Path) {
        self.ppt_story_index = 0;
        self.ppt_link_url = "https://example.com/filemeow".to_owned();
        self.add_ppt_hyperlink();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_table_col(&mut self, path: &Path) {
        if let Some(index) = self
            .ppt_shapes
            .iter()
            .position(|shape| shape.label.contains("Table"))
        {
            self.ppt_shape_index = index;
            self.edit_ppt_table("add_col");
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_table_row(&mut self, path: &Path) {
        if let Some(index) = self
            .ppt_shapes
            .iter()
            .position(|shape| shape.label.contains("Table"))
        {
            self.ppt_shape_index = index;
            self.edit_ppt_table("add_row");
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_table_text(&mut self, path: &Path) {
        let mut index = self
            .ppt_stories
            .iter()
            .position(|(_, id, _)| id.contains("table"));
        if index.is_none() {
            self.ppt_table_rows = 3;
            self.ppt_table_cols = 3;
            self.add_ppt_table();
            index = self
                .ppt_stories
                .iter()
                .position(|(_, id, _)| id.contains("table"));
        }
        if let Some(index) = index {
            self.ppt_story_index = index;
            self.ppt_text_value = "Cell A1".to_owned();
            self.apply_ppt_text();
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_table(&mut self, path: &Path) {
        self.ppt_table_rows = 3;
        self.ppt_table_cols = 3;
        self.add_ppt_table();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_comment(&mut self, path: &Path) {
        self.ppt_comment_text = "PPT 批注测试".to_owned();
        self.add_ppt_comment();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_background(&mut self, path: &Path) {
        self.apply_ppt_background(Some("1F4E79"));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_deco(&mut self, path: &Path) {
        self.ppt_story_index = 0;
        self.toggle_ppt_underline();
        self.toggle_ppt_strike();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_align(&mut self, path: &Path) {
        self.ppt_story_index = 0;
        self.apply_ppt_alignment("ctr");
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_notes(&mut self, path: &Path) {
        self.ppt_notes = "FileMeow 演讲者备注".to_owned();
        self.save_ppt_notes();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_style(&mut self, path: &Path) {
        self.ppt_story_index = 0;
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                bold: Some(true),
                font_size_pt: Some(28.0),
                color: Some("C00000".to_owned()),
                ..Default::default()
            },
            "测试 PPT 样式",
        );
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt_text(&mut self, path: &Path) {
        self.ppt_story_index = 0;
        self.ppt_text_value = "FileMeow 标题".to_owned();
        self.apply_ppt_text();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_ppt(&mut self, path: &Path) {
        self.ppt_action(PptAction::New);
        self.ppt_action(PptAction::Duplicate);
        self.ppt_action(PptAction::Delete);
        self.ppt_action(PptAction::MoveUp);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_painter(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = 1;
        self.format_painter();
        self.edit_index = 3;
        self.format_painter();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_clear_list(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = 2;
        self.apply_list(ListKind::Bullet);
        self.clear_list();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_range(&mut self, path: &Path) {
        self.open_editor();
        let ordinal = self
            .paragraphs
            .get(1)
            .map(|(ordinal, _)| *ordinal)
            .unwrap_or(0);
        let first = patch_docx_format_range(
            &self.source,
            ordinal,
            0,
            6,
            FormatAction::ToggleBold,
        );
        if let Ok(bytes) = first {
            let second = patch_docx_format_range(
                &bytes,
                ordinal,
                0,
                6,
                FormatAction::Color("C00000"),
            );
            if let Ok(bytes) = second {
                self.install_docx(bytes, "测试选区格式");
            }
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_word_split_down(&mut self, path: &Path) {
        self.open_editor();
        self.table_index = 0;
        self.table_row = 0;
        self.table_col = 0;
        self.merge_table_down();
        self.split_table_down();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_word_merge_down(&mut self, path: &Path) {
        self.open_editor();
        self.table_index = 0;
        self.table_row = 0;
        self.table_col = 0;
        self.merge_table_down();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_word_merge(&mut self, path: &Path) {
        self.open_editor();
        self.table_index = 0;
        self.table_row = 0;
        self.table_col = 0;
        self.merge_table_right();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_table_delete(&mut self, path: &Path) {
        self.open_editor();
        self.table_index = 0;
        self.table_row = 1;
        self.table_col = 1;
        self.delete_table_row();
        self.delete_table_col();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_table(&mut self, path: &Path) {
        self.open_editor();
        self.table_index = 0;
        self.table_row = 1;
        self.table_col = 1;
        self.cell_text = "FileMeow 单元格".to_owned();
        self.write_table_cell();
        self.add_table_row();
        self.add_table_col();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_header_update(&mut self, path: &Path) {
        self.open_editor();
        self.header_text = "Updated Header".to_owned();
        self.insert_header();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_footer(&mut self, path: &Path) {
        self.open_editor();
        self.footer_text = "FileMeow 页脚测试".to_owned();
        self.insert_footer();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_header(&mut self, path: &Path) {
        self.open_editor();
        self.header_text = "FileMeow 页眉测试".to_owned();
        self.insert_header();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_header_section(&mut self, path: &Path) {
        self.open_editor();
        self.docx_section_index = 1;
        self.docx_header_type = "default".to_owned();
        self.header_text = "Section2 Header".to_owned();
        self.insert_header();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_header_first(&mut self, path: &Path) {
        self.open_editor();
        self.docx_header_type = "first".to_owned();
        self.header_text = "First Header".to_owned();
        self.insert_header();
        self.docx_footer_type = "first".to_owned();
        self.footer_text = "First Footer".to_owned();
        self.insert_footer();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_hf_flags_off(&mut self, path: &Path) {
        self.open_editor();
        self.set_docx_title_page();
        self.set_docx_odd_even();
        self.clear_docx_title_page();
        self.clear_docx_odd_even();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_hf_flags(&mut self, path: &Path) {
        self.open_editor();
        self.set_docx_title_page();
        self.set_docx_odd_even();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_section_page(&mut self, path: &Path) {
        self.open_editor();
        self.docx_section_index = 1;
        self.apply_page_action(PageAction::Landscape);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_section(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.insert_section_break();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_blank(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.insert_blank_page();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_comment_delete(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.comment_text = "待删除批注".to_owned();
        self.insert_comment();
        self.docx_comment_index = 0;
        self.delete_selected_comment();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_comment(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.comment_text = "FileMeow 批注测试".to_owned();
        self.insert_comment();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_page_number(&mut self, path: &Path) {
        self.open_editor();
        self.insert_page_number();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_list(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 2 { 2 } else { 0 };
        self.apply_list(ListKind::Bullet);
        self.edit_index = if self.paragraphs.len() > 5 { 5 } else { 0 };
        self.apply_list(ListKind::Number);
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_image(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.insert_image_from(Path::new("../public/icon.png"));
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_link(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.link_url = "https://example.com/filemeow".to_owned();
        self.link_text = "FileMeow 链接".to_owned();
        self.insert_hyperlink();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_insert(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.insert_symbol("©");
        self.insert_table();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_toc(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.insert_toc();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_formula4(&mut self, path: &Path) {
        self.open_editor();
        self.formula_text = "x^2 + y^2".to_owned();
        self.formula_numbered = true;
        self.insert_formula();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_formula3(&mut self, path: &Path) {
        self.open_editor();
        self.formula_text = "\\begin{matrix}a & b \\\\ c & d\\end{matrix}".to_owned();
        self.insert_formula();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_formula2(&mut self, path: &Path) {
        self.open_editor();
        self.formula_text = "\\frac{a+b}{2}".to_owned();
        self.insert_formula();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_formula(&mut self, path: &Path) {
        self.open_editor();
        self.edit_index = if self.paragraphs.len() > 1 { 1 } else { 0 };
        self.formula_text = "a² + b² = c²".to_owned();
        self.insert_formula();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_page(&mut self, path: &Path) {
        self.open_editor();
        self.apply_page_action(PageAction::A3);
        self.apply_page_action(PageAction::Landscape);
        self.apply_page_action(PageAction::Margin(360));
        self.insert_page_break();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_layout(&mut self, path: &Path) {
        self.open_grid();
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if let Ok(cell) = betteroffice_xlsx::CellRef::parse_a1("A2") {
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetFreezePane {
                    sheet,
                    pane: Some(betteroffice_xlsx::FreezePane::new(1, 0, cell)),
                }],
                "测试冻结",
            );
        }
        self.run_ops(
            vec![betteroffice_xlsx::Op::SetRowHeight {
                sheet,
                row: 0,
                height: Some(36.0),
            }],
            "测试行高",
        );
        self.run_ops(
            vec![betteroffice_xlsx::Op::SetColWidth {
                sheet,
                col: 0,
                width: Some(20.0),
            }],
            "测试列宽",
        );
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_merge(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 0;
        self.sel_col = 0;
        self.sel_end_row = 1;
        self.sel_end_col = 1;
        let a1 = self.selection_a1();
        if let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) {
            self.run_ops(
                vec![betteroffice_xlsx::Op::MergeCells {
                    sheet: betteroffice_xlsx::SheetId(self.page as u32),
                    range,
                }],
                "测试合并",
            );
        }
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    pub fn test_sheet(&mut self, path: &Path) {
        self.open_grid();
        self.sel_row = 2;
        self.run_ops(
            vec![betteroffice_xlsx::Op::InsertRows {
                sheet: betteroffice_xlsx::SheetId(self.page as u32),
                at: 2,
                count: 1,
            }],
            "测试插入行",
        );
        self.sheet_name_input = "FileMeowTest".to_owned();
        self.rename_current_sheet();
        let index = self.count;
        self.run_ops(
            vec![betteroffice_xlsx::Op::AddSheet {
                index,
                name: "Extra".to_owned(),
            }],
            "测试新建工作表",
        );
        self.page = self.count.saturating_sub(1);
        self.load_grid();
        if let Err(e) = self.save(path) {
            self.edit_status = Some(e);
        }
    }

    fn load_paragraphs(&mut self) {
        let Doc::Docx(doc) = &self.doc else {
            return;
        };
        self.paragraphs = doc
            .paragraphs()
            .into_iter()
            .enumerate()
            .map(|(index, p)| {
                (
                    p.source_ordinal.unwrap_or(index as u32),
                    betteroffice_docx::get_paragraph_text(p),
                )
            })
            .collect();
        if self.edit_index >= self.paragraphs.len() {
            self.edit_index = 0;
        }
        self.edit_text = self
            .paragraphs
            .get(self.edit_index)
            .map(|(_, text)| text.clone())
            .unwrap_or_default();
        self.table_dims = doc
            .tables()
            .iter()
            .map(|table| {
                (
                    table.rows.len(),
                    table
                        .rows
                        .first()
                        .map(|row| row.cells.len())
                        .unwrap_or(0),
                )
            })
            .collect();
        self.refresh_docx_style();
        self.load_docx_comments();
        self.load_docx_header_footer();
        self.load_docx_images();
        self.load_docx_sections();
        self.load_docx_bookmarks();
    }

    fn apply_paragraph_edit(&mut self) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        let text = self.edit_text.clone();
        let index = self.edit_index;
        if matches!(self.doc, Doc::Docx(_)) {
            self.undo.push(self.source.clone());
            self.redo.clear();
        }
        let plain = match &mut self.doc {
            Doc::Docx(doc) => Some(doc.replace_paragraph_text_at(index, &text)),
            _ => None,
        };
        match plain {
            Some(Ok(_)) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some("已应用，记得保存".to_owned());
                if let Some(entry) = self.paragraphs.get_mut(self.edit_index) {
                    entry.1 = text;
                }
            }
            Some(Err(_)) => self.apply_xml_fallback(ordinal, &text),
            None => self.edit_status = Some("该格式不支持文字编辑".to_owned()),
        }
    }

    fn apply_xml_fallback(&mut self, ordinal: u32, text: &str) {
        match patch_docx_text(&self.source, ordinal, text) {
            Ok(bytes) => {
                match betteroffice_docx::Document::open(&bytes) {
                Ok(doc) => {
                    self.source = bytes;
                    self.doc = Doc::Docx(doc);
                    self.dirty = true;
                    self.texture = None;
                    self.pending = None;
                    self.edit_status = Some("已应用（保留段落首个格式）".to_owned());
                    self.load_paragraphs();
                }
                Err(e) => self.edit_status = Some(format!("重新解析失败：{e}")),
                }
            }
            Err(e) => self.edit_status = Some(format!("应用失败：{e}")),
        }
    }

    fn undo_edit(&mut self) {
        let Some(prev) = self.undo.pop() else {
            self.edit_status = Some("没有可撤销的修改".to_owned());
            return;
        };
        match betteroffice_docx::Document::open(&prev) {
            Ok(doc) => {
                self.redo.push(self.source.clone());
                self.source = prev;
                self.doc = Doc::Docx(doc);
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some("已撤销".to_owned());
                self.load_paragraphs();
            }
            Err(e) => self.edit_status = Some(format!("撤销失败：{e}")),
        }
    }

    fn redo_edit(&mut self) {
        let Some(next) = self.redo.pop() else {
            self.edit_status = Some("没有可重做的修改".to_owned());
            return;
        };
        match betteroffice_docx::Document::open(&next) {
            Ok(doc) => {
                self.undo.push(self.source.clone());
                self.source = next;
                self.doc = Doc::Docx(doc);
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some("已重做".to_owned());
                self.load_paragraphs();
            }
            Err(e) => self.edit_status = Some(format!("重做失败：{e}")),
        }
    }

    fn apply_format(&mut self, action: FormatAction) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        let character_action = matches!(
            action,
            FormatAction::ToggleBold
                | FormatAction::ToggleItalic
                | FormatAction::ToggleUnderline
                | FormatAction::ToggleStrike
                | FormatAction::Size(_)
                | FormatAction::Color(_)
                | FormatAction::Highlight(_)
                | FormatAction::Font(_)
                | FormatAction::Clear
        );
        let selection = self
            .selection
            .filter(|(start, end)| character_action && end > start);
        let patched = if let Some((start, end)) = selection {
            patch_docx_format_range(&self.source, ordinal, start, end, action)
        } else {
            patch_docx_format(&self.source, ordinal, action)
        };
        match patched {
            Ok(bytes) => match betteroffice_docx::Document::open(&bytes) {
                Ok(doc) => {
                    self.source = bytes;
                    self.doc = Doc::Docx(doc);
                    self.dirty = true;
                    self.texture = None;
                    self.pending = None;
                    self.edit_status = Some("已应用格式，记得保存".to_owned());
                    self.load_paragraphs();
                }
                Err(e) => self.edit_status = Some(format!("重新解析失败：{e}")),
            },
            Err(e) => self.edit_status = Some(format!("格式应用失败：{e}")),
        }
    }

    fn grid_ui(&mut self, ui: &mut egui::Ui, p: &Palette, path: &Path) {
        let mut commit = false;
        ui.horizontal(|ui| {
            ui.add_space(8.0);
            ui.label(
                egui::RichText::new(self.selection_a1())
                    .monospace()
                    .size(11.0)
                    .color(p.muted),
            );
            let resp = ui.add(
                egui::TextEdit::singleline(&mut self.edit_text)
                    .desired_width((ui.available_width() - 190.0).max(120.0))
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            if resp.lost_focus() && ui.input(|i| i.key_pressed(egui::Key::Enter)) {
                commit = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("应用").size(11.0).color(p.txt),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                commit = true;
            }
            let save = egui::Button::new(
                egui::RichText::new("保存").size(11.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(save).clicked() {
                if let Err(e) = self.save(path) {
                    self.edit_status = Some(e);
                }
            }
        });
        if commit {
            self.commit_cell();
        }
        if let Some(status) = &self.edit_status {
            ui.horizontal(|ui| {
                ui.add_space(10.0);
                ui.label(egui::RichText::new(status).size(10.5).color(p.muted));
            });
        }
        let mut action: Option<CellFormatAction> = None;
        ui.horizontal_wrapped(|ui| {
            for (label, act) in [
                ("B", CellFormatAction::ToggleBold),
                ("I", CellFormatAction::ToggleItalic),
                ("S", CellFormatAction::ToggleStrike),
            ] {
                let b = egui::Button::new(
                    egui::RichText::new(label).strong().size(11.0).color(p.txt),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    action = Some(act);
                }
            }
            egui::ComboBox::from_id_salt("cell-font-size")
                .selected_text("字号")
                .show_ui(ui, |ui| {
                    for size in [10.0_f64, 11.0, 12.0, 14.0, 18.0, 24.0] {
                        if ui.selectable_label(false, format!("{size}")).clicked() {
                            action = Some(CellFormatAction::FontSize(size));
                        }
                    }
                });
            egui::ComboBox::from_id_salt("cell-text-color")
                .selected_text("字色")
                .show_ui(ui, |ui| {
                    for (name, hex) in [
                        ("黑", "000000"),
                        ("红", "C00000"),
                        ("蓝", "0066CC"),
                        ("白", "FFFFFF"),
                    ] {
                        if ui.selectable_label(false, name).clicked() {
                            action = Some(CellFormatAction::TextColor(hex));
                        }
                    }
                });
            egui::ComboBox::from_id_salt("cell-fill-color")
                .selected_text("填充")
                .show_ui(ui, |ui| {
                    for (name, hex) in [
                        ("白", "FFFFFF"),
                        ("黄", "FFF2CC"),
                        ("绿", "E2EFDA"),
                        ("蓝", "DDEBF7"),
                        ("灰", "EDEDED"),
                    ] {
                        if ui.selectable_label(false, name).clicked() {
                            action = Some(CellFormatAction::FillColor(hex));
                        }
                    }
                });
            for (label, align) in [
                ("左", betteroffice_xlsx::HorizontalAlignment::Left),
                ("中", betteroffice_xlsx::HorizontalAlignment::Center),
                ("右", betteroffice_xlsx::HorizontalAlignment::Right),
            ] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    action = Some(CellFormatAction::Align(align));
                }
            }
            ui.label(egui::RichText::new("垂直").size(10.0).color(p.muted));
            for (label, value) in [("上", "top"), ("中", "middle"), ("下", "bottom")] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    self.apply_vertical_alignment(value);
                }
            }
            for (label, on) in [("换行", true), ("不换行", false)] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    action = Some(CellFormatAction::Wrap(on));
                }
            }
            egui::ComboBox::from_id_salt("cell-number-format")
                .selected_text("数字格式")
                .show_ui(ui, |ui| {
                    for (name, format) in [
                        ("常规", betteroffice_xlsx::NumberFormatMutation::Automatic),
                        ("数字", betteroffice_xlsx::NumberFormatMutation::Number),
                        ("百分比", betteroffice_xlsx::NumberFormatMutation::Percent),
                        ("货币", betteroffice_xlsx::NumberFormatMutation::Currency),
                        ("日期", betteroffice_xlsx::NumberFormatMutation::Date),
                    ] {
                        if ui.selectable_label(false, name).clicked() {
                            action = Some(CellFormatAction::NumberFormat(format));
                        }
                    }
                });
            let b = egui::Button::new(
                egui::RichText::new("清除格式").size(10.5).color(p.txt2),
            )
            .fill(p.bg);
            if ui.add(b).clicked() {
                action = Some(CellFormatAction::Clear);
            }
            let b = egui::Button::new(
                egui::RichText::new("复制格式").size(10.5).color(p.txt2),
            )
            .fill(p.bg);
            if ui.add(b).clicked() {
                self.copy_cell_format();
            }
            let b = egui::Button::new(
                egui::RichText::new("应用格式").size(10.5).color(p.txt2),
            )
            .fill(p.bg);
            if ui.add(b).clicked() {
                self.apply_copied_cell_format();
            }
            for (label, preset) in [("全框", "all"), ("外框", "outer"), ("无框", "none")] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.bg);
                if ui.add(b).clicked() {
                    self.apply_border_preset(preset);
                }
            }
        });
        if let Some(action) = action {
            self.apply_cell_format(action);
        }
        let mut insert_row = false;
        let mut delete_row = false;
        let mut insert_col = false;
        let mut delete_col = false;
        let mut add_sheet = false;
        let mut remove_sheet = false;
        let mut rename_sheet = false;
        let mut move_sheet_left = false;
        let mut move_sheet_right = false;
        let mut merge_cells = false;
        let mut unmerge_cells = false;
        let mut freeze_row = false;
        let mut freeze_col = false;
        let mut unfreeze = false;
        let mut row_tall = false;
        let mut row_default = false;
        let mut col_wide = false;
        let mut col_default = false;
        let mut auto_filter = false;
        let mut copy_cells = false;
        let mut paste_cells = false;
        let mut sort_asc = false;
        let mut sort_desc = false;
        let mut highlight_positive = false;
        let mut dedup = false;
        let mut fill_down = false;
        let mut fill_right = false;
        let mut auto_sum = false;
        let mut insert_chart: Option<&'static str> = None;
        let mut insert_picture = false;
        let mut insert_audio = false;
        let mut insert_video = false;
        let mut insert_shape = false;
        let mut find_next = false;
        let mut replace_all = false;
        let mut filter_column = false;
        let mut clear_filter = false;
        let mut hide_row = false;
        let mut show_row = false;
        let mut hide_col = false;
        let mut show_col = false;
        let mut filter_options: Vec<String> = Vec::new();
        for row in 1..self.grid.len() {
            if let Some(value) = self
                .grid
                .get(row)
                .and_then(|cells| cells.get(self.sel_col))
            {
                let value = value.trim().to_owned();
                if !value.is_empty() && !filter_options.contains(&value) {
                    filter_options.push(value);
                }
            }
            if filter_options.len() >= 50 {
                break;
            }
        }
        ui.horizontal_wrapped(|ui| {
            for (label, undo) in [("撤销", true), ("重做", false)] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    if undo {
                        self.undo_xlsx();
                    } else {
                        self.redo_xlsx();
                    }
                }
            }
            let label = if self.xlsx_advanced {
                "收起表格工具"
            } else {
                "更多表格"
            };
            let b = egui::Button::new(
                egui::RichText::new(label).size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.xlsx_advanced = !self.xlsx_advanced;
            }
        });
        if self.xlsx_advanced {
        ui.horizontal_wrapped(|ui| {
            for (label, kind) in [
                ("插入行", 0),
                ("删除行", 1),
                ("插入列", 2),
                ("删除列", 3),
                ("新建 Sheet", 4),
                ("删除 Sheet", 5),
                ("合并单元格", 6),
                ("取消合并", 7),
                ("复制", 8),
                ("粘贴", 9),
                ("升序", 10),
                ("降序", 11),
                ("标红>0", 12),
                ("隐藏行", 13),
                ("显示行", 14),
                ("隐藏列", 15),
                ("显示列", 16),
                ("删除重复", 17),
                ("向下填充", 18),
                ("向右填充", 19),
                ("自动求和", 20),
                ("插入柱状图", 21),
                ("插入折线图", 22),
                ("插入饼图", 23),
                ("插入条形图", 24),
                ("插入散点图", 25),
                ("插入图片", 26),
                ("插入音频", 27),
                ("插入视频", 28),
                ("插入矩形", 29),
            ] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    match kind {
                        0 => insert_row = true,
                        1 => delete_row = true,
                        2 => insert_col = true,
                        3 => delete_col = true,
                        4 => add_sheet = true,
                        5 => remove_sheet = true,
                        6 => merge_cells = true,
                        7 => unmerge_cells = true,
                        8 => copy_cells = true,
                        9 => paste_cells = true,
                        10 => sort_asc = true,
                        11 => sort_desc = true,
                        12 => highlight_positive = true,
                        13 => hide_row = true,
                        14 => show_row = true,
                        15 => hide_col = true,
                        16 => show_col = true,
                        17 => dedup = true,
                        18 => fill_down = true,
                        19 => fill_right = true,
                        20 => auto_sum = true,
                        21 => insert_chart = Some("bar"),
                        22 => insert_chart = Some("line"),
                        23 => insert_chart = Some("pie"),
                        24 => insert_chart = Some("hbar"),
                        25 => insert_chart = Some("scatter"),
                        26 => insert_picture = true,
                        27 => insert_audio = true,
                        28 => insert_video = true,
                        _ => insert_shape = true,
                    }
                }
            }
            let resp = ui.add(
                egui::TextEdit::singleline(&mut self.sheet_name_input)
                    .desired_width(120.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            if resp.lost_focus() && ui.input(|i| i.key_pressed(egui::Key::Enter)) {
                rename_sheet = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("重命名").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                rename_sheet = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("左移").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                move_sheet_left = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("右移").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                move_sheet_right = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("复制表").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.copy_current_sheet();
            }
            ui.label(egui::RichText::new("标签").size(10.0).color(p.muted));
            for (hex, color) in [
                ("C00000", egui::Color32::from_rgb(0xC0, 0x00, 0x00)),
                ("FFD700", egui::Color32::from_rgb(0xFF, 0xD7, 0x00)),
                ("00A650", egui::Color32::from_rgb(0x00, 0xA6, 0x50)),
                ("0066CC", egui::Color32::from_rgb(0x00, 0x66, 0xCC)),
            ] {
                if color_swatch(ui, color, false) {
                    self.set_sheet_tab_color(Some(hex));
                }
            }
            let b = egui::Button::new(
                egui::RichText::new("无颜色").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.set_sheet_tab_color(None);
            }
            let b = egui::Button::new(
                egui::RichText::new("隐藏表").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.set_sheet_hidden(true);
            }
            let b = egui::Button::new(
                egui::RichText::new("显示表").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.set_sheet_hidden(false);
            }
            ui.label(egui::RichText::new("验证").size(10.0).color(p.muted));
            ui.add(
                egui::TextEdit::singleline(&mut self.xlsx_validation)
                    .hint_text("低,中,高")
                    .desired_width(150.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            let b = egui::Button::new(
                egui::RichText::new("下拉验证").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.apply_data_validation();
            }
            let b = egui::Button::new(
                egui::RichText::new("自动筛选").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.apply_auto_filter();
            }
            ui.label(egui::RichText::new("条件").size(10.0).color(p.muted));
            ui.add(
                egui::TextEdit::singleline(&mut self.xlsx_cond_text)
                    .hint_text("包含文本")
                    .desired_width(110.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            let b = egui::Button::new(
                egui::RichText::new("文本标红").size(10.0).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                self.apply_text_highlight();
            }
            for (label, kind) in [
                ("冻结首行", 0),
                ("冻结首列", 1),
                ("取消冻结", 2),
                ("行高 36", 3),
                ("默认行高", 4),
                ("列宽 20", 5),
                ("默认列宽", 6),
                ("筛选", 7),
            ] {
                let b = egui::Button::new(
                    egui::RichText::new(label).size(10.5).color(p.txt2),
                )
                .fill(p.panel);
                if ui.add(b).clicked() {
                    match kind {
                        0 => freeze_row = true,
                        1 => freeze_col = true,
                        2 => unfreeze = true,
                        3 => row_tall = true,
                        4 => row_default = true,
                        5 => col_wide = true,
                        6 => col_default = true,
                        _ => auto_filter = true,
                    }
                }
            }
        });
        ui.horizontal_wrapped(|ui| {
            ui.add(
                egui::TextEdit::singleline(&mut self.find_text)
                    .hint_text("查找内容")
                    .desired_width(140.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            let b = egui::Button::new(
                egui::RichText::new("查找下一个").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                find_next = true;
            }
            ui.add(
                egui::TextEdit::singleline(&mut self.replace_text)
                    .hint_text("替换为")
                    .desired_width(140.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            let b = egui::Button::new(
                egui::RichText::new("全部替换").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                replace_all = true;
            }
            ui.add(
                egui::TextEdit::singleline(&mut self.filter_text)
                    .hint_text("筛选当前列")
                    .desired_width(120.0)
                    .background_color(p.bg_deep)
                    .text_color(p.txt),
            );
            if !filter_options.is_empty() {
                egui::ComboBox::from_id_salt("xlsx-filter-value")
                    .selected_text(if self.filter_text.trim().is_empty() {
                        "选择值".to_owned()
                    } else {
                        self.filter_text.clone()
                    })
                    .width(110.0)
                    .show_ui(ui, |ui| {
                        for value in &filter_options {
                            ui.selectable_value(
                                &mut self.filter_text,
                                value.clone(),
                                value,
                            );
                        }
                    });
            }
            let b = egui::Button::new(
                egui::RichText::new("筛选列").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                filter_column = true;
            }
            let b = egui::Button::new(
                egui::RichText::new("清除筛选").size(10.5).color(p.txt2),
            )
            .fill(p.panel);
            if ui.add(b).clicked() {
                clear_filter = true;
            }
        });
        }
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if insert_row {
            self.run_ops(
                vec![betteroffice_xlsx::Op::InsertRows {
                    sheet,
                    at: self.sel_row as u32,
                    count: 1,
                }],
                "已插入行，记得保存",
            );
        }
        if delete_row {
            self.run_ops(
                vec![betteroffice_xlsx::Op::DeleteRows {
                    sheet,
                    at: self.sel_row as u32,
                    count: 1,
                }],
                "已删除行，记得保存",
            );
        }
        if insert_col {
            self.run_ops(
                vec![betteroffice_xlsx::Op::InsertCols {
                    sheet,
                    at: self.sel_col as u32,
                    count: 1,
                }],
                "已插入列，记得保存",
            );
        }
        if delete_col {
            self.run_ops(
                vec![betteroffice_xlsx::Op::DeleteCols {
                    sheet,
                    at: self.sel_col as u32,
                    count: 1,
                }],
                "已删除列，记得保存",
            );
        }
        if add_sheet {
            let index = self.count;
            let name = format!("Sheet{}", index + 1);
            self.run_ops(
                vec![betteroffice_xlsx::Op::AddSheet { index, name }],
                "已新建工作表，记得保存",
            );
            self.page = self.count.saturating_sub(1);
            self.load_grid();
        }
        if remove_sheet && self.count > 1 {
            self.run_ops(
                vec![betteroffice_xlsx::Op::RemoveSheet {
                    index: self.page,
                }],
                "已删除工作表，记得保存",
            );
        }
        if rename_sheet {
            self.rename_current_sheet();
        }
        if move_sheet_left {
            self.move_current_sheet(-1);
        }
        if move_sheet_right {
            self.move_current_sheet(1);
        }
        if merge_cells || unmerge_cells {
            let a1 = self.selection_a1();
            let (r0, r1, c0, c1) = self.selection_bounds();
            if merge_cells && r0 == r1 && c0 == c1 {
                self.edit_status = Some("合并单元格需要先选择一个区域（Shift+点击）".to_owned());
            } else if let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) {
                let op = if merge_cells {
                    betteroffice_xlsx::Op::MergeCells { sheet, range }
                } else {
                    betteroffice_xlsx::Op::UnmergeCells { sheet, range }
                };
                self.run_ops(
                    vec![op],
                    if merge_cells {
                        "已合并单元格，记得保存"
                    } else {
                        "已取消合并，记得保存"
                    },
                );
            }
        }
        if freeze_row || freeze_col || unfreeze {
            let pane = if unfreeze {
                None
            } else if freeze_row {
                betteroffice_xlsx::CellRef::parse_a1("A2")
                    .ok()
                    .map(|cell| betteroffice_xlsx::FreezePane::new(1, 0, cell))
            } else {
                betteroffice_xlsx::CellRef::parse_a1("B1")
                    .ok()
                    .map(|cell| betteroffice_xlsx::FreezePane::new(0, 1, cell))
            };
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetFreezePane { sheet, pane }],
                "已更新冻结窗格，记得保存",
            );
        }
        if row_tall || row_default {
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetRowHeight {
                    sheet,
                    row: self.sel_row as u32,
                    height: if row_tall { Some(36.0) } else { None },
                }],
                "已调整行高，记得保存",
            );
        }
        if col_wide || col_default {
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetColWidth {
                    sheet,
                    col: self.sel_col as u32,
                    width: if col_wide { Some(20.0) } else { None },
                }],
                "已调整列宽，记得保存",
            );
        }
        if auto_filter {
            let a1 = self.selection_a1();
            if let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) {
                self.run_ops(
                    vec![betteroffice_xlsx::Op::SetAutoFilter {
                        sheet,
                        range: Some(range),
                    }],
                    "已设置筛选，记得保存",
                );
            }
        }
        if copy_cells {
            self.copy_selection();
        }
        if paste_cells {
            self.paste_selection();
        }
        if sort_asc {
            self.sort_selection(true);
        }
        if sort_desc {
            self.sort_selection(false);
        }
        if highlight_positive {
            self.apply_positive_highlight();
        }
        if find_next {
            self.find_next_cell();
        }
        if replace_all {
            self.replace_all_cells();
        }
        if filter_column {
            self.filter_column();
        }
        if clear_filter {
            self.clear_filter();
        }
        if dedup {
            self.delete_duplicate_rows();
        }
        if fill_down {
            self.fill_selection(true);
        }
        if fill_right {
            self.fill_selection(false);
        }
        if auto_sum {
            self.auto_sum_selection();
        }
        if let Some(kind) = insert_chart {
            self.insert_excel_chart_kind(kind);
        }
        if insert_picture {
            self.insert_excel_picture();
        }
        if insert_audio {
            self.add_ppt_audio();
        }
        if insert_video {
            self.add_ppt_video();
        }
        if insert_shape {
            self.insert_excel_shape();
        }
        if hide_row || show_row {
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetRowVisibility {
                    sheet,
                    row: self.sel_row as u32,
                    hidden: hide_row,
                }],
                if hide_row {
                    "已隐藏行，记得保存"
                } else {
                    "已显示行，记得保存"
                },
            );
        }
        if hide_col || show_col {
            self.run_ops(
                vec![betteroffice_xlsx::Op::SetColVisibility {
                    sheet,
                    col: self.sel_col as u32,
                    hidden: hide_col,
                }],
                if hide_col {
                    "已隐藏列，记得保存"
                } else {
                    "已显示列，记得保存"
                },
            );
        }
        if !ui.ctx().wants_keyboard_input() {
            let copy = ui.input(|input| {
                input.modifiers.command && input.key_pressed(egui::Key::C)
            });
            let paste = ui.input(|input| {
                input.modifiers.command && input.key_pressed(egui::Key::V)
            });
            if copy {
                self.copy_selection();
                let tsv = self.selection_tsv();
                ui.ctx().copy_text(tsv);
            }
            if paste {
                let pasted = ui.input(|input| {
                    input.events.iter().rev().find_map(|event| {
                        if let egui::Event::Paste(text) = event {
                            Some(text.clone())
                        } else {
                            None
                        }
                    })
                });
                if let Some(text) = pasted {
                    self.paste_text(&text);
                } else {
                    self.paste_selection();
                }
            }
        }
        let cols = self.grid.iter().map(|r| r.len()).max().unwrap_or(0).max(1);
        let rows = self.grid.len().max(1);
        let (r0, r1, c0, c1) = self.selection_bounds();
        let cw = 96.0;
        let rh = 24.0;
        let head_w = 44.0;
        let head_h = 24.0;
        egui::ScrollArea::both()
            .id_salt(("office-grid", self.page))
            .auto_shrink([false, false])
            .show(ui, |ui| {
                let total = egui::vec2(head_w + cols as f32 * cw, head_h + rows as f32 * rh);
                let (rect, resp) = ui.allocate_exact_size(total, egui::Sense::click());
                let painter = ui.painter();
                let origin = rect.min;
                painter.rect_filled(rect, egui::CornerRadius::ZERO, p.bg);
                painter.rect_filled(
                    egui::Rect::from_min_size(origin, egui::vec2(head_w, head_h)),
                    egui::CornerRadius::ZERO,
                    p.panel2,
                );
                for c in 0..cols {
                    let x = origin.x + head_w + c as f32 * cw;
                    painter.rect_filled(
                        egui::Rect::from_min_size(
                            egui::pos2(x, origin.y),
                            egui::vec2(cw, head_h),
                        ),
                        egui::CornerRadius::ZERO,
                        p.panel2,
                    );
                    painter.text(
                        egui::pos2(x + cw / 2.0, origin.y + head_h / 2.0),
                        egui::Align2::CENTER_CENTER,
                        column_letters(c),
                        egui::FontId::proportional(10.5),
                        p.muted,
                    );
                }
                for r in 0..rows {
                    let y = origin.y + head_h + r as f32 * rh;
                    painter.rect_filled(
                        egui::Rect::from_min_size(
                            egui::pos2(origin.x, y),
                            egui::vec2(head_w, rh),
                        ),
                        egui::CornerRadius::ZERO,
                        p.panel2,
                    );
                    painter.text(
                        egui::pos2(origin.x + head_w / 2.0, y + rh / 2.0),
                        egui::Align2::CENTER_CENTER,
                        format!("{}", r + 1),
                        egui::FontId::proportional(10.0),
                        p.muted,
                    );
                    for c in 0..cols {
                        let x = origin.x + head_w + c as f32 * cw;
                        let cell = egui::Rect::from_min_size(
                            egui::pos2(x, y),
                            egui::vec2(cw, rh),
                        );
                        let selected = r >= r0 && r <= r1 && c >= c0 && c <= c1;
                        let fill = if selected { p.sel } else { p.panel };
                        painter.rect_filled(cell, egui::CornerRadius::ZERO, fill);
                        painter.rect_stroke(
                            cell,
                            egui::CornerRadius::ZERO,
                            egui::Stroke::new(0.5, p.line_soft),
                            egui::StrokeKind::Inside,
                        );
                        let value = self
                            .grid
                            .get(r)
                            .and_then(|row| row.get(c))
                            .map(|s| s.as_str())
                            .unwrap_or("");
                        let clipped = painter.with_clip_rect(cell.shrink(3.0));
                        clipped.text(
                            egui::pos2(x + 4.0, y + rh / 2.0),
                            egui::Align2::LEFT_CENTER,
                            value,
                            egui::FontId::proportional(11.0),
                            if selected { p.txt } else { p.txt2 },
                        );
                    }
                }
                let range_rect = egui::Rect::from_min_max(
                    egui::pos2(
                        origin.x + head_w + c0 as f32 * cw,
                        origin.y + head_h + r0 as f32 * rh,
                    ),
                    egui::pos2(
                        origin.x + head_w + (c1 + 1) as f32 * cw,
                        origin.y + head_h + (r1 + 1) as f32 * rh,
                    ),
                );
                painter.rect_stroke(
                    range_rect,
                    egui::CornerRadius::ZERO,
                    egui::Stroke::new(1.5, p.accent),
                    egui::StrokeKind::Inside,
                );
                let handle = egui::Rect::from_center_size(
                    range_rect.right_bottom(),
                    egui::vec2(8.0, 8.0),
                );
                painter.rect_filled(handle, egui::CornerRadius::same(1), p.accent);
                let handle_response = ui.interact(
                    handle,
                    egui::Id::new(("fill-handle", self.page)),
                    egui::Sense::drag(),
                );
                if handle_response.drag_started() {
                    self.fill_source = Some((r1, c1));
                    self.sel_row = r0;
                    self.sel_col = c0;
                    self.sel_end_row = r1;
                    self.sel_end_col = c1;
                }
                if handle_response.dragged() {
                    if let (Some((source_row, source_col)), Some(position)) =
                        (self.fill_source, handle_response.interact_pointer_pos())
                    {
                        let relative = position - origin;
                        if relative.x >= head_w && relative.y >= head_h {
                            let column =
                                ((relative.x - head_w) / cw).floor() as usize;
                            let row = ((relative.y - head_h) / rh).floor() as usize;
                            if column + 1 >= cols {
                                self.extend_grid_cols(10);
                            }
                            if row + 1 >= rows {
                                self.extend_grid_rows(10);
                            }
                            self.sel_end_row = row.max(source_row);
                            self.sel_end_col = column.max(source_col);
                        }
                    }
                }
                if handle_response.drag_stopped() {
                    if let Some((source_row, source_col)) = self.fill_source.take() {
                        if self.sel_end_row > source_row {
                            self.fill_selection(true);
                        } else if self.sel_end_col > source_col {
                            self.fill_selection(false);
                        }
                    }
                }
                if resp.clicked() {
                    if let Some(pos) = resp.interact_pointer_pos() {
                        let rel = pos - origin;
                        if rel.x >= head_w && rel.y >= head_h {
                            let c = ((rel.x - head_w) / cw) as usize;
                            let r = ((rel.y - head_h) / rh) as usize;
                            if c < cols && r < rows {
                                if c + 1 >= cols {
                                    self.extend_grid_cols(10);
                                }
                                if r + 1 >= rows {
                                    self.extend_grid_rows(10);
                                }
                                let shift = ui.input(|i| i.modifiers.shift);
                                if shift {
                                    self.sel_end_row = r;
                                    self.sel_end_col = c;
                                } else {
                                    self.sel_row = r;
                                    self.sel_col = c;
                                    self.sel_end_row = r;
                                    self.sel_end_col = c;
                                    self.edit_text = self
                                        .grid
                                        .get(r)
                                        .and_then(|row| row.get(c))
                                        .cloned()
                                        .unwrap_or_default();
                                }
                            }
                        }
                    }
                }
            });
    }

    fn extend_grid_cols(&mut self, extra: usize) {
        let cols = self.grid.iter().map(|row| row.len()).max().unwrap_or(0);
        for row in &mut self.grid {
            row.resize(cols + extra, String::new());
        }
    }

    fn extend_grid_rows(&mut self, extra: usize) {
        let cols = self.grid.iter().map(|row| row.len()).max().unwrap_or(0);
        for _ in 0..extra {
            self.grid.push(vec![String::new(); cols]);
        }
    }

    fn apply_vertical_alignment(&mut self, value: &str) {
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let alignment = match value {
            "top" => betteroffice_xlsx::VerticalAlignment::Top,
            "bottom" => betteroffice_xlsx::VerticalAlignment::Bottom,
            _ => betteroffice_xlsx::VerticalAlignment::Middle,
        };
        let patch = betteroffice_xlsx::StylePatch {
            vertical_alignment: Some(alignment),
            ..Default::default()
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        self.run_ops(
            vec![betteroffice_xlsx::Op::PatchRangeStyle {
                sheet,
                range,
                patch,
            }],
            "垂直对齐已更新，记得保存",
        );
    }

    fn apply_border_preset(&mut self, preset: &str) {
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let preset = match preset {
            "outer" => betteroffice_xlsx::BorderPreset::Outer,
            "none" => betteroffice_xlsx::BorderPreset::None,
            _ => betteroffice_xlsx::BorderPreset::All,
        };
        let patch = betteroffice_xlsx::StylePatch {
            border: Some(betteroffice_xlsx::BorderPatch {
                preset: Some(preset),
                style: Some(betteroffice_xlsx::BorderLineStyle::Solid),
                color: Some("000000".to_owned()),
            }),
            ..Default::default()
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        self.run_ops(
            vec![betteroffice_xlsx::Op::PatchRangeStyle {
                sheet,
                range,
                patch,
            }],
            "边框已更新，记得保存",
        );
    }

    fn copy_cell_format(&mut self) {
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        let Doc::Xlsx(book) = &self.doc else {
            return;
        };
        match book.capture_format(sheet, range) {
            Ok(format) => {
                self.xlsx_paint = Some(format);
                self.edit_status = Some("已复制格式，选择目标区域后点应用格式".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("复制格式失败：{e}")),
        }
    }

    fn apply_copied_cell_format(&mut self) {
        let Some(format) = self.xlsx_paint.clone() else {
            self.edit_status = Some("请先复制格式".to_owned());
            return;
        };
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let sheet = betteroffice_xlsx::SheetId(self.page as u32);
        if let Doc::Xlsx(book) = &mut self.doc {
            match book.apply_format(
                sheet,
                range,
                format,
                betteroffice_xlsx::CalculationOptions::default(),
            ) {
                Ok(_) => {
                    self.dirty = true;
                    self.texture = None;
                    self.pending = None;
                    self.load_grid();
                    self.edit_status = Some("已应用格式，记得保存".to_owned());
                }
                Err(e) => self.edit_status = Some(format!("应用格式失败：{e}")),
            }
        }
    }

    fn apply_cell_format(&mut self, action: CellFormatAction) {
        self.save_xlsx_snapshot();
        let a1 = self.selection_a1();
        let Ok(range) = betteroffice_xlsx::CellRange::parse_a1(&a1) else {
            self.edit_status = Some(format!("无效单元格：{a1}"));
            return;
        };
        let current = if let Doc::Xlsx(book) = &self.doc {
            book.selection_formatting(
                betteroffice_xlsx::SheetId(self.page as u32),
                range,
            )
            .ok()
        } else {
            None
        };
        let mut patch = betteroffice_xlsx::StylePatch::default();
        let mut number = None;
        match action {
            CellFormatAction::ToggleBold => {
                patch.bold = Some(!current.as_ref().and_then(|c| c.bold).unwrap_or(false));
            }
            CellFormatAction::ToggleItalic => {
                patch.italic = Some(!current.as_ref().and_then(|c| c.italic).unwrap_or(false));
            }
            CellFormatAction::ToggleStrike => {
                patch.strikethrough =
                    Some(!current.as_ref().and_then(|c| c.strikethrough).unwrap_or(false));
            }
            CellFormatAction::FontSize(size) => patch.font_size = Some(size),
            CellFormatAction::TextColor(hex) => patch.text_color = Some(hex.to_owned()),
            CellFormatAction::FillColor(hex) => patch.fill_color = Some(hex.to_owned()),
            CellFormatAction::Align(align) => patch.horizontal_alignment = Some(align),
            CellFormatAction::Wrap(on) => {
                patch.text_wrapping = Some(if on {
                    betteroffice_xlsx::TextWrapping::Wrap
                } else {
                    betteroffice_xlsx::TextWrapping::Overflow
                });
            }
            CellFormatAction::NumberFormat(format) => number = Some(format),
            CellFormatAction::Clear => {
                patch.clear = vec![
                    betteroffice_xlsx::StyleProperty::Bold,
                    betteroffice_xlsx::StyleProperty::Italic,
                    betteroffice_xlsx::StyleProperty::Strikethrough,
                    betteroffice_xlsx::StyleProperty::FontFamily,
                    betteroffice_xlsx::StyleProperty::FontSize,
                    betteroffice_xlsx::StyleProperty::TextColor,
                    betteroffice_xlsx::StyleProperty::FillColor,
                    betteroffice_xlsx::StyleProperty::Borders,
                    betteroffice_xlsx::StyleProperty::HorizontalAlignment,
                    betteroffice_xlsx::StyleProperty::VerticalAlignment,
                    betteroffice_xlsx::StyleProperty::TextWrapping,
                ];
            }
        }
        let result = if let Doc::Xlsx(book) = &mut self.doc {
            let sheet = betteroffice_xlsx::SheetId(self.page as u32);
            let options = betteroffice_xlsx::CalculationOptions::default();
            if let Some(format) = number {
                book.set_range_number_format(sheet, range, format, options)
                    .map(|_| ())
                    .map_err(|e| e.to_string())
            } else {
                book.patch_range_style(sheet, range, patch, options)
                    .map(|_| ())
                    .map_err(|e| e.to_string())
            }
        } else {
            Err("当前不是 Excel 文档".to_owned())
        };
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some(format!("{a1} 格式已更新，记得保存"));
                self.load_grid();
            }
            Err(e) => self.edit_status = Some(format!("格式失败：{e}")),
        }
    }

    fn install_docx(&mut self, bytes: Vec<u8>, status: &str) {
        match betteroffice_docx::Document::open(&bytes) {
            Ok(doc) => {
                self.source = bytes;
                self.doc = Doc::Docx(doc);
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.edit_status = Some(status.to_owned());
                self.load_paragraphs();
            }
            Err(e) => self.edit_status = Some(format!("重新解析失败：{e}")),
        }
    }

    fn set_docx_title_page(&mut self) {
        let result = patch_docx_section_flag(
            &self.source,
            self.docx_section_index,
            "<w:titlePg/>",
        );
        match result {
            Ok(bytes) => self.install_docx(bytes, "已启用首页不同，记得保存"),
            Err(e) => self.edit_status = Some(format!("设置首页不同失败：{e}")),
        }
    }

    fn set_docx_odd_even(&mut self) {
        let result = patch_docx_settings_flag(
            &self.source,
            "<w:evenAndOddHeaders/>",
        );
        match result {
            Ok(bytes) => self.install_docx(bytes, "已启用奇偶页不同，记得保存"),
            Err(e) => self.edit_status = Some(format!("设置奇偶页失败：{e}")),
        }
    }

    fn clear_docx_title_page(&mut self) {
        let result = remove_docx_section_flag(
            &self.source,
            self.docx_section_index,
            "<w:titlePg/>",
        );
        match result {
            Ok(bytes) => self.install_docx(bytes, "已关闭首页不同，记得保存"),
            Err(e) => self.edit_status = Some(format!("关闭首页不同失败：{e}")),
        }
    }

    fn clear_docx_odd_even(&mut self) {
        let result = remove_docx_settings_flag(
            &self.source,
            "<w:evenAndOddHeaders/>",
        );
        match result {
            Ok(bytes) => self.install_docx(bytes, "已关闭奇偶页不同，记得保存"),
            Err(e) => self.edit_status = Some(format!("关闭奇偶页失败：{e}")),
        }
    }

    fn apply_page_action(&mut self, action: PageAction) {
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_page(&self.source, action, self.docx_section_index) {
            Ok(bytes) => self.install_docx(bytes, "页面设置已更新，记得保存"),
            Err(e) => self.edit_status = Some(format!("页面设置失败：{e}")),
        }
    }

    fn insert_page_break(&mut self) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_page_break(&self.source, ordinal) {
            Ok(bytes) => self.install_docx(bytes, "已插入分页符，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入分页符失败：{e}")),
        }
    }

    fn insert_fragment(&mut self, fragment: String, inside: bool, status: &str) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_insert(&self.source, ordinal, fragment, inside) {
            Ok(bytes) => self.install_docx(bytes, status),
            Err(e) => self.edit_status = Some(format!("插入失败：{e}")),
        }
    }

    fn load_docx_header_footer(&mut self) {
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        let Ok(Some(document)) = read_zip_entry(&self.source, "word/document.xml") else {
            return;
        };
        let rels = read_zip_entry(&self.source, "word/_rels/document.xml.rels")
            .ok()
            .flatten()
            .unwrap_or_default();
        for (kind, slot) in [
            ("header", &mut self.header_text),
            ("footer", &mut self.footer_text),
        ] {
            let Some(target) = default_hf_target(&document, &rels, kind, "default", 0) else {
                continue;
            };
            let part = if target.starts_with("word/") {
                target
            } else {
                format!("word/{target}")
            };
            if let Ok(Some(xml)) = read_zip_entry(&self.source, &part) {
                let text = extract_wt_text(&xml);
                if !text.trim().is_empty() {
                    *slot = text;
                }
            }
        }
    }

    fn load_docx_comments(&mut self) {
        self.docx_comments.clear();
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        if let Ok(Some(xml)) = read_zip_entry(&self.source, "word/comments.xml") {
            let mut search = 0usize;
            while let Some(rel) = xml[search..].find("<w:comment ") {
                let start = search + rel;
                let Some(close_rel) = xml[start..].find("</w:comment>") else {
                    break;
                };
                let end = start + close_rel + "</w:comment>".len();
                let block = &xml[start..end];
                if let Some(id) = attr_value(block, "w:id") {
                    self.docx_comments
                        .push((id, extract_wt_text(block)));
                }
                search = end;
            }
        }
        if self.docx_comment_index >= self.docx_comments.len() {
            self.docx_comment_index = 0;
        }
    }

    fn refresh_docx_style(&mut self) {
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            return;
        };
        let rpr = first_run_rpr(&self.source, ordinal).unwrap_or_default();
        let inherited = docx_style_rpr(&self.source, ordinal).unwrap_or_default();
        let value = |tag: &str, attr: &str| {
            element_attr(&rpr, tag, attr)
                .or_else(|| element_attr(&inherited, tag, attr))
        };
        let theme_font = value("w:rFonts", "w:eastAsiaTheme")
            .or_else(|| value("w:rFonts", "w:asciiTheme"))
            .and_then(|theme| docx_theme_font(&self.source, &theme));
        self.docx_font_label = value("w:rFonts", "w:eastAsia")
            .or_else(|| value("w:rFonts", "w:ascii"))
            .or(theme_font)
            .unwrap_or_else(|| "字体".to_owned());
        self.docx_size_label = value("w:sz", "w:val")
            .and_then(|size| size.parse::<f32>().ok())
            .and_then(|half_points| chinese_font_size(half_points / 2.0))
            .unwrap_or("字号")
            .to_owned();
        self.docx_color_hex = value("w:color", "w:val")
            .unwrap_or_else(|| "000000".to_owned())
            .trim_start_matches('#')
            .to_uppercase();
        self.docx_highlight_value = value("w:highlight", "w:val")
            .unwrap_or_else(|| "none".to_owned());
    }

    fn format_painter(&mut self) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        if let Some(rpr) = self.paint_rpr.take() {
            self.undo.push(self.source.clone());
            self.redo.clear();
            match patch_docx_apply_rpr(&self.source, ordinal, &rpr) {
                Ok(bytes) => self.install_docx(bytes, "已应用格式，记得保存"),
                Err(e) => self.edit_status = Some(format!("格式刷失败：{e}")),
            }
        } else {
            match first_run_rpr(&self.source, ordinal) {
                Ok(rpr) => {
                    self.paint_rpr = Some(rpr);
                    self.edit_status =
                        Some("格式已复制，选中目标段落后再点一次格式刷".to_owned());
                }
                Err(e) => self.edit_status = Some(format!("复制格式失败：{e}")),
            }
        }
    }

    fn clear_list(&mut self) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_clear_list(&self.source, ordinal) {
            Ok(bytes) => self.install_docx(bytes, "已取消列表，记得保存"),
            Err(e) => self.edit_status = Some(format!("取消列表失败：{e}")),
        }
    }

    fn ppt_action(&mut self, action: PptAction) {
        self.thumbs_dirty = true;
        let index = self.page;
        let layout_path = self
            .ppt_layouts
            .get(self.ppt_layout_index)
            .map(|(_, path)| path.clone());
        let result: Result<Option<usize>, String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let Some(id) = ids.get(index).cloned() else {
                return Err("找不到当前幻灯片".to_owned());
            };
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let outcome = match action {
                PptAction::New => deck
                    .insert_slide(&ctx, (index + 1) as u32, layout_path.as_deref())
                    .map(|_| Some(index + 1)),
                PptAction::Delete => deck
                    .delete_slide(&ctx, &id)
                    .map(|_| Some(index.saturating_sub(1))),
                PptAction::Duplicate => deck
                    .duplicate_slide(&ctx, &id, (index + 1) as u32)
                    .map(|_| Some(index + 1)),
                PptAction::MoveUp => {
                    if index == 0 {
                        Ok(Some(0))
                    } else {
                        deck.move_slide(&ctx, &id, (index - 1) as u32)
                            .map(|_| Some(index - 1))
                    }
                }
                PptAction::MoveDown => deck
                    .move_slide(&ctx, &id, (index + 1) as u32)
                    .map(|_| Some(index + 1)),
            };
            outcome.map_err(|e| e.to_string())
        })();
        match result {
            Ok(target) => {
                if let Doc::Pptx(deck) = &self.doc {
                    self.count = deck.slides().len().max(1);
                }
                self.page = target.unwrap_or(index).min(self.count.saturating_sub(1));
                self.texture = None;
                self.pending = None;
                self.dirty = true;
                self.edit_status = Some("幻灯片已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("幻灯片操作失败：{e}")),
        }
    }

    fn load_ppt_layouts(&mut self) {
        self.ppt_layouts.clear();
        if let Doc::Pptx(deck) = &self.doc {
            self.ppt_layouts = deck
                .layouts()
                .iter()
                .map(|layout| {
                    (
                        layout
                            .name
                            .clone()
                            .unwrap_or_else(|| layout.part_path.clone()),
                        layout.part_path.clone(),
                    )
                })
                .collect();
        }
        if self.ppt_layout_index >= self.ppt_layouts.len() {
            self.ppt_layout_index = 0;
        }
    }

    fn load_ppt_stories(&mut self) {        self.ppt_stories.clear();
        self.ppt_shapes.clear();
        if let Doc::Pptx(deck) = &self.doc {
            if let Ok(snapshot) = deck.snapshot() {
                self.ppt_slide_width = snapshot.width_emu;
                self.ppt_slide_height = snapshot.height_emu;
                if let Some(slide) = snapshot.slides.get(self.page) {
                    collect_ppt_stories(&slide.shapes, &mut self.ppt_stories);
                    collect_ppt_shapes(&slide.shapes, &mut self.ppt_shapes);
                }
            }
        }
        if self.ppt_story_index >= self.ppt_stories.len() {
            self.ppt_story_index = 0;
        }
        if self.ppt_shape_index >= self.ppt_shapes.len() {
            self.ppt_shape_index = 0;
        }
        self.ppt_text_value = self
            .ppt_stories
            .get(self.ppt_story_index)
            .map(|(_, _, text)| text.clone())
            .unwrap_or_default();
        self.ppt_style = self
            .ppt_stories
            .get(self.ppt_story_index)
            .and_then(|(_, id, _)| {
                let Doc::Pptx(deck) = &self.doc else {
                    return None;
                };
                deck.story(id)
                    .ok()
                    .and_then(|story| {
                        story
                            .paragraphs
                            .first()
                            .and_then(|paragraph| paragraph.runs.first())
                            .map(|run| run.style.clone())
                    })
            })
            .unwrap_or_default();
        if let Some(size) = self.ppt_style.font_size_pt {
            self.ppt_font_size = size as f32;
        }
        if let Some(family) = &self.ppt_style.font_family {
            self.ppt_font_family = family.clone();
        }
        self.ppt_notes = if let Doc::Pptx(deck) = &self.doc {
            deck.slides()
                .get(self.page)
                .map(|slide| slide.notes.clone())
                .unwrap_or_default()
        } else {
            String::new()
        };
    }

    fn ppt_copy_format(&mut self) {
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("当前没有可编辑文字".to_owned());
            return;
        };
        if let Doc::Pptx(deck) = &self.doc {
            if let Ok(story) = deck.story(&story_id) {
                if let Some(style) = story
                    .paragraphs
                    .first()
                    .and_then(|paragraph| paragraph.runs.first())
                    .map(|run| run.style.clone())
                {
                    self.ppt_paint_style = Some(style);
                    self.edit_status =
                        Some("格式已复制，选中目标文字后点“应用格式”".to_owned());
                    return;
                }
            }
        }
        self.edit_status = Some("复制的格式为空".to_owned());
    }

    fn ppt_apply_paint(&mut self) {
        let Some(style) = self.ppt_paint_style.clone() else {
            self.edit_status = Some("请先点“复制格式”".to_owned());
            return;
        };
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                bold: style.bold,
                italic: style.italic,
                font_size_pt: style.font_size_pt,
                color: style.color,
                font_family: style.font_family,
                underline: style.underline,
                strike: style.strike,
                spacing_pt: style.spacing_pt,
                baseline_pct: style.baseline_pct,
            },
            "已应用复制的文字格式",
        );
    }

    fn ppt_clear_format(&mut self) {
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                bold: Some(false),
                italic: Some(false),
                font_size_pt: Some(18.0),
                color: Some("000000".to_owned()),
                font_family: Some("Calibri".to_owned()),
                underline: Some("none".to_owned()),
                strike: Some("none".to_owned()),
                spacing_pt: Some(0.0),
                baseline_pct: Some(0.0),
            },
            "已清除文字格式",
        );
    }

    fn apply_ppt_highlight(&mut self) {
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("请先选择文字".to_owned());
            return;
        };
        let shape_id = story_id
            .strip_prefix("story:")
            .unwrap_or(story_id.as_str())
            .rsplit_once(':')
            .map(|(value, _)| value.to_owned())
            .unwrap_or_default();
        let Some(native_id) = self
            .ppt_shapes
            .iter()
            .find(|shape| shape.id == shape_id)
            .and_then(|shape| {
                shape
                    .label
                    .split(" (#")
                    .nth(1)
                    .and_then(|value| value.trim_end_matches(')').parse::<u32>().ok())
            })
        else {
            self.edit_status = Some("无法定位文字对象".to_owned());
            return;
        };
        let hex = self
            .ppt_highlight_color
            .trim()
            .trim_start_matches('#')
            .to_uppercase();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到幻灯片")?;
            let patched = patch_ppt_highlight(&bytes, &part, native_id, &hex)?;
            let new_deck = betteroffice_pptx::Presentation::open(&patched)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("文字高亮已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("设置高亮失败：{e}")),
        }
    }

    fn apply_ppt_line_spacing(&mut self) {
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("请先选择文字".to_owned());
            return;
        };
        let shape_id = story_id
            .strip_prefix("story:")
            .unwrap_or(story_id.as_str())
            .rsplit_once(':')
            .map(|(value, _)| value.to_owned())
            .unwrap_or_default();
        let Some(native_id) = self
            .ppt_shapes
            .iter()
            .find(|shape| shape.id == shape_id)
            .and_then(|shape| {
                shape
                    .label
                    .split(" (#")
                    .nth(1)
                    .and_then(|value| value.trim_end_matches(')').parse::<u32>().ok())
            })
        else {
            self.edit_status = Some("无法定位文字对象".to_owned());
            return;
        };
        let percent = self.ppt_line_spacing.clamp(50.0, 300.0);
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到幻灯片")?;
            let patched = patch_ppt_line_spacing(&bytes, &part, native_id, percent)?;
            let new_deck = betteroffice_pptx::Presentation::open(&patched)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status =
                    Some(format!("行距已设为 {:.0}%，记得保存", percent));
            }
            Err(e) => self.edit_status = Some(format!("设置行距失败：{e}")),
        }
    }

    fn apply_ppt_style(&mut self, patch: betteroffice_pptx::TextStylePatch, label: &str) {
        self.thumbs_dirty = true;
        self.push_ppt_undo();
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("当前页没有可编辑文字".to_owned());
            return;
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let length = deck
                .story(&story_id)
                .map_err(|e| e.to_string())?
                .length;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.format_text(&ctx, &story_id, 0, length, &patch)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.load_ppt_stories();
                self.edit_status = Some(format!("{label}，记得保存"));
            }
            Err(e) => self.edit_status = Some(format!("设置文字格式失败：{e}")),
        }
    }

    fn apply_ppt_text(&mut self) {
        self.thumbs_dirty = true;
        self.push_ppt_undo();
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("当前页没有可编辑文字".to_owned());
            return;
        };
        let text = self.ppt_text_value.clone();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let story = deck.story(&story_id).map_err(|e| e.to_string())?;
            let style = story
                .paragraphs
                .first()
                .and_then(|paragraph| paragraph.runs.first())
                .map(|run| run.style.clone())
                .unwrap_or_default();
            let alignment = story
                .paragraphs
                .first()
                .and_then(|paragraph| paragraph.alignment.clone());
            let mut paragraphs: Vec<betteroffice_pptx::TextParagraphDraft> = text
                .lines()
                .map(|line| betteroffice_pptx::TextParagraphDraft {
                    alignment: alignment.clone(),
                    bullet: None,
                    runs: vec![betteroffice_pptx::TextRunDraft {
                        text: line.to_owned(),
                        style: style.clone(),
                    }],
                })
                .collect();
            if paragraphs.is_empty() {
                paragraphs.push(betteroffice_pptx::TextParagraphDraft {
                    alignment,
                    bullet: None,
                    runs: vec![betteroffice_pptx::TextRunDraft {
                        text: String::new(),
                        style,
                    }],
                });
            }
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_story_paragraphs(&ctx, &story_id, &paragraphs)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.load_ppt_stories();
                self.edit_status = Some("幻灯片文字已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("写入文字失败：{e}")),
        }
    }

    fn toggle_ppt_underline(&mut self) {
        let active = self
            .ppt_style
            .underline
            .as_deref()
            .map(|value| value != "none" && !value.is_empty())
            .unwrap_or(false);
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                underline: Some(if active { "none" } else { "sng" }.to_owned()),
                ..Default::default()
            },
            if active { "已取消下划线" } else { "已添加下划线" },
        );
    }

    fn toggle_ppt_strike(&mut self) {
        let active = self
            .ppt_style
            .strike
            .as_deref()
            .map(|value| value != "noStrike" && !value.is_empty())
            .unwrap_or(false);
        self.apply_ppt_style(
            betteroffice_pptx::TextStylePatch {
                strike: Some(if active { "noStrike" } else { "sngStrike" }.to_owned()),
                ..Default::default()
            },
            if active { "已取消删除线" } else { "已添加删除线" },
        );
    }

    fn set_ppt_slide_size(&mut self, wide: bool) {
        let (cx, cy, kind) = if wide {
            (12192000i64, 6858000i64, "screen16x9")
        } else {
            (9144000, 6858000, "screen4x3")
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let presentation = read_zip_entry(&bytes, "ppt/presentation.xml")?
                .ok_or("缺少 ppt/presentation.xml")?;
            let start = presentation.find("<p:sldSz").ok_or("缺少 sldSz")?;
            let end = start
                + presentation[start..].find('>').ok_or("sldSz 不完整")?
                + 1;
            let patched = format!(
                "{}{}{}",
                &presentation[..start],
                format!("<p:sldSz cx=\"{cx}\" cy=\"{cy}\" type=\"{kind}\"/>"),
                &presentation[end..]
            );
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[("ppt/presentation.xml".to_owned(), patched)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.edit_status = Some(format!(
                    "页面尺寸已改为 {}，记得保存",
                    if wide { "16:9" } else { "4:3" }
                ));
            }
            Err(e) => self.edit_status = Some(format!("修改页面尺寸失败：{e}")),
        }
    }

    fn edit_ppt_table(&mut self, operation: &str) {
        let Some(shape) = self.ppt_shapes.get(self.ppt_shape_index).cloned() else {
            self.edit_status = Some("请先选择表格对象".to_owned());
            return;
        };
        let prefix = format!(":table:");
        let mut rows = 0usize;
        let mut cols = 0usize;
        for (_, story_id, _) in &self.ppt_stories {
            if !story_id.contains(&shape.id) {
                continue;
            }
            let Some(position) = story_id.find(&prefix) else {
                continue;
            };
            let parts: Vec<&str> = story_id[position + prefix.len()..].split(':').collect();
            if parts.len() == 2 {
                if let (Ok(row), Ok(col)) =
                    (parts[0].parse::<usize>(), parts[1].parse::<usize>())
                {
                    rows = rows.max(row + 1);
                    cols = cols.max(col + 1);
                }
            }
        }
        if rows == 0 || cols == 0 {
            self.edit_status = Some("当前选择的对象不是表格".to_owned());
            return;
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            match operation {
                "add_row" => {
                    let cells = vec![String::new(); cols];
                    deck.insert_table_row(
                        &ctx,
                        slide_id,
                        &shape.id,
                        (rows - 1) as u32,
                        betteroffice_pptx::TableInsertPosition::After,
                        &cells,
                    )
                    .map(|_| ())
                    .map_err(|e| e.to_string())
                }
                "delete_row" => {
                    if rows <= 1 {
                        return Err("表格至少保留一行".to_owned());
                    }
                    deck.delete_table_row(
                        &ctx,
                        slide_id,
                        &shape.id,
                        (rows - 1) as u32,
                    )
                    .map(|_| ())
                    .map_err(|e| e.to_string())
                }
                "add_col" => {
                    let cells = vec![String::new(); rows];
                    deck.insert_table_column(
                        &ctx,
                        slide_id,
                        &shape.id,
                        (cols - 1) as u32,
                        betteroffice_pptx::TableInsertPosition::After,
                        &cells,
                    )
                    .map(|_| ())
                    .map_err(|e| e.to_string())
                }
                _ => {
                    if cols <= 1 {
                        return Err("表格至少保留一列".to_owned());
                    }
                    deck.delete_table_column(
                        &ctx,
                        slide_id,
                        &shape.id,
                        (cols - 1) as u32,
                    )
                    .map(|_| ())
                    .map_err(|e| e.to_string())
                }
            }
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("表格结构已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("表格编辑失败：{e}")),
        }
    }

    fn apply_ppt_theme(&mut self, name: &str) {
        let palette: [&str; 6] = match name {
            "green" => ["2E7D32", "66BB6A", "A5D6A7", "C8E6C9", "1B5E20", "81C784"],
            "warm" => ["C00000", "F4B183", "FFD966", "ED7D31", "843C0C", "FFC000"],
            _ => ["4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47"],
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let mut theme = read_zip_entry(&bytes, "ppt/theme/theme1.xml")?
                .ok_or("缺少 ppt/theme/theme1.xml")?;
            for (index, color) in palette.iter().enumerate() {
                let tag = format!("a:accent{}", index + 1);
                let open = format!("<{tag}>");
                let close = format!("</{tag}>");
                let Some(start) = theme.find(&open) else {
                    continue;
                };
                let Some(end) = theme[start..].find(&close) else {
                    continue;
                };
                let end = start + end + close.len();
                theme.replace_range(
                    start..end,
                    &format!("<{tag}><a:srgbClr val=\"{color}\"/></{tag}>"),
                );
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[("ppt/theme/theme1.xml".to_owned(), theme)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.edit_status = Some("主题配色已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("应用主题失败：{e}")),
        }
    }

    fn add_ppt_footer_all(&mut self, kind: &str) {
        let count = if let Doc::Pptx(deck) = &self.doc {
            deck.slides().len()
        } else {
            return;
        };
        for page in 0..count {
            self.page = page;
            self.add_ppt_footer_field(kind);
        }
        self.edit_status = Some("已添加到全部幻灯片，记得保存".to_owned());
    }

    fn add_ppt_footer_field(&mut self, kind: &str) {
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let id = max_shape_id(&slide) + 1;
            let content = match kind {
                "number" => "<a:fld id=\"{B4E5A3C2-1D2F-4A8B-9C7D-5E6F708192A3}\" type=\"slidenum\"><a:rPr lang=\"zh-CN\" sz=\"1200\"/><a:t>1</a:t></a:fld>".to_owned(),
                "date" => "<a:r><a:rPr lang=\"zh-CN\" sz=\"1200\"/><a:t>2026-12-10</a:t></a:r>".to_owned(),
                _ => "<a:r><a:rPr lang=\"zh-CN\" sz=\"1200\"/><a:t>FileMeow</a:t></a:r>".to_owned(),
            };
            let name = match kind {
                "number" => "Slide Number",
                "date" => "Date",
                _ => "Footer",
            };
            let shape = format!(
                "<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr><p:spPr><a:xfrm><a:off x=\"5000000\" y=\"6200000\"/><a:ext cx=\"2300000\" cy=\"300000\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr><p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:pPr algn=\"ctr\"/>{content}</a:p></p:txBody></p:sp>"
            );
            let pos = slide.rfind("</p:spTree>").ok_or("缺少 spTree")?;
            let patched = format!("{}{}{}", &slide[..pos], shape, &slide[pos..]);
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, patched)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("页脚元素已添加，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("添加页脚元素失败：{e}")),
        }
    }

    fn apply_ppt_picture_edit(&mut self) {
        let Some(shape) = self.ppt_shapes.get(self.ppt_shape_index).cloned() else {
            self.edit_status = Some("请先选择图片对象".to_owned());
            return;
        };
        let native_id = shape
            .label
            .rsplit("(#")
            .next()
            .and_then(|value| value.trim_end_matches(')').parse::<u32>().ok());
        let shape_name = shape
            .label
            .split(" (#")
            .next()
            .unwrap_or(shape.label.as_str())
            .trim()
            .to_owned();
        if native_id.is_none()
            && !shape.label.contains("Picture")
            && !shape.label.contains("图片")
            && !shape.label.contains("Image")
        {
            self.edit_status = Some("无法定位图片对象".to_owned());
            return;
        }
        let crop = [
            (self.ppt_crop_l.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.ppt_crop_t.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.ppt_crop_r.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.ppt_crop_b.clamp(0.0, 90.0) * 1000.0) as i64,
        ];
        let alpha = (self.ppt_alpha.clamp(0.0, 100.0) * 1000.0) as i64;
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let mut patched = slide.clone();
            let mut search = 0usize;
            let mut changed = false;
            while let Some(relative) = patched[search..].find("<p:pic>") {
                let block_start = search + relative;
                let Some(close) = patched[block_start..].find("</p:pic>") else {
                    break;
                };
                let block_end = block_start + close + "</p:pic>".len();
                let block = patched[block_start..block_end].to_owned();
                let name_match = !shape_name.is_empty()
                    && block.contains(&format!(
                        "name=\"{}\"",
                        shape_name.replace('&', "&amp;").replace('"', "&quot;")
                    ));
                let matches = match native_id {
                    Some(id) => {
                        block.contains(&format!("<p:cNvPr id=\"{id}\""))
                            || name_match
                    }
                    None => name_match,
                };
                if !matches {
                    search = block_end;
                    continue;
                }
                let mut next = block.clone();
                let src = format!(
                    "<a:srcRect l=\"{}\" t=\"{}\" r=\"{}\" b=\"{}\"/>",
                    crop[0], crop[1], crop[2], crop[3]
                );
                if let Some(position) = next.find("</a:srcRect>") {
                    let begin = next[..position].rfind("<a:srcRect").unwrap_or(position);
                    next.replace_range(begin..position + "</a:srcRect>".len(), &src);
                } else if let Some(position) = next.find("<a:blip") {
                    let insert = next[position..]
                        .find('>')
                        .map(|value| position + value + 1)
                        .unwrap_or(position);
                    next.insert_str(insert, &src);
                }
                let alpha_tag = format!("<a:alpha val=\"{alpha}\"/>");
                if let Some(position) = next.find("<a:alpha ") {
                    if let Some(end) = next[position..].find("/>") {
                        next.replace_range(position..position + end + 2, &alpha_tag);
                    }
                } else if let Some(position) = next.find("</a:blip>") {
                    next.insert_str(position, &alpha_tag);
                } else if let Some(position) = next.find("<a:blip") {
                    if let Some(end) = next[position..].find('>') {
                        let absolute = position + end;
                        if next[..=absolute].ends_with("/>") {
                            next.replace_range(
                                absolute - 1..absolute + 1,
                                &format!(">{alpha_tag}</a:blip>"),
                            );
                        } else {
                            next.insert_str(absolute + 1, &alpha_tag);
                        }
                    }
                }
                patched.replace_range(block_start..block_end, &next);
                changed = true;
                break;
            }
            if !changed {
                return Err("找不到对应图片节点".to_owned());
            }
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, patched)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("图片裁剪/透明度已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("更新图片失败：{e}")),
        }
    }

    fn refresh_ppt_animation(&mut self) {
        self.ppt_anim_page = self.page;
        self.ppt_anim_steps.clear();
        self.ppt_anim_durations.clear();
        self.ppt_anim_auto.clear();
        self.ppt_anim_auto_delay.clear();
        self.ppt_auto_deadline = None;
        self.ppt_advance_deadline = None;
        self.ppt_slide_advance = None;
        self.ppt_reveal_step = self.ppt_start_step;
        self.ppt_start_step = 0;
        self.anim_texture = None;
        let Doc::Pptx(deck) = &self.doc else {
            return;
        };
        let Ok(bytes) = deck.save() else {
            return;
        };
        let Some(part) = deck
            .slides()
            .get(self.page)
            .map(|slide| slide.part_path.clone())
        else {
            return;
        };
        let Ok(Some(xml)) = read_zip_entry(&bytes, &part) else {
            return;
        };
        self.ppt_slide_advance = xml
            .find("<p:transition")
            .and_then(|position| {
                let end = xml[position..].find('>')?;
                let element = &xml[position..position + end + 1];
                attr_value(element, "advTm")
                    .and_then(|value| value.parse::<f32>().ok())
                    .map(|milliseconds| (milliseconds / 1000.0).clamp(0.5, 600.0))
            });
        let Some(start) = xml.find("<p:timing>") else {
            self.schedule_slide_advance();
            return;
        };
        let Some(close) = xml[start..].find("</p:timing>") else {
            return;
        };
        let timing = &xml[start..start + close];
        self.ppt_anim_effect = if timing.contains("wipe") {
            "wipe".to_owned()
        } else if timing.contains("ppt_x")
            || timing.contains("ppt_y")
            || timing.contains("filter=\"slide")
        {
            "fly".to_owned()
        } else {
            "fade".to_owned()
        };
        self.ppt_anim_direction = if self.ppt_anim_effect == "wipe" {
            timing
                .find("wipe(")
                .and_then(|position| {
                    let start = position + "wipe(".len();
                    let end = timing[start..].find(')')?;
                    Some(timing[start..start + end].to_owned())
                })
                .unwrap_or_else(|| "left".to_owned())
        } else if timing.contains("ppt_y") {
            "up".to_owned()
        } else {
            "left".to_owned()
        };
        let mut par_blocks: Vec<(usize, usize, usize)> = Vec::new();
        let mut stack: Vec<(usize, usize)> = Vec::new();
        let mut pos = 0usize;
        loop {
            let open = timing[pos..].find("<p:par");
            let close = timing[pos..].find("</p:par>");
            let (is_open, relative) = match (open, close) {
                (Some(o), Some(c)) => {
                    if o <= c {
                        (true, o)
                    } else {
                        (false, c)
                    }
                }
                (Some(o), None) => (true, o),
                (None, Some(c)) => (false, c),
                (None, None) => break,
            };
            let absolute = pos + relative;
            if is_open {
                stack.push((absolute, stack.len()));
                pos = absolute + "<p:par".len();
            } else {
                if let Some((block_start, depth)) = stack.pop() {
                    par_blocks.push((block_start, absolute + "</p:par>".len(), depth));
                }
                pos = absolute + "</p:par>".len();
            }
        }
        let extract = |block: &str| -> Option<String> {
            let target = block.find("<p:spTgt")?;
            let spid = block[target..].find("spid=\"")?;
            let value_start = target + spid + "spid=\"".len();
            let end = block[value_start..].find('"')?;
            Some(block[value_start..value_start + end].to_owned())
        };
        let duration_of = |block: &str| -> f32 {
            block
                .find("dur=\"")
                .and_then(|position| {
                    let start = position + "dur=\"".len();
                    let end = block[start..].find('"')?;
                    block[start..start + end].parse::<f32>().ok()
                })
                .map(|milliseconds| (milliseconds / 1000.0).clamp(0.05, 3.0))
                .unwrap_or(0.3)
        };
        let condition_of = |block: &str| -> Option<Option<f32>> {
            let position = block.find("<p:cond")?;
            let end = block[position..].find('>')?;
            let element = &block[position..position + end + 1];
            let delay = element.find("delay=\"")?;
            let value_start = delay + "delay=\"".len();
            let value_end = element[value_start..].find('"')?;
            let value = &element[value_start..value_start + value_end];
            if value == "indefinite" {
                Some(None)
            } else {
                value
                    .parse::<f32>()
                    .ok()
                    .map(|milliseconds| Some((milliseconds / 1000.0).clamp(0.05, 10.0)))
            }
        };
        let mut effect_ranges: Vec<(usize, usize, String)> = Vec::new();
        for (tag, close_tag, needs_visibility) in [
            ("<p:set>", "</p:set>", true),
            ("<p:animEffect", "</p:animEffect>", false),
        ] {
            let mut search = 0usize;
            while let Some(relative) = timing[search..].find(tag) {
                let block_start = search + relative;
                let Some(close) = timing[block_start..].find(close_tag) else {
                    break;
                };
                let block_end = block_start + close + close_tag.len();
                let candidate = &timing[block_start..block_end];
                let valid = if needs_visibility {
                    candidate.contains("style.visibility") && candidate.contains("visible")
                } else {
                    candidate.contains("transition=\"in\"")
                };
                if valid {
                    if let Some(id) = extract(candidate) {
                        effect_ranges.push((block_start, block_end, id));
                    }
                }
                search = block_end;
            }
        }
        let mut groups: std::collections::BTreeMap<usize, Vec<String>> =
            std::collections::BTreeMap::new();
        for (start, end, id) in effect_ranges {
            let mut chosen = None;
            let mut chosen_start = 0usize;
            for (index, (block_start, block_end, _)) in par_blocks.iter().enumerate() {
                if *block_start <= start && *block_end >= end && *block_start >= chosen_start {
                    chosen = Some(index);
                    chosen_start = *block_start;
                }
            }
            if let Some(index) = chosen {
                let ids = groups.entry(index).or_default();
                if !ids.contains(&id) {
                    ids.push(id);
                }
            }
        }
        let mut ordered: Vec<(usize, usize)> = groups
            .keys()
            .map(|index| (*index, par_blocks[*index].0))
            .collect();
        ordered.sort_by_key(|(_, start)| *start);
        for (index, _) in ordered {
            let (block_start, block_end, _) = par_blocks[index];
            let block = &timing[block_start..block_end];
            let mut mode = condition_of(block);
            if mode.is_none() {
                let mut parent_start = 0usize;
                let mut parent_mode = None;
                for (ancestor_start, ancestor_end, _) in &par_blocks {
                    if *ancestor_start < block_start
                        && *ancestor_end >= block_end
                        && *ancestor_start >= parent_start
                    {
                        parent_start = *ancestor_start;
                        parent_mode =
                            condition_of(&timing[*ancestor_start..*ancestor_end]);
                    }
                }
                mode = parent_mode;
            }
            let (auto, delay) = match mode {
                Some(Some(delay)) => (true, delay),
                _ => (false, 0.0),
            };
            let ids = groups.remove(&index).unwrap_or_default();
            if ids.is_empty() {
                continue;
            }
            self.ppt_anim_durations.push(duration_of(block));
            self.ppt_anim_auto.push(auto);
            self.ppt_anim_auto_delay.push(delay);
            self.ppt_anim_steps.push(ids);
        }
        if self.ppt_anim_steps.is_empty() {
            for tag in ["<p:set>", "<p:animEffect"] {
                let close_tag = if tag == "<p:set>" {
                    "</p:set>"
                } else {
                    "</p:animEffect>"
                };
                let mut pos = 0usize;
                while let Some(relative) = timing[pos..].find(tag) {
                    let start = pos + relative;
                    let Some(close) = timing[start..].find(close_tag) else {
                        break;
                    };
                    let end = start + close + close_tag.len();
                    let block = &timing[start..end];
                    let valid = if tag == "<p:set>" {
                        block.contains("style.visibility") && block.contains("visible")
                    } else {
                        block.contains("transition=\"in\"")
                    };
                    if valid {
                        if let Some(id) = extract(block) {
                            self.ppt_anim_durations.push(duration_of(block));
                            self.ppt_anim_auto.push(false);
                            self.ppt_anim_auto_delay.push(0.0);
                            self.ppt_anim_steps.push(vec![id]);
                        }
                    }
                    pos = end;
                }
            }
        }
        self.schedule_ppt_auto();
        self.schedule_slide_advance();
    }

    fn add_ppt_audio(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("音频", &["mp3", "wav", "m4a"])
            .pick_file()
        else {
            return;
        };
        self.add_ppt_audio_path(path);
    }

    fn add_ppt_audio_path(&mut self, path: std::path::PathBuf) {
        let media = match std::fs::read(&path) {
            Ok(bytes) => bytes,
            Err(error) => {
                self.edit_status = Some(format!("读取音频失败：{error}"));
                return;
            }
        };
        let extension = path
            .extension()
            .and_then(|ext| ext.to_str())
            .unwrap_or("mp3")
            .to_lowercase();
        let content_type = match extension.as_str() {
            "wav" => "audio/wav",
            "m4a" => "audio/mp4",
            _ => "audio/mpeg",
        };
        let mut poster = image::RgbaImage::from_pixel(
            96,
            96,
            image::Rgba([24, 32, 44, 255]),
        );
        for y in 24..72 {
            let width = (y - 24) as f32 / 48.0 * 20.0;
            for x in 34..(34 + width as u32) {
                poster.put_pixel(x, y as u32, image::Rgba([120, 220, 180, 255]));
            }
        }
        let mut poster_bytes = Vec::new();
        {
            let mut cursor = std::io::Cursor::new(&mut poster_bytes);
            if image::DynamicImage::ImageRgba8(poster)
                .write_to(&mut cursor, image::ImageFormat::Png)
                .is_err()
            {
                self.edit_status = Some("生成音频图标失败".to_owned());
                return;
            }
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let rels_path = part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位关系文件")?;
            let mut rels = read_zip_entry(&bytes, &rels_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
            });
            let names = zip_entry_names(&bytes)?;
            let mut media_number = 1usize;
            while names.contains(&format!("ppt/media/audio{media_number}.{extension}")) {
                media_number += 1;
            }
            let media_path = format!("ppt/media/audio{media_number}.{extension}");
            let mut poster_number = 1usize;
            while names.contains(&format!("ppt/media/audio-poster{poster_number}.png")) {
                poster_number += 1;
            }
            let poster_path = format!("ppt/media/audio-poster{poster_number}.png");
            let audio_rid = format!("rId{}", next_relationship_id(&rels));
            if let Some(pos) = rels.rfind("</Relationships>") {
                rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{audio_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/audio\" Target=\"../media/audio{media_number}.{extension}\"/>"
                    ),
                );
            }
            let image_rid = format!("rId{}", next_relationship_id(&rels));
            if let Some(pos) = rels.rfind("</Relationships>") {
                rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{image_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/audio-poster{poster_number}.png\"/>"
                    ),
                );
            }
            let id = max_shape_id(&slide) + 1;
            let shape = format!(
                "<p:pic><p:nvPicPr><p:cNvPr id=\"{id}\" name=\"Audio {media_number}\"/><p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr><a:audioFile r:id=\"{audio_rid}\"/></p:nvPr></p:nvPicPr><p:blipFill><a:blip r:embed=\"{image_rid}\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr><a:xfrm><a:off x=\"6400800\" y=\"5486400\"/><a:ext cx=\"914400\" cy=\"914400\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>"
            );
            let pos = slide.rfind("</p:spTree>").ok_or("缺少 spTree")?;
            let patched = format!("{}{}{}", &slide[..pos], shape, &slide[pos..]);
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, patched), (rels_path, rels)],
                &[
                    (media_path, media),
                    (poster_path, poster_bytes),
                ],
            )?;
            let mut content_types = read_zip_entry(&new_bytes, "[Content_Types].xml")?
                .unwrap_or_default();
            let mut changed = false;
            if !content_types.contains(&format!("Extension=\"{extension}\"")) {
                if let Some(pos) = content_types.rfind("</Types>") {
                    content_types.insert_str(
                        pos,
                        &format!("<Default Extension=\"{extension}\" ContentType=\"{content_type}\"/>"),
                    );
                    changed = true;
                }
            }
            if !content_types.contains("Extension=\"png\"") {
                if let Some(pos) = content_types.rfind("</Types>") {
                    content_types.insert_str(
                        pos,
                        "<Default Extension=\"png\" ContentType=\"image/png\"/>",
                    );
                    changed = true;
                }
            }
            let final_bytes = if changed {
                rewrite_docx_with_additions(
                    &new_bytes,
                    &[("[Content_Types].xml".to_owned(), content_types)],
                    &[],
                )?
            } else {
                new_bytes
            };
            let new_deck = betteroffice_pptx::Presentation::open(&final_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.load_ppt_stories();
                self.edit_status = Some("音频已插入，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入音频失败：{e}")),
        }
    }

    fn add_ppt_comment(&mut self) {
        let text = self.ppt_comment_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请输入批注内容".to_owned());
            return;
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.add_comment(
                &ctx,
                slide_id,
                "FileMeow",
                "FM",
                &text,
                "2026-01-01T00:00:00Z",
                914400,
                914400,
            )
            .map(|_| ())
            .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.ppt_comment_text.clear();
                self.edit_status = Some("批注已添加，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("添加批注失败：{e}")),
        }
    }

    fn add_ppt_hyperlink(&mut self) {
        let url = self.ppt_link_url.trim().to_owned();
        if url.is_empty() {
            self.edit_status = Some("请输入超链接地址".to_owned());
            return;
        }
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            self.edit_status = Some("请先选择文本框".to_owned());
            return;
        };
        let shape_id = story_id
            .split(':')
            .nth(1)
            .unwrap_or_default()
            .to_owned();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let rels_path = part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位关系文件")?;
            let rels = read_zip_entry(&bytes, &rels_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
            });
            let rid = format!("rId{}", next_relationship_id(&rels));
            let mut new_rels = rels;
            if let Some(pos) = new_rels.rfind("</Relationships>") {
                new_rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink\" Target=\"{}\" TargetMode=\"External\"/>",
                        escape_xml(&url)
                    ),
                );
            }
            let marker = format!("<p:cNvPr id=\"{shape_id}\"");
            let start = slide.find(&marker).ok_or("找不到当前文本框形状")?;
            let tag_end = start + slide[start..].find('>').ok_or("形状属性不完整")?;
            let element = &slide[start..=tag_end];
            let link = format!("<a:hlinkClick r:id=\"{rid}\"/>");
            let new_element = if element.ends_with("/>") {
                format!(
                    "{}>{link}</p:cNvPr>",
                    &element[..element.len() - 2]
                )
            } else if element.ends_with("</p:cNvPr>") {
                format!(
                    "{}{link}</p:cNvPr>",
                    &element[..element.len() - "</p:cNvPr>".len()]
                )
            } else {
                format!("{element}{link}")
            };
            let patched = format!(
                "{}{}{}",
                &slide[..start],
                new_element,
                &slide[tag_end + 1..]
            );
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, patched), (rels_path, new_rels)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some("超链接已添加，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("添加超链接失败：{e}")),
        }
    }

    fn add_ppt_picture(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("图片", &["png", "jpg", "jpeg", "gif", "bmp"])
            .pick_file()
        else {
            return;
        };
        let bytes = match std::fs::read(&path) {
            Ok(bytes) => bytes,
            Err(e) => {
                self.edit_status = Some(format!("读取图片失败：{e}"));
                return;
            }
        };
        let image = match image::load_from_memory(&bytes) {
            Ok(image) => image,
            Err(e) => {
                self.edit_status = Some(format!("图片解码失败：{e}"));
                return;
            }
        };
        let ext = path
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("png")
            .to_ascii_lowercase();
        let content_type = match ext.as_str() {
            "png" => "image/png",
            "jpg" | "jpeg" => "image/jpeg",
            "gif" => "image/gif",
            "bmp" => "image/bmp",
            _ => "image/png",
        }
        .to_owned();
        let max_w = 4_572_000i64;
        let max_h = 3_429_000i64;
        let (mut width, mut height) = (
            i64::from(image.width()) * 9525,
            i64::from(image.height()) * 9525,
        );
        if width > max_w {
            height = height * max_w / width.max(1);
            width = max_w;
        }
        if height > max_h {
            width = width * max_h / height.max(1);
            height = max_h;
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let draft = betteroffice_pptx::PictureDraft {
                name: "FileMeow Picture".to_owned(),
                rect: betteroffice_pptx::ShapeRect {
                    x: 914_400,
                    y: 914_400,
                    width,
                    height,
                },
                content_type,
                media_bytes: bytes,
            };
            deck.add_picture(&ctx, slide_id, &draft)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("已插入图片，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入图片失败：{e}")),
        }
    }

    fn add_ppt_preset(&mut self, geometry: &str, label: &str) {
        self.thumbs_dirty = true;
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let fill = format!("#{}", self.ppt_fill_color.trim().trim_start_matches('#'));
            let draft = betteroffice_pptx::PresetShapeDraft {
                name: format!("FileMeow {label}"),
                geometry: geometry.to_owned(),
                rect: betteroffice_pptx::ShapeRect {
                    x: 1_371_600,
                    y: 1_828_800,
                    width: 2_743_200,
                    height: 1_828_800,
                },
                fill: Some(fill),
            };
            deck.add_shape(&ctx, slide_id, &draft)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.load_ppt_stories();
                self.edit_status = Some(format!("已插入{label}，记得保存"));
            }
            Err(e) => self.edit_status = Some(format!("插入形状失败：{e}")),
        }
    }

    fn add_ppt_table(&mut self) {
        self.push_ppt_undo();
        let rows = self.ppt_table_rows.clamp(1, 12);
        let cols = self.ppt_table_cols.clamp(1, 8);
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let id = max_shape_id(&slide) + 1;
            let table = build_ppt_table_xml(id, rows, cols);
            let pos = slide
                .rfind("</p:spTree>")
                .ok_or("幻灯片缺少 spTree")?;
            let patched = format!("{}{}{}", &slide[..pos], table, &slide[pos..]);
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part.clone(), patched)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                if let Doc::Pptx(deck) = &self.doc {
                    self.count = deck.slides().len().max(1);
                }
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status =
                    Some(format!("已插入 {rows}×{cols} 表格，记得保存"));
            }
            Err(e) => self.edit_status = Some(format!("插入表格失败：{e}")),
        }
    }

    fn add_ppt_textbox(&mut self) {
        let text = self.ppt_new_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请先填写文本框内容".to_owned());
            return;
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let draft = betteroffice_pptx::ShapeDraft {
                name: "FileMeow TextBox".to_owned(),
                rect: betteroffice_pptx::ShapeRect {
                    x: 914_400,
                    y: 914_400,
                    width: 4_572_000,
                    height: 914_400,
                },
                text,
                style: betteroffice_pptx::TextStyle {
                    font_size_pt: Some(24.0),
                    ..Default::default()
                },
            };
            deck.add_text_box(&ctx, slide_id, &draft)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.load_ppt_stories();
                self.edit_status = Some("已插入文本框，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入文本框失败：{e}")),
        }
    }

    fn add_ppt_video(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("视频", &["mp4", "mov", "m4v"])
            .pick_file()
        else {
            return;
        };
        self.add_ppt_video_path(path);
    }

    fn add_ppt_video_path(&mut self, path: std::path::PathBuf) {
        let media = match std::fs::read(&path) {
            Ok(bytes) => bytes,
            Err(error) => {
                self.edit_status = Some(format!("读取视频失败：{error}"));
                return;
            }
        };
        let extension = path
            .extension()
            .and_then(|ext| ext.to_str())
            .unwrap_or("mp3")
            .to_lowercase();
        let content_type = match extension.as_str() {
            "mov" => "video/quicktime",
            "m4v" => "video/mp4",
            _ => "video/mp4",
        };
        let mut poster = image::RgbaImage::from_pixel(
            96,
            96,
            image::Rgba([24, 32, 44, 255]),
        );
        for y in 24..72 {
            let width = (y - 24) as f32 / 48.0 * 20.0;
            for x in 34..(34 + width as u32) {
                poster.put_pixel(x, y as u32, image::Rgba([120, 220, 180, 255]));
            }
        }
        let mut poster_bytes = Vec::new();
        {
            let mut cursor = std::io::Cursor::new(&mut poster_bytes);
            if image::DynamicImage::ImageRgba8(poster)
                .write_to(&mut cursor, image::ImageFormat::Png)
                .is_err()
            {
                self.edit_status = Some("生成视频图标失败".to_owned());
                return;
            }
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            let rels_path = part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位关系文件")?;
            let mut rels = read_zip_entry(&bytes, &rels_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
            });
            let names = zip_entry_names(&bytes)?;
            let mut media_number = 1usize;
            while names.contains(&format!("ppt/media/video{media_number}.{extension}")) {
                media_number += 1;
            }
            let media_path = format!("ppt/media/video{media_number}.{extension}");
            let mut poster_number = 1usize;
            while names.contains(&format!("ppt/media/video-poster{poster_number}.png")) {
                poster_number += 1;
            }
            let poster_path = format!("ppt/media/video-poster{poster_number}.png");
            let video_rid = format!("rId{}", next_relationship_id(&rels));
            if let Some(pos) = rels.rfind("</Relationships>") {
                rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{video_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/video\" Target=\"../media/video{media_number}.{extension}\"/>"
                    ),
                );
            }
            let image_rid = format!("rId{}", next_relationship_id(&rels));
            if let Some(pos) = rels.rfind("</Relationships>") {
                rels.insert_str(
                    pos,
                    &format!(
                        "<Relationship Id=\"{image_rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/video-poster{poster_number}.png\"/>"
                    ),
                );
            }
            let id = max_shape_id(&slide) + 1;
            let shape = format!(
                "<p:pic><p:nvPicPr><p:cNvPr id=\"{id}\" name=\"Audio {media_number}\"/><p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr><a:videoFile r:id=\"{video_rid}\"/></p:nvPr></p:nvPicPr><p:blipFill><a:blip r:embed=\"{image_rid}\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr><a:xfrm><a:off x=\"6400800\" y=\"5486400\"/><a:ext cx=\"914400\" cy=\"914400\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>"
            );
            let pos = slide.rfind("</p:spTree>").ok_or("缺少 spTree")?;
            let patched = format!("{}{}{}", &slide[..pos], shape, &slide[pos..]);
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[(part, patched), (rels_path, rels)],
                &[
                    (media_path, media),
                    (poster_path, poster_bytes),
                ],
            )?;
            let mut content_types = read_zip_entry(&new_bytes, "[Content_Types].xml")?
                .unwrap_or_default();
            let mut changed = false;
            if !content_types.contains(&format!("Extension=\"{extension}\"")) {
                if let Some(pos) = content_types.rfind("</Types>") {
                    content_types.insert_str(
                        pos,
                        &format!("<Default Extension=\"{extension}\" ContentType=\"{content_type}\"/>"),
                    );
                    changed = true;
                }
            }
            if !content_types.contains("Extension=\"png\"") {
                if let Some(pos) = content_types.rfind("</Types>") {
                    content_types.insert_str(
                        pos,
                        "<Default Extension=\"png\" ContentType=\"image/png\"/>",
                    );
                    changed = true;
                }
            }
            let final_bytes = if changed {
                rewrite_docx_with_additions(
                    &new_bytes,
                    &[("[Content_Types].xml".to_owned(), content_types)],
                    &[],
                )?
            } else {
                new_bytes
            };
            let new_deck = betteroffice_pptx::Presentation::open(&final_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.load_ppt_stories();
                self.edit_status = Some("视频已插入，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入视频失败：{e}")),
        }
    }

    fn add_table_col(&mut self) {
        let table = self.table_index;
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_col(&self.source, table) {
            Ok(bytes) => self.install_docx(bytes, "已添加列，记得保存"),
            Err(e) => self.edit_status = Some(format!("添加列失败：{e}")),
        }
    }

    fn add_table_row(&mut self) {
        let table = self.table_index;
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_row(&self.source, table) {
            Ok(bytes) => self.install_docx(bytes, "已添加行，记得保存"),
            Err(e) => self.edit_status = Some(format!("添加行失败：{e}")),
        }
    }

    fn apply_docx_image_edit(&mut self) {
        let image_index = self.docx_image_index;
        let crop = [
            (self.docx_crop_l.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.docx_crop_t.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.docx_crop_r.clamp(0.0, 90.0) * 1000.0) as i64,
            (self.docx_crop_b.clamp(0.0, 90.0) * 1000.0) as i64,
        ];
        let alpha = (self.docx_alpha.clamp(0.0, 100.0) * 1000.0) as i64;
        self.undo.push(self.source.clone());
        self.redo.clear();
        let result = patch_docx_image_crop(&self.source, image_index, crop, alpha);
        match result {
            Ok(bytes) => self.install_docx(bytes, "图片裁剪/透明度已更新，记得保存"),
            Err(e) => self.edit_status = Some(format!("编辑图片失败：{e}")),
        }
    }

    fn apply_docx_image_wrap(&mut self, mode: &str) {
        let index = self.docx_image_index;
        let result = patch_docx_image_wrap(&self.source, index, mode);
        match result {
            Ok(bytes) => {
                self.undo.push(self.source.clone());
                self.redo.clear();
                self.install_docx(bytes, "图片环绕方式已更新，记得保存");
            }
            Err(e) => self.edit_status = Some(format!("设置环绕失败：{e}")),
        }
    }

    fn apply_list(&mut self, kind: ListKind) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_list(&self.source, ordinal, kind) {
            Ok(bytes) => self.install_docx(
                bytes,
                if matches!(kind, ListKind::Bullet) {
                    "已应用项目符号，记得保存"
                } else {
                    "已应用编号，记得保存"
                },
            ),
            Err(e) => self.edit_status = Some(format!("列表设置失败：{e}")),
        }
    }

    fn apply_ppt_alignment(&mut self, alignment: &str) {
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            return;
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let length = deck.story(&story_id).map_err(|e| e.to_string())?.length;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_paragraph_alignment(&ctx, &story_id, 0, length, Some(alignment))
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.edit_status = Some("段落对齐已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("设置对齐失败：{e}")),
        }
    }

    fn set_ppt_custom_size(&mut self) {
        let cx = (self.ppt_width_cm.clamp(5.0, 100.0) * 360_000.0) as i64;
        let cy = (self.ppt_height_cm.clamp(5.0, 100.0) * 360_000.0) as i64;
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let presentation = read_zip_entry(&bytes, "ppt/presentation.xml")?
                .ok_or("缺少 ppt/presentation.xml")?;
            let start = presentation.find("<p:sldSz").ok_or("缺少 sldSz")?;
            let end = start
                + presentation[start..].find('>').ok_or("sldSz 不完整")?
                + 1;
            let patched = format!(
                "{}{}{}",
                &presentation[..start],
                format!("<p:sldSz cx=\"{cx}\" cy=\"{cy}\" type=\"custom\"/>"),
                &presentation[end..]
            );
            let new_bytes = rewrite_docx_with_additions(
                &bytes,
                &[("ppt/presentation.xml".to_owned(), patched)],
                &[],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.edit_status = Some(format!(
                    "页面尺寸已改为 {:.1}×{:.1} cm，记得保存",
                    self.ppt_width_cm, self.ppt_height_cm
                ));
            }
            Err(e) => self.edit_status = Some(format!("修改页面尺寸失败：{e}")),
        }
    }

    fn apply_ppt_background(&mut self, hex: Option<&str>) {
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let fill = hex.map(|hex| betteroffice_pptx::ShapeFill {
                fill_type: "solid".to_owned(),
                color: Some(betteroffice_pptx::ColorValue {
                    rgb: Some(hex.trim_start_matches('#').to_uppercase()),
                    ..Default::default()
                }),
                gradient: None,
            });
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_slide_background(&ctx, slide_id, fill.as_ref())
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.edit_status = Some(if hex.is_some() {
                    "幻灯片背景已更新，记得保存".to_owned()
                } else {
                    "已清除幻灯片背景".to_owned()
                });
            }
            Err(e) => self.edit_status = Some(format!("设置背景失败：{e}")),
        }
    }

    fn set_ppt_background_image(&mut self, path: &Path) {
        let media = match std::fs::read(path) {
            Ok(bytes) => bytes,
            Err(e) => {
                self.edit_status = Some(format!("读取背景图片失败：{e}"));
                return;
            }
        };
        let extension = path
            .extension()
            .and_then(|ext| ext.to_str())
            .unwrap_or("png")
            .to_ascii_lowercase();
        let content_type = match extension.as_str() {
            "jpg" | "jpeg" => "image/jpeg",
            "gif" => "image/gif",
            "bmp" => "image/bmp",
            _ => "image/png",
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let rels_path = part
                .rsplit_once('/')
                .map(|(dir, file)| format!("{dir}/_rels/{file}.rels"))
                .ok_or("无法定位关系文件")?;
            let mut rels = read_zip_entry(&bytes, &rels_path)?.unwrap_or_else(|| {
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
            });
            let names = zip_entry_names(&bytes)?;
            let mut number = 1usize;
            while names.contains(&format!("ppt/media/bg{number}.{extension}")) {
                number += 1;
            }
            let media_path = format!("ppt/media/bg{number}.{extension}");
            let rid = format!("rId{}", next_relationship_id(&rels));
            if let Some(position) = rels.rfind("</Relationships>") {
                rels.insert_str(
                    position,
                    &format!(
                        "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/bg{number}.{extension}\"/>"
                    ),
                );
            }
            let mut slide = read_zip_entry(&bytes, &part)?
                .ok_or("幻灯片 XML 缺失")?;
            if let Some(start) = slide.find("<p:bg>") {
                if let Some(close) = slide[start..].find("</p:bg>") {
                    let end = start + close + "</p:bg>".len();
                    slide.replace_range(start..end, "");
                }
            }
            let bg = format!(
                "<p:bg><p:bgPr><a:blipFill rotWithShape=\"1\"><a:blip r:embed=\"{rid}\"/><a:stretch><a:fillRect/></a:stretch></a:blipFill><a:effectLst/></p:bgPr></p:bg>"
            );
            let c_sld = slide.find("<p:cSld").ok_or("缺少 cSld")?;
            let insert = c_sld + slide[c_sld..].find('>').ok_or("cSld 不完整")? + 1;
            slide.insert_str(insert, &bg);
            let mut content_types = read_zip_entry(&bytes, "[Content_Types].xml")?
                .ok_or("缺少内容类型")?;
            let default_tag = format!("Extension=\"{extension}\"");
            if !content_types.contains(&default_tag) {
                if let Some(position) = content_types.rfind("</Types>") {
                    content_types.insert_str(
                        position,
                        &format!(
                            "<Default Extension=\"{extension}\" ContentType=\"{content_type}\"/>"
                        ),
                    );
                }
            }
            let patched = rewrite_docx_with_additions(
                &bytes,
                &[
                    (part, slide),
                    (rels_path, rels),
                    ("[Content_Types].xml".to_owned(), content_types),
                ],
                &[(media_path, media)],
            )?;
            let new_deck = betteroffice_pptx::Presentation::open(&patched)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.edit_status = Some("幻灯片背景图片已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("设置背景图片失败：{e}")),
        }
    }

    fn apply_ppt_bullet(&mut self, bullet: bool) {
        let Some((_, story_id, _)) = self.ppt_stories.get(self.ppt_story_index).cloned() else {
            return;
        };
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let story = deck.story(&story_id).map_err(|e| e.to_string())?;
            let style = story
                .paragraphs
                .first()
                .and_then(|paragraph| paragraph.runs.first())
                .map(|run| run.style.clone())
                .unwrap_or_default();
            let alignment = story
                .paragraphs
                .first()
                .and_then(|paragraph| paragraph.alignment.clone());
            let text = story.plain_text();
            let mut paragraphs = Vec::new();
            for line in text.lines() {
                paragraphs.push(betteroffice_pptx::TextParagraphDraft {
                    alignment: alignment.clone(),
                    bullet: Some(bullet),
                    runs: vec![betteroffice_pptx::TextRunDraft {
                        text: line.to_owned(),
                        style: style.clone(),
                    }],
                });
            }
            if paragraphs.is_empty() {
                paragraphs.push(betteroffice_pptx::TextParagraphDraft {
                    alignment,
                    bullet: Some(bullet),
                    runs: vec![betteroffice_pptx::TextRunDraft {
                        text: String::new(),
                        style,
                    }],
                });
            }
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_story_paragraphs(&ctx, &story_id, &paragraphs)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some(if bullet {
                    "已添加项目符号，记得保存".to_owned()
                } else {
                    "已清除项目符号，记得保存".to_owned()
                });
            }
            Err(e) => self.edit_status = Some(format!("设置列表失败：{e}")),
        }
    }

    fn apply_ppt_fill(&mut self) {
        let color = format!(
            "#{}",
            self.ppt_fill_color.trim().trim_start_matches('#')
        );
        self.apply_ppt_shape_op("已应用填充色", move |deck, slide, info| {
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_shape_fill(&ctx, slide, &info.id, Some(color.as_str()))
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    fn delete_selected_comment(&mut self) {
        let Some((id, _)) = self.docx_comments.get(self.docx_comment_index).cloned() else {
            self.edit_status = Some("没有可删除的批注".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_delete_comment(&self.source, &id) {
            Ok(bytes) => self.install_docx(bytes, "已删除批注，记得保存"),
            Err(e) => self.edit_status = Some(format!("删除批注失败：{e}")),
        }
    }

    fn delete_table_col(&mut self) {
        let (table, col) = (self.table_index, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_delete_col(&self.source, table, col) {
            Ok(bytes) => self.install_docx(bytes, "已删除列，记得保存"),
            Err(e) => self.edit_status = Some(format!("删除列失败：{e}")),
        }
    }

    fn delete_table_row(&mut self) {
        let (table, row) = (self.table_index, self.table_row);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_delete_row(&self.source, table, row) {
            Ok(bytes) => self.install_docx(bytes, "已删除行，记得保存"),
            Err(e) => self.edit_status = Some(format!("删除行失败：{e}")),
        }
    }

    fn find_next_paragraph(&mut self) {
        let query = self.docx_find_text.trim().to_lowercase();
        if query.is_empty() {
            self.edit_status = Some("请输入查找内容".to_owned());
            return;
        }
        let total = self.paragraphs.len();
        if total == 0 {
            self.edit_status = Some("当前文档没有段落".to_owned());
            return;
        }
        for offset in 0..total {
            let index = (self.docx_find_index + offset) % total;
            let text = self
                .paragraphs
                .get(index)
                .map(|(_, text)| text.to_lowercase())
                .unwrap_or_default();
            if text.contains(&query) {
                self.edit_index = index;
                self.edit_text = self.paragraphs[index].1.clone();
                self.docx_find_index = (index + 1) % total;
                self.refresh_docx_style();
                self.edit_status = Some(format!(
                    "找到第 {} 段：{}",
                    index + 1,
                    self.paragraphs[index].1
                ));
                return;
            }
        }
        self.edit_status = Some("没有找到匹配段落".to_owned());
    }

    fn find_next_ppt(&mut self) {
        let query = self.ppt_find_text.trim().to_owned();
        if query.is_empty() {
            self.edit_status = Some("请输入查找内容".to_owned());
            return;
        }
        let result: Result<Vec<betteroffice_pptx::TextSearchMatch>, String> =
            (|| {
                let Doc::Pptx(deck) = &self.doc else {
                    return Err("当前不是 PPTX 文档".to_owned());
                };
                deck.search_text(&query, false, Some(100))
                    .map_err(|e| e.to_string())
            })();
        match result {
            Ok(matches) if !matches.is_empty() => {
                let index = self.ppt_find_index % matches.len();
                let found = matches[index].clone();
                self.ppt_find_index = (index + 1) % matches.len();
                self.page = found.slide_index.min(self.count.saturating_sub(1));
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                if let Some(position) = self
                    .ppt_stories
                    .iter()
                    .position(|(_, id, _)| id == &found.story_id)
                {
                    self.ppt_story_index = position;
                }
                self.edit_status = Some(format!(
                    "找到：{}（第 {} 页）",
                    found.text,
                    self.page + 1
                ));
            }
            Ok(_) => self.edit_status = Some("没有找到匹配文字".to_owned()),
            Err(e) => self.edit_status = Some(format!("查找失败：{e}")),
        }
    }

    fn insert_blank_page(&mut self) {
        let fragment = "<w:r><w:br w:type=\"page\"/></w:r><w:r><w:br w:type=\"page\"/></w:r>".to_owned();
        self.insert_fragment(fragment, true, "已插入空白页，记得保存");
    }

    fn insert_comment(&mut self) {
        let text = self.comment_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请先填写批注内容".to_owned());
            return;
        }
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_comment(&self.source, ordinal, &text) {
            Ok(bytes) => self.install_docx(bytes, "已插入批注，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入批注失败：{e}")),
        }
    }

    fn insert_cross_reference(&mut self) {
        let name = self.docx_bookmark_name.trim().to_owned();
        if name.is_empty() {
            self.edit_status = Some("请先选择或输入书签".to_owned());
            return;
        }
        let escaped = escape_xml(&name);
        let fragment = format!(
            "<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> REF {escaped} \\h </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r><w:r><w:t>{escaped}</w:t></w:r><w:r><w:fldChar w:fldCharType=\"end\"/></w:r>"
        );
        self.insert_fragment(fragment, true, "已插入交叉引用，记得保存");
    }

    fn insert_docx_bookmark(&mut self) {
        let name = self.docx_bookmark_name.trim().to_owned();
        if name.is_empty() {
            self.edit_status = Some("请输入书签名称".to_owned());
            return;
        }
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_bookmark(&self.source, ordinal, &name) {
            Ok(bytes) => {
                self.docx_bookmark_name = name;
                self.install_docx(bytes, "已插入书签，记得保存");
            }
            Err(e) => self.edit_status = Some(format!("插入书签失败：{e}")),
        }
    }

    fn delete_docx_bookmark(&mut self) {
        let name = self.docx_bookmark_name.trim().to_owned();
        if name.is_empty() {
            self.edit_status = Some("请选择要删除的书签".to_owned());
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        match remove_docx_bookmark(&self.source, &name) {
            Ok(bytes) => self.install_docx(bytes, "已删除书签，记得保存"),
            Err(e) => self.edit_status = Some(format!("删除书签失败：{e}")),
        }
    }

    fn delete_docx_hf(&mut self, kind: &str) {
        let hf_type = if kind == "header" {
            self.docx_header_type.clone()
        } else {
            self.docx_footer_type.clone()
        };
        let result = remove_docx_hf_reference(
            &self.source,
            kind,
            &hf_type,
            self.docx_section_index,
        );
        match result {
            Ok(bytes) => self.install_docx(
                bytes,
                if kind == "header" {
                    "已删除该页眉引用，记得保存"
                } else {
                    "已删除该页脚引用，记得保存"
                },
            ),
            Err(e) => self.edit_status = Some(format!("删除页眉页脚失败：{e}")),
        }
    }

    fn insert_docx_footnote(&mut self) {
        let text = self.docx_footnote_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请输入脚注内容".to_owned());
            return;
        }
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_footnote(&self.source, ordinal, &text) {
            Ok(bytes) => {
                self.install_docx(bytes, "已插入脚注，记得保存");
            }
            Err(e) => self.edit_status = Some(format!("插入脚注失败：{e}")),
        }
    }

    fn insert_footer(&mut self) {
        let text = self.footer_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请先填写页脚内容".to_owned());
            return;
        }
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        let result = (|| -> Result<Vec<u8>, String> {
            let mut bytes = patch_docx_footer(
                &self.source,
                &text,
                &self.docx_footer_type,
                self.docx_section_index,
            )?;
            if self.docx_footer_type == "first" {
                bytes = patch_docx_section_flag(
                    &bytes,
                    self.docx_section_index,
                    "<w:titlePg/>",
                )?;
            } else if self.docx_footer_type == "even" {
                bytes = patch_docx_settings_flag(&bytes, "<w:evenAndOddHeaders/>")?;
            }
            Ok(bytes)
        })();
        match result {
            Ok(bytes) => self.install_docx(bytes, "已设置页脚文本，记得保存"),
            Err(e) => self.edit_status = Some(format!("设置页脚失败：{e}")),
        }
    }

    fn insert_formula(&mut self) {
        let text = self.formula_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请先填写公式内容".to_owned());
            return;
        }
        let mut body =
            docmux_transform_math::latex_to_omml::latex_to_omml_inline(&text);
        if body.is_empty() || body == "<m:oMath></m:oMath>" {
            body = omml_from_formula(&text);
        }
        let mut fragment = body.replacen(
            "<m:oMath>",
            "<m:oMath xmlns:m=\"http://schemas.openxmlformats.org/officeDocument/2006/math\">",
            1,
        );
        if self.formula_numbered {
            self.formula_number = self.formula_number.saturating_add(1);
            fragment.push_str(&format!(
                "<w:r><w:tab/></w:r><w:r><w:t>({})</w:t></w:r>",
                self.formula_number
            ));
        }
        self.insert_fragment(fragment, true, "已插入公式，记得保存");
    }

    fn insert_header(&mut self) {
        let text = self.header_text.trim().to_owned();
        if text.is_empty() {
            self.edit_status = Some("请先填写页眉内容".to_owned());
            return;
        }
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        let result = (|| -> Result<Vec<u8>, String> {
            let mut bytes = patch_docx_header(
                &self.source,
                &text,
                &self.docx_header_type,
                self.docx_section_index,
            )?;
            if self.docx_header_type == "first" {
                bytes = patch_docx_section_flag(
                    &bytes,
                    self.docx_section_index,
                    "<w:titlePg/>",
                )?;
            } else if self.docx_header_type == "even" {
                bytes = patch_docx_settings_flag(&bytes, "<w:evenAndOddHeaders/>")?;
            }
            Ok(bytes)
        })();
        match result {
            Ok(bytes) => self.install_docx(bytes, "已设置页眉，记得保存"),
            Err(e) => self.edit_status = Some(format!("设置页眉失败：{e}")),
        }
    }

    fn insert_hyperlink(&mut self) {
        let url = self.link_url.trim().to_owned();
        if url.is_empty() {
            self.edit_status = Some("请先填写链接地址".to_owned());
            return;
        }
        let text = if self.link_text.trim().is_empty() {
            url.clone()
        } else {
            self.link_text.trim().to_owned()
        };
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_hyperlink(&self.source, ordinal, &url, &text) {
            Ok(bytes) => self.install_docx(bytes, "已插入超链接，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入链接失败：{e}")),
        }
    }

    fn insert_image(&mut self) {
        let Some(path) = rfd::FileDialog::new()
            .add_filter("图片", &["png", "jpg", "jpeg", "gif", "bmp", "webp"])
            .pick_file()
        else {
            return;
        };
        self.insert_image_from(&path);
    }

    fn insert_image_from(&mut self, path: &Path) {
        let bytes = match std::fs::read(path) {
            Ok(bytes) => bytes,
            Err(e) => {
                self.edit_status = Some(format!("读取图片失败：{e}"));
                return;
            }
        };
        let decoded = match image::load_from_memory(&bytes) {
            Ok(image) => image,
            Err(e) => {
                self.edit_status = Some(format!("图片解码失败：{e}"));
                return;
            }
        };
        let ext = path
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("png")
            .to_ascii_lowercase();
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_image(
            &self.source,
            ordinal,
            &bytes,
            &ext,
            decoded.width(),
            decoded.height(),
        ) {
            Ok(bytes) => self.install_docx(bytes, "已插入图片，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入图片失败：{e}")),
        }
    }

    fn insert_page_number(&mut self) {
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_page_number(&self.source) {
            Ok(bytes) => self.install_docx(bytes, "已插入页码，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入页码失败：{e}")),
        }
    }

    fn insert_section_break(&mut self) {
        let Some((ordinal, _)) = self.paragraphs.get(self.edit_index).cloned() else {
            self.edit_status = Some("没有可编辑的段落".to_owned());
            return;
        };
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_section_break(&self.source, ordinal) {
            Ok(bytes) => self.install_docx(bytes, "已插入分节符，记得保存"),
            Err(e) => self.edit_status = Some(format!("插入分节符失败：{e}")),
        }
    }

    fn insert_symbol(&mut self, symbol: &str) {
        let escaped = escape_xml(symbol);
        let fragment = format!(
            "<w:r><w:t xml:space=\"preserve\">{escaped}</w:t></w:r>"
        );
        self.insert_fragment(fragment, true, "已插入符号，记得保存");
    }

    fn insert_table(&mut self) {
        const COLS: usize = 3;
        const ROWS: usize = 3;
        const WIDTH: usize = 2000;
        let mut fragment = String::from("<w:tbl><w:tblPr><w:tblW w:w=\"0\" w:type=\"auto\"/><w:tblBorders>");
        for edge in ["top", "left", "bottom", "right", "insideH", "insideV"] {
            fragment.push_str(&format!(
                "<w:{edge} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"auto\"/>"
            ));
        }
        fragment.push_str("</w:tblBorders></w:tblPr><w:tblGrid>");
        for _ in 0..COLS {
            fragment.push_str(&format!("<w:gridCol w:w=\"{WIDTH}\"/>"));
        }
        fragment.push_str("</w:tblGrid>");
        for _ in 0..ROWS {
            fragment.push_str("<w:tr>");
            for _ in 0..COLS {
                fragment.push_str(&format!(
                    "<w:tc><w:tcPr><w:tcW w:w=\"{WIDTH}\" w:type=\"dxa\"/></w:tcPr><w:p/></w:tc>"
                ));
            }
            fragment.push_str("</w:tr>");
        }
        fragment.push_str("</w:tbl><w:p/>");
        self.insert_fragment(fragment, false, "已插入 3×3 表格，记得保存");
    }

    fn insert_toc(&mut self) {
        let fragment = r#"<w:p><w:r><w:fldChar w:fldCharType="begin"/></w:r><w:r><w:instrText xml:space="preserve"> TOC \o "1-3" \h \z \u </w:instrText></w:r><w:r><w:fldChar w:fldCharType="separate"/></w:r><w:r><w:t>（在 Word 中右键“更新域”生成目录）</w:t></w:r><w:r><w:fldChar w:fldCharType="end"/></w:r></w:p>"#;
        self.insert_fragment(fragment.to_owned(), false, "已插入目录域，记得保存");
    }

    fn load_docx_bookmarks(&mut self) {
        self.docx_bookmarks.clear();
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        if let Ok(Some(document)) = read_zip_entry(&self.source, "word/document.xml") {
            let mut search = 0usize;
            while let Some(relative) = document[search..].find("<w:bookmarkStart") {
                let start = search + relative;
                let Some(end) = document[start..].find('>') else {
                    break;
                };
                let element = &document[start..start + end + 1];
                if let Some(name) = attr_value(element, "w:name") {
                    if !name.starts_with('_') {
                        self.docx_bookmarks.push(name);
                    }
                }
                search = start + end + 1;
            }
        }
    }

    fn load_docx_images(&mut self) {
        self.docx_images.clear();
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        if let Ok(Some(document)) = read_zip_entry(&self.source, "word/document.xml") {
            let mut search = 0usize;
            let mut count = 0usize;
            while let Some(relative) = document[search..].find("<a:blip") {
                let start = search + relative;
                let Some(end) = document[start..].find('>') else {
                    break;
                };
                let element = &document[start..start + end + 1];
                count += 1;
                let rid = attr_value(element, "r:embed").unwrap_or_default();
                self.docx_images.push(format!("图片 {count} ({rid})"));
                search = start + end + 1;
            }
        }
        if self.docx_image_index >= self.docx_images.len() {
            self.docx_image_index = 0;
        }
    }

    fn load_docx_sections(&mut self) {
        self.docx_sections = 1;
        if !matches!(self.doc, Doc::Docx(_)) {
            return;
        }
        if let Ok(Some(document)) = read_zip_entry(&self.source, "word/document.xml") {
            let count = document.matches("<w:sectPr").count();
            self.docx_sections = count.max(1);
        }
        if self.docx_section_index >= self.docx_sections {
            self.docx_section_index = 0;
        }
    }

    fn maybe_autosave(&mut self, path: &Path) {
        if !self.autosave_enabled || !self.dirty {
            return;
        }
        let seconds = std::env::var("FILEMEOW_AUTOSAVE_SECS")
            .ok()
            .and_then(|value| value.parse::<u64>().ok())
            .unwrap_or(60);
        if self.last_autosave.elapsed() < std::time::Duration::from_secs(seconds) {
            return;
        }
        self.last_autosave = std::time::Instant::now();
        match self.save(path) {
            Ok(()) => self.edit_status = Some("已自动保存".to_owned()),
            Err(e) => self.edit_status = Some(format!("自动保存失败：{e}")),
        }
    }

    fn merge_table_down(&mut self) {
        let (table, row, col) = (self.table_index, self.table_row, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_merge_down(&self.source, table, row, col) {
            Ok(bytes) => self.install_docx(bytes, "已向下合并单元格，记得保存"),
            Err(e) => self.edit_status = Some(format!("合并失败：{e}")),
        }
    }

    fn merge_table_right(&mut self) {
        let (table, row, col) = (self.table_index, self.table_row, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_merge_right(&self.source, table, row, col) {
            Ok(bytes) => self.install_docx(bytes, "已向右合并单元格，记得保存"),
            Err(e) => self.edit_status = Some(format!("合并失败：{e}")),
        }
    }

    fn move_ppt_shape(&mut self, dx: i64, dy: i64) {
        self.apply_ppt_shape_op("已移动对象", |deck, slide, info| {
            let rect = betteroffice_pptx::ShapeRect {
                x: info.x + dx,
                y: info.y + dy,
                width: info.width,
                height: info.height,
            };
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_shape_rect(&ctx, slide, &info.id, rect)
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    fn move_ppt_slide_to(&mut self, from: usize, to: usize) {
        if from == to {
            return;
        }
        self.thumbs_dirty = true;
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let id = ids.get(from).ok_or("找不到要移动的幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.move_slide(&ctx, id, to as u32)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.page = to;
                self.texture = None;
                self.pending = None;
                self.dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("幻灯片顺序已调整，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("移动幻灯片失败：{e}")),
        }
    }

    fn push_ppt_undo(&mut self) {
        if let Doc::Pptx(deck) = &self.doc {
            if let Ok(bytes) = deck.save() {
                let size = bytes.len();
                self.ppt_undo.push(bytes);
                if self.ppt_undo.len() > 30 {
                    self.ppt_undo.remove(0);
                }
                while self.ppt_undo.len() > 1
                    && self.ppt_undo.iter().map(|item| item.len()).sum::<usize>()
                        > 96_000_000
                {
                    self.ppt_undo.remove(0);
                }
                let _ = size;
                self.ppt_redo.clear();
            }
        }
    }

    fn ppt_history(&mut self, undo: bool) {
        self.thumbs_dirty = true;
        let snapshot = if undo {
            self.ppt_undo.pop()
        } else {
            self.ppt_redo.pop()
        };
        let Some(bytes) = snapshot else {
            let changed = if let Doc::Pptx(deck) = &self.doc {
                if undo {
                    deck.undo()
                } else {
                    deck.redo()
                }
            } else {
                false
            };
            if changed {
                if let Doc::Pptx(deck) = &self.doc {
                    self.count = deck.slides().len().max(1);
                }
                self.page = self.page.min(self.count.saturating_sub(1));
                self.texture = None;
                self.pending = None;
                self.dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some(if undo {
                    "已撤销，记得保存".to_owned()
                } else {
                    "已重做，记得保存".to_owned()
                });
            } else {
                self.edit_status = Some("没有可撤销/重做的操作".to_owned());
            }
            return;
        };
        if let Doc::Pptx(deck) = &self.doc {
            if let Ok(current) = deck.save() {
                if undo {
                    self.ppt_redo.push(current);
                } else {
                    self.ppt_undo.push(current);
                }
            }
        }
        match betteroffice_pptx::Presentation::open(&bytes) {
            Ok(deck) => {
                let count = deck.slides().len().max(1);
                self.doc = Doc::Pptx(deck);
                self.count = count;
                self.page = self.page.min(count.saturating_sub(1));
                self.texture = None;
                self.pending = None;
                self.ppt_inline_tex = None;
                self.ppt_inline_shape = None;
                self.dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some(if undo {
                    "已撤销".to_owned()
                } else {
                    "已重做".to_owned()
                });
            }
            Err(e) => self.edit_status = Some(format!("撤销失败：{e}")),
        }
    }

    fn office_canvas(&mut self, ui: &mut egui::Ui, ctx: &egui::Context, p: &Palette, tab_id: u64) {
            if matches!(self.doc, Doc::Pptx(_)) && !self.presenting {
                if let Ok(value) = std::env::var("FILEMEOW_PPT_SELECT") {
                    if let Ok(index) = value.parse::<usize>() {
                        if index < self.ppt_shapes.len() {
                            self.ppt_shape_index = index;
                        }
                    }
                }
                if let Ok(value) = std::env::var("FILEMEOW_PPT_INLINE") {
                    if let Ok(index) = value.parse::<usize>() {
                        if self.ppt_inline_shape.is_none() && index < self.ppt_shapes.len() {
                            self.start_inline_edit(index);
                        }
                    }
                }
            }
            if matches!(self.doc, Doc::Pptx(_))
                && !ctx.wants_keyboard_input()
                && !self.presenting
            {
                let (undo, redo) = ctx.input(|i| {
                    let ctrl = i.modifiers.ctrl || i.modifiers.command;
                    (
                        ctrl && !i.modifiers.shift && i.key_pressed(egui::Key::Z),
                        ctrl
                            && (i.key_pressed(egui::Key::Y)
                                || (i.modifiers.shift && i.key_pressed(egui::Key::Z))),
                    )
                });
                if undo {
                    self.ppt_history(true);
                }
                if redo {
                    self.ppt_history(false);
                }
            }
            egui::ScrollArea::both()
            .id_salt(("office", tab_id))
            .auto_shrink([false, false])
            .show(ui, |ui| {
                let Some((mut tex, mut base)) = self.texture(ctx, tab_id) else {
                    ui.add_space(40.0);
                    ui.horizontal(|ui| {
                        ui.add_space(18.0);
                        ui.label(
                            egui::RichText::new("正在渲染 Office 页面…")
                                .size(12.0)
                                .color(p.muted),
                        );
                    });
                    return;
                };
                if let Some(index) = self.ppt_inline_shape {
                    if let Some(shape) = self.ppt_shapes.get(index) {
                        let stale = self
                            .ppt_inline_tex
                            .as_ref()
                            .map(|(_, _, page, cached)| {
                                *page != self.page || *cached != index
                            })
                            .unwrap_or(true);
                        if stale {
                            let mut hidden = std::collections::HashSet::new();
                            hidden.insert(shape.source_id.to_string());
                            if let Some((handle, size, _)) =
                                self.render_ppt_hidden(ctx, &hidden, tab_id)
                            {
                                self.ppt_inline_tex =
                                    Some((handle, size, self.page, index));
                            }
                        }
                        if let Some((handle, size, _, _)) = &self.ppt_inline_tex {
                            tex = handle.id();
                            base = *size;
                        }
                    }
                }
                let avail = ui.available_size();
                let ratio = ((avail.x - 70.0) / base.x)
                    .min((avail.y - 40.0) / base.y)
                    .min(1.6)
                    * self.zoom;
                let size = base * ratio.max(0.1);
                let pad = ((avail.x - size.x) / 2.0).max(10.0);
                ui.horizontal(|ui| {
                    ui.add_space(pad);
                    let (rect, _) =
                        ui.allocate_exact_size(size, egui::Sense::hover());
                    ui.painter().rect_filled(
                        rect.expand(1.0),
                        egui::CornerRadius::same(2),
                        p.line_soft,
                    );
                    ui.painter().image(
                        tex,
                        rect,
                        egui::Rect::from_min_max(egui::pos2(0.0, 0.0), egui::pos2(1.0, 1.0)),
                        egui::Color32::WHITE,
                    );
                    if matches!(self.doc, Doc::Pptx(_)) && self.ppt_slide_width > 0 {
                        let scale = rect.width() / self.ppt_slide_width as f32;
                        let tool_active = self.ppt_tool != 0;
                        let selected = if tool_active {
                            usize::MAX
                        } else {
                            self.ppt_shape_index
                        };
                        let slide_resp = ui.interact(
                            rect,
                            egui::Id::new(("ppt-slide", tab_id)),
                            egui::Sense::click_and_drag(),
                        );
                        if tool_active {
                            if slide_resp.drag_started() {
                                if let Some(pos) = slide_resp.interact_pointer_pos() {
                                    self.ppt_draw_start = Some(pos);
                                }
                            }
                            if let Some(start) = self.ppt_draw_start {
                                if let Some(cur) = ui.ctx().pointer_interact_pos() {
                                    if self.ppt_tool == 4 {
                                        let preview = egui::Rect::from_two_pos(start, cur);
                                        ui.painter().rect_stroke(
                                            preview,
                                            egui::CornerRadius::ZERO,
                                            egui::Stroke::new(1.5, p.accent),
                                            egui::StrokeKind::Inside,
                                        );
                                    } else {
                                        ui.painter().line_segment(
                                            [start, cur],
                                            egui::Stroke::new(2.0, p.accent),
                                        );
                                    }
                                }
                            }
                            let mut finish = None;
                            if slide_resp.drag_stopped() {
                                if let Some(end) = slide_resp.interact_pointer_pos() {
                                    let start = self.ppt_draw_start.unwrap_or(end);
                                    finish = Some((start, end));
                                }
                                self.ppt_draw_start = None;
                            }
                            if slide_resp.clicked() {
                                if let Some(pos) = slide_resp.interact_pointer_pos() {
                                    finish = Some((pos, pos));
                                }
                            }
                            if let Some((start, end)) = finish {
                                self.finish_ppt_draw(start, end, rect, scale);
                            }
                        }
                        if !tool_active
                            && (slide_resp.clicked() || slide_resp.double_clicked())
                        {
                            if let Some(pos) = slide_resp.interact_pointer_pos() {
                                if let Some(index) =
                                    ppt_hit_shape(&self.ppt_shapes, rect, scale, pos)
                                {
                                    let double = slide_resp.double_clicked();
                                    if double || index != self.ppt_shape_index {
                                        self.ppt_shape_index = index;
                                        if let Some(shape) = self.ppt_shapes.get(index) {
                                            self.edit_status =
                                                Some(format!("已选中 {}", shape.label));
                                        }
                                    }
                                    if double {
                                        self.start_inline_edit(index);
                                    }
                                }
                            }
                        }
                        if !tool_active && slide_resp.drag_started() {
                            if let Some(pos) = slide_resp.interact_pointer_pos() {
                                if let Some(index) =
                                    ppt_hit_shape(&self.ppt_shapes, rect, scale, pos)
                                {
                                    self.ppt_shape_index = index;
                                    self.ppt_drag_active = true;
                                    self.ppt_drag_delta = egui::Vec2::ZERO;
                                    self.push_ppt_undo();
                                }
                            }
                        }
                        if slide_resp.dragged() && self.ppt_drag_active {
                            self.ppt_drag_delta += slide_resp.drag_delta();
                            let now = std::time::Instant::now();
                            let due = self
                                .ppt_live_last
                                .map(|t| now.duration_since(t).as_millis() >= 110)
                                .unwrap_or(true);
                            if due && self.ppt_drag_delta.length() * scale > 3.0 {
                                let step = self.ppt_drag_delta;
                                self.ppt_drag_delta = egui::Vec2::ZERO;
                                self.ppt_live_last = Some(now);
                                self.move_ppt_shape(
                                    (step.x / scale) as i64,
                                    (step.y / scale) as i64,
                                );
                            }
                        }
                        if slide_resp.drag_stopped() {
                            let delta = self.ppt_drag_delta;
                            let active = self.ppt_drag_active;
                            self.ppt_drag_active = false;
                            self.ppt_drag_delta = egui::Vec2::ZERO;
                            if active && delta.length() > 2.0 {
                                self.move_ppt_shape(
                                    (delta.x / scale) as i64,
                                    (delta.y / scale) as i64,
                                );
                            }
                        }
                        slide_resp.context_menu(|ui| {
                            ui.set_min_width(150.0);
                            if ui.button("编辑文字").clicked() {
                                self.open_ppt_editor_for(self.ppt_shape_index);
                                ui.close_menu();
                            }
                            if ui.button("删除对象").clicked() {
                                self.remove_ppt_shape();
                                ui.close_menu();
                            }
                            if ui.button("置于顶层").clicked() {
                                self.zorder_ppt_shape(true);
                                ui.close_menu();
                            }
                            if ui.button("置于底层").clicked() {
                                self.zorder_ppt_shape(false);
                                ui.close_menu();
                            }
                        });
                        if let Some(shape) = self.ppt_shapes.get(selected).cloned() {
                            let base_rect = egui::Rect::from_min_size(
                                rect.min
                                    + egui::vec2(
                                        shape.x as f32 * scale,
                                        shape.y as f32 * scale,
                                    ),
                                egui::vec2(
                                    (shape.width as f32 * scale).max(2.0),
                                    (shape.height as f32 * scale).max(2.0),
                                ),
                            );
                            let mut outline = base_rect;
                            if self.ppt_drag_active {
                                outline = outline.translate(self.ppt_drag_delta);
                            }
                            ui.painter().rect_stroke(
                                outline,
                                egui::CornerRadius::ZERO,
                                egui::Stroke::new(1.5, p.accent),
                                egui::StrokeKind::Inside,
                            );
                        }
                        if !ui.ctx().wants_keyboard_input()
                            && ui.input(|i| {
                                i.key_pressed(egui::Key::Delete)
                                    || i.key_pressed(egui::Key::Backspace)
                            })
                        {
                            self.remove_ppt_shape();
                        }
                        if let Some(shape) = self.ppt_shapes.get(selected).cloned() {
                            if shape.geometry == "line" {
                                let sx = shape.x
                                    + if shape.flip_h { shape.width } else { 0 };
                                let sy = shape.y
                                    + if shape.flip_v { shape.height } else { 0 };
                                let ex = shape.x
                                    + if shape.flip_h { 0 } else { shape.width };
                                let ey = shape.y
                                    + if shape.flip_v { 0 } else { shape.height };
                                let p1 = rect.min
                                    + egui::vec2(sx as f32 * scale, sy as f32 * scale);
                                let p2 = rect.min
                                    + egui::vec2(ex as f32 * scale, ey as f32 * scale);
                                for (point, code) in [(p1, 0u8), (p2, 1u8)] {
                                    ui.painter().circle_filled(point, 5.0, p.accent);
                                    ui.painter().circle_stroke(
                                        point,
                                        5.0,
                                        egui::Stroke::new(1.0, egui::Color32::WHITE),
                                    );
                                    let handle = egui::Rect::from_center_size(
                                        point,
                                        egui::vec2(11.0, 11.0),
                                    );
                                    let response = ui.interact(
                                        handle.expand(6.0),
                                        egui::Id::new((
                                            "ppt-line-handle",
                                            tab_id,
                                            selected,
                                            code,
                                        )),
                                        egui::Sense::drag(),
                                    );
                                    if response.drag_started() {
                                        self.ppt_resize_corner = Some(8 + code);
                                        self.ppt_resize_delta = egui::Vec2::ZERO;
                                    }
                                    if response.dragged()
                                        && self.ppt_resize_corner == Some(8 + code)
                                    {
                                        self.ppt_resize_delta += response.drag_delta();
                                    }
                                    if self.ppt_resize_corner == Some(8 + code) {
                                        let moved = point + self.ppt_resize_delta;
                                        let other = if code == 0 { p2 } else { p1 };
                                        ui.painter().line_segment(
                                            [other, moved],
                                            egui::Stroke::new(1.5, p.accent),
                                        );
                                    }
                                    if response.drag_stopped() {
                                        let delta = self.ppt_resize_delta;
                                        if self.ppt_resize_corner == Some(8 + code) {
                                            self.ppt_resize_corner = None;
                                            self.ppt_resize_delta = egui::Vec2::ZERO;
                                        }
                                        if delta.length() > 2.0 {
                                            let mut nsx = sx;
                                            let mut nsy = sy;
                                            let mut nex = ex;
                                            let mut ney = ey;
                                            let dx = (delta.x / scale) as i64;
                                            let dy = (delta.y / scale) as i64;
                                            if code == 0 {
                                                nsx += dx;
                                                nsy += dy;
                                            } else {
                                                nex += dx;
                                                ney += dy;
                                            }
                                            self.replace_ppt_line(
                                                selected, nsx, nsy, nex, ney,
                                            );
                                        }
                                    }
                                }
                            } else {
                            let base_rect = egui::Rect::from_min_size(
                                rect.min
                                    + egui::vec2(
                                        shape.x as f32 * scale,
                                        shape.y as f32 * scale,
                                    ),
                                egui::vec2(
                                    shape.width as f32 * scale,
                                    shape.height as f32 * scale,
                                ),
                            );
                            let mut resized: Option<(u8, i64, i64)> = None;
                            for corner in 0..8u8 {
                                let position = match corner {
                                    0 => base_rect.left_top(),
                                    1 => base_rect.right_top(),
                                    2 => base_rect.left_bottom(),
                                    3 => base_rect.right_bottom(),
                                    4 => egui::pos2(base_rect.center().x, base_rect.top()),
                                    5 => egui::pos2(base_rect.center().x, base_rect.bottom()),
                                    6 => egui::pos2(base_rect.left(), base_rect.center().y),
                                    _ => egui::pos2(base_rect.right(), base_rect.center().y),
                                };
                                let handle_rect = egui::Rect::from_center_size(
                                    position,
                                    egui::vec2(9.0, 9.0),
                                );
                                ui.painter().rect_filled(
                                    handle_rect,
                                    egui::CornerRadius::same(2),
                                    p.accent,
                                );
                                let response = ui.interact(
                                    handle_rect.expand(4.0),
                                    egui::Id::new((
                                        "ppt-resize-handle",
                                        tab_id,
                                        selected,
                                        corner,
                                    )),
                                    egui::Sense::drag(),
                                );
                                if response.drag_started() {
                                    self.ppt_resize_corner = Some(corner);
                                    self.ppt_resize_delta = egui::Vec2::ZERO;
                                }
                                if response.dragged() && self.ppt_resize_corner == Some(corner) {
                                    self.ppt_resize_delta += response.drag_delta();
                                }
                                if response.dragged() {
                                    let delta = self.ppt_resize_delta;
                                    let preview = match corner {
                                        0 => egui::Rect::from_min_max(
                                            base_rect.min + egui::vec2(delta.x, delta.y),
                                            base_rect.max,
                                        ),
                                        1 => egui::Rect::from_min_max(
                                            egui::pos2(
                                                base_rect.min.x,
                                                base_rect.min.y + delta.y,
                                            ),
                                            egui::pos2(
                                                base_rect.max.x + delta.x,
                                                base_rect.max.y,
                                            ),
                                        ),
                                        2 => egui::Rect::from_min_max(
                                            egui::pos2(
                                                base_rect.min.x + delta.x,
                                                base_rect.min.y,
                                            ),
                                            egui::pos2(
                                                base_rect.max.x,
                                                base_rect.max.y + delta.y,
                                            ),
                                        ),
                                        3 => egui::Rect::from_min_max(
                                            base_rect.min,
                                            base_rect.max + egui::vec2(delta.x, delta.y),
                                        ),
                                        4 => egui::Rect::from_min_max(
                                            egui::pos2(
                                                base_rect.min.x,
                                                base_rect.min.y + delta.y,
                                            ),
                                            base_rect.max,
                                        ),
                                        5 => egui::Rect::from_min_max(
                                            base_rect.min,
                                            egui::pos2(
                                                base_rect.max.x,
                                                base_rect.max.y + delta.y,
                                            ),
                                        ),
                                        6 => egui::Rect::from_min_max(
                                            egui::pos2(
                                                base_rect.min.x + delta.x,
                                                base_rect.min.y,
                                            ),
                                            base_rect.max,
                                        ),
                                        _ => egui::Rect::from_min_max(
                                            base_rect.min,
                                            egui::pos2(
                                                base_rect.max.x + delta.x,
                                                base_rect.max.y,
                                            ),
                                        ),
                                    };
                                    ui.painter().rect_stroke(
                                        preview,
                                        egui::CornerRadius::ZERO,
                                        egui::Stroke::new(1.5, p.accent),
                                        egui::StrokeKind::Inside,
                                    );
                                }
                                if response.drag_stopped() {
                                    let delta = self.ppt_resize_delta;
                                    if self.ppt_resize_corner == Some(corner) {
                                        self.ppt_resize_corner = None;
                                        self.ppt_resize_delta = egui::Vec2::ZERO;
                                    }
                                    if delta.length() > 2.0 {
                                        resized = Some((
                                            corner,
                                            (delta.x / scale) as i64,
                                            (delta.y / scale) as i64,
                                        ));
                                    }
                                }
                            }
                            if let Some((corner, dx, dy)) = resized {
                                self.resize_ppt_shape_corner(corner, dx, dy);
                            }
                            }
                        }
                        if let Some(index) = self.ppt_inline_shape {
                            if let Some(shape) = self.ppt_shapes.get(index).cloned() {
                                let r = egui::Rect::from_min_size(
                                    rect.min
                                        + egui::vec2(
                                            shape.x as f32 * scale,
                                            shape.y as f32 * scale,
                                        ),
                                    egui::vec2(
                                        (shape.width as f32 * scale).max(90.0),
                                        (shape.height as f32 * scale).max(36.0),
                                    ),
                                );
                                let area_id = egui::Id::new(("ppt-inline-edit", index));
                                let mut lost = false;
                                egui::Area::new(area_id)
                                    .order(egui::Order::Foreground)
                                    .fixed_pos(r.min)
                                    .show(ctx, |ui| {
                                        ui.set_width(r.width());
                                        let output = egui::TextEdit::multiline(
                                            &mut self.ppt_inline_text,
                                        )
                                        .frame(false)
                                        .desired_width(r.width())
                                        .desired_rows(2)
                                        .font(egui::FontId::proportional(
                                            (self.ppt_inline_pt * scale * 1.05).max(9.0),
                                        ))
                                        .text_color(self.ppt_inline_color)
                                        .background_color(egui::Color32::TRANSPARENT)
                                        .show(ui);
                                        if !self.ppt_inline_focus {
                                            self.ppt_inline_focus = true;
                                            output.response.request_focus();
                                        }
                                        if output.response.lost_focus() {
                                            lost = true;
                                        }
                                    });
                                if lost
                                    || ctx.input(|i| i.key_pressed(egui::Key::Escape))
                                {
                                    self.commit_inline_edit();
                                }
                            }
                        }
                    }
                });
                ui.add_space(24.0);
            });
    }

    fn ppt_ribbon(
        &mut self,
        ui: &mut egui::Ui,
        _ctx: &egui::Context,
        p: &Palette,
        path: &Path,
    ) {
        let width = ui.available_width();
        let (rect, _) = ui.allocate_exact_size(egui::vec2(width, 42.0), egui::Sense::hover());
        if let Ok(tab) = std::env::var("FILEMEOW_PPT_TAB") {
            if let Ok(value) = tab.parse::<u8>() {
                self.ppt_tab = value.min(1);
            }
        }
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::ZERO, p.panel);
        ui.painter().line_segment(
            [rect.left_bottom(), rect.right_bottom()],
            egui::Stroke::new(1.0, p.line),
        );
        let inner = rect.shrink2(egui::vec2(10.0, 2.0));
        ui.scope_builder(
            egui::UiBuilder::new()
                .max_rect(inner)
                .layout(egui::Layout::left_to_right(egui::Align::Center)),
            |ui| {
                ui.spacing_mut().item_spacing = egui::vec2(5.0, 4.0);
                if rib_icon_button(ui, p, RibbonIcon::Save, false, egui::Color32::TRANSPARENT, "保存") {
                    if let Err(e) = self.save(path) {
                        self.edit_status = Some(e);
                    }
                }
                if rib_icon_button(ui, p, RibbonIcon::Undo, false, egui::Color32::TRANSPARENT, "撤销") {
                    self.ppt_history(true);
                }
                if rib_icon_button(ui, p, RibbonIcon::Redo, false, egui::Color32::TRANSPARENT, "重做") {
                    self.ppt_history(false);
                }
                ribbon_divider(ui, p);
                if ribbon_tab(ui, p, "开始", self.ppt_tab == 0) {
                    self.ppt_tab = 0;
                }
                if ribbon_tab(ui, p, "插入", self.ppt_tab == 1) {
                    self.ppt_tab = 1;
                }
                ribbon_divider(ui, p);
                if self.ppt_tab == 0 {
                    self.ppt_ribbon_start(ui, p);
                } else {
                    self.ppt_ribbon_insert(ui, p);
                }
            },
        );
    }

    fn ppt_ribbon_start(&mut self, ui: &mut egui::Ui, p: &Palette) {
        let fonts = [
            "Arial",
            "Calibri",
            "微软雅黑",
            "宋体",
            "黑体",
            "等线",
            "Times New Roman",
        ];
        let mut family = self.ppt_font_family.clone();
        egui::ComboBox::from_id_salt("ppt-ribbon-font")
            .selected_text(family.clone())
            .width(100.0)
            .show_ui(ui, |ui| {
                for name in fonts {
                    ui.selectable_value(&mut family, name.to_owned(), name);
                }
            });
        if family != self.ppt_font_family {
            self.ppt_font_family = family.clone();
            self.apply_ppt_style(
                betteroffice_pptx::TextStylePatch {
                    font_family: Some(family),
                    ..Default::default()
                },
                "字体已更新",
            );
        }

        let mut size = self.ppt_font_size;
        let response = ui.add_sized(
            [40.0, 24.0],
            egui::DragValue::new(&mut size).speed(0.5).range(6.0..=96.0),
        );
        if response.changed() {
            self.ppt_font_size = size;
        }
        if response.lost_focus() {
            let value = self.ppt_font_size as f64;
            self.apply_ppt_style(
                betteroffice_pptx::TextStylePatch {
                    font_size_pt: Some(value),
                    ..Default::default()
                },
                "字号已更新",
            );
        }

        ribbon_divider(ui, p);
        if rib_icon_button(
            ui,
            p,
            RibbonIcon::TextColor,
            false,
            hex_color32(&self.ppt_color),
            "文字颜色",
        ) {
            self.ppt_dialog = 5;
        }
        if rib_icon_button(
            ui,
            p,
            RibbonIcon::Highlight,
            false,
            hex_color32(&self.ppt_highlight_color),
            "高亮颜色",
        ) {
            self.ppt_dialog = 6;
        }
        ribbon_divider(ui, p);

        let bold = self.ppt_style.bold.unwrap_or(false);
        if rib_icon_button(ui, p, RibbonIcon::Bold, bold, egui::Color32::TRANSPARENT, "加粗") {
            self.apply_ppt_style(
                betteroffice_pptx::TextStylePatch {
                    bold: Some(!bold),
                    ..Default::default()
                },
                if bold { "已取消加粗" } else { "已加粗" },
            );
        }
        let italic = self.ppt_style.italic.unwrap_or(false);
        if rib_icon_button(ui, p, RibbonIcon::Italic, italic, egui::Color32::TRANSPARENT, "斜体") {
            self.apply_ppt_style(
                betteroffice_pptx::TextStylePatch {
                    italic: Some(!italic),
                    ..Default::default()
                },
                if italic { "已取消斜体" } else { "已斜体" },
            );
        }
        if rib_icon_button(
            ui,
            p,
            RibbonIcon::Underline,
            self.ppt_style.underline.is_some(),
            egui::Color32::TRANSPARENT,
            "下划线",
        ) {
            self.toggle_ppt_underline();
        }
        if rib_icon_button(
            ui,
            p,
            RibbonIcon::Strike,
            self.ppt_style.strike.is_some(),
            egui::Color32::TRANSPARENT,
            "删除线",
        ) {
            self.toggle_ppt_strike();
        }

        ribbon_divider(ui, p);
        let painting = self.ppt_paint_style.is_some();
        if rib_icon_button(
            ui,
            p,
            RibbonIcon::Painter,
            painting,
            egui::Color32::TRANSPARENT,
            if painting { "应用复制的格式" } else { "复制格式" },
        ) {
            if painting {
                self.ppt_apply_paint();
            } else {
                self.ppt_copy_format();
            }
        }
    }

    fn ppt_ribbon_insert(&mut self, ui: &mut egui::Ui, p: &Palette) {
        if rib_icon_button(ui, p, RibbonIcon::Picture, false, egui::Color32::TRANSPARENT, "插入图片") {
            self.add_ppt_picture();
            self.select_last_ppt_shape();
        }
        if rib_icon_button(ui, p, RibbonIcon::Line, false, egui::Color32::TRANSPARENT, "线条（直线/箭头/双向箭头）") {
            self.ppt_dialog = 7;
        }
        if rib_icon_button(ui, p, RibbonIcon::TextBox, false, egui::Color32::TRANSPARENT, "文本框：点一下后在幻灯片上拖动或单击") {
            self.ppt_tool = 4;
            self.ppt_draw_start = None;
        }
        ribbon_divider(ui, p);
        if rib_icon_button(ui, p, RibbonIcon::Link, false, egui::Color32::TRANSPARENT, "插入链接") {
            self.ppt_dialog = 2;
        }
        if rib_icon_button(ui, p, RibbonIcon::Comment, false, egui::Color32::TRANSPARENT, "添加批注") {
            self.ppt_dialog = 3;
        }
        if rib_icon_button(ui, p, RibbonIcon::Footer, false, egui::Color32::TRANSPARENT, "页码/页脚") {
            self.ppt_dialog = 4;
        }
        ribbon_divider(ui, p);
        if rib_icon_button(ui, p, RibbonIcon::Video, false, egui::Color32::TRANSPARENT, "插入视频") {
            self.add_ppt_video();
            self.select_last_ppt_shape();
        }
        if rib_icon_button(ui, p, RibbonIcon::Audio, false, egui::Color32::TRANSPARENT, "插入音频") {
            self.add_ppt_audio();
            self.select_last_ppt_shape();
        }
    }

    fn ppt_dialog_window(&mut self, ctx: &egui::Context, p: &Palette) {
        let _ = p;
        if self.ppt_dialog == 0 {
            return;
        }
        let mut open = true;
        let title = match self.ppt_dialog {
            1 => "插入文本框",
            2 => "插入链接",
            3 => "添加批注",
            5 => "文字颜色",
            6 => "高亮颜色",
            7 => "线条样式",
            _ => "页眉页脚",
        };
        egui::Window::new(title)
            .open(&mut open)
            .collapsible(false)
            .resizable(false)
            .default_width(320.0)
            .show(ctx, |ui| match self.ppt_dialog {
                1 => {
                    ui.add(
                        egui::TextEdit::singleline(&mut self.ppt_new_text)
                            .hint_text("文本框内容")
                            .desired_width(280.0),
                    );
                    if ui.button("插入").clicked() {
                        self.add_ppt_textbox();
                        self.select_last_ppt_shape();
                        self.ppt_dialog = 0;
                    }
                }
                2 => {
                    ui.add(
                        egui::TextEdit::singleline(&mut self.ppt_link_url)
                            .hint_text("https://…")
                            .desired_width(280.0),
                    );
                    if ui.button("添加超链接").clicked() {
                        self.add_ppt_hyperlink();
                        self.ppt_dialog = 0;
                    }
                }
                3 => {
                    ui.add(
                        egui::TextEdit::singleline(&mut self.ppt_comment_text)
                            .hint_text("评论内容")
                            .desired_width(280.0),
                    );
                    if ui.button("添加批注").clicked() {
                        self.add_ppt_comment();
                        self.ppt_dialog = 0;
                    }
                }
                5 => {
                    if let Some(rgb) = color_grid(ui, &self.ppt_color) {
                        self.ppt_color =
                            format!("{:02X}{:02X}{:02X}", rgb[0], rgb[1], rgb[2]);
                        self.apply_ppt_style(
                            betteroffice_pptx::TextStylePatch {
                                color: Some(self.ppt_color.clone()),
                                ..Default::default()
                            },
                            "颜色已更新",
                        );
                        self.ppt_dialog = 0;
                    }
                }
                6 => {
                    if let Some(rgb) = color_grid(ui, &self.ppt_highlight_color) {
                        self.ppt_highlight_color =
                            format!("{:02X}{:02X}{:02X}", rgb[0], rgb[1], rgb[2]);
                        self.apply_ppt_highlight();
                        self.ppt_dialog = 0;
                    }
                }
                7 => {
                    ui.label("选择样式后，在幻灯片上按住左键拖动绘制：");
                    ui.add_space(4.0);
                    ui.horizontal(|ui| {
                        if ui.button("直线").clicked() {
                            self.ppt_tool = 1;
                            self.ppt_draw_start = None;
                            self.ppt_dialog = 0;
                        }
                        if ui.button("箭头").clicked() {
                            self.ppt_tool = 2;
                            self.ppt_draw_start = None;
                            self.ppt_dialog = 0;
                        }
                        if ui.button("双向箭头").clicked() {
                            self.ppt_tool = 3;
                            self.ppt_draw_start = None;
                            self.ppt_dialog = 0;
                        }
                    });
                }
                _ => {
                    ui.horizontal(|ui| {
                        if ui.button("当前页页码").clicked() {
                            self.add_ppt_footer_field("number");
                        }
                        if ui.button("当前页页脚").clicked() {
                            self.add_ppt_footer_field("footer");
                        }
                    });
                    ui.horizontal(|ui| {
                        if ui.button("全部页码").clicked() {
                            self.add_ppt_footer_all("number");
                        }
                        if ui.button("全部页脚").clicked() {
                            self.add_ppt_footer_all("footer");
                        }
                    });
                }
            });
        if !open {
            self.ppt_dialog = 0;
        }
    }

    fn open_ppt_editor_for(&mut self, index: usize) {
        self.ppt_editor_open = true;
        let name = self
            .ppt_shapes
            .get(index)
            .map(|shape| shape.label.split(" (#").next().unwrap_or("").to_owned())
            .unwrap_or_default();
        if name.is_empty() {
            return;
        }
        if let Some(pos) = self.ppt_stories.iter().position(|(label, _, _)| {
            label
                .strip_prefix(&name)
                .map(|rest| rest.starts_with(':'))
                .unwrap_or(false)
        }) {
            self.ppt_story_index = pos;
            self.ppt_text_value = self.ppt_stories[pos].2.clone();
        }
    }

    fn select_last_ppt_shape(&mut self) {
        if self.ppt_shapes.is_empty() {
            return;
        }
        let index = self.ppt_shapes.len() - 1;
        self.ppt_shape_index = index;
        self.edit_status = Some(format!("已选中 {}", self.ppt_shapes[index].label));
    }

    fn ppt_editor_window(&mut self, ctx: &egui::Context, p: &Palette) {
        let _ = p;
        if !self.ppt_editor_open {
            return;
        }
        let mut open = true;
        egui::Window::new("编辑文字")
            .open(&mut open)
            .collapsible(false)
            .default_width(380.0)
            .show(ctx, |ui| {
                let labels: Vec<String> = self
                    .ppt_stories
                    .iter()
                    .map(|(label, _, _)| label.clone())
                    .collect();
                let mut selected = self.ppt_story_index;
                egui::ComboBox::from_id_salt("ppt-editor-story")
                    .selected_text(
                        labels
                            .get(selected)
                            .cloned()
                            .unwrap_or_else(|| "（无文字）".to_owned()),
                    )
                    .width(300.0)
                    .show_ui(ui, |ui| {
                        for (i, label) in labels.iter().enumerate() {
                            ui.selectable_value(&mut selected, i, label);
                        }
                    });
                if selected != self.ppt_story_index {
                    self.ppt_story_index = selected;
                    self.ppt_text_value = self
                        .ppt_stories
                        .get(selected)
                        .map(|(_, _, text)| text.clone())
                        .unwrap_or_default();
                }
                ui.add(
                    egui::TextEdit::multiline(&mut self.ppt_text_value)
                        .desired_rows(6)
                        .desired_width(340.0),
                );
                ui.horizontal(|ui| {
                    if ui.button("应用文字").clicked() {
                        self.apply_ppt_text();
                    }
                    if ui.button("关闭").clicked() {
                        self.ppt_editor_open = false;
                    }
                });
            });
        if !open {
            self.ppt_editor_open = false;
        }
    }

    fn ppt_notes_pane(&mut self, ui: &mut egui::Ui, p: &Palette) {
        if self.ppt_notes_page != self.page {
            self.ppt_notes_page = self.page;
            self.load_ppt_stories();
        }
        let width = ui.available_width();
        let (rect, _) = ui.allocate_exact_size(egui::vec2(width, 96.0), egui::Sense::hover());
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::ZERO, p.panel);
        ui.painter().line_segment(
            [rect.left_top(), rect.right_top()],
            egui::Stroke::new(1.0, p.line),
        );
        let inner = rect.shrink2(egui::vec2(12.0, 5.0));
        ui.scope_builder(
            egui::UiBuilder::new()
                .max_rect(inner)
                .layout(egui::Layout::top_down(egui::Align::Min)),
            |ui| {
                ui.horizontal(|ui| {
                    ui.label(
                        egui::RichText::new("备注")
                            .size(11.0)
                            .color(p.muted),
                    );
                    if ui.small_button("保存备注").clicked() {
                        self.save_ppt_notes();
                    }
                    if let Some(status) = &self.edit_status {
                        ui.label(
                            egui::RichText::new(status)
                                .size(10.0)
                                .color(p.muted),
                        );
                    }
                });
                ui.add_sized(
                    [inner.width(), 62.0],
                    egui::TextEdit::multiline(&mut self.ppt_notes)
                        .desired_width(inner.width())
                        .background_color(p.bg_deep)
                        .text_color(p.txt)
                        .hint_text("点击输入当前这页的演讲者备注"),
                );
            },
        );
    }

    fn ppt_status_bar(
        &mut self,
        ui: &mut egui::Ui,
        ctx: &egui::Context,
        p: &Palette,
        tab_id: u64,
    ) {
        let width = ui.available_width();
        let (rect, _) = ui.allocate_exact_size(egui::vec2(width, 26.0), egui::Sense::hover());
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::ZERO, p.panel);
        ui.painter().line_segment(
            [rect.left_top(), rect.right_top()],
            egui::Stroke::new(1.0, p.line),
        );
        let inner = rect.shrink2(egui::vec2(10.0, 1.0));
        ui.scope_builder(
            egui::UiBuilder::new()
                .max_rect(inner)
                .layout(egui::Layout::left_to_right(egui::Align::Center)),
            |ui| {
                ui.spacing_mut().item_spacing = egui::vec2(2.0, 4.0);
                if rib_icon_button(ui, p, RibbonIcon::Prev, false, egui::Color32::TRANSPARENT, "上一页") {
                    self.change_ppt_page(ctx, tab_id, false);
                }
                if rib_icon_button(ui, p, RibbonIcon::Next, false, egui::Color32::TRANSPARENT, "下一页") {
                    self.change_ppt_page(ctx, tab_id, true);
                }
                ui.label(
                    egui::RichText::new(format!("第 {} / {} 页", self.page + 1, self.count))
                        .size(11.0)
                        .color(p.muted),
                );
                let hint = if let Some(shape) = self.ppt_shapes.get(self.ppt_shape_index) {
                    let label: String = shape.label.chars().take(20).collect();
                    format!("已选：{label}")
                } else {
                    "单击选中对象 · 双击编辑 · 右键更多 · Delete 删除".to_owned()
                };
                ui.label(egui::RichText::new(hint).size(10.5).color(p.muted));
                if rib_icon_button(ui, p, RibbonIcon::Play, false, egui::Color32::TRANSPARENT, "放映") {
                    self.presenting = true;
                    ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(true));
                }
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    if rib_icon_button(ui, p, RibbonIcon::ZoomIn, false, egui::Color32::TRANSPARENT, "放大") {
                        self.zoom = (self.zoom + 0.1).clamp(0.4, 2.5);
                    }
                    ui.label(
                        egui::RichText::new(format!("{:.0}%", self.zoom * 100.0))
                            .size(11.0)
                            .color(p.muted),
                    );
                    if rib_icon_button(ui, p, RibbonIcon::ZoomOut, false, egui::Color32::TRANSPARENT, "缩小") {
                        self.zoom = (self.zoom - 0.1).clamp(0.4, 2.5);
                    }
                });
            },
        );
    }

    fn replace_ppt_line(&mut self, index: usize, x1: i64, y1: i64, x2: i64, y2: i64) {
        let Some(info) = self.ppt_shapes.get(index).cloned() else {
            return;
        };
        self.push_ppt_undo();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?.ok_or("幻灯片 XML 缺失")?;
            let marker = format!("<p:cNvPr id=\"{}\"", info.source_id);
            let id_pos = slide.find(&marker).ok_or("找不到线条")?;
            let block_start = slide[..id_pos].rfind("<p:cxnSp>").ok_or("找不到线条块")?;
            let block_end = slide[id_pos..]
                .find("</p:cxnSp>")
                .ok_or("线条块不完整")?
                + id_pos
                + "</p:cxnSp>".len();
            let block = &slide[block_start..block_end];
            let xfrm_start = block.find("<a:xfrm").ok_or("线条缺少变换")?;
            let xfrm_end = block[xfrm_start..]
                .find("</a:xfrm>")
                .ok_or("线条变换不完整")?
                + xfrm_start
                + "</a:xfrm>".len();
            let (x, y, cx, cy, flip_h, flip_v) = if x2 >= x1 && y2 >= y1 {
                (x1, y1, (x2 - x1).max(1), (y2 - y1).max(1), false, false)
            } else if x2 < x1 && y2 >= y1 {
                (x2, y1, (x1 - x2).max(1), (y2 - y1).max(1), true, false)
            } else if x2 >= x1 && y2 < y1 {
                (x1, y2, (x2 - x1).max(1), (y1 - y2).max(1), false, true)
            } else {
                (x2, y2, (x1 - x2).max(1), (y1 - y2).max(1), true, true)
            };
            let new_xfrm = format!(
                "<a:xfrm flipH=\"{}\" flipV=\"{}\"><a:off x=\"{x}\" y=\"{y}\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm>",
                if flip_h { "1" } else { "0" },
                if flip_v { "1" } else { "0" }
            );
            let new_block = format!(
                "{}{}{}",
                &block[..xfrm_start],
                new_xfrm,
                &block[xfrm_end..]
            );
            let patched = format!(
                "{}{}{}",
                &slide[..block_start],
                new_block,
                &slide[block_end..]
            );
            let new_bytes =
                rewrite_docx_with_additions(&bytes, &[(part.clone(), patched)], &[])?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.ppt_shape_index = index.min(self.ppt_shapes.len().saturating_sub(1));
                self.edit_status = Some("线条已调整".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("调整线条失败：{e}")),
        }
    }

    fn add_ppt_line(&mut self) {
        self.add_ppt_line_between(1_371_600, 2_743_200, 5_943_600, 2_743_200, 0);
    }

    fn add_ppt_line_between(&mut self, x1: i64, y1: i64, x2: i64, y2: i64, arrows: u8) {
        self.push_ppt_undo();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let bytes = deck.save().map_err(|e| e.to_string())?;
            let part = deck
                .slides()
                .get(self.page)
                .map(|slide| slide.part_path.clone())
                .ok_or("找不到当前幻灯片部件")?;
            let slide = read_zip_entry(&bytes, &part)?.ok_or("幻灯片 XML 缺失")?;
            let id = max_shape_id(&slide) + 1;
            let color = self
                .ppt_color
                .trim()
                .trim_start_matches('#')
                .to_owned();
            let (x, y, cx, cy, flip_h, flip_v) = if x2 >= x1 && y2 >= y1 {
                (x1, y1, (x2 - x1).max(1), (y2 - y1).max(1), false, false)
            } else if x2 < x1 && y2 >= y1 {
                (x2, y1, (x1 - x2).max(1), (y2 - y1).max(1), true, false)
            } else if x2 >= x1 && y2 < y1 {
                (x1, y2, (x2 - x1).max(1), (y1 - y2).max(1), false, true)
            } else {
                (x2, y2, (x1 - x2).max(1), (y1 - y2).max(1), true, true)
            };
            let line = build_ppt_line_xml(id, x, y, cx, cy, flip_h, flip_v, &color, arrows);
            let pos = slide.rfind("</p:spTree>").ok_or("幻灯片缺少 spTree")?;
            let patched = format!("{}{}{}", &slide[..pos], line, &slide[pos..]);
            let new_bytes =
                rewrite_docx_with_additions(&bytes, &[(part.clone(), patched)], &[])?;
            let new_deck = betteroffice_pptx::Presentation::open(&new_bytes)
                .map_err(|e| format!("重新解析 PPTX 失败：{e}"))?;
            self.doc = Doc::Pptx(new_deck);
            Ok(())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("已插入线条，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入线条失败：{e}")),
        }
    }

    fn add_ppt_textbox_at(&mut self, x: i64, y: i64, width: i64, height: i64) {
        self.push_ppt_undo();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let draft = betteroffice_pptx::ShapeDraft {
                name: "文本框".to_owned(),
                rect: betteroffice_pptx::ShapeRect {
                    x,
                    y,
                    width,
                    height,
                },
                text: " ".to_owned(),
                style: betteroffice_pptx::TextStyle {
                    font_size_pt: Some(24.0),
                    ..Default::default()
                },
            };
            deck.add_text_box(&ctx, slide_id, &draft)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.select_last_ppt_shape();
                if let Some(index) = self.ppt_shapes.len().checked_sub(1) {
                    self.start_inline_edit(index);
                }
            }
            Err(e) => self.edit_status = Some(format!("插入文本框失败：{e}")),
        }
    }

    fn finish_ppt_draw(
        &mut self,
        start: egui::Pos2,
        end: egui::Pos2,
        rect: egui::Rect,
        scale: f32,
    ) {
        let tool = self.ppt_tool;
        self.ppt_tool = 0;
        let to_emu = |p: egui::Pos2| {
            (
                ((p.x - rect.min.x) / scale) as i64,
                ((p.y - rect.min.y) / scale) as i64,
            )
        };
        if tool == 4 {
            let (x1, y1) = to_emu(start);
            let (x2, y2) = to_emu(end);
            let (x, y, width, height) = if (end - start).length() < 6.0 {
                (x1, y1, 3_200_400, 800_100)
            } else {
                (
                    x1.min(x2),
                    y1.min(y2),
                    (x2 - x1).abs().max(500_000),
                    (y2 - y1).abs().max(300_000),
                )
            };
            self.add_ppt_textbox_at(x, y, width, height);
            return;
        }
        if tool == 0 || (end - start).length() < 4.0 {
            return;
        }
        let (x1, y1) = to_emu(start);
        let (x2, y2) = to_emu(end);
        self.add_ppt_line_between(x1, y1, x2, y2, tool - 1);
        self.select_last_ppt_shape();
    }

    fn ppt_story_for_shape(&self, index: usize) -> Option<usize> {
        let shape = self.ppt_shapes.get(index)?;
        let name = shape.label.split(" (#").next()?.to_owned();
        if !name.is_empty() {
            let ordinal = self
                .ppt_shapes
                .iter()
                .take(index)
                .filter(|other| other.label.split(" (#").next() == Some(name.as_str()))
                .count();
            let matches: Vec<usize> = self
                .ppt_stories
                .iter()
                .enumerate()
                .filter(|(_, (label, _, _))| {
                    label
                        .strip_prefix(&name)
                        .map(|rest| rest.starts_with(':'))
                        .unwrap_or(false)
                })
                .map(|(pos, _)| pos)
                .collect();
            if let Some(pos) = matches.get(ordinal) {
                return Some(*pos);
            }
        }
        let marker = format!(":shape:{}", shape.source_id);
        self.ppt_stories
            .iter()
            .position(|(_, id, _)| id.contains(&marker))
    }

    fn start_inline_edit(&mut self, index: usize) {
        self.ppt_inline_shape = Some(index);
        self.ppt_inline_focus = false;
        self.ppt_inline_tex = None;
        self.ppt_inline_text = self
            .ppt_story_for_shape(index)
            .and_then(|story| self.ppt_stories.get(story).map(|(_, _, text)| text.clone()))
            .unwrap_or_default();
        let style = self
            .ppt_story_for_shape(index)
            .and_then(|story| self.ppt_stories.get(story).map(|(_, id, _)| id.clone()))
            .and_then(|id| {
                let Doc::Pptx(deck) = &self.doc else {
                    return None;
                };
                let story = deck.story(&id).ok()?;
                let run = story
                    .paragraphs
                    .first()
                    .and_then(|paragraph| paragraph.runs.first())?;
                Some((
                    run.style.font_size_pt.map(|pt| pt as f32),
                    run.style.color.clone(),
                ))
            });
        if let Some((pt, color)) = style {
            if let Some(pt) = pt {
                self.ppt_inline_pt = pt;
            }
            if let Some(color) = color {
                self.ppt_inline_color = hex_color32(&color);
            }
        }
    }

    fn commit_inline_edit(&mut self) {
        let Some(index) = self.ppt_inline_shape.take() else {
            return;
        };
        self.ppt_inline_focus = false;
        self.ppt_inline_tex = None;
        let text = self.ppt_inline_text.clone();
        if let Some(story) = self.ppt_story_for_shape(index) {
            self.ppt_story_index = story;
            self.ppt_text_value = text;
            self.apply_ppt_text();
        }
    }

    fn ppt_sidebar(&mut self, ui: &mut egui::Ui, ctx: &egui::Context, p: &Palette) {
        if self.thumbs_dirty {
            self.thumbs.clear();
            self.thumbs_dirty = false;
        }
        let thumb_width = 132.0;
        let thumb_height = 74.25;
        egui::Frame::default()
            .fill(p.panel2)
            .inner_margin(egui::Margin::symmetric(6, 6))
            .show(ui, |ui| {
                ui.with_layout(egui::Layout::top_down(egui::Align::Min), |ui| {
                ui.set_width(150.0);
                ui.label(
                    egui::RichText::new("幻灯片")
                        .size(10.5)
                        .color(p.muted),
                );
                ui.add_space(4.0);
                egui::ScrollArea::vertical()
                    .id_salt("ppt-thumbnails")
                    .show(ui, |ui| {
                        for index in 0..self.count {
                            let needs_thumb = self
                                .thumbs
                                .get(index)
                                .map_or(true, |thumb| thumb.is_none());
                            if needs_thumb {
                                let texture = self.render(index, 0.25).ok().and_then(|bytes| {
                                    let image = image::load_from_memory(&bytes).ok()?.to_rgba8();
                                    let size = [
                                        image.width() as usize,
                                        image.height() as usize,
                                    ];
                                    let color = egui::ColorImage::from_rgba_unmultiplied(
                                        size,
                                        image.as_raw(),
                                    );
                                    Some(ctx.load_texture(
                                        format!("ppt-thumb-{index}"),
                                        color,
                                        egui::TextureOptions::LINEAR,
                                    ))
                                });
                                if self.thumbs.len() <= index {
                                    self.thumbs.resize_with(index + 1, || None);
                                }
                                self.thumbs[index] = texture;
                            }
                            let Some(texture) = self
                                .thumbs
                                .get(index)
                                .and_then(|thumb| thumb.as_ref())
                            else {
                                continue;
                            };
                            let (rect, response) = ui.allocate_exact_size(
                                egui::vec2(thumb_width, thumb_height),
                                egui::Sense::click_and_drag(),
                            );
                            ui.painter().image(
                                texture.id(),
                                rect,
                                egui::Rect::from_min_max(
                                    egui::pos2(0.0, 0.0),
                                    egui::pos2(1.0, 1.0),
                                ),
                                egui::Color32::WHITE,
                            );
                            if index == self.page {
                                ui.painter().rect_stroke(
                                    rect.expand(1.0),
                                    egui::CornerRadius::same(2),
                                    egui::Stroke::new(2.0, p.accent),
                                    egui::StrokeKind::Inside,
                                );
                            }
                            ui.painter().text(
                                egui::pos2(rect.left() + 4.0, rect.bottom() - 2.0),
                                egui::Align2::LEFT_BOTTOM,
                                format!("{}", index + 1),
                                egui::FontId::proportional(10.0),
                                p.txt2,
                            );
                            if response.drag_started() {
                                self.ppt_thumb_drag = Some(index);
                                self.ppt_thumb_target = Some(index);
                            }
                            if self.ppt_thumb_drag.is_some() {
                                if let Some(pos) = ui.ctx().pointer_interact_pos() {
                                    if rect.expand2(egui::vec2(0.0, 3.0)).contains(pos) {
                                        self.ppt_thumb_target = Some(index);
                                    }
                                }
                                ui.painter().line_segment(
                                    [rect.left_top(), rect.right_top()],
                                    egui::Stroke::new(2.0, p.accent),
                                );
                            }
                            if response.drag_stopped() {
                                if let (Some(from), Some(to)) = (
                                    self.ppt_thumb_drag.take(),
                                    self.ppt_thumb_target.take(),
                                ) {
                                    if from != to {
                                        self.move_ppt_slide_to(from, to);
                                    }
                                }
                            }
                            let clicked = response.clicked();
                            let mut action: Option<PptAction> = None;
                            response.context_menu(|ui| {
                                if ui.button("新建幻灯片").clicked() {
                                    action = Some(PptAction::New);
                                    ui.close_menu();
                                }
                                if ui.button("复制幻灯片").clicked() {
                                    action = Some(PptAction::Duplicate);
                                    ui.close_menu();
                                }
                                if ui.button("删除幻灯片").clicked() {
                                    action = Some(PptAction::Delete);
                                    ui.close_menu();
                                }
                                ui.separator();
                                if ui.button("向上移动").clicked() {
                                    action = Some(PptAction::MoveUp);
                                    ui.close_menu();
                                }
                                if ui.button("向下移动").clicked() {
                                    action = Some(PptAction::MoveDown);
                                    ui.close_menu();
                                }
                            });
                            if clicked {
                                self.page = index;
                                self.texture = None;
                                self.pending = None;
                                self.message = None;
                                self.load_ppt_stories();
                            }
                            if let Some(action) = action {
                                self.page = index;
                                self.ppt_action(action);
                                break;
                            }
                            ui.add_space(6.0);
                        }
                    });
                });
            });
    }

    fn read_table_cell(&mut self) {
        match table_cell_text(&self.source, self.table_index, self.table_row, self.table_col) {
            Ok(text) => {
                self.cell_text = text;
                self.edit_status = Some("已读取单元格".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("读取单元格失败：{e}")),
        }
    }

    fn remove_ppt_shape(&mut self) {
        self.apply_ppt_shape_op("已删除对象", |deck, slide, info| {
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.remove_shape(&ctx, slide, &info.id)
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    fn resize_ppt_shape(&mut self, factor: f64) {
        self.apply_ppt_shape_op("已缩放对象", move |deck, slide, info| {
            let rect = betteroffice_pptx::ShapeRect {
                x: info.x,
                y: info.y,
                width: ((info.width as f64 * factor) as i64).max(100_000),
                height: ((info.height as f64 * factor) as i64).max(100_000),
            };
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_shape_rect(&ctx, slide, &info.id, rect)
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    fn resize_ppt_shape_corner(&mut self, corner: u8, dx: i64, dy: i64) {
        self.apply_ppt_shape_op("已缩放对象", move |deck, slide, info| {
            let (mut x, mut y, mut width, mut height) =
                (info.x, info.y, info.width, info.height);
            match corner {
                0 => {
                    x += dx;
                    y += dy;
                    width -= dx;
                    height -= dy;
                }
                1 => {
                    y += dy;
                    width += dx;
                    height -= dy;
                }
                2 => {
                    x += dx;
                    width -= dx;
                    height += dy;
                }
                _ => {
                    width += dx;
                    height += dy;
                }
            }
            let rect = betteroffice_pptx::ShapeRect {
                x,
                y,
                width: width.max(100_000),
                height: height.max(100_000),
            };
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_shape_rect(&ctx, slide, &info.id, rect)
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    fn resize_ppt_shape_to(&mut self, width: i64, height: i64) {
        self.apply_ppt_shape_op("已缩放对象", move |deck, slide, info| {
            let rect = betteroffice_pptx::ShapeRect {
                x: info.x,
                y: info.y,
                width: width.max(100_000),
                height: height.max(100_000),
            };
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_shape_rect(&ctx, slide, &info.id, rect)
                .map(|_| ())
                .map_err(|e| e.to_string())
        });
    }

    pub fn save(&mut self, path: &Path) -> Result<(), String> {
        let bytes = match &self.doc {
            Doc::Docx(doc) => doc.save().map_err(|e| e.to_string()),
            Doc::Xlsx(book) => book.save().map_err(|e| e.to_string()),
            Doc::Pptx(deck) => deck.save().map_err(|e| e.to_string()),
        }
        .map_err(|e| format!("保存失败：{e}"))?;
        std::fs::write(path, bytes).map_err(|e| format!("写入失败：{e}"))?;
        self.dirty = false;
        self.edit_status = Some("已保存".to_owned());
        Ok(())
    }

    pub fn save_as(&mut self, current: &Path) {
        let ext = current
            .extension()
            .and_then(|ext| ext.to_str())
            .unwrap_or("dat")
            .to_owned();
        let Some(path) = rfd::FileDialog::new()
            .add_filter(ext.to_uppercase(), &[ext.as_str()])
            .set_file_name(
                current
                    .file_name()
                    .and_then(|name| name.to_str())
                    .unwrap_or("FileMeow"),
            )
            .save_file()
        else {
            return;
        };
        match self.save(&path) {
            Ok(()) => {
                self.saved_as = Some(path.clone());
                self.edit_status = Some(format!("已另存为 {}", path.display()));
            }
            Err(e) => self.edit_status = Some(format!("另存为失败：{e}")),
        }
    }

    fn save_ppt_notes(&mut self) {
        let notes = self.ppt_notes.clone();
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            deck.set_slide_notes(&ctx, slide_id, &notes)
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.edit_status = Some("备注已更新，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("保存备注失败：{e}")),
        }
    }

    fn split_table_cell(&mut self) {
        let (table, row, col) = (self.table_index, self.table_row, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_split_cell(&self.source, table, row, col) {
            Ok(bytes) => self.install_docx(bytes, "已拆分单元格，记得保存"),
            Err(e) => self.edit_status = Some(format!("拆分失败：{e}")),
        }
    }

    fn split_table_down(&mut self) {
        let (table, row, col) = (self.table_index, self.table_row, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_split_down(&self.source, table, row, col) {
            Ok(bytes) => self.install_docx(bytes, "已取消纵向合并，记得保存"),
            Err(e) => self.edit_status = Some(format!("纵向拆分失败：{e}")),
        }
    }

    fn texture(
        &mut self,
        ctx: &egui::Context,
        tab_id: u64,
    ) -> Option<(egui::TextureId, egui::Vec2)> {
        if let Some((tex, size, index)) = &self.texture {
            if *index == self.page {
                return Some((tex.id(), *size));
            }
        }
        let png = match self.pending.take() {
            Some((index, bytes)) if index == self.page => bytes,
            other => {
                self.pending = other;
                match self.render(self.page, 1.5) {
                    Ok(bytes) => bytes,
                    Err(e) => {
                        self.message = Some(e);
                        return None;
                    }
                }
            }
        };
        match image::load_from_memory(&png) {
                Ok(img) => {
                    let rgba = img.to_rgba8();
                    let w = rgba.width() as usize;
                    let h = rgba.height() as usize;
                    let color = egui::ColorImage::from_rgba_unmultiplied([w, h], rgba.as_raw());
                    let tex = ctx.load_texture(
                        format!("office-{tab_id}-{}-{}", self.page, self.kind_label()),
                        color,
                        egui::TextureOptions::LINEAR,
                    );
                    let size = egui::vec2(w as f32, h as f32);
                    self.texture = Some((tex, size, self.page));
                    self.message = None;
                    Some((self.texture.as_ref()?.0.id(), size))
                }
                Err(e) => {
                    self.message = Some(format!("预览解码失败：{e}"));
                    None
                }
        }
    }

    fn write_table_cell(&mut self) {
        let text = self.cell_text.clone();
        let (table, row, col) = (self.table_index, self.table_row, self.table_col);
        self.undo.push(self.source.clone());
        self.redo.clear();
        match patch_docx_table_cell(&self.source, table, row, col, &text) {
            Ok(bytes) => self.install_docx(bytes, "单元格已更新，记得保存"),
            Err(e) => self.edit_status = Some(format!("写入单元格失败：{e}")),
        }
    }

    fn zorder_ppt_shape(&mut self, front: bool) {
        self.apply_ppt_shape_op("已调整层级", move |deck, slide, info| {
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            if front {
                deck.bring_shape_forward(&ctx, slide, &info.id)
            } else {
                deck.send_shape_backward(&ctx, slide, &info.id)
            }
            .map(|_| ())
            .map_err(|e| e.to_string())
        });
    }

    fn apply_ppt_shape_op<F>(&mut self, status: &str, op: F)
    where
        F: FnOnce(
            &betteroffice_pptx::Presentation,
            &str,
            &PptShapeInfo,
        ) -> Result<(), String>,
    {
        let Some(info) = self.ppt_shapes.get(self.ppt_shape_index).cloned() else {
            self.edit_status = Some("请先选择对象".to_owned());
            return;
        };
        if !self.ppt_drag_active {
            self.push_ppt_undo();
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            op(deck, slide, &info)
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some(status.to_owned());
            }
            Err(e) => self.edit_status = Some(format!("操作失败：{e}")),
        }
    }

    fn add_ppt_picture_from(&mut self, path: &Path) {
        self.push_ppt_undo();
        let bytes = match std::fs::read(path) {
            Ok(bytes) => bytes,
            Err(e) => {
                self.edit_status = Some(format!("读取图片失败：{e}"));
                return;
            }
        };
        let image = match image::load_from_memory(&bytes) {
            Ok(image) => image,
            Err(e) => {
                self.edit_status = Some(format!("图片解码失败：{e}"));
                return;
            }
        };
        let ext = path
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("png")
            .to_ascii_lowercase();
        let content_type = match ext.as_str() {
            "png" => "image/png",
            "jpg" | "jpeg" => "image/jpeg",
            "gif" => "image/gif",
            "bmp" => "image/bmp",
            _ => "image/png",
        }
        .to_owned();
        let max_w = 4_572_000i64;
        let max_h = 3_429_000i64;
        let (mut width, mut height) = (
            i64::from(image.width()) * 9525,
            i64::from(image.height()) * 9525,
        );
        if width > max_w {
            height = height * max_w / width.max(1);
            width = max_w;
        }
        if height > max_h {
            width = width * max_h / height.max(1);
            height = max_h;
        }
        let result: Result<(), String> = (|| {
            let Doc::Pptx(deck) = &self.doc else {
                return Err("当前不是 PPTX 文档".to_owned());
            };
            let ids = deck.slide_ids().map_err(|e| e.to_string())?;
            let slide_id = ids.get(self.page).ok_or("找不到当前幻灯片")?;
            let ctx = betteroffice_pptx::EditCtx::local("FileMeow");
            let draft = betteroffice_pptx::PictureDraft {
                name: "FileMeow Picture".to_owned(),
                rect: betteroffice_pptx::ShapeRect {
                    x: 914_400,
                    y: 914_400,
                    width,
                    height,
                },
                content_type,
                media_bytes: bytes,
            };
            deck.add_picture(&ctx, slide_id, &draft)
                .map(|_| ())
                .map_err(|e| e.to_string())
        })();
        match result {
            Ok(()) => {
                self.dirty = true;
                self.texture = None;
                self.pending = None;
                self.thumbs_dirty = true;
                self.load_ppt_stories();
                self.edit_status = Some("已插入图片，记得保存".to_owned());
            }
            Err(e) => self.edit_status = Some(format!("插入图片失败：{e}")),
        }
    }

    fn add_ppt_media_path(&mut self, path: std::path::PathBuf, video: bool) {
        if video {
            self.add_ppt_video_path(path);
        } else {
            self.add_ppt_audio_path(path);
        }
    }

    pub fn take_saved_as(&mut self) -> Option<std::path::PathBuf> {
        self.saved_as.take()
    }

    pub fn start_slideshow(&mut self) {
        self.presenting = true;
        self.present_start = Some(std::time::Instant::now());
    }

    pub fn set_present_step(&mut self, step: usize) {
        self.ppt_start_step = step;
    }

    pub fn start_presenter(&mut self) {
        self.presenter_mode = true;
    }

    fn render(&self, index: usize, scale: f32) -> Result<Vec<u8>, String> {
        let options = betteroffice_docx::RenderOptions {
            scale,
            ..Default::default()
        };
        match &self.doc {
            Doc::Docx(doc) => doc
                .render_png(
                    betteroffice_docx::PngTarget { page: index },
                    &options,
                )
                .map(|rendered| rendered.bytes)
                .map_err(|e| format!("渲染 DOCX 失败：{e}")),
            Doc::Xlsx(book) => book
                .render_png(
                    betteroffice_xlsx::PngTarget::UsedRange {
                        sheet: betteroffice_xlsx::SheetId(index as u32),
                    },
                    &betteroffice_xlsx::RenderOptions {
                        scale,
                        ..Default::default()
                    },
                )
                .map(|rendered| rendered.bytes)
                .map_err(|e| format!("渲染 XLSX 失败：{e}")),
            Doc::Pptx(deck) => deck
                .render_png(
                    betteroffice_pptx::PngTarget { slide: index },
                    &betteroffice_pptx::RenderOptions {
                        scale,
                        ..Default::default()
                    },
                )
                .map(|rendered| rendered.bytes)
                .map_err(|e| format!("渲染 PPTX 失败：{e}")),
        }
    }

    fn render_ppt_hidden(
        &self,
        ctx: &egui::Context,
        hidden: &std::collections::HashSet<String>,
        tab_id: u64,
    ) -> Option<(egui::TextureHandle, egui::Vec2, Vec<u8>)> {
        let Doc::Pptx(deck) = &self.doc else {
            return None;
        };
        let bytes = deck.save().ok()?;
        let part = deck.slides().get(self.page)?.part_path.clone();
        let mut slide = read_zip_entry(&bytes, &part).ok()??;
        for tag in ["<p:sp>", "<p:pic>", "<p:graphicFrame>"] {
            let close_tag = format!("</{}>", &tag[1..tag.len() - 1]);
            let mut search = 0usize;
            while let Some(relative) = slide[search..].find(tag) {
                let start = search + relative;
                let Some(close) = slide[start..].find(&close_tag) else {
                    break;
                };
                let end = start + close + close_tag.len();
                let block = &slide[start..end];
                let id = block
                    .find("<p:cNvPr id=\"")
                    .and_then(|id_start| {
                        let value = id_start + "<p:cNvPr id=\"".len();
                        let quote = block[value..].find('"')?;
                        Some(block[value..value + quote].to_owned())
                    })
                    .unwrap_or_default();
                if hidden.contains(&id) {
                    slide.replace_range(start..end, "");
                    search = start;
                } else {
                    search = end;
                }
            }
        }
        let patched = rewrite_docx_with_additions(
            &bytes,
            &[(part, slide)],
            &[],
        )
        .ok()?;
        let temp = betteroffice_pptx::Presentation::open(&patched).ok()?;
        let options = betteroffice_pptx::RenderOptions {
            scale: 1.5,
            ..Default::default()
        };
        let png = temp
            .render_png(
                betteroffice_pptx::PngTarget { slide: self.page },
                &options,
            )
            .ok()?
            .bytes;
        let image = image::load_from_memory(&png).ok()?.to_rgba8();
        let width = image.width() as usize;
        let height = image.height() as usize;
        let color =
            egui::ColorImage::from_rgba_unmultiplied([width, height], image.as_raw());
        let handle = ctx.load_texture(
            format!(
                "office-anim-{tab_id}-{}-{}",
                self.page, self.ppt_reveal_step
            ),
            color,
            egui::TextureOptions::LINEAR,
        );
        Some((handle, egui::vec2(width as f32, height as f32), png))
    }

    fn slideshow_texture(
        &mut self,
        ctx: &egui::Context,
        tab_id: u64,
    ) -> Option<(egui::TextureId, egui::Vec2)> {
        if self.ppt_anim_page != self.page {
            self.refresh_ppt_animation();
        }
        if self.ppt_anim_steps.is_empty() {
            return self.texture(ctx, tab_id);
        }
        if let Some((handle, size, page, step)) = &self.anim_texture {
            if *page == self.page && *step == self.ppt_reveal_step {
                return Some((handle.id(), *size));
            }
        }
        let hidden: std::collections::HashSet<String> = self
            .ppt_anim_steps
            .iter()
            .skip(self.ppt_reveal_step)
            .flatten()
            .cloned()
            .collect();
        if hidden.is_empty() {
            return self.texture(ctx, tab_id);
        }
        let (handle, size, png) = self.render_ppt_hidden(ctx, &hidden, tab_id)?;
        let id = handle.id();
        self.anim_current_png = Some(png);
        self.anim_texture = Some((handle, size, self.page, self.ppt_reveal_step));
        Some((id, size))
    }

    fn presenter_next_texture(
        &mut self,
        ctx: &egui::Context,
    ) -> Option<(egui::TextureHandle, egui::Vec2)> {
        let next = self.page + 1;
        if next >= self.count {
            return None;
        }
        if let Some((handle, page)) = &self.presenter_next {
            if *page == next {
                return Some((handle.clone(), egui::vec2(handle.size()[0] as f32, handle.size()[1] as f32)));
            }
        }
        let png = self.render(next, 1.0).ok()?;
        let image = image::load_from_memory(&png).ok()?.to_rgba8();
        let size = egui::vec2(image.width() as f32, image.height() as f32);
        let color = egui::ColorImage::from_rgba_unmultiplied(
            [image.width() as usize, image.height() as usize],
            image.as_raw(),
        );
        let handle = ctx.load_texture(
            format!("presenter-next-{}", next),
            color,
            egui::TextureOptions::LINEAR,
        );
        self.presenter_next = Some((handle.clone(), next));
        Some((handle, size))
    }

    fn slideshow_texture_handle(
        &mut self,
        ctx: &egui::Context,
        tab_id: u64,
    ) -> Option<(egui::TextureHandle, egui::Vec2)> {
        let (id, size) = self.slideshow_texture(ctx, tab_id)?;
        if let Some((handle, cached_size, _, _)) = &self.anim_texture {
            if handle.id() == id {
                return Some((handle.clone(), *cached_size));
            }
        }
        if let Some((handle, cached_size, _)) = &self.texture {
            if handle.id() == id {
                return Some((handle.clone(), *cached_size));
            }
        }
        None
    }

    fn ensure_anim_overlay(&mut self, ctx: &egui::Context) -> bool {
        if self.anim_overlay.is_some() {
            return true;
        }
        let (Some(old_png), Some(new_png)) =
            (self.anim_prev_png.as_ref(), self.anim_current_png.as_ref())
        else {
            return false;
        };
        let Ok(old_image) = image::load_from_memory(old_png) else {
            return false;
        };
        let Ok(new_image) = image::load_from_memory(new_png) else {
            return false;
        };
        let old = old_image.to_rgba8();
        let new = new_image.to_rgba8();
        if old.dimensions() != new.dimensions() {
            return false;
        }
        let mut overlay = image::RgbaImage::new(new.width(), new.height());
        for (x, y, pixel) in new.enumerate_pixels() {
            if pixel != old.get_pixel(x, y) {
                overlay.put_pixel(x, y, *pixel);
            }
        }
        let color = egui::ColorImage::from_rgba_unmultiplied(
            [overlay.width() as usize, overlay.height() as usize],
            overlay.as_raw(),
        );
        self.anim_overlay = Some(ctx.load_texture(
            "ppt-anim-overlay",
            color,
            egui::TextureOptions::LINEAR,
        ));
        true
    }

    fn change_ppt_page(
        &mut self,
        ctx: &egui::Context,
        tab_id: u64,
        forward: bool,
    ) {
        if forward {
            if self.page + 1 >= self.count {
                return;
            }
        } else if self.page == 0 {
            return;
        }
        let old_frame = self.slideshow_texture_handle(ctx, tab_id);
        if forward {
            self.page += 1;
        } else {
            self.page -= 1;
        }
        self.texture = None;
        self.pending = None;
        self.anim_prev = old_frame;
        self.anim_prev_png = None;
        self.anim_current_png = None;
        self.anim_overlay = None;
        self.page_transition = self.anim_prev.is_some();
        self.anim_fade_start = if self.page_transition {
            Some(std::time::Instant::now())
        } else {
            None
        };
        self.presenter_next = None;
        self.ppt_advance_deadline = None;
        self.refresh_ppt_animation();
    }

    fn schedule_slide_advance(&mut self) {
        self.ppt_advance_deadline = None;
        if self.ppt_reveal_step < self.ppt_anim_steps.len() {
            return;
        }
        if let Some(seconds) = self.ppt_slide_advance {
            self.ppt_advance_deadline = Some(
                std::time::Instant::now()
                    + std::time::Duration::from_secs_f32(seconds),
            );
        }
    }

    fn schedule_ppt_auto(&mut self) {
        self.ppt_auto_deadline = None;
        let next = self.ppt_reveal_step;
        if next < self.ppt_anim_auto.len()
            && self.ppt_anim_auto[next]
            && next < self.ppt_anim_steps.len()
        {
            let delay = self
                .ppt_anim_auto_delay
                .get(next)
                .copied()
                .unwrap_or(0.3)
                .clamp(0.05, 10.0);
            self.ppt_auto_deadline = Some(
                std::time::Instant::now()
                    + std::time::Duration::from_secs_f32(delay),
            );
        }
    }

    fn slideshow(&mut self, ctx: &egui::Context, tab_id: u64) {
        let screen = ctx.screen_rect();
        let painter = ctx.layer_painter(egui::LayerId::new(
            egui::Order::Foreground,
            egui::Id::new("slideshow-layer"),
        ));
        painter.rect_filled(screen, egui::CornerRadius::ZERO, egui::Color32::BLACK);
        let mut control_next = false;
        let mut control_prev = false;
        let mut control_exit = false;
        if self.ppt_anim_page != self.page {
            self.refresh_ppt_animation();
        }
        if let Some(deadline) = self.ppt_auto_deadline {
            if std::time::Instant::now() >= deadline
                && self.ppt_reveal_step < self.ppt_anim_steps.len()
            {
                if let Some(pair) = self.slideshow_texture_handle(ctx, tab_id) {
                    self.anim_prev = Some(pair);
                    self.anim_fade_start = Some(std::time::Instant::now());
                }
                self.ppt_reveal_step += 1;
                self.anim_texture = None;
                self.anim_overlay = None;
                self.page_transition = false;
                self.ppt_auto_deadline = None;
                self.schedule_ppt_auto();
                self.schedule_slide_advance();
            }
        }
        if let Some(deadline) = self.ppt_advance_deadline {
            if std::time::Instant::now() >= deadline
                && self.ppt_reveal_step >= self.ppt_anim_steps.len()
            {
                self.change_ppt_page(ctx, tab_id, true);
            }
        }
        if self.presenter_mode {
            let left_width = screen.width() * 0.68;
            if self.presenter_black {
                let area = egui::Rect::from_min_max(
                    screen.min + egui::vec2(16.0, 24.0),
                    egui::pos2(left_width - 16.0, screen.bottom() - 60.0),
                );
                painter.rect_filled(area, egui::CornerRadius::ZERO, egui::Color32::BLACK);
                painter.text(
                    area.center(),
                    egui::Align2::CENTER_CENTER,
                    "黑屏中",
                    egui::FontId::proportional(28.0),
                    egui::Color32::from_gray(120),
                );
            } else if let Some((texture, size)) = self.slideshow_texture(ctx, tab_id) {
                let area = egui::Rect::from_min_max(
                    screen.min + egui::vec2(16.0, 24.0),
                    egui::pos2(left_width - 16.0, screen.bottom() - 60.0),
                );
                let scale = (area.width() / size.x).min(area.height() / size.y);
                painter.image(
                    texture,
                    egui::Rect::from_center_size(area.center(), size * scale),
                    egui::Rect::from_min_max(egui::pos2(0.0, 0.0), egui::pos2(1.0, 1.0)),
                    egui::Color32::WHITE,
                );
            }
            let panel = egui::Rect::from_min_max(
                egui::pos2(left_width + 8.0, 24.0),
                screen.max - egui::vec2(16.0, 40.0),
            );
            painter.rect_filled(panel, egui::CornerRadius::same(8), egui::Color32::from_rgb(24, 26, 32));
            painter.text(
                panel.min + egui::vec2(16.0, 14.0),
                egui::Align2::LEFT_TOP,
                "下一页",
                egui::FontId::proportional(13.0),
                egui::Color32::from_gray(170),
            );
            let thumb_area = egui::Rect::from_min_max(
                panel.min + egui::vec2(16.0, 38.0),
                egui::pos2(panel.right() - 16.0, panel.min.y + panel.height() * 0.32),
            );
            if let Some((handle, size)) = self.presenter_next_texture(ctx) {
                let scale = (thumb_area.width() / size.x).min(thumb_area.height() / size.y);
                painter.image(
                    handle.id(),
                    egui::Rect::from_center_size(thumb_area.center(), size * scale),
                    egui::Rect::from_min_max(egui::pos2(0.0, 0.0), egui::pos2(1.0, 1.0)),
                    egui::Color32::WHITE,
                );
            } else {
                painter.text(
                    thumb_area.center(),
                    egui::Align2::CENTER_CENTER,
                    "已是最后一页",
                    egui::FontId::proportional(13.0),
                    egui::Color32::from_gray(140),
                );
            }
            let notes_top = thumb_area.bottom() + 18.0;
            painter.text(
                egui::pos2(panel.left() + 16.0, notes_top),
                egui::Align2::LEFT_TOP,
                "备注",
                egui::FontId::proportional(13.0),
                egui::Color32::from_gray(170),
            );
            let mut lines = Vec::new();
            for line in self.ppt_notes.lines() {
                let chars: Vec<char> = line.chars().collect();
                if chars.is_empty() {
                    lines.push(String::new());
                } else {
                    for chunk in chars.chunks(20) {
                        lines.push(chunk.iter().collect());
                    }
                }
                if lines.len() >= 14 {
                    break;
                }
            }
            for (index, line) in lines.iter().enumerate() {
                painter.text(
                    egui::pos2(panel.left() + 16.0, notes_top + 24.0 + index as f32 * 20.0),
                    egui::Align2::LEFT_TOP,
                    line,
                    egui::FontId::proportional(14.0),
                    egui::Color32::from_gray(220),
                );
            }
            let elapsed = self
                .present_start
                .map(|start| start.elapsed().as_secs())
                .unwrap_or(0);
            painter.text(
                screen.min + egui::vec2(20.0, 8.0),
                egui::Align2::LEFT_TOP,
                format!(
                    "{:02}:{:02}  P 退出演讲者视图  Esc 退出放映",
                    elapsed / 60,
                    elapsed % 60
                ),
                egui::FontId::proportional(12.0),
                egui::Color32::from_gray(180),
            );
            egui::Area::new(egui::Id::new("presenter-controls"))
                .order(egui::Order::Tooltip)
                .anchor(egui::Align2::CENTER_BOTTOM, egui::vec2(0.0, -14.0))
                .show(ctx, |ui| {
                    egui::Frame::popup(ui.style()).show(ui, |ui| {
                        ui.horizontal(|ui| {
                            if ui.button("上一页").clicked() {
                                control_prev = true;
                            }
                            if ui.button("下一页").clicked() {
                                control_next = true;
                            }
                            if ui
                                .button(if self.presenter_black {
                                    "显示画面"
                                } else {
                                    "黑屏"
                                })
                                .clicked()
                            {
                                self.presenter_black = !self.presenter_black;
                            }
                            if ui.button("结束放映").clicked() {
                                control_exit = true;
                            }
                            ui.label(format!(
                                "第 {} / {} 页",
                                self.page + 1,
                                self.count.max(1)
                            ));
                        });
                    });
                });
        } else if let Some((texture, size)) = self.slideshow_texture(ctx, tab_id) {
            let draw_rect = |size: egui::Vec2| {
                let scale = (screen.width() * 0.98 / size.x)
                    .min(screen.height() * 0.98 / size.y);
                egui::Rect::from_center_size(screen.center(), size * scale)
            };
            let prev = self.anim_prev.clone();
            let fade = self.anim_fade_start;
            if let (Some((prev_handle, prev_size)), Some(start)) = (prev, fade) {
                let duration = self
                    .ppt_anim_durations
                    .get(self.ppt_reveal_step.saturating_sub(1))
                    .copied()
                    .unwrap_or(0.3);
                let progress =
                    (start.elapsed().as_secs_f32() / duration.max(0.05)).clamp(0.0, 1.0);
                painter.image(
                    prev_handle.id(),
                    draw_rect(prev_size),
                    egui::Rect::from_min_max(
                        egui::pos2(0.0, 0.0),
                        egui::pos2(1.0, 1.0),
                    ),
                    egui::Color32::WHITE,
                );
                let overlay = if self.ensure_anim_overlay(ctx) {
                    self.anim_overlay.clone()
                } else {
                    None
                };
                if let Some(overlay) = overlay {
                    let base = draw_rect(size);
                    let alpha = egui::Color32::from_white_alpha((progress * 255.0) as u8);
                    if self.ppt_anim_effect == "wipe" {
                        let (reveal, uv) = match self.ppt_anim_direction.as_str() {
                            "right" => (
                                egui::Rect::from_min_max(
                                    egui::pos2(
                                        base.right() - base.width() * progress,
                                        base.top(),
                                    ),
                                    base.right_bottom(),
                                ),
                                egui::Rect::from_min_max(
                                    egui::pos2(1.0 - progress, 0.0),
                                    egui::pos2(1.0, 1.0),
                                ),
                            ),
                            "up" => (
                                egui::Rect::from_min_max(
                                    egui::pos2(
                                        base.left(),
                                        base.bottom() - base.height() * progress,
                                    ),
                                    base.right_bottom(),
                                ),
                                egui::Rect::from_min_max(
                                    egui::pos2(0.0, 1.0 - progress),
                                    egui::pos2(1.0, 1.0),
                                ),
                            ),
                            "down" => (
                                egui::Rect::from_min_max(
                                    base.left_top(),
                                    egui::pos2(
                                        base.right(),
                                        base.top() + base.height() * progress,
                                    ),
                                ),
                                egui::Rect::from_min_max(
                                    egui::pos2(0.0, 0.0),
                                    egui::pos2(1.0, progress),
                                ),
                            ),
                            _ => (
                                egui::Rect::from_min_max(
                                    base.left_top(),
                                    egui::pos2(
                                        base.left() + base.width() * progress,
                                        base.bottom(),
                                    ),
                                ),
                                egui::Rect::from_min_max(
                                    egui::pos2(0.0, 0.0),
                                    egui::pos2(progress, 1.0),
                                ),
                            ),
                        };
                        painter.image(
                            overlay.id(),
                            reveal,
                            uv,
                            egui::Color32::WHITE,
                        );
                    } else if self.ppt_anim_effect == "fly" {
                        let offset = if self.ppt_anim_direction == "up" {
                            egui::vec2(0.0, base.height() * 0.18 * (1.0 - progress))
                        } else {
                            egui::vec2(base.width() * 0.18 * (1.0 - progress), 0.0)
                        };
                        let rect = base.translate(offset);
                        painter.image(
                            overlay.id(),
                            rect,
                            egui::Rect::from_min_max(
                                egui::pos2(0.0, 0.0),
                                egui::pos2(1.0, 1.0),
                            ),
                            alpha,
                        );
                    } else {
                        let scale = 0.94 + 0.06 * progress;
                        let rect = egui::Rect::from_center_size(
                            base.center(),
                            base.size() * scale,
                        );
                        painter.image(
                            overlay.id(),
                            rect,
                            egui::Rect::from_min_max(
                                egui::pos2(0.0, 0.0),
                                egui::pos2(1.0, 1.0),
                            ),
                            alpha,
                        );
                    }
                } else {
                    painter.image(
                        texture,
                        draw_rect(size),
                        egui::Rect::from_min_max(
                            egui::pos2(0.0, 0.0),
                            egui::pos2(1.0, 1.0),
                        ),
                        egui::Color32::from_white_alpha((progress * 255.0) as u8),
                    );
                }
                if progress >= 1.0 {
                    self.anim_fade_start = None;
                    self.anim_prev = None;
                    self.anim_overlay = None;
                    self.anim_prev_png = None;
                    self.anim_current_png = None;
                    self.page_transition = false;
                }
            } else {
                painter.image(
                    texture,
                    draw_rect(size),
                    egui::Rect::from_min_max(
                        egui::pos2(0.0, 0.0),
                        egui::pos2(1.0, 1.0),
                    ),
                    egui::Color32::WHITE,
                );
            }
        }
        painter.text(
            egui::pos2(screen.right() - 18.0, screen.bottom() - 16.0),
            egui::Align2::RIGHT_BOTTOM,
            format!("{}/{}  Esc 退出", self.page + 1, self.count.max(1)),
            egui::FontId::proportional(12.0),
            egui::Color32::from_gray(180),
        );
        let pointer_over_controls = ctx.is_pointer_over_area();
        let (mut next, mut prev, mut exit, toggle_presenter, toggle_black) = ctx.input(|i| {
            (
                i.key_pressed(egui::Key::ArrowRight)
                    || i.key_pressed(egui::Key::Space)
                    || (i.pointer.primary_clicked() && !pointer_over_controls),
                i.key_pressed(egui::Key::ArrowLeft)
                    || (i.pointer.secondary_clicked() && !pointer_over_controls),
                i.key_pressed(egui::Key::Escape),
                i.key_pressed(egui::Key::P),
                i.key_pressed(egui::Key::B),
            )
        });
        next = next || control_next;
        prev = prev || control_prev;
        exit = exit || control_exit;
        if toggle_black {
            self.presenter_black = !self.presenter_black;
        }
        if toggle_presenter {
            self.presenter_mode = !self.presenter_mode;
            self.presenter_next = None;
            if self.presenter_mode && self.present_start.is_none() {
                self.present_start = Some(std::time::Instant::now());
            }
        }
        if next {
            if self.ppt_reveal_step < self.ppt_anim_steps.len() {
                if let Some(pair) = self.slideshow_texture_handle(ctx, tab_id) {
                    self.anim_prev = Some(pair);
                    self.anim_fade_start = Some(std::time::Instant::now());
                }
                self.ppt_reveal_step += 1;
                self.anim_texture = None;
                self.anim_overlay = None;
                self.page_transition = false;
                self.schedule_ppt_auto();
                self.schedule_slide_advance();
            } else if self.page + 1 < self.count {
                self.change_ppt_page(ctx, tab_id, true);
            }
        }
        if prev && self.page > 0 {
            self.change_ppt_page(ctx, tab_id, false);
        }
        if exit {
            self.presenting = false;
            self.presenter_mode = false;
            self.present_start = None;
            self.presenter_next = None;
            self.presenter_black = false;
            self.ppt_auto_deadline = None;
            self.ppt_advance_deadline = None;
            self.ppt_anim_page = usize::MAX;
            self.anim_texture = None;
            ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(false));
        }
        ctx.request_repaint();
    }

    pub fn ui(
        &mut self,
        ui: &mut egui::Ui,
        ctx: &egui::Context,
        p: &Palette,
        path: &Path,
        tab_id: u64,
    ) {
        self.maybe_autosave(path);
        if self.presenting {
            self.slideshow(ctx, tab_id);
            return;
        }
        if matches!(self.doc, Doc::Pptx(_)) {
            self.ppt_ribbon(ui, ctx, p, path);
            self.ppt_dialog_window(ctx, p);
            self.ppt_editor_window(ctx, p);
            if let Some(message) = &self.message {
                ui.horizontal(|ui| {
                    ui.add_space(12.0);
                    ui.label(egui::RichText::new(message).size(11.5).color(p.red));
                });
            }
            let avail = ui.available_size();
            let canvas_h = (avail.y - 96.0 - 28.0 - 6.0).max(160.0);
            ui.allocate_ui_with_layout(
                egui::vec2(avail.x, canvas_h),
                egui::Layout::left_to_right(egui::Align::Min),
                |ui| {
                    self.ppt_sidebar(ui, ctx, p);
                    ui.separator();
                    self.office_canvas(ui, ctx, p, tab_id);
                },
            );
            self.ppt_notes_pane(ui, p);
            self.ppt_status_bar(ui, ctx, p, tab_id);
            return;
        }
        let bar = ui
            .allocate_exact_size(egui::vec2(ui.available_width(), 34.0), egui::Sense::hover())
            .0;
        ui.painter().rect_filled(bar, egui::CornerRadius::ZERO, p.panel);
        ui.painter().line_segment(
            [bar.left_bottom(), bar.right_bottom()],
            egui::Stroke::new(1.0, p.line),
        );
        let mut x = bar.left() + 10.0;
        let prev = RectButton::new(ui, p, x, bar.top() + 6.0, 54.0, "上一页");
        x += 58.0;
        let next = RectButton::new(ui, p, x, bar.top() + 6.0, 54.0, "下一页");
        x += 62.0;
        let minus = RectButton::new(ui, p, x, bar.top() + 6.0, 26.0, "-");
        x += 30.0;
        let plus = RectButton::new(ui, p, x, bar.top() + 6.0, 26.0, "+");
        x += 38.0;
        let edit = if self.supports_text_edit() || self.supports_grid_edit() {
            let label = if self.supports_text_edit() {
                "编辑文字"
            } else {
                "编辑表格"
            };
            let b = RectButton::new(ui, p, x, bar.top() + 6.0, 66.0, label);
            x += 72.0;
            Some(b)
        } else {
            None
        };
        if matches!(self.doc, Doc::Pptx(_)) {
            let b = RectButton::new(ui, p, x, bar.top() + 6.0, 50.0, "放映");
            x += 56.0;
            if b.clicked {
                self.presenting = true;
                ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(true));
                ctx.request_repaint();
            }
        }
        let total = if self.count_known {
            format!(" / {}", self.count)
        } else {
            String::new()
        };
        ui.painter().text(
            egui::pos2(x, bar.center().y),
            egui::Align2::LEFT_CENTER,
            format!("{}  第 {}{} 页", self.kind_label(), self.page + 1, total),
            egui::FontId::proportional(11.5),
            p.txt2,
        );

        let icon_size = 26.0;
        let icon_y = bar.center().y - icon_size / 2.0;
        let icon_rect = |offset: f32| {
            egui::Rect::from_min_size(
                egui::pos2(bar.right() - offset - icon_size, icon_y),
                egui::vec2(icon_size, icon_size),
            )
        };
        let print = IconButton::new(ui, p, icon_rect(154.0), OfficeIcon::Print, "打印");
        let saveas = IconButton::new(ui, p, icon_rect(124.0), OfficeIcon::SaveAs, "另存为");
        let export = IconButton::new(ui, p, icon_rect(94.0), OfficeIcon::ExportPdf, "导出 PDF");
        let open = IconButton::new(ui, p, icon_rect(64.0), OfficeIcon::Open, "系统程序打开");
        let reveal = IconButton::new(ui, p, icon_rect(34.0), OfficeIcon::Reveal, "资源管理器显示");

        if prev.clicked && self.page > 0 {
            self.page -= 1;
            self.texture = None;
            self.pending = None;
            self.message = None;
            if self.supports_grid_edit() && self.edit_open {
                self.load_grid();
            }
        }
        if next.clicked {
            let target = self.page + 1;
            if self.count_known && target >= self.count {
                self.message = Some("已经是最后一页".to_owned());
            } else {
                match self.render(target, 1.5) {
                    Ok(bytes) => {
                        self.page = target;
                        self.pending = Some((target, bytes));
                        self.texture = None;
                        self.message = None;
                        if !self.count_known {
                            self.count = target + 1;
                        }
                        if self.supports_grid_edit() && self.edit_open {
                            self.load_grid();
                        }
                    }
                    Err(_) => {
                        self.count = target;
                        self.count_known = true;
                        self.message = Some("已经是最后一页".to_owned());
                    }
                }
            }
        }
        if minus.clicked {
            self.zoom = (self.zoom - 0.15).clamp(0.4, 2.5);
        }
        if plus.clicked {
            self.zoom = (self.zoom + 0.15).clamp(0.4, 2.5);
        }
        if edit.map(|b| b.clicked).unwrap_or(false) {
            self.edit_open = !self.edit_open;
            if self.edit_open {
                self.open_editor();
            }
        }
        if print.response.clicked() {
            crate::util::print_file(path);
        }
        if open.response.clicked() {
            crate::util::open_external(path);
        }
        if export.response.clicked() {
            self.export_pdf();
        }
        if saveas.response.clicked() {
            self.save_as(path);
        }
        if reveal.response.clicked() {
            crate::util::reveal(path);
        }


        if self.edit_open && self.supports_text_edit() {
            egui::Frame::default()
                .fill(p.panel2)
                .stroke(egui::Stroke::new(1.0, p.line))
                .inner_margin(egui::Margin::symmetric(12, 8))
                .show(ui, |ui| {
                    let labels: Vec<String> = self
                        .paragraphs
                        .iter()
                        .map(|(_, text)| {
                            let line = text.lines().next().unwrap_or("");
                            let mut short: String = line.chars().take(28).collect();
                            if line.chars().count() > 28 {
                                short.push('…');
                            }
                            if short.is_empty() {
                                "（空段落）".to_owned()
                            } else {
                                short
                            }
                        })
                        .collect();
                    let mut selected = self.edit_index;
                    ui.horizontal(|ui| {
                        ui.label(
                            egui::RichText::new("段落")
                                .size(11.0)
                                .color(p.muted),
                        );
                        egui::ComboBox::from_id_salt("office-paragraph")
                            .selected_text(format!(
                                "{} / {}",
                                selected + 1,
                                labels.len().max(1)
                            ))
                            .show_ui(ui, |ui| {
                                for (i, label) in labels.iter().enumerate() {
                                    ui.selectable_value(&mut selected, i, label);
                                }
                            });
                        ui.label(
                            egui::RichText::new("只改文字，格式保留")
                                .size(10.5)
                                .color(p.muted),
                        );
                    });
                    if selected != self.edit_index {
                        self.edit_index = selected;
                        self.edit_text = self
                            .paragraphs
                            .get(self.edit_index)
                            .map(|(_, text)| text.clone())
                            .unwrap_or_default();
                        self.refresh_docx_style();
                    }
                    self.docx_format_toolbar(ui, p);
                    if self.docx_advanced {
                    ui.horizontal_wrapped(|ui| {
                        ui.label(egui::RichText::new("书签").size(10.0).color(p.muted));
                        ui.add(
                            egui::TextEdit::singleline(&mut self.docx_bookmark_name)
                                .desired_width(120.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入书签").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_docx_bookmark();
                        }
                        if !self.docx_bookmarks.is_empty() {
                            let labels = self.docx_bookmarks.clone();
                            egui::ComboBox::from_id_salt("docx-bookmarks")
                                .selected_text("已有书签")
                                .width(100.0)
                                .show_ui(ui, |ui| {
                                    for label in labels {
                                        if ui.selectable_label(false, &label).clicked() {
                                            self.docx_bookmark_name = label;
                                        }
                                    }
                                });
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("插入引用").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_cross_reference();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("删除书签").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.delete_docx_bookmark();
                        }
                        ui.add(
                            egui::TextEdit::singleline(&mut self.docx_footnote_text)
                                .hint_text("脚注内容")
                                .desired_width(120.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入脚注").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_docx_footnote();
                        }
                    });
                    ui.horizontal_wrapped(|ui| {
                        if self.docx_sections > 1 {
                            ui.label(
                                egui::RichText::new("节").size(10.0).color(p.muted),
                            );
                            egui::ComboBox::from_id_salt("docx-section")
                                .selected_text(format!(
                                    "第 {} / {} 节",
                                    self.docx_section_index + 1,
                                    self.docx_sections
                                ))
                                .width(90.0)
                                .show_ui(ui, |ui| {
                                    for index in 0..self.docx_sections {
                                        ui.selectable_value(
                                            &mut self.docx_section_index,
                                            index,
                                            format!("第 {} 节", index + 1),
                                        );
                                    }
                                });
                        }
                        for (label, action) in [
                            ("首页不同", "title"),
                            ("奇偶页不同", "oddeven"),
                        ] {
                            let b = egui::Button::new(
                                egui::RichText::new(label).size(10.0).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                if action == "title" {
                                    self.set_docx_title_page();
                                } else {
                                    self.set_docx_odd_even();
                                }
                            }
                        }
                        for (label, action) in [
                            ("取消首页不同", "title"),
                            ("取消奇偶页", "oddeven"),
                        ] {
                            let b = egui::Button::new(
                                egui::RichText::new(label).size(10.0).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                if action == "title" {
                                    self.clear_docx_title_page();
                                } else {
                                    self.clear_docx_odd_even();
                                }
                            }
                        }
                        for (label, action) in [
                            ("A4", PageAction::A4),
                            ("A3", PageAction::A3),
                            ("横向", PageAction::Landscape),
                            ("纵向", PageAction::Portrait),
                            ("页边距+", PageAction::Margin(360)),
                            ("页边距-", PageAction::Margin(-360)),
                        ] {
                            let b = egui::Button::new(
                                egui::RichText::new(label).size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.apply_page_action(action);
                            }
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("分页符").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_page_break();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("分节符").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_section_break();
                        }
                    });
                    ui.horizontal_wrapped(|ui| {
                        for symbol in ["©", "®", "™", "±", "×", "÷", "≤", "≥", "≠", "→", "•", "…"] {
                            let b = egui::Button::new(
                                egui::RichText::new(symbol).size(11.0).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.insert_symbol(symbol);
                            }
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("插入 3×3 表格").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_table();
                        }
                        ui.add(
                            egui::TextEdit::singleline(&mut self.formula_text)
                                .hint_text("公式")
                                .desired_width(100.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入公式").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_formula();
                        }
                        ui.checkbox(
                            &mut self.formula_numbered,
                            egui::RichText::new("编号").size(10.0).color(p.txt2),
                        );
                        for (label, snippet) in [
                            ("分式", "\\frac{}{}"),
                            ("上标", "^{}"),
                            ("下标", "_{}"),
                            ("根号", "\\sqrt{}"),
                            ("求和", "\\sum_{}^{}"),
                            ("矩阵", "\\begin{matrix}a & b \\\\ c & d\\end{matrix}"),
                            ("括号", "\\left( \\right)"),
                            ("α", "\\alpha"),
                        ] {
                            let b = egui::Button::new(
                                egui::RichText::new(label).size(10.0).color(p.txt2),
                            )
                            .fill(p.bg_deep);
                            if ui.add(b).clicked() {
                                self.formula_text.push_str(snippet);
                            }
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("插入目录").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_toc();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("插入图片").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_image();
                        }
                        for (label, kind) in [
                            ("项目符号", ListKind::Bullet),
                            ("编号", ListKind::Number),
                        ] {
                            let b = egui::Button::new(
                                egui::RichText::new(label).size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.apply_list(kind);
                            }
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("取消列表").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.clear_list();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("插入页码").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_page_number();
                        }
                        ui.add(
                            egui::TextEdit::singleline(&mut self.link_url)
                                .hint_text("https://…")
                                .desired_width(150.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        ui.add(
                            egui::TextEdit::singleline(&mut self.link_text)
                                .hint_text("链接文字")
                                .desired_width(100.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入链接").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_hyperlink();
                        }
                        ui.add(
                            egui::TextEdit::singleline(&mut self.comment_text)
                                .hint_text("批注内容")
                                .desired_width(130.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入批注").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_comment();
                        }
                        ui.add(
                            egui::TextEdit::singleline(&mut self.docx_find_text)
                                .hint_text("查找段落")
                                .desired_width(110.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("查找").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.find_next_paragraph();
                        }
                        egui::ComboBox::from_id_salt("docx-header-type")
                            .selected_text(match self.docx_header_type.as_str() {
                                "first" => "首页",
                                "even" => "偶数页",
                                _ => "默认",
                            })
                            .width(72.0)
                            .show_ui(ui, |ui| {
                                for (label, value) in [
                                    ("默认", "default"),
                                    ("首页", "first"),
                                    ("偶数页", "even"),
                                ] {
                                    ui.selectable_value(
                                        &mut self.docx_header_type,
                                        value.to_owned(),
                                        label,
                                    );
                                }
                            });
                        ui.add(
                            egui::TextEdit::singleline(&mut self.header_text)
                                .hint_text("页眉内容")
                                .desired_width(120.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入页眉").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_header();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("删除页眉").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.delete_docx_hf("header");
                        }
                        egui::ComboBox::from_id_salt("docx-footer-type")
                            .selected_text(match self.docx_footer_type.as_str() {
                                "first" => "首页",
                                "even" => "偶数页",
                                _ => "默认",
                            })
                            .width(72.0)
                            .show_ui(ui, |ui| {
                                for (label, value) in [
                                    ("默认", "default"),
                                    ("首页", "first"),
                                    ("偶数页", "even"),
                                ] {
                                    ui.selectable_value(
                                        &mut self.docx_footer_type,
                                        value.to_owned(),
                                        label,
                                    );
                                }
                            });
                        ui.add(
                            egui::TextEdit::singleline(&mut self.footer_text)
                                .hint_text("页脚内容")
                                .desired_width(120.0)
                                .background_color(p.bg_deep)
                                .text_color(p.txt),
                        );
                        let b = egui::Button::new(
                            egui::RichText::new("插入页脚").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_footer();
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("删除页脚").size(10.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.delete_docx_hf("footer");
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("空白页").size(10.5).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            self.insert_blank_page();
                        }
                    });
                    if !self.docx_images.is_empty() {
                        ui.horizontal_wrapped(|ui| {
                            ui.label(egui::RichText::new("图片").size(10.0).color(p.muted));
                            let labels = self.docx_images.clone();
                            egui::ComboBox::from_id_salt("docx-image")
                                .selected_text(
                                    labels
                                        .get(self.docx_image_index)
                                        .cloned()
                                        .unwrap_or_else(|| "图片".to_owned()),
                                )
                                .width(150.0)
                                .show_ui(ui, |ui| {
                                    for (index, label) in labels.iter().enumerate() {
                                        ui.selectable_value(
                                            &mut self.docx_image_index,
                                            index,
                                            label,
                                        );
                                    }
                                });
                            for (label, value) in [
                                ("左", &mut self.docx_crop_l),
                                ("上", &mut self.docx_crop_t),
                                ("右", &mut self.docx_crop_r),
                                ("下", &mut self.docx_crop_b),
                            ] {
                                ui.label(
                                    egui::RichText::new(label).size(10.0).color(p.muted),
                                );
                                ui.add(
                                    egui::DragValue::new(value)
                                        .speed(0.2)
                                        .range(0.0..=90.0)
                                        .suffix("%"),
                                );
                            }
                            ui.label(egui::RichText::new("透明").size(10.0).color(p.muted));
                            ui.add(
                                egui::DragValue::new(&mut self.docx_alpha)
                                    .speed(0.5)
                                    .range(0.0..=100.0)
                                    .suffix("%"),
                            );
                            let b = egui::Button::new(
                                egui::RichText::new("应用图片").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.apply_docx_image_edit();
                            }
                            ui.label(egui::RichText::new("环绕").size(10.0).color(p.muted));
                            for (label, mode) in [
                                ("嵌入", "inline"),
                                ("四周", "square"),
                                ("上下", "top"),
                            ] {
                                let b = egui::Button::new(
                                    egui::RichText::new(label).size(10.0).color(p.txt2),
                                )
                                .fill(p.panel);
                                if ui.add(b).clicked() {
                                    self.apply_docx_image_wrap(mode);
                                }
                            }
                        });
                    }
                    if !self.table_dims.is_empty() {
                        ui.horizontal_wrapped(|ui| {
                            let labels: Vec<String> = self
                                .table_dims
                                .iter()
                                .enumerate()
                                .map(|(i, (r, c))| format!("表格 {} ({}×{})", i + 1, r, c))
                                .collect();
                            let mut selected = self.table_index;
                            egui::ComboBox::from_id_salt("docx-table")
                                .selected_text(
                                    labels
                                        .get(selected)
                                        .cloned()
                                        .unwrap_or_else(|| "表格".to_owned()),
                                )
                                .show_ui(ui, |ui| {
                                    for (i, label) in labels.iter().enumerate() {
                                        ui.selectable_value(&mut selected, i, label);
                                    }
                                });
                            self.table_index = selected.min(self.table_dims.len() - 1);
                            let (rows, cols) = self.table_dims[self.table_index];
                            ui.label(
                                egui::RichText::new("行").size(10.0).color(p.muted),
                            );
                            ui.add(
                                egui::DragValue::new(&mut self.table_row)
                                    .speed(0.1)
                                    .range(0..=rows.saturating_sub(1)),
                            );
                            ui.label(
                                egui::RichText::new("列").size(10.0).color(p.muted),
                            );
                            ui.add(
                                egui::DragValue::new(&mut self.table_col)
                                    .speed(0.1)
                                    .range(0..=cols.saturating_sub(1)),
                            );
                            self.table_row = self.table_row.min(rows.saturating_sub(1));
                            self.table_col = self.table_col.min(cols.saturating_sub(1));
                            let b = egui::Button::new(
                                egui::RichText::new("读取").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.read_table_cell();
                            }
                            ui.add(
                                egui::TextEdit::singleline(&mut self.cell_text)
                                    .desired_width(140.0)
                                    .background_color(p.bg_deep)
                                    .text_color(p.txt),
                            );
                            let b = egui::Button::new(
                                egui::RichText::new("写入").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.write_table_cell();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("加行").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.add_table_row();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("加列").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.add_table_col();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("删行").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.delete_table_row();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("删列").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.delete_table_col();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("向右合并").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.merge_table_right();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("向下合并").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.merge_table_down();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("纵向拆分").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.split_table_down();
                            }
                            let b = egui::Button::new(
                                egui::RichText::new("拆分").size(10.5).color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.split_table_cell();
                            }
                        });
                    }
                    }
                    if !self.docx_comments.is_empty() {
                        ui.horizontal_wrapped(|ui| {
                            ui.label(
                                egui::RichText::new("批注")
                                    .size(10.5)
                                    .color(p.muted),
                            );
                            let labels: Vec<String> = self
                                .docx_comments
                                .iter()
                                .enumerate()
                                .map(|(index, (_, text))| {
                                    let short: String = text.chars().take(30).collect();
                                    format!("{}: {}", index + 1, short)
                                })
                                .collect();
                            let mut selected = self.docx_comment_index;
                            egui::ComboBox::from_id_salt("docx-comments")
                                .selected_text(
                                    labels
                                        .get(selected)
                                        .cloned()
                                        .unwrap_or_else(|| "批注".to_owned()),
                                )
                                .width(260.0)
                                .show_ui(ui, |ui| {
                                    for (index, label) in labels.iter().enumerate() {
                                        ui.selectable_value(
                                            &mut selected,
                                            index,
                                            label,
                                        );
                                    }
                                });
                            self.docx_comment_index = selected;
                            let b = egui::Button::new(
                                egui::RichText::new("删除批注")
                                    .size(10.5)
                                    .color(p.txt2),
                            )
                            .fill(p.panel);
                            if ui.add(b).clicked() {
                                self.delete_selected_comment();
                            }
                        });
                    }
                    ui.add_space(4.0);
                    let edit_output = egui::TextEdit::multiline(&mut self.edit_text)
                        .desired_rows(3)
                        .desired_width(f32::INFINITY)
                        .background_color(p.bg_deep)
                        .text_color(p.txt)
                        .show(ui);
                    self.selection = edit_output.cursor_range.map(|range| {
                        let a = range.primary.index;
                        let b = range.secondary.index;
                        (a.min(b), a.max(b))
                    });
                    ui.add_space(4.0);
                    let mut apply = false;
                    let mut save = false;
                    let mut close = false;
                    let mut undo = false;
                    let mut redo = false;
                    ui.horizontal(|ui| {
                        let b = egui::Button::new(
                            egui::RichText::new("撤销").size(11.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            undo = true;
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("重做").size(11.0).color(p.txt2),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            redo = true;
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("应用修改").size(11.0).color(p.txt),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            apply = true;
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("保存 DOCX").size(11.0).color(p.txt),
                        )
                        .fill(p.panel);
                        if ui.add(b).clicked() {
                            save = true;
                        }
                        let b = egui::Button::new(
                            egui::RichText::new("关闭编辑器").size(11.0).color(p.txt2),
                        )
                        .fill(p.bg);
                        if ui.add(b).clicked() {
                            close = true;
                        }
                    });
                    if apply {
                        self.apply_paragraph_edit();
                    }
                    if undo {
                        self.undo_edit();
                    }
                    if redo {
                        self.redo_edit();
                    }
                    if save {
                        if let Err(e) = self.save(path) {
                            self.edit_status = Some(e);
                        }
                    }
                    if close {
                        self.edit_open = false;
                    }
                    if let Some(status) = &self.edit_status {
                        ui.label(
                            egui::RichText::new(status)
                                .size(10.5)
                                .color(p.muted),
                        );
                    }
                });
        }

        if let Some(message) = &self.message {
            ui.allocate_space(egui::vec2(ui.available_width(), 8.0));
            ui.horizontal(|ui| {
                ui.add_space(14.0);
                ui.label(
                    egui::RichText::new(message)
                        .size(11.5)
                        .color(p.red),
                );
            });
        }

        if self.supports_grid_edit() && self.edit_open {
            self.grid_ui(ui, p, path);
            return;
        }

        ui.horizontal_top(|ui| {
            if matches!(self.doc, Doc::Pptx(_)) {
                self.ppt_sidebar(ui, ctx, p);
                ui.separator();
            }
            self.office_canvas(ui, ctx, p, tab_id);
        });
    }
}

fn ribbon_divider(ui: &mut egui::Ui, p: &Palette) {
    let (rect, _) = ui.allocate_exact_size(egui::vec2(9.0, 24.0), egui::Sense::hover());
    let x = rect.center().x;
    ui.painter().line_segment(
        [egui::pos2(x, rect.top() + 2.0), egui::pos2(x, rect.bottom() - 2.0)],
        egui::Stroke::new(1.0, p.line),
    );
}

fn ribbon_button(ui: &mut egui::Ui, p: &Palette, label: &str, active: bool) -> bool {
    let color = if active { p.accent } else { p.txt };
    ui.add(
        egui::Button::new(egui::RichText::new(label).size(12.0).color(color))
            .frame(active)
            .min_size(egui::vec2(0.0, 25.0)),
    )
    .clicked()
}

fn ribbon_tab(ui: &mut egui::Ui, p: &Palette, label: &str, active: bool) -> bool {
    let color = if active { p.accent } else { p.txt2 };
    let response = ui.add(
        egui::Label::new(egui::RichText::new(label).size(13.0).color(color))
            .sense(egui::Sense::click()),
    );
    if active {
        let rect = response.rect;
        ui.painter().line_segment(
            [
                egui::pos2(rect.left(), rect.bottom() + 2.0),
                egui::pos2(rect.right(), rect.bottom() + 2.0),
            ],
            egui::Stroke::new(2.0, p.accent),
        );
    }
    response.clicked()
}

fn ribbon_toggle(ui: &mut egui::Ui, p: &Palette, label: &str, active: bool) -> bool {
    let color = if active { p.accent } else { p.txt };
    let mut text = egui::RichText::new(label).size(12.5).color(color);
    text = match label {
        "B" => text.strong(),
        "I" => text.italics(),
        "U" => text.underline(),
        "S" => text.strikethrough(),
        _ => text,
    };
    ui.add(
        egui::Button::new(text)
            .frame(active)
            .min_size(egui::vec2(0.0, 25.0)),
    )
    .clicked()
}

fn hex_rgb(hex: &str) -> [u8; 3] {
    let hex = hex.trim().trim_start_matches('#');
    if hex.len() == 6 {
        if let Ok(value) = u32::from_str_radix(hex, 16) {
            return [
                ((value >> 16) & 0xFF) as u8,
                ((value >> 8) & 0xFF) as u8,
                (value & 0xFF) as u8,
            ];
        }
    }
    [0, 0, 0]
}

fn hex_color32(hex: &str) -> egui::Color32 {
    let [r, g, b] = hex_rgb(hex);
    egui::Color32::from_rgb(r, g, b)
}

fn color_grid(ui: &mut egui::Ui, current: &str) -> Option<[u8; 3]> {
    const COLORS: [[u8; 3]; 20] = [
        [0, 0, 0],
        [64, 64, 64],
        [128, 128, 128],
        [192, 192, 192],
        [255, 255, 255],
        [192, 0, 0],
        [255, 0, 0],
        [255, 102, 0],
        [255, 204, 0],
        [255, 255, 0],
        [0, 128, 0],
        [0, 176, 80],
        [0, 176, 240],
        [0, 112, 192],
        [0, 32, 96],
        [112, 48, 160],
        [153, 51, 204],
        [255, 102, 204],
        [255, 153, 153],
        [51, 51, 255],
    ];
    let mut picked = None;
    egui::Grid::new("ppt-color-grid")
        .spacing(egui::vec2(6.0, 6.0))
        .show(ui, |ui| {
            for (index, rgb) in COLORS.iter().enumerate() {
                let color = egui::Color32::from_rgb(rgb[0], rgb[1], rgb[2]);
                let (rect, response) =
                    ui.allocate_exact_size(egui::vec2(24.0, 24.0), egui::Sense::click());
                ui.painter()
                    .rect_filled(rect, egui::CornerRadius::same(3), color);
                let selected = hex_rgb(current) == *rgb;
                ui.painter().rect_stroke(
                    rect,
                    egui::CornerRadius::same(3),
                    egui::Stroke::new(
                        if selected { 2.0 } else { 1.0 },
                        if selected {
                            egui::Color32::WHITE
                        } else {
                            egui::Color32::from_gray(90)
                        },
                    ),
                    egui::StrokeKind::Inside,
                );
                if response.clicked() {
                    picked = Some(*rgb);
                }
                if index % 5 == 4 {
                    ui.end_row();
                }
            }
        });
    picked
}

fn build_ppt_line_xml(
    id: u32,
    x: i64,
    y: i64,
    cx: i64,
    cy: i64,
    flip_h: bool,
    flip_v: bool,
    color: &str,
    arrows: u8,
) -> String {
    let flip = format!(
        " flipH=\"{}\" flipV=\"{}\"",
        if flip_h { "1" } else { "0" },
        if flip_v { "1" } else { "0" }
    );
    let head = if arrows == 2 {
        "<a:headEnd type=\"triangle\" w=\"med\" len=\"med\"/>"
    } else {
        ""
    };
    let tail = if arrows >= 1 {
        "<a:tailEnd type=\"triangle\" w=\"med\" len=\"med\"/>"
    } else {
        ""
    };
    format!(
        "<p:cxnSp><p:nvCxnSpPr><p:cNvPr id=\"{id}\" name=\"FileMeow Line {id}\"/><p:cNvCxnSpPr/><p:nvPr/></p:nvCxnSpPr><p:spPr><a:xfrm{flip}><a:off x=\"{x}\" y=\"{y}\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"line\"><a:avLst/></a:prstGeom><a:ln w=\"28575\"><a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill>{head}{tail}</a:ln></p:spPr></p:cxnSp>"
    )
}

#[derive(Clone, Copy)]
enum RibbonIcon {
    Save,
    Undo,
    Redo,
    TextColor,
    Highlight,
    Bold,
    Italic,
    Underline,
    Strike,
    Painter,
    Bullets,
    NoBullets,
    Table,
    Picture,
    Line,
    TextBox,
    Link,
    Comment,
    Footer,
    Video,
    Audio,
    Prev,
    Next,
    Play,
    ZoomIn,
    ZoomOut,
}

fn rib_icon_button(
    ui: &mut egui::Ui,
    p: &Palette,
    icon: RibbonIcon,
    active: bool,
    swatch: egui::Color32,
    tip: &str,
) -> bool {
    let (rect, response) = ui.allocate_exact_size(egui::vec2(24.0, 26.0), egui::Sense::click());
    let response = response.on_hover_text(tip);
    if active || response.hovered() {
        ui.painter().rect_filled(
            rect.shrink(1.0),
            egui::CornerRadius::same(3),
            if active { p.hover } else { p.panel2 },
        );
    }
    let color = if active {
        p.accent
    } else if response.hovered() {
        p.txt
    } else {
        p.txt2
    };
    paint_rib_icon(ui.painter(), rect, icon, color, swatch);
    response.clicked()
}

fn paint_rib_icon(
    painter: &egui::Painter,
    rect: egui::Rect,
    icon: RibbonIcon,
    color: egui::Color32,
    swatch: egui::Color32,
) {
    let c = rect.center();
    let s = rect.width() * 0.42;
    let stroke = egui::Stroke::new(1.4, color);
    let thin = egui::Stroke::new(1.1, color);
    let tri = |a: egui::Pos2, b: egui::Pos2, d: egui::Pos2| {
        egui::Shape::convex_polygon(vec![a, b, d], color, egui::Stroke::NONE)
    };
    match icon {
        RibbonIcon::Save => {
            let body = egui::Rect::from_center_size(c, egui::vec2(s * 1.5, s * 1.5));
            painter.rect_stroke(body, egui::CornerRadius::same(1), stroke, egui::StrokeKind::Inside);
            painter.rect_stroke(
                egui::Rect::from_min_size(
                    egui::pos2(c.x - s * 0.42, body.top() + 1.0),
                    egui::vec2(s * 0.84, s * 0.5),
                ),
                egui::CornerRadius::ZERO,
                thin,
                egui::StrokeKind::Inside,
            );
            painter.rect_filled(
                egui::Rect::from_min_size(
                    egui::pos2(c.x - s * 0.55, body.bottom() - s * 0.55),
                    egui::vec2(s * 1.1, s * 0.5),
                ),
                egui::CornerRadius::ZERO,
                color,
            );
        }
        RibbonIcon::Undo | RibbonIcon::Redo => {
            let dir = if matches!(icon, RibbonIcon::Undo) { -1.0 } else { 1.0 };
            let pts = vec![
                egui::pos2(c.x - dir * s * 0.75, c.y - s * 0.45),
                egui::pos2(c.x + dir * s * 0.05, c.y - s * 0.45),
                egui::pos2(c.x + dir * s * 0.45, c.y),
                egui::pos2(c.x + dir * s * 0.05, c.y + s * 0.45),
                egui::pos2(c.x - dir * s * 0.75, c.y + s * 0.45),
            ];
            painter.add(egui::Shape::line(pts, stroke));
            painter.add(tri(
                egui::pos2(c.x - dir * s * 0.75, c.y - s * 0.45),
                egui::pos2(c.x - dir * s * 0.95, c.y),
                egui::pos2(c.x - dir * s * 0.75, c.y + s * 0.45),
            ));
        }
        RibbonIcon::TextColor => {
            painter.text(
                egui::pos2(c.x, c.y - s * 0.18),
                egui::Align2::CENTER_CENTER,
                "A",
                egui::FontId::proportional(s * 1.35),
                color,
            );
            painter.rect_filled(
                egui::Rect::from_min_size(
                    egui::pos2(c.x - s * 0.62, c.y + s * 0.62),
                    egui::vec2(s * 1.24, s * 0.24),
                ),
                egui::CornerRadius::ZERO,
                swatch,
            );
        }
        RibbonIcon::Highlight => {
            painter.add(egui::Shape::convex_polygon(
                vec![
                    egui::pos2(c.x - s * 0.62, c.y + s * 0.28),
                    egui::pos2(c.x - s * 0.18, c.y - s * 0.55),
                    egui::pos2(c.x + s * 0.30, c.y - s * 0.12),
                    egui::pos2(c.x - s * 0.14, c.y + s * 0.62),
                ],
                color,
                egui::Stroke::NONE,
            ));
            painter.rect_filled(
                egui::Rect::from_min_size(
                    egui::pos2(c.x - s * 0.78, c.y + s * 0.72),
                    egui::vec2(s * 1.56, s * 0.22),
                ),
                egui::CornerRadius::ZERO,
                swatch,
            );
        }
        RibbonIcon::Bold => {
            painter.text(c, egui::Align2::CENTER_CENTER, "B", egui::FontId::proportional(s * 1.5), color);
        }
        RibbonIcon::Italic => {
            painter.text(c, egui::Align2::CENTER_CENTER, "I", egui::FontId::proportional(s * 1.5), color);
        }
        RibbonIcon::Underline => {
            painter.text(
                egui::pos2(c.x, c.y - s * 0.15),
                egui::Align2::CENTER_CENTER,
                "U",
                egui::FontId::proportional(s * 1.4),
                color,
            );
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.6, c.y + s * 0.65),
                    egui::pos2(c.x + s * 0.6, c.y + s * 0.65),
                ],
                egui::Stroke::new(1.3, color),
            );
        }
        RibbonIcon::Strike => {
            painter.text(c, egui::Align2::CENTER_CENTER, "S", egui::FontId::proportional(s * 1.5), color);
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.7, c.y),
                    egui::pos2(c.x + s * 0.7, c.y),
                ],
                egui::Stroke::new(1.1, color),
            );
        }
        RibbonIcon::Painter => {
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.55, c.y + s * 0.6),
                    egui::pos2(c.x + s * 0.45, c.y - s * 0.55),
                ],
                egui::Stroke::new(1.8, color),
            );
            painter.add(tri(
                egui::pos2(c.x - s * 0.7, c.y + s * 0.75),
                egui::pos2(c.x - s * 0.25, c.y + s * 0.35),
                egui::pos2(c.x - s * 0.45, c.y + s * 0.2),
            ));
        }
        RibbonIcon::Bullets | RibbonIcon::NoBullets => {
            for row in 0..3 {
                let y = c.y + (row as f32 - 1.0) * s * 0.55;
                painter.circle_filled(egui::pos2(c.x - s * 0.65, y), 1.6, color);
                painter.line_segment(
                    [
                        egui::pos2(c.x - s * 0.3, y),
                        egui::pos2(c.x + s * 0.7, y),
                    ],
                    egui::Stroke::new(1.3, color),
                );
            }
            if matches!(icon, RibbonIcon::NoBullets) {
                painter.line_segment(
                    [
                        egui::pos2(c.x - s * 0.8, c.y + s * 0.75),
                        egui::pos2(c.x + s * 0.8, c.y - s * 0.75),
                    ],
                    egui::Stroke::new(1.6, color),
                );
            }
        }
        RibbonIcon::Table => {
            let r = egui::Rect::from_center_size(c, egui::vec2(s * 1.6, s * 1.3));
            painter.rect_stroke(r, egui::CornerRadius::same(1), stroke, egui::StrokeKind::Inside);
            painter.line_segment([egui::pos2(r.left(), c.y), egui::pos2(r.right(), c.y)], thin);
            painter.line_segment([egui::pos2(c.x, r.top()), egui::pos2(c.x, r.bottom())], thin);
        }
        RibbonIcon::Picture => {
            let r = egui::Rect::from_center_size(c, egui::vec2(s * 1.6, s * 1.3));
            painter.rect_stroke(r, egui::CornerRadius::same(1), stroke, egui::StrokeKind::Inside);
            painter.add(tri(
                egui::pos2(r.left() + s * 0.15, r.bottom() - 1.0),
                egui::pos2(c.x - s * 0.25, c.y - s * 0.1),
                egui::pos2(c.x + s * 0.2, r.bottom() - 1.0),
            ));
            painter.circle_filled(egui::pos2(r.right() - s * 0.35, r.top() + s * 0.3), 1.6, color);
        }
        RibbonIcon::Line => {
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.7, c.y + s * 0.55),
                    egui::pos2(c.x + s * 0.7, c.y - s * 0.55),
                ],
                egui::Stroke::new(1.8, color),
            );
            painter.circle_filled(egui::pos2(c.x - s * 0.7, c.y + s * 0.55), 1.8, color);
            painter.circle_filled(egui::pos2(c.x + s * 0.7, c.y - s * 0.55), 1.8, color);
        }
        RibbonIcon::TextBox => {
            let r = egui::Rect::from_center_size(c, egui::vec2(s * 1.6, s * 1.3));
            painter.rect_stroke(r, egui::CornerRadius::same(1), stroke, egui::StrokeKind::Inside);
            painter.text(c, egui::Align2::CENTER_CENTER, "T", egui::FontId::proportional(s * 1.3), color);
        }
        RibbonIcon::Link => {
            let a = egui::Rect::from_center_size(
                egui::pos2(c.x - s * 0.35, c.y - s * 0.2),
                egui::vec2(s * 0.8, s * 0.5),
            );
            let b = egui::Rect::from_center_size(
                egui::pos2(c.x + s * 0.35, c.y + s * 0.2),
                egui::vec2(s * 0.8, s * 0.5),
            );
            painter.rect_stroke(a, egui::CornerRadius::same(3), thin, egui::StrokeKind::Inside);
            painter.rect_stroke(b, egui::CornerRadius::same(3), thin, egui::StrokeKind::Inside);
        }
        RibbonIcon::Comment => {
            let r = egui::Rect::from_center_size(
                egui::pos2(c.x, c.y - s * 0.15),
                egui::vec2(s * 1.6, s * 1.1),
            );
            painter.rect_stroke(r, egui::CornerRadius::same(2), stroke, egui::StrokeKind::Inside);
            painter.add(tri(
                egui::pos2(c.x - s * 0.3, r.bottom() - 1.0),
                egui::pos2(c.x + s * 0.1, r.bottom() - 1.0),
                egui::pos2(c.x - s * 0.2, r.bottom() + s * 0.35),
            ));
        }
        RibbonIcon::Footer => {
            painter.text(
                egui::pos2(c.x, c.y - s * 0.25),
                egui::Align2::CENTER_CENTER,
                "T",
                egui::FontId::proportional(s),
                color,
            );
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.75, c.y + s * 0.55),
                    egui::pos2(c.x + s * 0.75, c.y + s * 0.55),
                ],
                egui::Stroke::new(1.6, color),
            );
        }
        RibbonIcon::Video => {
            let r = egui::Rect::from_center_size(c, egui::vec2(s * 1.6, s * 1.2));
            painter.rect_stroke(r, egui::CornerRadius::same(2), stroke, egui::StrokeKind::Inside);
            painter.add(tri(
                egui::pos2(c.x - s * 0.2, c.y - s * 0.35),
                egui::pos2(c.x - s * 0.2, c.y + s * 0.35),
                egui::pos2(c.x + s * 0.35, c.y),
            ));
        }
        RibbonIcon::Audio => {
            painter.add(egui::Shape::convex_polygon(
                vec![
                    egui::pos2(c.x - s * 0.75, c.y - s * 0.2),
                    egui::pos2(c.x - s * 0.4, c.y - s * 0.2),
                    egui::pos2(c.x - s * 0.05, c.y - s * 0.55),
                    egui::pos2(c.x - s * 0.05, c.y + s * 0.55),
                    egui::pos2(c.x - s * 0.4, c.y + s * 0.2),
                    egui::pos2(c.x - s * 0.75, c.y + s * 0.2),
                ],
                color,
                egui::Stroke::NONE,
            ));
            painter.circle_stroke(egui::pos2(c.x + s * 0.05, c.y), s * 0.25, thin);
            painter.circle_stroke(egui::pos2(c.x + s * 0.05, c.y), s * 0.5, thin);
        }
        RibbonIcon::Prev | RibbonIcon::Next => {
            let dir = if matches!(icon, RibbonIcon::Prev) { -1.0 } else { 1.0 };
            painter.add(egui::Shape::line(
                vec![
                    egui::pos2(c.x + dir * s * 0.45, c.y - s * 0.55),
                    egui::pos2(c.x - dir * s * 0.3, c.y),
                    egui::pos2(c.x + dir * s * 0.45, c.y + s * 0.55),
                ],
                stroke,
            ));
        }
        RibbonIcon::Play => {
            painter.add(tri(
                egui::pos2(c.x - s * 0.4, c.y - s * 0.55),
                egui::pos2(c.x - s * 0.4, c.y + s * 0.55),
                egui::pos2(c.x + s * 0.6, c.y),
            ));
        }
        RibbonIcon::ZoomIn | RibbonIcon::ZoomOut => {
            painter.circle_stroke(
                egui::pos2(c.x - s * 0.15, c.y - s * 0.15),
                s * 0.55,
                stroke,
            );
            painter.line_segment(
                [
                    egui::pos2(c.x + s * 0.25, c.y + s * 0.25),
                    egui::pos2(c.x + s * 0.75, c.y + s * 0.75),
                ],
                stroke,
            );
            painter.line_segment(
                [
                    egui::pos2(c.x - s * 0.45, c.y - s * 0.15),
                    egui::pos2(c.x + s * 0.15, c.y - s * 0.15),
                ],
                thin,
            );
            if matches!(icon, RibbonIcon::ZoomIn) {
                painter.line_segment(
                    [
                        egui::pos2(c.x - s * 0.15, c.y - s * 0.45),
                        egui::pos2(c.x - s * 0.15, c.y + s * 0.15),
                    ],
                    thin,
                );
            }
        }
    }
}

fn chinese_font_size(points: f32) -> Option<&'static str> {
    let table = [
        (9.0, "小五"),
        (10.5, "五号"),
        (12.0, "小四"),
        (14.0, "四号"),
        (15.0, "小三"),
        (16.0, "三号"),
        (18.0, "小二"),
        (22.0, "二号"),
        (24.0, "小一"),
        (26.0, "一号"),
        (36.0, "小初"),
        (42.0, "初号"),
    ];
    table
        .iter()
        .find(|(size, _)| (points - size).abs() < 0.05)
        .map(|(_, label)| *label)
}

fn color_swatch(
    ui: &mut egui::Ui,
    color: egui::Color32,
    selected: bool,
) -> bool {
    let (rect, response) =
        ui.allocate_exact_size(egui::vec2(20.0, 20.0), egui::Sense::click());
    ui.painter()
        .rect_filled(rect, egui::CornerRadius::same(3), color);
    let stroke = if selected {
        egui::Stroke::new(2.0, egui::Color32::WHITE)
    } else {
        egui::Stroke::new(1.0, egui::Color32::from_gray(110))
    };
    ui.painter().rect_stroke(
        rect,
        egui::CornerRadius::same(3),
        stroke,
        egui::StrokeKind::Inside,
    );
    response.clicked()
}

fn parse_hex_color(hex: &str) -> Option<egui::Color32> {
    let hex = hex.trim_start_matches('#');
    if hex.len() != 6 {
        return None;
    }
    let value = u32::from_str_radix(hex, 16).ok()?;
    Some(egui::Color32::from_rgb(
        ((value >> 16) & 0xFF) as u8,
        ((value >> 8) & 0xFF) as u8,
        (value & 0xFF) as u8,
    ))
}

fn highlight_color(value: &str) -> egui::Color32 {
    match value {
        "green" => egui::Color32::from_rgb(0x39, 0xD3, 0x53),
        "cyan" => egui::Color32::from_rgb(0x4D, 0xD0, 0xE1),
        "none" => egui::Color32::TRANSPARENT,
        _ => egui::Color32::from_rgb(0xF2, 0xD0, 0x2B),
    }
}

fn extract_rpr_block(xml: &str) -> Option<String> {
    let start = xml.find("<w:rPr>")? + "<w:rPr>".len();
    let close = xml[start..].find("</w:rPr>")?;
    Some(xml[start..start + close].to_owned())
}

fn docx_style_rpr(source: &[u8], ordinal: u32) -> Result<String, String> {
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (ps, pe) = paragraph_bounds(&document, ordinal)?;
    let paragraph = &document[ps..pe];
    let ppr = paragraph
        .find("<w:pPr>")
        .and_then(|start| {
            let close = paragraph[start..].find("</w:pPr>")?;
            Some(&paragraph[start..start + close])
        })
        .unwrap_or("");
    let style_id = ppr
        .find("<w:pStyle")
        .and_then(|start| attr_value(&ppr[start..], "w:val"));
    let styles = read_zip_entry(source, "word/styles.xml")?.unwrap_or_default();
    if let Some(style_id) = style_id {
        if let Some(block_start) = styles
            .find(&format!("w:styleId=\"{style_id}\""))
            .and_then(|pos| styles[..pos].rfind("<w:style"))
        {
            if let Some(close) = styles[block_start..].find("</w:style>") {
                let block = &styles[block_start..block_start + close];
                if let Some(rpr) = extract_rpr_block(block) {
                    return Ok(rpr);
                }
            }
        }
    }
    if let Some(start) = styles.find("<w:rPrDefault>") {
        if let Some(close) = styles[start..].find("</w:rPrDefault>") {
            if let Some(rpr) = extract_rpr_block(&styles[start..start + close]) {
                return Ok(rpr);
            }
        }
    }
    Ok(String::new())
}

fn docx_theme_font(source: &[u8], theme: &str) -> Option<String> {
    let xml = read_zip_entry(source, "word/theme/theme1.xml").ok()??;
    let (open, close) = if theme.contains("major") {
        ("<a:majorFont>", "</a:majorFont>")
    } else {
        ("<a:minorFont>", "</a:minorFont>")
    };
    let start = xml.find(open)?;
    let end = start + xml[start..].find(close)?;
    let block = &xml[start..end];
    for tag in ["a:ea", "a:latin"] {
        if let Some(pos) = block.find(&format!("<{tag}")) {
            if let Some(end) = block[pos..].find('>') {
                let element = &block[pos..pos + end + 1];
                if let Some(name) = attr_value(element, "typeface") {
                    if !name.is_empty() {
                        return Some(name);
                    }
                }
            }
        }
    }
    None
}

fn element_attr(xml: &str, tag: &str, attr: &str) -> Option<String> {
    let open = format!("<{tag}");
    let start = xml.find(&open)?;
    if !matches!(
        xml.as_bytes().get(start + open.len()),
        Some(b' ') | Some(b'/') | Some(b'>')
    ) {
        return None;
    }
    let end = start + xml[start..].find('>')?;
    attr_value(&xml[start..=end], attr)
}

fn escape_xml(text: &str) -> String {    text.replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
}

fn replace_text_in_paragraph(body: &str, text: &str) -> String {
    let escaped = escape_xml(&text.replace('\n', " "));
    let mut out = body.to_owned();
    if let Some(start) = out.find("<w:t") {
        if let Some(gt) = out[start..].find('>') {
            let content_start = start + gt + 1;
            if let Some(close) = out[content_start..].find("</w:t>") {
                let content_end = content_start + close;
                out.replace_range(content_start..content_end, &escaped);
                let mut pos = content_end + "</w:t>".len();
                loop {
                    let Some(next) = out[pos..].find("<w:t") else {
                        break;
                    };
                    let tstart = pos + next;
                    let Some(tgt) = out[tstart..].find('>') else {
                        break;
                    };
                    let cstart = tstart + tgt + 1;
                    let Some(tclose) = out[cstart..].find("</w:t>") else {
                        break;
                    };
                    let cend = cstart + tclose;
                    out.replace_range(cstart..cend, "");
                    pos = cend + "</w:t>".len();
                }
                return out;
            }
        }
    }
    if let Some(end) = out.rfind("</w:p>") {
        out.insert_str(
            end,
            &format!("<w:r><w:t xml:space=\"preserve\">{escaped}</w:t></w:r>"),
        );
    }
    out
}

fn patch_paragraph_xml(xml: &str, ordinal: u32, text: &str) -> Result<String, String> {
    let mut search = 0usize;
    let mut current = 0u32;
    while let Some(rel) = xml[search..].find("<w:p") {
        let start = search + rel;
        match xml.as_bytes().get(start + 4) {
            Some(b' ') | Some(b'>') | Some(b'/') => {}
            _ => {
                search = start + 4;
                continue;
            }
        }
        let Some(close_rel) = xml[start..].find("</w:p>") else {
            break;
        };
        let end = start + close_rel + "</w:p>".len();
        if current == ordinal {
            let body = &xml[start..end];
            let replaced = replace_text_in_paragraph(body, text);
            return Ok(format!("{}{}{}", &xml[..start], replaced, &xml[end..]));
        }
        current += 1;
        search = end;
    }
    Err(format!("找不到第 {ordinal} 个段落"))
}

fn patch_docx_text(source: &[u8], ordinal: u32, text: &str) -> Result<Vec<u8>, String> {
    use std::io::{Cursor, Read, Write};
    use zip::write::SimpleFileOptions;
    use zip::{CompressionMethod, ZipArchive, ZipWriter};

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.is_dir() {
            continue;
        }
        let name = file.name().to_owned();
        let mut data = Vec::new();
        file.read_to_end(&mut data).map_err(|e| e.to_string())?;
        files.push((name, data));
    }
    let mut found = false;
    for (name, data) in &mut files {
        if name == "word/document.xml" {
            let xml = String::from_utf8_lossy(data).to_string();
            let patched = patch_paragraph_xml(&xml, ordinal, text)?;
            *data = patched.into_bytes();
            found = true;
            break;
        }
    }
    if !found {
        return Err("DOCX 缺少 word/document.xml".to_owned());
    }
    let mut writer = ZipWriter::new(Cursor::new(Vec::new()));
    let options = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    for (name, data) in files {
        writer.start_file(name, options).map_err(|e| e.to_string())?;
        writer.write_all(&data).map_err(|e| e.to_string())?;
    }
    let cursor = writer.finish().map_err(|e| e.to_string())?;
    Ok(cursor.into_inner())
}

fn has_tag(s: &str, tag: &str) -> bool {
    let pat = format!("<{tag}");
    let mut pos = 0;
    while let Some(i) = s[pos..].find(&pat) {
        let j = pos + i + pat.len();
        match s.as_bytes().get(j) {
            Some(b' ') | Some(b'>') | Some(b'/') => return true,
            _ => pos = j,
        }
    }
    false
}

fn remove_tag(s: &str, tag: &str) -> String {
    let open = format!("<{tag}");
    let close = format!("</{tag}>");
    let mut out = s.to_owned();
    let mut pos = 0;
    while let Some(i) = out[pos..].find(&open) {
        let start = pos + i;
        let after = start + open.len();
        match out.as_bytes().get(after) {
            Some(b' ') | Some(b'/') | Some(b'>') => {}
            _ => {
                pos = after;
                continue;
            }
        }
        let Some(gt) = out[start..].find('>') else {
            break;
        };
        let gt = start + gt;
        if out.as_bytes().get(gt.wrapping_sub(1)) == Some(&b'/') {
            out.replace_range(start..gt + 1, "");
            pos = start;
            continue;
        }
        let Some(rel) = out[gt..].find(&close) else {
            break;
        };
        let end = gt + rel + close.len();
        out.replace_range(start..end, "");
        pos = start;
    }
    out
}

fn edit_props(run: &str, tag: &str, insert_after_first_tag: bool, f: &dyn Fn(&str) -> String) -> String {
    let open = format!("<{tag}>");
    let close = format!("</{tag}>");
    if let Some(start) = run.find(&open) {
        let cs = start + open.len();
        if let Some(rel) = run[cs..].find(&close) {
            let ce = cs + rel;
            let inner = f(&run[cs..ce]);
            return format!("{}{}{}", &run[..cs], inner, &run[ce..]);
        }
        return run.to_owned();
    }
    let insert_at = if insert_after_first_tag {
        run.find('>').map(|i| i + 1).unwrap_or(0)
    } else {
        0
    };
    let inner = f("");
    if inner.is_empty() {
        return run.to_owned();
    }
    format!(
        "{}{}<{tag}>{}</{tag}>{}",
        &run[..insert_at],
        "",
        inner,
        &run[insert_at..]
    )
}

fn map_runs(body: &str, f: &dyn Fn(&str) -> String) -> String {
    let mut out = body.to_owned();
    let mut pos = 0;
    while let Some(rel) = out[pos..].find("<w:r") {
        let start = pos + rel;
        match out.as_bytes().get(start + 4) {
            Some(b' ') | Some(b'>') => {}
            _ => {
                pos = start + 4;
                continue;
            }
        }
        let Some(gt) = out[start..].find('>') else {
            break;
        };
        let gt = start + gt + 1;
        let Some(close_rel) = out[gt..].find("</w:r>") else {
            break;
        };
        let end = gt + close_rel + 6;
        let run = &out[start..end];
        let replaced = f(run);
        out.replace_range(start..end, &replaced);
        pos = start + replaced.len();
    }
    out
}

fn edit_run_rpr(run: &str, f: &dyn Fn(&str) -> String) -> String {
    edit_props(run, "w:rPr", true, f)
}

fn all_runs_have(body: &str, tag: &str) -> bool {
    let found = std::cell::Cell::new(false);
    let result = std::cell::Cell::new(true);
    map_runs(body, &|run| {
        if !found.get() {
            found.set(true);
        }
        let has = edit_run_rpr(run, &|inner| inner.to_owned());
        if !has_tag(&has, tag) {
            result.set(false);
        }
        run.to_owned()
    });
    found.get() && result.get()
}

fn format_paragraph_body(body: &str, action: FormatAction) -> String {
    match action {
        FormatAction::ToggleBold
        | FormatAction::ToggleItalic
        | FormatAction::ToggleUnderline
        | FormatAction::ToggleStrike => {
            let tag = match action {
                FormatAction::ToggleBold => "w:b",
                FormatAction::ToggleItalic => "w:i",
                FormatAction::ToggleUnderline => "w:u",
                _ => "w:strike",
            };
            let all = all_runs_have(body, tag);
            map_runs(body, &|run| {
                edit_run_rpr(run, &|inner| {
                    let mut next = remove_tag(inner, tag);
                    if !all {
                        next.push_str(&format!("<{tag}/>"));
                    }
                    next
                })
            })
        }
        FormatAction::Size(half_points) => map_runs(body, &|run| {
            edit_run_rpr(run, &|inner| {
                let mut next = remove_tag(inner, "w:sz");
                next = remove_tag(&next, "w:szCs");
                next.push_str(&format!(
                    "<w:sz w:val=\"{half_points}\"/><w:szCs w:val=\"{half_points}\"/>"
                ));
                next
            })
        }),
        FormatAction::Color(hex) => map_runs(body, &|run| {
            edit_run_rpr(run, &|inner| {
                let mut next = remove_tag(inner, "w:color");
                next.push_str(&format!("<w:color w:val=\"{hex}\"/>"));
                next
            })
        }),
        FormatAction::Highlight(color) => map_runs(body, &|run| {
            edit_run_rpr(run, &|inner| {
                let mut next = remove_tag(inner, "w:highlight");
                next.push_str(&format!("<w:highlight w:val=\"{color}\"/>"));
                next
            })
        }),
        FormatAction::Font(family) => map_runs(body, &|run| {
            edit_run_rpr(run, &|inner| {
                let mut next = remove_tag(inner, "w:rFonts");
                next.push_str(&format!(
                    "<w:rFonts w:ascii=\"{family}\" w:hAnsi=\"{family}\" w:eastAsia=\"{family}\"/>"
                ));
                next
            })
        }),
        FormatAction::LineSpacing(line) => {
            edit_props(body, "w:pPr", true, &|inner| set_spacing(inner, Some(line), None, None))
        }
        FormatAction::SpaceBefore(delta) => {
            edit_props(body, "w:pPr", true, &|inner| set_spacing(inner, None, Some(delta), None))
        }
        FormatAction::SpaceAfter(delta) => {
            edit_props(body, "w:pPr", true, &|inner| set_spacing(inner, None, None, Some(delta)))
        }
        FormatAction::Indent(delta) => {
            edit_props(body, "w:pPr", true, &|inner| set_indent(inner, delta))
        }
        FormatAction::Align(value) => {
            let ppr = edit_props(body, "w:pPr", true, &|inner| {
                let mut next = remove_tag(inner, "w:jc");
                next.push_str(&format!("<w:jc w:val=\"{value}\"/>"));
                next
            });
            ppr
        }
        FormatAction::Clear => {
            let cleared = map_runs(body, &|run| remove_tag(run, "w:rPr"));
            remove_tag(&cleared, "w:pPr")
        }
    }
}

fn attr_value(element: &str, name: &str) -> Option<String> {
    let pat = format!("{name}=\"");
    let i = element.find(&pat)?;
    let rest = &element[i + pat.len()..];
    let end = rest.find('"')?;
    Some(rest[..end].to_owned())
}

fn spacing_element(inner: &str) -> Option<&str> {
    let start = inner.find("<w:spacing")?;
    match inner.as_bytes().get(start + 10) {
        Some(b' ') | Some(b'/') | Some(b'>') => {}
        _ => return None,
    }
    let gt = start + inner[start..].find('>')?;
    Some(&inner[start..=gt])
}

fn set_spacing(
    inner: &str,
    line: Option<u32>,
    before_delta: Option<i32>,
    after_delta: Option<i32>,
) -> String {
    let existing = spacing_element(inner).unwrap_or("");
    let mut before = attr_value(existing, "w:before")
        .and_then(|v| v.parse::<i32>().ok())
        .unwrap_or(0);
    let mut after = attr_value(existing, "w:after")
        .and_then(|v| v.parse::<i32>().ok())
        .unwrap_or(0);
    let mut line_value = attr_value(existing, "w:line")
        .and_then(|v| v.parse::<u32>().ok())
        .unwrap_or(240);
    if let Some(l) = line {
        line_value = l;
    }
    if let Some(d) = before_delta {
        before = (before + d).max(0);
    }
    if let Some(d) = after_delta {
        after = (after + d).max(0);
    }
    let cleaned = remove_tag(inner, "w:spacing");
    format!(
        "{cleaned}<w:spacing w:before=\"{before}\" w:after=\"{after}\" w:line=\"{line_value}\" w:lineRule=\"auto\"/>"
    )
}

fn set_indent(inner: &str, delta: i32) -> String {
    let start = inner.find("<w:ind");
    let (left, first_line, hanging) = match start {
        Some(s) if matches!(inner.as_bytes().get(s + 6), Some(b' ') | Some(b'/') | Some(b'>')) => {
            let element = inner[s..].split('>').next().unwrap_or("");
            (
                attr_value(element, "w:left")
                    .and_then(|v| v.parse::<i32>().ok())
                    .unwrap_or(0),
                attr_value(element, "w:firstLine").and_then(|v| v.parse::<i32>().ok()),
                attr_value(element, "w:hanging").and_then(|v| v.parse::<i32>().ok()),
            )
        }
        _ => (0, None, None),
    };
    let new_left = (left + delta).max(0);
    let cleaned = remove_tag(inner, "w:ind");
    let mut attrs = format!(" w:left=\"{new_left}\"");
    if let Some(v) = first_line {
        attrs.push_str(&format!(" w:firstLine=\"{v}\""));
    }
    if let Some(v) = hanging {
        attrs.push_str(&format!(" w:hanging=\"{v}\""));
    }
    format!("{cleaned}<w:ind{attrs}/>")
}

fn patch_paragraph_format(xml: &str, ordinal: u32, action: FormatAction) -> Result<String, String> {
    let mut search = 0usize;
    let mut current = 0u32;
    while let Some(rel) = xml[search..].find("<w:p") {
        let start = search + rel;
        match xml.as_bytes().get(start + 4) {
            Some(b' ') | Some(b'>') | Some(b'/') => {}
            _ => {
                search = start + 4;
                continue;
            }
        }
        let Some(close_rel) = xml[start..].find("</w:p>") else {
            break;
        };
        let end = start + close_rel + "</w:p>".len();
        if current == ordinal {
            let body = &xml[start..end];
            let replaced = format_paragraph_body(body, action);
            return Ok(format!("{}{}{}", &xml[..start], replaced, &xml[end..]));
        }
        current += 1;
        search = end;
    }
    Err(format!("找不到第 {ordinal} 个段落"))
}

fn patch_docx_format(source: &[u8], ordinal: u32, action: FormatAction) -> Result<Vec<u8>, String> {
    use std::io::{Cursor, Read, Write};
    use zip::write::SimpleFileOptions;
    use zip::{CompressionMethod, ZipArchive, ZipWriter};

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.is_dir() {
            continue;
        }
        let name = file.name().to_owned();
        let mut data = Vec::new();
        file.read_to_end(&mut data).map_err(|e| e.to_string())?;
        files.push((name, data));
    }
    let mut found = false;
    for (name, data) in &mut files {
        if name == "word/document.xml" {
            let xml = String::from_utf8_lossy(data).to_string();
            let patched = patch_paragraph_format(&xml, ordinal, action)?;
            *data = patched.into_bytes();
            found = true;
            break;
        }
    }
    if !found {
        return Err("DOCX 缺少 word/document.xml".to_owned());
    }
    let mut writer = ZipWriter::new(Cursor::new(Vec::new()));
    let options = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    for (name, data) in files {
        writer.start_file(name, options).map_err(|e| e.to_string())?;
        writer.write_all(&data).map_err(|e| e.to_string())?;
    }
    let cursor = writer.finish().map_err(|e| e.to_string())?;
    Ok(cursor.into_inner())
}

fn column_letters(mut col: usize) -> String {
    let mut out = String::new();
    col += 1;
    while col > 0 {
        let rem = (col - 1) % 26;
        out.insert(0, (b'A' + rem as u8) as char);
        col = (col - 1) / 26;
    }
    out
}

fn cell_ref(col: usize, row: usize) -> String {
    format!("{}{}", column_letters(col), row + 1)
}

fn replace_self_closing(section: &str, tag: &str, element: &str) -> String {
    let open = format!("<{tag}");
    if let Some(start) = section.find(&open) {
        if matches!(
            section.as_bytes().get(start + open.len()),
            Some(b' ') | Some(b'/') | Some(b'>')
        ) {
            if let Some(gt) = section[start..].find('>') {
                let end = start + gt + 1;
                return format!("{}{}{}", &section[..start], element, &section[end..]);
            }
        }
    }
    if let Some(end) = section.rfind("</w:sectPr>") {
        return format!("{}{}{}", &section[..end], element, &section[end..]);
    }
    section.to_owned()
}

fn patch_section(section: &str, action: PageAction) -> String {
    match action {
        PageAction::A4 => {
            replace_self_closing(
                section,
                "w:pgSz",
                "<w:pgSz w:w=\"11906\" w:h=\"16838\" w:orient=\"portrait\"/>",
            )
        }
        PageAction::A3 => {
            replace_self_closing(
                section,
                "w:pgSz",
                "<w:pgSz w:w=\"16838\" w:h=\"23811\" w:orient=\"portrait\"/>",
            )
        }
        PageAction::Landscape | PageAction::Portrait => {
            let existing = section
                .find("<w:pgSz")
                .map(|start| {
                    let gt = start + section[start..].find('>').unwrap_or(0);
                    &section[start..=gt]
                })
                .unwrap_or("");
            let mut w = attr_value(existing, "w:w")
                .and_then(|v| v.parse::<u32>().ok())
                .unwrap_or(11906);
            let mut h = attr_value(existing, "w:h")
                .and_then(|v| v.parse::<u32>().ok())
                .unwrap_or(16838);
            let is_landscape = attr_value(existing, "w:orient").as_deref() == Some("landscape");
            if matches!(action, PageAction::Landscape) && !is_landscape {
                std::mem::swap(&mut w, &mut h);
            } else if matches!(action, PageAction::Portrait) && is_landscape {
                std::mem::swap(&mut w, &mut h);
            }
            let orient = if matches!(action, PageAction::Landscape) {
                "landscape"
            } else {
                "portrait"
            };
            replace_self_closing(
                section,
                "w:pgSz",
                &format!("<w:pgSz w:w=\"{w}\" w:h=\"{h}\" w:orient=\"{orient}\"/>"),
            )
        }
        PageAction::Margin(delta) => {
            let existing = section
                .find("<w:pgMar")
                .map(|start| {
                    let gt = start + section[start..].find('>').unwrap_or(0);
                    &section[start..=gt]
                })
                .unwrap_or("");
            let mut top = attr_value(existing, "w:top")
                .and_then(|v| v.parse::<i32>().ok())
                .unwrap_or(1440);
            let mut right = attr_value(existing, "w:right")
                .and_then(|v| v.parse::<i32>().ok())
                .unwrap_or(1440);
            let mut bottom = attr_value(existing, "w:bottom")
                .and_then(|v| v.parse::<i32>().ok())
                .unwrap_or(1440);
            let mut left = attr_value(existing, "w:left")
                .and_then(|v| v.parse::<i32>().ok())
                .unwrap_or(1440);
            top = (top + delta).max(0);
            right = (right + delta).max(0);
            bottom = (bottom + delta).max(0);
            left = (left + delta).max(0);
            let header = attr_value(existing, "w:header").unwrap_or_else(|| "720".to_owned());
            let footer = attr_value(existing, "w:footer").unwrap_or_else(|| "720".to_owned());
            let gutter = attr_value(existing, "w:gutter").unwrap_or_else(|| "0".to_owned());
            replace_self_closing(
                section,
                "w:pgMar",
                &format!(
                    "<w:pgMar w:top=\"{top}\" w:right=\"{right}\" w:bottom=\"{bottom}\" w:left=\"{left}\" w:header=\"{header}\" w:footer=\"{footer}\" w:gutter=\"{gutter}\"/>"
                ),
            )
        }
    }
}

fn rewrite_docx_document(
    source: &[u8],
    f: &dyn Fn(&str) -> Result<String, String>,
) -> Result<Vec<u8>, String> {
    use std::io::{Cursor, Read, Write};
    use zip::write::SimpleFileOptions;
    use zip::{CompressionMethod, ZipArchive, ZipWriter};

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.is_dir() {
            continue;
        }
        let name = file.name().to_owned();
        let mut data = Vec::new();
        file.read_to_end(&mut data).map_err(|e| e.to_string())?;
        files.push((name, data));
    }
    let mut found = false;
    for (name, data) in &mut files {
        if name == "word/document.xml" {
            let xml = String::from_utf8_lossy(data).to_string();
            *data = f(&xml)?.into_bytes();
            found = true;
            break;
        }
    }
    if !found {
        return Err("DOCX 缺少 word/document.xml".to_owned());
    }
    let mut writer = ZipWriter::new(Cursor::new(Vec::new()));
    let options = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    for (name, data) in files {
        writer.start_file(name, options).map_err(|e| e.to_string())?;
        writer.write_all(&data).map_err(|e| e.to_string())?;
    }
    let cursor = writer.finish().map_err(|e| e.to_string())?;
    Ok(cursor.into_inner())
}

fn patch_docx_section_flag(
    source: &[u8],
    section_index: usize,
    flag: &str,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let mut search = 0usize;
        let mut found = None;
        for _ in 0..=section_index {
            let relative = xml[search..].find("<w:sectPr").ok_or("找不到 sectPr")?;
            let start = search + relative;
            let end = start
                + xml[start..]
                    .find("</w:sectPr>")
                    .ok_or("sectPr 不完整")?
                + "</w:sectPr>".len();
            found = Some((start, end));
            search = end;
        }
        let (start, end) = found.ok_or("找不到 sectPr")?;
        if xml[start..end].contains(flag) {
            return Ok(xml.to_owned());
        }
        let mut result = xml.to_owned();
        result.insert_str(end - "</w:sectPr>".len(), flag);
        Ok(result)
    })
}

fn patch_docx_settings_flag(source: &[u8], flag: &str) -> Result<Vec<u8>, String> {
    let settings = read_zip_entry(source, "word/settings.xml")?
        .ok_or("文档缺少 word/settings.xml")?;
    if settings.contains(flag) {
        return Ok(source.to_vec());
    }
    let close = settings.rfind("</w:settings>").ok_or("settings 不完整")?;
    let mut patched = settings;
    patched.insert_str(close, flag);
    rewrite_docx_replacements(
        source,
        &[("word/settings.xml".to_owned(), patched)],
    )
}

fn remove_docx_section_flag(
    source: &[u8],
    section_index: usize,
    flag: &str,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let mut search = 0usize;
        let mut bounds = None;
        for _ in 0..=section_index {
            let start = search + xml[search..].find("<w:sectPr").ok_or("找不到 sectPr")?;
            let end = start
                + xml[start..]
                    .find("</w:sectPr>")
                    .ok_or("sectPr 不完整")?
                + "</w:sectPr>".len();
            bounds = Some((start, end));
            search = end;
        }
        let (start, end) = bounds.ok_or("找不到 sectPr")?;
        let mut section = xml[start..end].to_owned();
        section = section.replace(flag, "");
        Ok(format!("{}{}{}", &xml[..start], section, &xml[end..]))
    })
}

fn remove_docx_settings_flag(source: &[u8], flag: &str) -> Result<Vec<u8>, String> {
    let settings = read_zip_entry(source, "word/settings.xml")?
        .ok_or("文档缺少 word/settings.xml")?;
    if !settings.contains(flag) {
        return Ok(source.to_vec());
    }
    let patched = settings.replace(flag, "");
    rewrite_docx_replacements(
        source,
        &[("word/settings.xml".to_owned(), patched)],
    )
}

fn patch_docx_bookmark(
    source: &[u8],
    ordinal: u32,
    name: &str,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (start, end) = paragraph_bounds(xml, ordinal)?;
        let mut paragraph = xml[start..end].to_owned();
        let open_end = paragraph.find('>').ok_or("段落节点不完整")? + 1;
        let mut insert_at = open_end;
        if paragraph[open_end..].starts_with("<w:pPr>") {
            let ppr_end = open_end
                + paragraph[open_end..]
                    .find("</w:pPr>")
                    .ok_or("pPr 不完整")?
                + "</w:pPr>".len();
            insert_at = ppr_end;
        }
        let mut id = 1u32;
        let mut search = 0usize;
        while let Some(relative) = xml[search..].find("<w:bookmarkStart") {
            let bookmark_start = search + relative;
            let Some(close) = xml[bookmark_start..].find('>') else {
                break;
            };
            let element = &xml[bookmark_start..bookmark_start + close + 1];
            if let Some(value) = attr_value(element, "w:id") {
                if let Ok(value) = value.parse::<u32>() {
                    id = id.max(value + 1);
                }
            }
            search = bookmark_start + close + 1;
        }
        let safe_name = name.replace('&', "&amp;").replace('"', "&quot;");
        paragraph.insert_str(
            insert_at,
            &format!("<w:bookmarkStart w:id=\"{id}\" w:name=\"{safe_name}\"/>"),
        );
        let close_end = paragraph.len() - "</w:p>".len();
        paragraph.insert_str(
            close_end,
            &format!("<w:bookmarkEnd w:id=\"{id}\"/>"),
        );
        Ok(format!("{}{}{}", &xml[..start], paragraph, &xml[end..]))
    })
}

fn patch_docx_footnote(
    source: &[u8],
    ordinal: u32,
    text: &str,
) -> Result<Vec<u8>, String> {
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 document.xml")?;
    let existing = read_zip_entry(source, "word/footnotes.xml")?;
    let (footnotes, footnote_id) = match existing {
        Some(mut xml) => {
            let mut id = 1u32;
            let mut search = 0usize;
            while let Some(relative) = xml[search..].find("<w:footnote ") {
                let start = search + relative;
                let Some(close) = xml[start..].find('>') else {
                    break;
                };
                if let Some(value) = attr_value(&xml[start..start + close + 1], "w:id") {
                    if let Ok(value) = value.parse::<u32>() {
                        id = id.max(value + 1);
                    }
                }
                search = start + close + 1;
            }
            let close = xml.rfind("</w:footnotes>").ok_or("footnotes 不完整")?;
            xml.insert_str(
                close,
                &format!(
                    "<w:footnote w:id=\"{id}\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></w:footnote>",
                    escape_xml(text)
                ),
            );
            (xml, id)
        }
        None => (
            format!(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:footnotes xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:footnote w:type=\"separator\" w:id=\"-1\"><w:p><w:r><w:separator/></w:r></w:p></w:footnote><w:footnote w:type=\"continuationSeparator\" w:id=\"0\"><w:p><w:r><w:continuationSeparator/></w:r></w:p></w:footnote><w:footnote w:id=\"1\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></w:footnote></w:footnotes>",
                escape_xml(text)
            ),
            1,
        ),
    };
    let mut new_document = document.clone();
    let (start, end) = paragraph_bounds(&new_document, ordinal)?;
    let close = start + new_document[start..end].rfind("</w:p>").ok_or("段落不完整")?;
    new_document.insert_str(
        close,
        &format!(
            "<w:r><w:rPr><w:rStyle w:val=\"FootnoteReference\"/></w:rPr><w:footnoteReference w:id=\"{footnote_id}\"/></w:r>"
        ),
    );
    let mut rels = read_zip_entry(source, "word/_rels/document.xml.rels")?
        .unwrap_or_else(|| {
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
        });
    if !rels.contains("relationships/footnotes") {
        let rid = format!("rId{}", next_relationship_id(&rels));
        if let Some(position) = rels.rfind("</Relationships>") {
            rels.insert_str(
                position,
                &format!(
                    "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/footnotes\" Target=\"footnotes.xml\"/>"
                ),
            );
        }
    }
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?
        .unwrap_or_else(|| {
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
        });
    if !content_types.contains("/word/footnotes.xml") {
        if let Some(position) = content_types.rfind("</Types>") {
            content_types.insert_str(
                position,
                "<Override PartName=\"/word/footnotes.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.footnotes+xml\"/>",
            );
        }
    }
    let mut replacements = vec![
        ("word/document.xml".to_owned(), new_document),
        ("word/_rels/document.xml.rels".to_owned(), rels),
        ("[Content_Types].xml".to_owned(), content_types),
    ];
    let mut additions = Vec::new();
    if read_zip_entry(source, "word/footnotes.xml")?.is_some() {
        replacements.push(("word/footnotes.xml".to_owned(), footnotes));
    } else {
        additions.push(("word/footnotes.xml".to_owned(), footnotes.into_bytes()));
    }
    rewrite_docx_with_additions(source, &replacements, &additions)
}

fn remove_docx_bookmark(source: &[u8], name: &str) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let safe_name = name.replace('&', "&amp;").replace('"', "&quot;");
        let marker = format!("w:name=\"{safe_name}\"");
        let Some(name_position) = xml.find(&marker) else {
            return Err("找不到该书签".to_owned());
        };
        let start = xml[..name_position]
            .rfind("<w:bookmarkStart")
            .ok_or("书签节点不完整")?;
        let end = start + xml[start..].find('>').ok_or("书签节点不完整")? + 1;
        let element = &xml[start..end];
        let id = attr_value(element, "w:id").ok_or("书签缺少 id")?;
        let mut result = xml.to_owned();
        result.replace_range(start..end, "");
        let end_tag = format!("<w:bookmarkEnd w:id=\"{id}\"/>");
        if let Some(position) = result.find(&end_tag) {
            result.replace_range(position..position + end_tag.len(), "");
        }
        Ok(result)
    })
}

fn remove_docx_hf_reference(
    source: &[u8],
    kind: &str,
    hf_type: &str,
    section_index: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let mut search = 0usize;
        let mut bounds = None;
        for _ in 0..=section_index {
            let start = search + xml[search..].find("<w:sectPr").ok_or("找不到 sectPr")?;
            let end = start
                + xml[start..]
                    .find("</w:sectPr>")
                    .ok_or("sectPr 不完整")?
                + "</w:sectPr>".len();
            bounds = Some((start, end));
            search = end;
        }
        let (start, end) = bounds.ok_or("找不到 sectPr")?;
        let mut section = xml[start..end].to_owned();
        let tag = format!("<w:{kind}Reference");
        let mut position = 0usize;
        while let Some(relative) = section[position..].find(&tag) {
            let absolute = position + relative;
            let Some(close) = section[absolute..].find(">") else {
                break;
            };
            let element_end = absolute + close + 1;
            let element = &section[absolute..element_end];
            if element.contains(&format!("w:type=\"{hf_type}\"")) {
                section.replace_range(absolute..element_end, "");
                position = absolute;
            } else {
                position = element_end;
            }
        }
        Ok(format!("{}{}{}", &xml[..start], section, &xml[end..]))
    })
}

fn patch_docx_page(
    source: &[u8],
    action: PageAction,
    section_index: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let mut search = 0usize;
        let mut found = None;
        for _ in 0..=section_index {
            let relative = xml[search..].find("<w:sectPr").ok_or("找不到 sectPr")?;
            let start = search + relative;
            let end = start
                + xml[start..]
                    .find("</w:sectPr>")
                    .ok_or("sectPr 不完整")?
                + "</w:sectPr>".len();
            found = Some((start, end));
            search = end;
        }
        let (start, end) = found.ok_or("找不到 sectPr")?;
        let section = patch_section(&xml[start..end], action);
        Ok(format!("{}{}{}", &xml[..start], section, &xml[end..]))
    })
}

fn paragraph_bounds(xml: &str, ordinal: u32) -> Result<(usize, usize), String> {
    let mut search = 0usize;
    let mut current = 0u32;
    while let Some(rel) = xml[search..].find("<w:p") {
        let start = search + rel;
        match xml.as_bytes().get(start + 4) {
            Some(b' ') | Some(b'>') | Some(b'/') => {}
            _ => {
                search = start + 4;
                continue;
            }
        }
        let Some(close_rel) = xml[start..].find("</w:p>") else {
            break;
        };
        let end = start + close_rel + "</w:p>".len();
        if current == ordinal {
            return Ok((start, end));
        }
        current += 1;
        search = end;
    }
    Err(format!("找不到第 {ordinal} 个段落"))
}

fn patch_docx_page_break(source: &[u8], ordinal: u32) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (start, end) = paragraph_bounds(xml, ordinal)?;
        let mut body = xml[start..end].to_owned();
        if let Some(close) = body.rfind("</w:p>") {
            body.insert_str(
                close,
                "<w:r><w:br w:type=\"page\"/></w:r>",
            );
        }
        Ok(format!("{}{}{}", &xml[..start], body, &xml[end..]))
    })
}

fn patch_docx_insert(
    source: &[u8],
    ordinal: u32,
    fragment: String,
    inside: bool,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (start, end) = paragraph_bounds(xml, ordinal)?;
        let pos = if inside {
            end.saturating_sub("</w:p>".len())
        } else {
            end
        };
        Ok(format!(
            "{}{}{}",
            &xml[..pos],
            fragment,
            &xml[pos..]
        ))
    })
}

fn read_zip_entry(source: &[u8], name: &str) -> Result<Option<String>, String> {
    use std::io::{Cursor, Read};
    use zip::ZipArchive;

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.name() == name {
            let mut data = Vec::new();
            file.read_to_end(&mut data).map_err(|e| e.to_string())?;
            return Ok(Some(String::from_utf8_lossy(&data).to_string()));
        }
    }
    Ok(None)
}

fn rewrite_docx_replacements(
    source: &[u8],
    replacements: &[(String, String)],
) -> Result<Vec<u8>, String> {
    use std::io::{Cursor, Read, Write};
    use zip::write::SimpleFileOptions;
    use zip::{CompressionMethod, ZipArchive, ZipWriter};

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.is_dir() {
            continue;
        }
        let name = file.name().to_owned();
        let mut data = Vec::new();
        file.read_to_end(&mut data).map_err(|e| e.to_string())?;
        if let Some((_, replacement)) = replacements.iter().find(|(n, _)| n == &name) {
            data = replacement.clone().into_bytes();
        }
        files.push((name, data));
    }
    let mut writer = ZipWriter::new(Cursor::new(Vec::new()));
    let options = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    for (name, data) in files {
        writer.start_file(name, options).map_err(|e| e.to_string())?;
        writer.write_all(&data).map_err(|e| e.to_string())?;
    }
    let cursor = writer.finish().map_err(|e| e.to_string())?;
    Ok(cursor.into_inner())
}

fn escape_attr(text: &str) -> String {
    escape_xml(text).replace('"', "&quot;")
}

fn patch_docx_hyperlink(
    source: &[u8],
    ordinal: u32,
    url: &str,
    text: &str,
) -> Result<Vec<u8>, String> {
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let mut max_id = 0u32;
    let mut search = 0usize;
    while let Some(rel) = rels[search..].find("Id=\"rId") {
        let start = search + rel + "Id=\"rId".len();
        let digits: String = rels[start..]
            .chars()
            .take_while(|c| c.is_ascii_digit())
            .collect();
        if let Ok(value) = digits.parse::<u32>() {
            max_id = max_id.max(value);
        }
        search = start;
    }
    let rid = format!("rId{}", max_id + 1);
    let link = format!(
        "<w:hyperlink r:id=\"{rid}\"><w:r><w:rPr><w:color w:val=\"0563C1\"/><w:u w:val=\"single\"/></w:rPr><w:t xml:space=\"preserve\">{}</w:t></w:r></w:hyperlink>",
        escape_xml(text)
    );
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (start, end) = paragraph_bounds(&document, ordinal)?;
    let pos = end.saturating_sub("</w:p>".len());
    let new_document = format!(
        "{}{}{}",
        &document[..pos],
        link,
        &document[pos..]
    );
    let relationship = format!(
        "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink\" Target=\"{}\" TargetMode=\"External\"/>",
        escape_attr(url)
    );
    let new_rels = if let Some(pos) = rels.rfind("</Relationships>") {
        format!("{}{}{}", &rels[..pos], relationship, &rels[pos..])
    } else {
        rels
    };
    rewrite_docx_replacements(
        source,
        &[
            ("word/document.xml".to_owned(), new_document),
            ("word/_rels/document.xml.rels".to_owned(), new_rels),
        ],
    )
}

fn zip_entry_names(source: &[u8]) -> Result<Vec<String>, String> {
    use std::io::Cursor;
    use zip::ZipArchive;

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut names = Vec::new();
    for i in 0..archive.len() {
        let file = archive.by_index(i).map_err(|e| e.to_string())?;
        names.push(file.name().to_owned());
    }
    Ok(names)
}

fn rewrite_docx_with_additions(
    source: &[u8],
    replacements: &[(String, String)],
    additions: &[(String, Vec<u8>)],
) -> Result<Vec<u8>, String> {
    use std::io::{Cursor, Read, Write};
    use zip::write::SimpleFileOptions;
    use zip::{CompressionMethod, ZipArchive, ZipWriter};

    let mut archive = ZipArchive::new(Cursor::new(source)).map_err(|e| e.to_string())?;
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    for i in 0..archive.len() {
        let mut file = archive.by_index(i).map_err(|e| e.to_string())?;
        if file.is_dir() {
            continue;
        }
        let name = file.name().to_owned();
        let mut data = Vec::new();
        file.read_to_end(&mut data).map_err(|e| e.to_string())?;
        if let Some((_, replacement)) = replacements.iter().find(|(n, _)| n == &name) {
            data = replacement.clone().into_bytes();
        }
        files.push((name, data));
    }
    for (name, data) in additions {
        if !files.iter().any(|(n, _)| n == name) {
            files.push((name.clone(), data.clone()));
        }
    }
    let mut writer = ZipWriter::new(Cursor::new(Vec::new()));
    let options = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    for (name, data) in files {
        writer.start_file(name, options).map_err(|e| e.to_string())?;
        writer.write_all(&data).map_err(|e| e.to_string())?;
    }
    let cursor = writer.finish().map_err(|e| e.to_string())?;
    Ok(cursor.into_inner())
}

fn next_relationship_id(rels: &str) -> u32 {
    let mut max_id = 0u32;
    let mut search = 0usize;
    while let Some(rel) = rels[search..].find("Id=\"rId") {
        let start = search + rel + "Id=\"rId".len();
        let digits: String = rels[start..]
            .chars()
            .take_while(|c| c.is_ascii_digit())
            .collect();
        if let Ok(value) = digits.parse::<u32>() {
            max_id = max_id.max(value);
        }
        search = start;
    }
    max_id + 1
}

fn math_run(text: &str) -> String {
    if text.is_empty() {
        return String::new();
    }
    format!(
        "<m:r><m:t xml:space=\"preserve\">{}</m:t></m:r>",
        escape_xml(text)
    )
}

fn math_read_command(chars: &[char], position: &mut usize) -> String {
    *position += 1;
    let start = *position;
    while *position < chars.len() && chars[*position].is_ascii_alphabetic() {
        *position += 1;
    }
    chars[start..*position].iter().collect()
}

fn math_symbol(command: &str) -> &'static str {
    match command {
        "alpha" => "α",
        "beta" => "β",
        "gamma" => "γ",
        "delta" => "δ",
        "theta" => "θ",
        "lambda" => "λ",
        "mu" => "μ",
        "pi" => "π",
        "sigma" => "σ",
        "phi" => "φ",
        "omega" => "ω",
        "epsilon" => "ε",
        "zeta" => "ζ",
        "eta" => "η",
        "kappa" => "κ",
        "nu" => "ν",
        "rho" => "ρ",
        "tau" => "τ",
        "chi" => "χ",
        "psi" => "ψ",
        "xi" => "ξ",
        "times" => "×",
        "cdot" => "·",
        "pm" => "±",
        "le" => "≤",
        "ge" => "≥",
        "ne" => "≠",
        "approx" => "≈",
        "equiv" => "≡",
        "sim" => "∼",
        "to" => "→",
        "partial" => "∂",
        "nabla" => "∇",
        "angle" => "∠",
        "degree" => "°",
        "prime" => "′",
        "infty" => "∞",
        "sum" => "∑",
        "int" => "∫",
        _ => "",
    }
}

fn math_raw_group(chars: &[char], position: &mut usize) -> String {
    while *position < chars.len() && chars[*position].is_whitespace() {
        *position += 1;
    }
    if *position >= chars.len() || chars[*position] != '{' {
        return String::new();
    }
    *position += 1;
    let mut depth = 1usize;
    let mut output = String::new();
    while *position < chars.len() {
        let character = chars[*position];
        *position += 1;
        if character == '{' {
            depth += 1;
            if depth > 1 {
                output.push(character);
            }
        } else if character == '}' {
            depth -= 1;
            if depth == 0 {
                break;
            }
            output.push(character);
        } else {
            output.push(character);
        }
    }
    output
}

fn math_from_text(text: &str) -> String {
    let chars: Vec<char> = text.chars().collect();
    let mut position = 0usize;
    math_parse(&chars, &mut position, None)
}

fn math_group(chars: &[char], position: &mut usize) -> String {
    while *position < chars.len() && chars[*position].is_whitespace() {
        *position += 1;
    }
    if *position >= chars.len() {
        return String::new();
    }
    if chars[*position] == '{' {
        *position += 1;
        let inner = math_parse(chars, position, Some('}'));
        if *position < chars.len() && chars[*position] == '}' {
            *position += 1;
        }
        return inner;
    }
    if chars[*position] == '\\' {
        let command = math_read_command(chars, position);
        let symbol = math_symbol(&command);
        if !symbol.is_empty() {
            return math_run(symbol);
        }
        return math_run(&command);
    }
    let character = chars[*position];
    *position += 1;
    math_run(&character.to_string())
}

fn math_parse(chars: &[char], position: &mut usize, stop: Option<char>) -> String {
    let mut output: Vec<String> = Vec::new();
    let mut buffer = String::new();
    while *position < chars.len() {
        let character = chars[*position];
        if Some(character) == stop {
            break;
        }
        if character == '\\' {
            if !buffer.is_empty() {
                output.push(math_run(&buffer));
                buffer.clear();
            }
            let start = *position;
            let command = math_read_command(chars, position);
            match command.as_str() {
                "frac" => {
                    let numerator = math_group(chars, position);
                    let denominator = math_group(chars, position);
                    output.push(format!(
                        "<m:f><m:num>{numerator}</m:num><m:den>{denominator}</m:den></m:f>"
                    ));
                }
                "sqrt" => {
                    let body = math_group(chars, position);
                    output.push(format!(
                        "<m:rad><m:radPr><m:degHide m:val=\"1\"/></m:radPr><m:deg/><m:e>{body}</m:e></m:rad>"
                    ));
                }
                "matrix" => {
                    let raw = math_raw_group(chars, position);
                    let rows: Vec<&str> = raw.split("\\\\").collect();
                    let cols = rows
                        .iter()
                        .map(|row| row.split('&').count())
                        .max()
                        .unwrap_or(1);
                    let mut rows_xml = String::new();
                    for row in rows {
                        if row.trim().is_empty() {
                            continue;
                        }
                        let mut cells = row.split('&');
                        let mut row_xml = String::new();
                        for cell in cells.by_ref() {
                            row_xml.push_str(&format!(
                                "<m:e>{}</m:e>",
                                math_from_text(cell.trim())
                            ));
                        }
                        if row_xml.is_empty() {
                            continue;
                        }
                        rows_xml.push_str(&format!("<m:mr>{row_xml}</m:mr>"));
                    }
                    output.push(format!(
                        "<m:m><m:mPr><m:mcs><m:mc><m:mcPr><m:count m:val=\"{cols}\"/><m:mcJc m:val=\"center\"/></m:mcPr></m:mc></m:mcs></m:mPr>{rows_xml}</m:m>"
                    ));
                }
                "paren" | "abs" => {
                    let body = math_group(chars, position);
                    let (begin, end) = if command == "paren" {
                        ("(", ")")
                    } else {
                        ("|", "|")
                    };
                    output.push(format!(
                        "<m:d><m:dPr><m:begChr m:val=\"{begin}\"/><m:endChr m:val=\"{end}\"/></m:dPr><m:e>{body}</m:e></m:d>"
                    ));
                }
                "sin" | "cos" | "tan" | "log" | "ln" | "lim" | "max" | "min" => {
                    output.push(math_run(&command));
                }
                "sum" | "int" => {
                    let mut sub = String::new();
                    let mut sup = String::new();
                    loop {
                        while *position < chars.len() && chars[*position].is_whitespace() {
                            *position += 1;
                        }
                        if *position < chars.len() && chars[*position] == '_' {
                            *position += 1;
                            sub = math_group(chars, position);
                        } else if *position < chars.len() && chars[*position] == '^' {
                            *position += 1;
                            sup = math_group(chars, position);
                        } else {
                            break;
                        }
                    }
                    let body = if *position < chars.len() && chars[*position] == '{' {
                        math_group(chars, position)
                    } else {
                        math_parse(chars, position, stop)
                    };
                    let symbol = if command == "sum" { "∑" } else { "∫" };
                    let location = if command == "sum" { "undOvr" } else { "subSup" };
                    output.push(format!(
                        "<m:nary><m:naryPr><m:chr m:val=\"{symbol}\"/><m:limLoc m:val=\"{location}\"/></m:naryPr><m:sub>{sub}</m:sub><m:sup>{sup}</m:sup><m:e>{body}</m:e></m:nary>"
                    ));
                }
                _ => {
                    let symbol = math_symbol(&command);
                    if !symbol.is_empty() {
                        output.push(math_run(symbol));
                    } else if !command.is_empty() {
                        output.push(math_run(&command));
                    } else {
                        output.push(math_run(&chars[start..*position].iter().collect::<String>()));
                    }
                }
            }
        } else if character == '{' {
            if !buffer.is_empty() {
                output.push(math_run(&buffer));
                buffer.clear();
            }
            *position += 1;
            output.push(math_parse(chars, position, Some('}')));
            if *position < chars.len() && chars[*position] == '}' {
                *position += 1;
            }
        } else if character == '^' || character == '_' {
            if !buffer.is_empty() {
                output.push(math_run(&buffer));
                buffer.clear();
            }
            *position += 1;
            let script = math_group(chars, position);
            let base = output.pop().unwrap_or_else(|| math_run(""));
            if character == '^' {
                output.push(format!(
                    "<m:sSup><m:e>{base}</m:e><m:sup>{script}</m:sup></m:sSup>"
                ));
            } else {
                output.push(format!(
                    "<m:sSub><m:e>{base}</m:e><m:sub>{script}</m:sub></m:sSub>"
                ));
            }
        } else {
            buffer.push(character);
            *position += 1;
        }
    }
    if !buffer.is_empty() {
        output.push(math_run(&buffer));
    }
    output.concat()
}

fn omml_from_formula(input: &str) -> String {
    let chars: Vec<char> = input.chars().collect();
    let mut position = 0usize;
    let body = math_parse(&chars, &mut position, None);
    format!("<m:oMath>{body}</m:oMath>")
}

fn patch_ppt_highlight(
    source: &[u8],
    part: &str,
    native_id: u32,
    hex: &str,
) -> Result<Vec<u8>, String> {
    let mut slide = read_zip_entry(source, part)?.ok_or("幻灯片 XML 缺失")?;
    let mut search = 0usize;
    let mut found = false;
    while let Some(relative) = slide[search..].find("<p:sp>") {
        let block_start = search + relative;
        let Some(close) = slide[block_start..].find("</p:sp>") else {
            break;
        };
        let block_end = block_start + close + "</p:sp>".len();
        let block = slide[block_start..block_end].to_owned();
        if !block.contains(&format!("<p:cNvPr id=\"{native_id}\"")) {
            search = block_end;
            continue;
        }
        let mut patched = block;
        loop {
            let Some(position) = patched.find("<a:highlight") else {
                break;
            };
            let Some(close) = patched[position..].find("</a:highlight>") else {
                break;
            };
            patched.replace_range(
                position..position + close + "</a:highlight>".len(),
                "",
            );
        }
        let highlight = format!(
            "<a:highlight><a:srgbClr val=\"{hex}\"/></a:highlight>"
        );
        let mut position = 0usize;
        let mut any = false;
        while let Some(relative) = patched[position..].find("<a:rPr") {
            let start = position + relative;
            let Some(gt) = patched[start..].find('>') else {
                break;
            };
            let end = start + gt;
            if patched[..=end].ends_with("/>") {
                patched.replace_range(
                    end - 1..end + 1,
                    &format!(">{highlight}</a:rPr>"),
                );
            } else if let Some(close) = patched[start..].find("</a:rPr>") {
                patched.insert_str(start + close, &highlight);
            }
            any = true;
            position = start + 1;
        }
        if !any {
            if let Some(opening) = patched.find("<a:r>") {
                patched.insert_str(
                    opening + "<a:r>".len(),
                    &format!("<a:rPr>{highlight}</a:rPr>"),
                );
            }
        }
        slide.replace_range(block_start..block_end, &patched);
        found = true;
        break;
    }
    if !found {
        return Err("找不到对应文字对象".to_owned());
    }
    rewrite_docx_with_additions(source, &[(part.to_owned(), slide)], &[])
}

fn patch_ppt_line_spacing(
    source: &[u8],
    part: &str,
    native_id: u32,
    percent: f32,
) -> Result<Vec<u8>, String> {
    let mut slide = read_zip_entry(source, part)?.ok_or("幻灯片 XML 缺失")?;
    let mut search = 0usize;
    let mut found = false;
    while let Some(relative) = slide[search..].find("<p:sp>") {
        let block_start = search + relative;
        let Some(close) = slide[block_start..].find("</p:sp>") else {
            break;
        };
        let block_end = block_start + close + "</p:sp>".len();
        let block = slide[block_start..block_end].to_owned();
        if !block.contains(&format!("<p:cNvPr id=\"{native_id}\"")) {
            search = block_end;
            continue;
        }
        let Some(body_start) = block.find("<p:txBody>") else {
            return Err("该对象没有文字内容".to_owned());
        };
        let Some(body_close) = block[body_start..].find("</p:txBody>") else {
            return Err("文本框不完整".to_owned());
        };
        let body_end = body_start + body_close + "</p:txBody>".len();
        let mut body = block[body_start..body_end].to_owned();
        loop {
            let Some(position) = body.find("<a:lnSpc") else {
                break;
            };
            let Some(end) = body[position..].find("</a:lnSpc>") else {
                break;
            };
            body.replace_range(
                position..position + end + "</a:lnSpc>".len(),
                "",
            );
        }
        let spacing = format!(
            "<a:lnSpc><a:spcPct val=\"{}\"/></a:lnSpc>",
            (percent * 1000.0) as i64
        );
        let mut position = 0usize;
        while let Some(relative) = body[position..].find("<a:p>") {
            let start = position + relative;
            let Some(close) = body[start..].find("</a:p>") else {
                break;
            };
            let end = start + close + "</a:p>".len();
            let mut paragraph = body[start..end].to_owned();
            if let Some(ppr) = paragraph.find("<a:pPr") {
                let Some(gt) = paragraph[ppr..].find('>') else {
                    break;
                };
                if paragraph[..=ppr + gt].ends_with("/>") {
                    let opening = format!("{}>", &paragraph[..ppr + gt - 1]);
                    paragraph = format!(
                        "{opening}{spacing}</a:pPr>{}",
                        &paragraph[ppr + gt + 1..]
                    );
                } else {
                    paragraph.insert_str(ppr + gt + 1, &spacing);
                }
            } else if let Some(gt) = paragraph.find('>') {
                paragraph.insert_str(
                    gt + 1,
                    &format!("<a:pPr>{spacing}</a:pPr>"),
                );
            }
            body.replace_range(start..end, &paragraph);
            position = start + paragraph.len();
        }
        let mut new_block = block;
        new_block.replace_range(body_start..body_end, &body);
        slide.replace_range(block_start..block_end, &new_block);
        found = true;
        break;
    }
    if !found {
        return Err("找不到对应文字对象".to_owned());
    }
    rewrite_docx_with_additions(source, &[(part.to_owned(), slide)], &[])
}

fn patch_docx_image(
    source: &[u8],
    ordinal: u32,
    image_bytes: &[u8],
    ext: &str,
    width: u32,
    height: u32,
) -> Result<Vec<u8>, String> {
    let mime = match ext {
        "png" => "image/png",
        "jpg" | "jpeg" => "image/jpeg",
        "gif" => "image/gif",
        "bmp" => "image/bmp",
        "webp" => "image/webp",
        _ => return Err(format!("不支持的图片格式：{ext}")),
    };
    let names = zip_entry_names(source)?;
    let mut index = 1u32;
    let media_name = loop {
        let candidate = format!("word/media/filemeow_image_{index}.{ext}");
        if !names.iter().any(|name| name == &candidate) {
            break candidate;
        }
        index += 1;
    };
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let rid_number = next_relationship_id(&rels);
    let rid = format!("rId{rid_number}");
    let max_width = 5_486_400u64;
    let mut cx = u64::from(width) * 9525;
    let mut cy = u64::from(height) * 9525;
    if cx > max_width {
        cy = cy * max_width / cx.max(1);
        cx = max_width;
    }
    let drawing = format!(
        "<w:r><w:drawing><wp:inline xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{cx}\" cy=\"{cy}\"/><wp:docPr id=\"{rid_number}\" name=\"Picture {rid_number}\"/><a:graphic xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:nvPicPr><pic:cNvPr id=\"{rid_number}\" name=\"{}\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"{rid}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>",
        media_name.rsplit('/').next().unwrap_or("image")
    );
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (start, end) = paragraph_bounds(&document, ordinal)?;
    let pos = end.saturating_sub("</w:p>".len());
    let new_document = format!("{}{}{}", &document[..pos], drawing, &document[pos..]);
    let target = media_name
        .strip_prefix("word/")
        .unwrap_or(media_name.as_str());
    let relationship = format!(
        "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"{target}\"/>"
    );
    let new_rels = if let Some(pos) = rels.rfind("</Relationships>") {
        format!("{}{}{}", &rels[..pos], relationship, &rels[pos..])
    } else {
        rels
    };
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if !content_types.contains(&format!("Extension=\"{ext}\"")) {
        let insert_at = content_types
            .find("<Override")
            .or_else(|| content_types.rfind("</Types>"));
        if let Some(pos) = insert_at {
            content_types.insert_str(
                pos,
                &format!("<Default Extension=\"{ext}\" ContentType=\"{mime}\"/>"),
            );
        }
    }
    rewrite_docx_with_additions(
        source,
        &[
            ("word/document.xml".to_owned(), new_document),
            ("word/_rels/document.xml.rels".to_owned(), new_rels),
            ("[Content_Types].xml".to_owned(), content_types),
        ],
        &[(media_name, image_bytes.to_vec())],
    )
}

fn list_definition(kind: ListKind, num_id: u32) -> String {
    let (format, text, run_props) = match kind {
        ListKind::Bullet => (
            "bullet",
            "•",
            "<w:rPr><w:rFonts w:ascii=\"Symbol\" w:hAnsi=\"Symbol\"/></w:rPr>",
        ),
        ListKind::Number => ("decimal", "%1.", ""),
    };
    format!(
        "<w:abstractNum w:abstractNumId=\"{num_id}\"><w:multiLevelType w:val=\"hybridMultilevel\"/><w:lvl w:ilvl=\"0\"><w:start w:val=\"1\"/><w:numFmt w:val=\"{format}\"/><w:lvlText w:val=\"{text}\"/><w:lvlJc w:val=\"left\"/><w:pPr><w:ind w:left=\"720\" w:hanging=\"360\"/></w:pPr>{run_props}</w:lvl></w:abstractNum><w:num w:numId=\"{num_id}\"><w:abstractNumId w:val=\"{num_id}\"/></w:num>"
    )
}

fn apply_numpr(body: &str, num_id: u32) -> String {
    edit_props(body, "w:pPr", true, &|inner| {
        let next = remove_tag(inner, "w:numPr");
        format!(
            "{next}<w:numPr><w:ilvl w:val=\"0\"/><w:numId w:val=\"{num_id}\"/></w:numPr>"
        )
    })
}

fn patch_docx_list(source: &[u8], ordinal: u32, kind: ListKind) -> Result<Vec<u8>, String> {
    let existing_numbering = read_zip_entry(source, "word/numbering.xml")?;
    let numbering = existing_numbering.clone().unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:numbering xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"></w:numbering>".to_owned()
    });
    let mut max_id = 0u32;
    let mut search = 0usize;
    for prefix in ["w:numId=\"", "w:abstractNumId=\""] {
        search = 0;
        while let Some(rel) = numbering[search..].find(prefix) {
            let start = search + rel + prefix.len();
            let digits: String = numbering[start..]
                .chars()
                .take_while(|c| c.is_ascii_digit())
                .collect();
            if let Ok(value) = digits.parse::<u32>() {
                max_id = max_id.max(value);
            }
            search = start;
        }
    }
    let num_id = max_id + 1;
    let definition = list_definition(kind, num_id);
    let new_numbering = if let Some(pos) = numbering.rfind("</w:numbering>") {
        format!("{}{}{}", &numbering[..pos], definition, &numbering[pos..])
    } else {
        numbering
    };
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (start, end) = paragraph_bounds(&document, ordinal)?;
    let body = &document[start..end];
    let new_body = apply_numpr(body, num_id);
    let new_document = format!("{}{}{}", &document[..start], new_body, &document[end..]);
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let mut new_rels = rels.clone();
    if existing_numbering.is_none() {
        let rid = format!("rId{}", next_relationship_id(&rels));
        if let Some(pos) = new_rels.rfind("</Relationships>") {
            new_rels.insert_str(
                pos,
                &format!(
                    "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/numbering\" Target=\"numbering.xml\"/>"
                ),
            );
        }
    }
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if existing_numbering.is_none() && !content_types.contains("/word/numbering.xml") {
        if let Some(pos) = content_types.rfind("</Types>") {
            content_types.insert_str(
                pos,
                "<Override PartName=\"/word/numbering.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml\"/>",
            );
        }
    }
    let replacements = vec![
        ("word/document.xml".to_owned(), new_document),
        ("word/_rels/document.xml.rels".to_owned(), new_rels),
        ("[Content_Types].xml".to_owned(), content_types),
        ("word/numbering.xml".to_owned(), new_numbering.clone()),
    ];
    let additions = if existing_numbering.is_none() {
        vec![("word/numbering.xml".to_owned(), new_numbering.into_bytes())]
    } else {
        Vec::new()
    };
    rewrite_docx_with_additions(source, &replacements, &additions)
}

fn patch_docx_page_number(source: &[u8]) -> Result<Vec<u8>, String> {
    let names = zip_entry_names(source)?;
    let mut number = 1u32;
    let footer_name = loop {
        let candidate = format!("word/footer{number}.xml");
        if !names.iter().any(|name| name == &candidate) {
            break candidate;
        }
        number += 1;
    };
    let footer_target = footer_name
        .strip_prefix("word/")
        .unwrap_or(footer_name.as_str())
        .to_owned();
    let footer = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:ftr xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr><w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> PAGE </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r><w:r><w:t>1</w:t></w:r><w:r><w:fldChar w:fldCharType=\"end\"/></w:r></w:p></w:ftr>".to_owned();
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let rid = format!("rId{}", next_relationship_id(&rels));
    let mut new_rels = rels.clone();
    if let Some(pos) = new_rels.rfind("</Relationships>") {
        new_rels.insert_str(
            pos,
            &format!(
                "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer\" Target=\"{footer_target}\"/>"
            ),
        );
    }
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX missing word/document.xml")?;
    let sect_start = document.find("<w:sectPr").ok_or("sectPr not found")?;
    let sect_end = sect_start
        + document[sect_start..]
            .find("</w:sectPr>")
            .ok_or("sectPr incomplete")?
        + "</w:sectPr>".len();
    let mut section = document[sect_start..sect_end].to_owned();
    let mut pos = 0usize;
    while let Some(rel) = section[pos..].find("<w:footerReference") {
        let start = pos + rel;
        let Some(gt) = section[start..].find('>') else {
            break;
        };
        let end = start + gt + 1;
        let element = &section[start..end];
        if element.contains("w:type=\"default\"") {
            section.replace_range(start..end, "");
            pos = start;
        } else {
            pos = end;
        }
    }
    let open_end = section.find('>').map(|offset| offset + 1).unwrap_or(0);
    section.insert_str(
        open_end,
        &format!("<w:footerReference w:type=\"default\" r:id=\"{rid}\"/>"),
    );
    let new_document = format!("{}{}{}", &document[..sect_start], section, &document[sect_end..]);
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if !content_types.contains(&format!("/{footer_name}")) {
        if let Some(pos) = content_types.rfind("</Types>") {
            content_types.insert_str(
                pos,
                &format!(
                    "<Override PartName=\"/{footer_name}\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml\"/>"
                ),
            );
        }
    }
    rewrite_docx_with_additions(
        source,
        &[
            ("word/document.xml".to_owned(), new_document),
            ("word/_rels/document.xml.rels".to_owned(), new_rels),
            ("[Content_Types].xml".to_owned(), content_types),
        ],
        &[(footer_name, footer.into_bytes())],
    )
}

fn patch_docx_comment(source: &[u8], ordinal: u32, text: &str) -> Result<Vec<u8>, String> {
    let existing = read_zip_entry(source, "word/comments.xml")?;
    let comments = existing.clone().unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:comments xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"></w:comments>".to_owned()
    });
    let mut max_id = 0i32;
    let mut search = 0usize;
    while let Some(rel) = comments[search..].find("w:id=\"") {
        let start = search + rel + "w:id=\"".len();
        let digits: String = comments[start..]
            .chars()
            .take_while(|c| c.is_ascii_digit())
            .collect();
        if let Ok(value) = digits.parse::<i32>() {
            max_id = max_id.max(value);
        }
        search = start;
    }
    let id = max_id + 1;
    let comment = format!(
        "<w:comment w:id=\"{id}\" w:author=\"FileMeow\" w:date=\"2026-12-10T00:00:00Z\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></w:comment>",
        escape_xml(text)
    );
    let new_comments = if let Some(pos) = comments.rfind("</w:comments>") {
        format!("{}{}{}", &comments[..pos], comment, &comments[pos..])
    } else {
        comments
    };
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (start, end) = paragraph_bounds(&document, ordinal)?;
    let mut body = document[start..end].to_owned();
    let open_end = body.find('>').map(|offset| offset + 1).unwrap_or(0);
    let insert_at = if body[open_end..].starts_with("<w:pPr>") {
        body[open_end..]
            .find("</w:pPr>")
            .map(|offset| open_end + offset + "</w:pPr>".len())
            .unwrap_or(open_end)
    } else {
        open_end
    };
    body.insert_str(
        insert_at,
        &format!("<w:commentRangeStart w:id=\"{id}\"/>"),
    );
    if let Some(close) = body.rfind("</w:p>") {
        body.insert_str(
            close,
            &format!(
                "<w:commentRangeEnd w:id=\"{id}\"/><w:r><w:rPr><w:rStyle w:val=\"CommentReference\"/></w:rPr><w:commentReference w:id=\"{id}\"/></w:r>"
            ),
        );
    }
    let new_document = format!("{}{}{}", &document[..start], body, &document[end..]);
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let mut new_rels = rels.clone();
    if !rels.contains("relationships/comments") {
        let rid = format!("rId{}", next_relationship_id(&rels));
        if let Some(pos) = new_rels.rfind("</Relationships>") {
            new_rels.insert_str(
                pos,
                &format!(
                    "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/comments\" Target=\"comments.xml\"/>"
                ),
            );
        }
    }
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if !content_types.contains("/word/comments.xml") {
        if let Some(pos) = content_types.rfind("</Types>") {
            content_types.insert_str(
                pos,
                "<Override PartName=\"/word/comments.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.comments+xml\"/>",
            );
        }
    }
    let replacements = vec![
        ("word/document.xml".to_owned(), new_document),
        ("word/_rels/document.xml.rels".to_owned(), new_rels),
        ("[Content_Types].xml".to_owned(), content_types),
        ("word/comments.xml".to_owned(), new_comments.clone()),
    ];
    let additions = if existing.is_none() {
        vec![("word/comments.xml".to_owned(), new_comments.into_bytes())]
    } else {
        Vec::new()
    };
    rewrite_docx_with_additions(source, &replacements, &additions)
}

fn build_ppt_table_xml(id: u32, rows: u32, cols: u32) -> String {
    let total_w = 5486400i64;
    let col_w = total_w / cols.max(1) as i64;
    let row_h = 400000i64;
    let total_h = row_h * rows.max(1) as i64;
    let x = 3352800i64;
    let y = 4000000i64;
    let mut grid = String::new();
    for _ in 0..cols.max(1) {
        grid.push_str(&format!("<a:gridCol w=\"{col_w}\"/>"));
    }
    let mut body = String::new();
    for _ in 0..rows.max(1) {
        body.push_str(&format!("<a:tr h=\"{row_h}\">"));
        for _ in 0..cols.max(1) {
            body.push_str(
                "<a:tc><a:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"zh-CN\" sz=\"1200\"/></a:p></a:txBody><a:tcPr/></a:tc>",
            );
        }
        body.push_str("</a:tr>");
    }
    format!(
        "<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{id}\" name=\"Table {id}\"/><p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr><p:xfrm><a:off x=\"{x}\" y=\"{y}\"/><a:ext cx=\"{total_w}\" cy=\"{total_h}\"/></p:xfrm><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/table\"><a:tbl><a:tblPr firstRow=\"1\" bandRow=\"1\"><a:tableStyleId>{{5C22544A-7EE6-4342-B048-85BDC9FD1C3A}}</a:tableStyleId></a:tblPr><a:tblGrid>{grid}</a:tblGrid>{body}</a:tbl></a:graphicData></a:graphic></p:graphicFrame>"
    )
}

fn max_shape_id(xml: &str) -> u32 {
    let mut max = 1u32;
    let mut search = 0usize;
    while let Some(rel) = xml[search..].find(" id=\"") {
        let start = search + rel + " id=\"".len();
        let Some(end) = xml[start..].find('"') else {
            break;
        };
        if let Ok(value) = xml[start..start + end].parse::<u32>() {
            max = max.max(value);
        }
        search = start + end;
    }
    max
}

fn patch_docx_image_wrap(
    source: &[u8],
    image_index: usize,
    mode: &str,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let find_block = |open: &str, close: &str| -> Option<(usize, usize)> {
            let mut search = 0usize;
            let mut found = None;
            for _ in 0..=image_index {
                let relative = xml[search..].find(open)?;
                let start = search + relative;
                let end = start + xml[start..].find(close)? + close.len();
                found = Some((start, end));
                search = end;
            }
            found
        };
        let inline = find_block("<wp:inline", "</wp:inline>");
        let anchor = find_block("<wp:anchor", "</wp:anchor>");
        let (start, end, is_inline) = match (inline, anchor) {
            (Some(a), Some(b)) => {
                if a.0 <= b.0 {
                    (a.0, a.1, true)
                } else {
                    (b.0, b.1, false)
                }
            }
            (Some(a), None) => (a.0, a.1, true),
            (None, Some(b)) => (b.0, b.1, false),
            (None, None) => return Err("找不到对应图片".to_owned()),
        };
        let block = &xml[start..end];
        let wrap = match mode {
            "square" => "<wp:wrapSquare wrapText=\"bothSides\"/>",
            "top" => "<wp:wrapTopAndBottom/>",
            _ => "<wp:wrapSquare wrapText=\"bothSides\"/>",
        };
        if is_inline {
            if mode == "inline" {
                return Ok(xml.to_owned());
            }
            let extract = |tag: &str, close: Option<&str>| -> Option<String> {
                let tag_start = block.find(tag)?;
                let tag_end = tag_start + block[tag_start..].find('>')? + 1;
                let element = &block[tag_start..tag_end];
                if let Some(close) = close {
                    if !element.ends_with("/>") {
                        let end = tag_end + block[tag_end..].find(close)? + close.len();
                        return Some(block[tag_start..end].to_owned());
                    }
                }
                Some(element.to_owned())
            };
            let extent = extract("<wp:extent", None).ok_or("图片缺少 extent")?;
            let doc_pr = extract("<wp:docPr", Some("</wp:docPr>"))
                .ok_or("图片缺少 docPr")?;
            let graphic = extract("<a:graphic", Some("</a:graphic>"))
                .ok_or("图片缺少 graphic")?;
            let anchor = format!(
                "<wp:anchor distT=\"0\" distB=\"0\" distL=\"114300\" distR=\"114300\" simplePos=\"0\" relativeHeight=\"251658240\" behindDoc=\"0\" locked=\"0\" layoutInCell=\"1\" allowOverlap=\"1\"><wp:simplePos x=\"0\" y=\"0\"/><wp:positionH relativeFrom=\"column\"><wp:posOffset>0</wp:posOffset></wp:positionH><wp:positionV relativeFrom=\"paragraph\"><wp:posOffset>0</wp:posOffset></wp:positionV>{extent}{wrap}{doc_pr}{graphic}</wp:anchor>"
            );
            let mut result = xml.to_owned();
            result.replace_range(start..end, &anchor);
            Ok(result)
        } else {
            let mut new_block = block.to_owned();
            if let Some(wrap_start) = new_block.find("<wp:wrap") {
                let wrap_end = wrap_start
                    + new_block[wrap_start..]
                        .find('>')
                        .ok_or("wrap 节点不完整")?
                    + 1;
                new_block.replace_range(wrap_start..wrap_end, wrap);
            } else if let Some(doc_start) = new_block.find("<wp:docPr") {
                new_block.insert_str(doc_start, wrap);
            } else {
                return Err("图片缺少 wrap 插入位置".to_owned());
            }
            let mut result = xml.to_owned();
            result.replace_range(start..end, &new_block);
            Ok(result)
        }
    })
}

fn patch_docx_image_crop(
    source: &[u8],
    image_index: usize,
    crop: [i64; 4],
    alpha: i64,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let mut search = 0usize;
        let mut found = None;
        for _ in 0..=image_index {
            let Some(relative) = xml[search..].find("<a:blip") else {
                return Err("找不到对应图片".to_owned());
            };
            let start = search + relative;
            let end = start
                + xml[start..].find('>').ok_or("图片节点不完整")?
                + 1;
            found = Some((start, end));
            search = end;
        }
        let (start, end) = found.ok_or("找不到对应图片")?;
        let element = &xml[start..end];
        let replacement = if element.ends_with("/>") {
            format!(
                "{}><a:alpha val=\"{alpha}\"/></a:blip>",
                &element[..element.len() - 2]
            )
        } else {
            format!(
                "{}<a:alpha val=\"{alpha}\"/></a:blip>",
                &element[..element.len() - "</a:blip>".len()]
            )
        };
        let mut result = format!("{}{}{}", &xml[..start], replacement, &xml[end..]);
        let blip_end = start + replacement.len();
        let window_end = result[blip_end..]
            .find("</pic:blipFill>")
            .map(|offset| blip_end + offset)
            .unwrap_or_else(|| (blip_end + 4000).min(result.len()));
        let src_rect = format!(
            "<a:srcRect l=\"{}\" t=\"{}\" r=\"{}\" b=\"{}\"/>",
            crop[0], crop[1], crop[2], crop[3]
        );
        if let Some(relative) = result[blip_end..window_end].find("<a:srcRect") {
            let rect_start = blip_end + relative;
            let rect_end = rect_start
                + result[rect_start..]
                    .find('>')
                    .ok_or("srcRect 不完整")?
                + 1;
            result.replace_range(rect_start..rect_end, &src_rect);
        } else {
            result.insert_str(blip_end, &src_rect);
        }
        Ok(result)
    })
}

fn minimal_hf_xml(kind: &str, text: &str) -> String {
    let (root, ns) = if kind == "header" {
        ("w:hdr", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")
    } else {
        ("w:ftr", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")
    };
    format!(
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><{root} xmlns:w=\"{ns}\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></{root}>",
        escape_xml(text)
    )
}

fn default_hf_target(
    document: &str,
    rels: &str,
    kind: &str,
    hf_type: &str,
    section_index: usize,
) -> Option<String> {
    let mut search = 0usize;
    let mut bounds = None;
    for _ in 0..=section_index {
        let start = search + document[search..].find("<w:sectPr")?;
        let end = start + document[start..].find("</w:sectPr>")? + "</w:sectPr>".len();
        bounds = Some((start, end));
        search = end;
    }
    let (sect_start, sect_end) = bounds?;
    let section = &document[sect_start..sect_end];
    let tag = format!("<w:{kind}Reference");
    let mut search = 0usize;
    while let Some(rel) = section[search..].find(&tag) {
        let start = search + rel;
        let end = start + section[start..].find('>')? + 1;
        let element = &section[start..end];
        if element.contains(&format!("w:type=\"{hf_type}\"")) {
            if let Some(rid) = attr_value(element, "r:id") {
                let marker = format!("<Relationship Id=\"{rid}\"");
                let rel_start = rels.find(&marker)?;
                let rel_end = rel_start + rels[rel_start..].find('>')? + 1;
                let relationship = &rels[rel_start..rel_end];
                if let Some(target) = attr_value(relationship, "Target") {
                    return Some(
                        target.trim_start_matches('/').to_owned(),
                    );
                }
            }
        }
        search = end;
    }
    None
}

fn patch_existing_hf(
    source: &[u8],
    text: &str,
    kind: &str,
    hf_type: &str,
    section_index: usize,
) -> Result<Option<Vec<u8>>, String> {
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?
        .unwrap_or_default();
    let Some(target) = default_hf_target(&document, &rels, kind, hf_type, section_index) else {
        return Ok(None);
    };
    let part = if target.starts_with("word/") {
        target
    } else {
        format!("word/{target}")
    };
    if read_zip_entry(source, &part)?.is_none() {
        return Ok(None);
    }
    let xml = minimal_hf_xml(kind, text);
    Ok(Some(rewrite_docx_with_additions(
        source,
        &[(part, xml)],
        &[],
    )?))
}

fn patch_docx_header(source: &[u8], text: &str, hf_type: &str, section_index: usize) -> Result<Vec<u8>, String> {
    if section_index == 0 {
        if let Some(bytes) = patch_existing_hf(source, text, "header", hf_type, section_index)? {
            return Ok(bytes);
        }
    }
    let names = zip_entry_names(source)?;
    let mut number = 1u32;
    let header_name = loop {
        let candidate = format!("word/header{number}.xml");
        if !names.iter().any(|name| name == &candidate) {
            break candidate;
        }
        number += 1;
    };
    let header_target = header_name
        .strip_prefix("word/")
        .unwrap_or(header_name.as_str())
        .to_owned();
    let header = format!(
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:hdr xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></w:hdr>",
        escape_xml(text)
    );
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let rid = format!("rId{}", next_relationship_id(&rels));
    let mut new_rels = rels.clone();
    if let Some(pos) = new_rels.rfind("</Relationships>") {
        new_rels.insert_str(
            pos,
            &format!(
                "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/header\" Target=\"{header_target}\"/>"
            ),
        );
    }
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let mut sect_search = 0usize;
    let mut sect_bounds = None;
    for _ in 0..=section_index {
        let start = sect_search
            + document[sect_search..]
                .find("<w:sectPr")
                .ok_or("找不到 sectPr")?;
        let end = start
            + document[start..]
                .find("</w:sectPr>")
                .ok_or("sectPr 不完整")?
            + "</w:sectPr>".len();
        sect_bounds = Some((start, end));
        sect_search = end;
    }
    let (sect_start, sect_end) = sect_bounds.ok_or("找不到 sectPr")?;
    let mut section = document[sect_start..sect_end].to_owned();
    let mut pos = 0usize;
    while let Some(rel) = section[pos..].find("<w:headerReference") {
        let start = pos + rel;
        let Some(gt) = section[start..].find('>') else {
            break;
        };
        let end = start + gt + 1;
        let element = &section[start..end];
        if element.contains(&format!("w:type=\"{hf_type}\"")) {
            section.replace_range(start..end, "");
            pos = start;
        } else {
            pos = end;
        }
    }
    let open_end = section.find('>').map(|offset| offset + 1).unwrap_or(0);
    section.insert_str(
        open_end,
        &format!("<w:headerReference w:type=\"{hf_type}\" r:id=\"{rid}\"/>"),
    );
    let new_document = format!("{}{}{}", &document[..sect_start], section, &document[sect_end..]);
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if !content_types.contains(&format!("/{header_name}")) {
        if let Some(pos) = content_types.rfind("</Types>") {
            content_types.insert_str(
                pos,
                &format!(
                    "<Override PartName=\"/{header_name}\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml\"/>"
                ),
            );
        }
    }
    rewrite_docx_with_additions(
        source,
        &[
            ("word/document.xml".to_owned(), new_document),
            ("word/_rels/document.xml.rels".to_owned(), new_rels),
            ("[Content_Types].xml".to_owned(), content_types),
        ],
        &[(header_name, header.into_bytes())],
    )
}

fn patch_docx_footer(source: &[u8], text: &str, hf_type: &str, section_index: usize) -> Result<Vec<u8>, String> {
    if section_index == 0 {
        if let Some(bytes) = patch_existing_hf(source, text, "footer", hf_type, section_index)? {
            return Ok(bytes);
        }
    }
    let names = zip_entry_names(source)?;
    let mut number = 1u32;
    let footer_name = loop {
        let candidate = format!("word/footer{number}.xml");
        if !names.iter().any(|name| name == &candidate) {
            break candidate;
        }
        number += 1;
    };
    let footer_target = footer_name
        .strip_prefix("word/")
        .unwrap_or(footer_name.as_str())
        .to_owned();
    let footer = format!(
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:ftr xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p></w:ftr>",
        escape_xml(text)
    );
    let rels = read_zip_entry(source, "word/_rels/document.xml.rels")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>".to_owned()
    });
    let rid = format!("rId{}", next_relationship_id(&rels));
    let mut new_rels = rels.clone();
    if let Some(pos) = new_rels.rfind("</Relationships>") {
        new_rels.insert_str(
            pos,
            &format!(
                "<Relationship Id=\"{rid}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer\" Target=\"{footer_target}\"/>"
            ),
        );
    }
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let mut sect_search = 0usize;
    let mut sect_bounds = None;
    for _ in 0..=section_index {
        let start = sect_search
            + document[sect_search..]
                .find("<w:sectPr")
                .ok_or("找不到 sectPr")?;
        let end = start
            + document[start..]
                .find("</w:sectPr>")
                .ok_or("sectPr 不完整")?
            + "</w:sectPr>".len();
        sect_bounds = Some((start, end));
        sect_search = end;
    }
    let (sect_start, sect_end) = sect_bounds.ok_or("找不到 sectPr")?;
    let mut section = document[sect_start..sect_end].to_owned();
    let mut pos = 0usize;
    while let Some(rel) = section[pos..].find("<w:footerReference") {
        let start = pos + rel;
        let Some(gt) = section[start..].find('>') else {
            break;
        };
        let end = start + gt + 1;
        let element = &section[start..end];
        if element.contains(&format!("w:type=\"{hf_type}\"")) {
            section.replace_range(start..end, "");
            pos = start;
        } else {
            pos = end;
        }
    }
    let open_end = section.find('>').map(|offset| offset + 1).unwrap_or(0);
    section.insert_str(
        open_end,
        &format!("<w:footerReference w:type=\"{hf_type}\" r:id=\"{rid}\"/>"),
    );
    let new_document = format!("{}{}{}", &document[..sect_start], section, &document[sect_end..]);
    let mut content_types = read_zip_entry(source, "[Content_Types].xml")?.unwrap_or_else(|| {
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>".to_owned()
    });
    if !content_types.contains(&format!("/{footer_name}")) {
        if let Some(pos) = content_types.rfind("</Types>") {
            content_types.insert_str(
                pos,
                &format!(
                    "<Override PartName=\"/{footer_name}\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml\"/>"
                ),
            );
        }
    }
    rewrite_docx_with_additions(
        source,
        &[
            ("word/document.xml".to_owned(), new_document),
            ("word/_rels/document.xml.rels".to_owned(), new_rels),
            ("[Content_Types].xml".to_owned(), content_types),
        ],
        &[(footer_name, footer.into_bytes())],
    )
}

fn nth_element(
    xml: &str,
    open: &str,
    close: &str,
    index: usize,
) -> Option<(usize, usize)> {
    let mut search = 0usize;
    let mut current = 0usize;
    while let Some(rel) = xml[search..].find(open) {
        let start = search + rel;
        if !matches!(
            xml.as_bytes().get(start + open.len()),
            Some(b' ') | Some(b'>') | Some(b'/')
        ) {
            search = start + open.len();
            continue;
        }
        let end = start + xml[start..].find(close)? + close.len();
        if current == index {
            return Some((start, end));
        }
        current += 1;
        search = end;
    }
    None
}

fn table_bounds(xml: &str, index: usize) -> Result<(usize, usize), String> {
    nth_element(xml, "<w:tbl", "</w:tbl>", index)
        .ok_or_else(|| format!("找不到第 {} 个表格", index + 1))
}

fn row_bounds(table: &str, index: usize) -> Result<(usize, usize), String> {
    nth_element(table, "<w:tr", "</w:tr>", index)
        .ok_or_else(|| format!("找不到第 {} 行", index + 1))
}

fn cell_bounds(row: &str, index: usize) -> Result<(usize, usize), String> {
    nth_element(row, "<w:tc", "</w:tc>", index)
        .ok_or_else(|| format!("找不到第 {} 列", index + 1))
}

fn extract_wt_text(fragment: &str) -> String {
    let mut out = String::new();
    let mut search = 0usize;
    while let Some(rel) = fragment[search..].find("<w:t") {
        let start = search + rel;
        let Some(gt) = fragment[start..].find('>') else {
            break;
        };
        let content_start = start + gt + 1;
        let Some(close) = fragment[content_start..].find("</w:t>") else {
            break;
        };
        let content_end = content_start + close;
        out.push_str(&fragment[content_start..content_end]);
        search = content_end + "</w:t>".len();
    }
    out
}

fn table_cell_text(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
) -> Result<String, String> {
    let xml = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (ts, te) = table_bounds(&xml, table)?;
    let (rs, re) = row_bounds(&xml[ts..te], row)?;
    let (cs, ce) = cell_bounds(&xml[ts + rs..ts + re], col)?;
    Ok(extract_wt_text(&xml[ts + rs + cs..ts + rs + ce]))
}

fn patch_docx_table_cell(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
    text: &str,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let (rs, re) = row_bounds(&xml[ts..te], row)?;
        let (cs, ce) = cell_bounds(&xml[ts + rs..ts + re], col)?;
        let cell_start = ts + rs + cs;
        let cell_end = ts + rs + ce;
        let cell = &xml[cell_start..cell_end];
        let new_cell = if let Some((ps, pe)) = nth_element(cell, "<w:p", "</w:p>", 0) {
            let paragraph = replace_text_in_paragraph(&cell[ps..pe], text);
            format!("{}{}{}", &cell[..ps], paragraph, &cell[pe..])
        } else if let Some(close) = cell.rfind("</w:tc>") {
            format!(
                "{}{}{}",
                &cell[..close],
                format!(
                    "<w:p><w:r><w:t xml:space=\"preserve\">{}</w:t></w:r></w:p>",
                    escape_xml(text)
                ),
                &cell[close..]
            )
        } else {
            cell.to_owned()
        };
        Ok(format!(
            "{}{}{}",
            &xml[..cell_start],
            new_cell,
            &xml[cell_end..]
        ))
    })
}

fn patch_docx_table_row(source: &[u8], table: usize) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let cols = nth_element(table_xml, "<w:tr", "</w:tr>", 0)
            .map(|(rs, re)| {
                let mut count = 0usize;
                let mut search = rs;
                while let Some(rel) = table_xml[search..re].find("<w:tc") {
                    count += 1;
                    search += rel + 5;
                }
                count.max(1)
            })
            .unwrap_or(1);
        let mut row = String::from("<w:tr>");
        for _ in 0..cols {
            row.push_str("<w:tc><w:p/></w:tc>");
        }
        row.push_str("</w:tr>");
        let new_table = format!("{}{}{}", &table_xml[..table_xml.len() - "</w:tbl>".len()], row, "</w:tbl>");
        Ok(format!("{}{}{}", &xml[..ts], new_table, &xml[te..]))
    })
}

fn patch_docx_table_col(source: &[u8], table: usize) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let mut out = String::new();
        let mut pos = 0usize;
        while let Some(rel) = table_xml[pos..].find("<w:tr") {
            let start = pos + rel;
            let Some(close_rel) = table_xml[start..].find("</w:tr>") else {
                break;
            };
            let end = start + close_rel;
            out.push_str(&table_xml[pos..end]);
            out.push_str("<w:tc><w:p/></w:tc>");
            pos = end;
        }
        out.push_str(&table_xml[pos..]);
        let mut table_new = out;
        if let Some(grid_start) = table_new.find("<w:tblGrid>") {
            if let Some(grid_close) = table_new[grid_start..].find("</w:tblGrid>") {
                let insert = grid_start + grid_close;
                table_new.insert_str(insert, "<w:gridCol w:w=\"2000\"/>");
            }
        }
        Ok(format!("{}{}{}", &xml[..ts], table_new, &xml[te..]))
    })
}

fn patch_docx_table_delete_row(
    source: &[u8],
    table: usize,
    row: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let (rs, re) = row_bounds(table_xml, row)?;
        let new_table = format!("{}{}", &table_xml[..rs], &table_xml[re..]);
        Ok(format!("{}{}{}", &xml[..ts], new_table, &xml[te..]))
    })
}

fn patch_docx_table_delete_col(
    source: &[u8],
    table: usize,
    col: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let mut out = String::new();
        let mut pos = 0usize;
        while let Some(rel) = table_xml[pos..].find("<w:tr") {
            let start = pos + rel;
            let Some(close_rel) = table_xml[start..].find("</w:tr>") else {
                break;
            };
            let end = start + close_rel + "</w:tr>".len();
            out.push_str(&table_xml[pos..start]);
            let row = &table_xml[start..end];
            let new_row = if let Ok((cs, ce)) = cell_bounds(row, col) {
                format!("{}{}", &row[..cs], &row[ce..])
            } else {
                row.to_owned()
            };
            out.push_str(&new_row);
            pos = end;
        }
        out.push_str(&table_xml[pos..]);
        let mut new_table = out;
        if let Some(grid_start) = new_table.find("<w:tblGrid>") {
            if let Some(grid_close) = new_table[grid_start..].find("</w:tblGrid>") {
                let grid_end = grid_start + grid_close;
                let grid = &new_table[grid_start..grid_end];
                let mut search = 0usize;
                let mut current = 0usize;
                while let Some(rel) = grid[search..].find("<w:gridCol") {
                    let start = grid_start + search + rel;
                    let Some(gt) = new_table[start..].find('>') else {
                        break;
                    };
                    let end = start + gt + 1;
                    if current == col {
                        new_table.replace_range(start..end, "");
                        break;
                    }
                    current += 1;
                    search = end - grid_start;
                }
            }
        }
        Ok(format!("{}{}{}", &xml[..ts], new_table, &xml[te..]))
    })
}

struct RunSpan {
    start: usize,
    end: usize,
    cursor_start: usize,
    text: String,
    rpr: String,
}

fn parse_runs(body: &str) -> Vec<RunSpan> {
    let mut runs = Vec::new();
    let mut search = 0usize;
    let mut cursor = 0usize;
    while let Some(rel) = body[search..].find("<w:r") {
        let start = search + rel;
        if !matches!(
            body.as_bytes().get(start + 4),
            Some(b' ') | Some(b'>')
        ) {
            search = start + 4;
            continue;
        }
        let Some(close_rel) = body[start..].find("</w:r>") else {
            break;
        };
        let end = start + close_rel + "</w:r>".len();
        let run = &body[start..end];
        let rpr = run
            .find("<w:rPr>")
            .and_then(|pos| {
                let cs = pos + "<w:rPr>".len();
                run[cs..]
                    .find("</w:rPr>")
                    .map(|close| run[cs..cs + close].to_owned())
            })
            .unwrap_or_default();
        let text = extract_wt_text(run);
        let count = text.chars().count();
        runs.push(RunSpan {
            start,
            end,
            cursor_start: cursor,
            text,
            rpr,
        });
        cursor += count;
        search = end;
    }
    runs
}

fn apply_char_action(inner: &str, action: FormatAction, remove: bool) -> String {
    match action {
        FormatAction::ToggleBold
        | FormatAction::ToggleItalic
        | FormatAction::ToggleUnderline
        | FormatAction::ToggleStrike => {
            let tag = match action {
                FormatAction::ToggleBold => "w:b",
                FormatAction::ToggleItalic => "w:i",
                FormatAction::ToggleUnderline => "w:u",
                _ => "w:strike",
            };
            let mut next = remove_tag(inner, tag);
            if !remove {
                next.push_str(&format!("<{tag}/>"));
            }
            next
        }
        FormatAction::Size(half_points) => {
            let next = remove_tag(inner, "w:sz");
            let next = remove_tag(&next, "w:szCs");
            format!(
                "{next}<w:sz w:val=\"{half_points}\"/><w:szCs w:val=\"{half_points}\"/>"
            )
        }
        FormatAction::Color(hex) => {
            let next = remove_tag(inner, "w:color");
            format!("{next}<w:color w:val=\"{hex}\"/>")
        }
        FormatAction::Highlight(color) => {
            let next = remove_tag(inner, "w:highlight");
            format!("{next}<w:highlight w:val=\"{color}\"/>")
        }
        FormatAction::Font(family) => {
            let next = remove_tag(inner, "w:rFonts");
            format!(
                "{next}<w:rFonts w:ascii=\"{family}\" w:hAnsi=\"{family}\" w:eastAsia=\"{family}\"/>"
            )
        }
        FormatAction::Clear => String::new(),
        _ => inner.to_owned(),
    }
}

fn build_run(text: &str, rpr: &str) -> String {
    let rpr = if rpr.is_empty() {
        String::new()
    } else {
        format!("<w:rPr>{rpr}</w:rPr>")
    };
    format!(
        "<w:r>{rpr}<w:t xml:space=\"preserve\">{}</w:t></w:r>",
        escape_xml(text)
    )
}

fn patch_docx_format_range(
    source: &[u8],
    ordinal: u32,
    start: usize,
    end: usize,
    action: FormatAction,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ps, pe) = paragraph_bounds(xml, ordinal)?;
        let body = &xml[ps..pe];
        let runs = parse_runs(body);
        let tag = match action {
            FormatAction::ToggleBold => Some("w:b"),
            FormatAction::ToggleItalic => Some("w:i"),
            FormatAction::ToggleUnderline => Some("w:u"),
            FormatAction::ToggleStrike => Some("w:strike"),
            _ => None,
        };
        let selected: Vec<&RunSpan> = runs
            .iter()
            .filter(|run| {
                !run.text.is_empty()
                    && run.cursor_start < end
                    && run.cursor_start + run.text.chars().count() > start
            })
            .collect();
        let remove = tag
            .map(|tag| !selected.is_empty() && selected.iter().all(|run| has_tag(&run.rpr, tag)))
            .unwrap_or(false);
        let mut out = String::new();
        let mut pos = 0usize;
        for run in &runs {
            out.push_str(&body[pos..run.start]);
            let run_len = run.text.chars().count();
            let run_end = run.cursor_start + run_len;
            if run.text.is_empty() || run_end <= start || run.cursor_start >= end {
                out.push_str(&body[run.start..run.end]);
                pos = run.end;
                continue;
            }
            let local_start = start.saturating_sub(run.cursor_start).min(run_len);
            let local_end = end.saturating_sub(run.cursor_start).min(run_len);
            let chars: Vec<char> = run.text.chars().collect();
            if local_start > 0 {
                let before: String = chars[..local_start].iter().collect();
                out.push_str(&build_run(&before, &run.rpr));
            }
            let selected_text: String = chars[local_start..local_end].iter().collect();
            let new_rpr = apply_char_action(&run.rpr, action, remove);
            out.push_str(&build_run(&selected_text, &new_rpr));
            if local_end < run_len {
                let after: String = chars[local_end..].iter().collect();
                out.push_str(&build_run(&after, &run.rpr));
            }
            pos = run.end;
        }
        out.push_str(&body[pos..]);
        let new_body = format!("{}{}{}", &xml[..ps], out, &xml[pe..]);
        Ok(new_body)
    })
}

fn first_run_rpr(source: &[u8], ordinal: u32) -> Result<String, String> {
    let xml = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let (ps, pe) = paragraph_bounds(&xml, ordinal)?;
    let runs = parse_runs(&xml[ps..pe]);
    Ok(runs
        .iter()
        .find(|run| !run.text.is_empty() && !run.rpr.is_empty())
        .map(|run| run.rpr.clone())
        .unwrap_or_default())
}

fn patch_docx_apply_rpr(source: &[u8], ordinal: u32, rpr: &str) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ps, pe) = paragraph_bounds(xml, ordinal)?;
        let body = &xml[ps..pe];
        let replaced = map_runs(body, &|run| {
            edit_run_rpr(run, &|_| rpr.to_owned())
        });
        Ok(format!("{}{}{}", &xml[..ps], replaced, &xml[pe..]))
    })
}

fn patch_docx_clear_list(source: &[u8], ordinal: u32) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ps, pe) = paragraph_bounds(xml, ordinal)?;
        let body = &xml[ps..pe];
        let cleared = remove_tag(body, "w:numPr");
        Ok(format!("{}{}{}", &xml[..ps], cleared, &xml[pe..]))
    })
}

fn collect_ppt_stories(
    shapes: &[betteroffice_pptx::ShapeSnapshot],
    out: &mut Vec<(String, String, String)>,
) {
    for shape in shapes {
        for story in &shape.text_stories {
            let text = story.plain_text();
            let mut short: String = text.chars().take(18).collect();
            if short.is_empty() {
                short = "（空）".to_owned();
            }
            let name = if shape.name.is_empty() {
                "文本框"
            } else {
                shape.name.as_str()
            };
            out.push((
                format!("{name}: {short}"),
                story.id.clone(),
                text,
            ));
        }
        collect_ppt_stories(&shape.children, out);
    }
}

fn ppt_hit_shape(
    shapes: &[PptShapeInfo],
    rect: egui::Rect,
    scale: f32,
    pos: egui::Pos2,
) -> Option<usize> {
    shapes
        .iter()
        .enumerate()
        .rev()
        .find_map(|(index, shape)| {
            let min = rect.min
                + egui::vec2(shape.x as f32 * scale, shape.y as f32 * scale);
            let shape_rect = egui::Rect::from_min_size(
                min,
                egui::vec2(
                    (shape.width as f32 * scale).max(6.0),
                    (shape.height as f32 * scale).max(6.0),
                ),
            )
            .expand(4.0);
            if shape_rect.contains(pos) {
                Some(index)
            } else {
                None
            }
        })
}

fn collect_ppt_shapes(
    shapes: &[betteroffice_pptx::ShapeSnapshot],
    out: &mut Vec<PptShapeInfo>,
) {
    for shape in shapes {
        let name = if shape.name.is_empty() {
            "对象"
        } else {
            shape.name.as_str()
        };
        let (x, y, width, height) = shape
            .inherited
            .map(|geometry| {
                (
                    geometry.x,
                    geometry.y,
                    geometry.width,
                    geometry.height,
                )
            })
            .unwrap_or((shape.x, shape.y, shape.width, shape.height));
        out.push(PptShapeInfo {
            id: shape.id.clone(),
            label: format!("{} (#{})", name, shape.source_id),
            x,
            y,
            width,
            height,
            geometry: shape.geometry.clone(),
            flip_h: shape.flip_h,
            flip_v: shape.flip_v,
            source_id: shape.source_id,
        });
        collect_ppt_shapes(&shape.children, out);
    }
}

fn cell_grid_span(cell: &str) -> u32 {
    cell.find("<w:gridSpan")
        .map(|start| {
            let gt = start + cell[start..].find('>').unwrap_or(0);
            attr_value(&cell[start..=gt], "w:val")
                .and_then(|value| value.parse::<u32>().ok())
                .unwrap_or(1)
        })
        .unwrap_or(1)
}

fn set_cell_grid_span(cell: &str, span: u32) -> String {
    let mut result = cell.to_owned();
    let Some(open) = result.find("<w:tcPr>") else {
        return result;
    };
    let content_start = open + "<w:tcPr>".len();
    let Some(close_rel) = result[content_start..].find("</w:tcPr>") else {
        return result;
    };
    let close = content_start + close_rel;
    let inner = &result[content_start..close];
    let cleaned = remove_tag(inner, "w:gridSpan");
    let replacement = if span > 1 {
        format!("{cleaned}<w:gridSpan w:val=\"{span}\"/>")
    } else {
        cleaned
    };
    result.replace_range(content_start..close, &replacement);
    result
}

fn cell_content_without_props(cell: &str) -> String {
    let Some(open) = cell.find("<w:tcPr>") else {
        return cell.to_owned();
    };
    let Some(close_rel) = cell[open..].find("</w:tcPr>") else {
        return cell.to_owned();
    };
    let close = open + close_rel + "</w:tcPr>".len();
    let Some(end) = cell.rfind("</w:tc>") else {
        return String::new();
    };
    cell[close..end].to_owned()
}

fn patch_docx_table_merge_right(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let (rs, re) = row_bounds(&xml[ts..te], row)?;
        let row_start = ts + rs;
        let row_end = ts + re;
        let row_xml = &xml[row_start..row_end];
        let (cs, ce) = cell_bounds(row_xml, col)?;
        let (ns, ne) = cell_bounds(row_xml, col + 1)?;
        let first = &row_xml[cs..ce];
        let second = &row_xml[ns..ne];
        let span = cell_grid_span(first) + 1;
        let mut merged = set_cell_grid_span(first, span);
        if let Some(pos) = merged.rfind("</w:tc>") {
            merged.insert_str(pos, &cell_content_without_props(second));
        }
        let new_row = format!(
            "{}{}{}{}",
            &row_xml[..cs],
            merged,
            &row_xml[ce..ns],
            &row_xml[ne..]
        );
        Ok(format!(
            "{}{}{}",
            &xml[..row_start],
            new_row,
            &xml[row_end..]
        ))
    })
}

fn patch_docx_table_split_cell(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let (rs, re) = row_bounds(&xml[ts..te], row)?;
        let row_start = ts + rs;
        let row_end = ts + re;
        let row_xml = &xml[row_start..row_end];
        let (cs, ce) = cell_bounds(row_xml, col)?;
        let cell = &row_xml[cs..ce];
        let span = cell_grid_span(cell);
        if span <= 1 {
            return Err("该单元格没有合并".to_owned());
        }
        let first = set_cell_grid_span(cell, span - 1);
        let empty = "<w:tc><w:tcPr><w:tcW w:w=\"2000\" w:type=\"dxa\"/></w:tcPr><w:p/></w:tc>";
        let new_row = format!("{}{}{}{}", &row_xml[..cs], first, empty, &row_xml[ce..]);
        Ok(format!(
            "{}{}{}",
            &xml[..row_start],
            new_row,
            &xml[row_end..]
        ))
    })
}

fn set_cell_vmerge(cell: &str, value: Option<&str>) -> String {
    let mut result = cell.to_owned();
    if !result.contains("<w:tcPr>") {
        if let Some(gt) = result.find('>') {
            result.insert_str(gt + 1, "<w:tcPr></w:tcPr>");
        }
    }
    let Some(open) = result.find("<w:tcPr>") else {
        return result;
    };
    let content_start = open + "<w:tcPr>".len();
    let Some(close_rel) = result[content_start..].find("</w:tcPr>") else {
        return result;
    };
    let close = content_start + close_rel;
    let cleaned = remove_tag(&result[content_start..close], "w:vMerge");
    let replacement = match value {
        Some("restart") => format!("{cleaned}<w:vMerge w:val=\"restart\"/>"),
        Some(_) => format!("{cleaned}<w:vMerge/>"),
        None => cleaned,
    };
    result.replace_range(content_start..close, &replacement);
    result
}

fn patch_docx_table_merge_down(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let (rs1, re1) = row_bounds(table_xml, row)?;
        let (cs1, ce1) = cell_bounds(&table_xml[rs1..re1], col)?;
        let top_start = rs1 + cs1;
        let top_end = rs1 + ce1;
        let (rs2, re2) = row_bounds(table_xml, row + 1)?;
        let (cs2, ce2) = cell_bounds(&table_xml[rs2..re2], col)?;
        let bottom_start = rs2 + cs2;
        let bottom_end = rs2 + ce2;
        let top = &table_xml[top_start..top_end];
        let bottom = &table_xml[bottom_start..bottom_end];
        let mut merged_top = set_cell_vmerge(top, Some("restart"));
        if let Some(pos) = merged_top.rfind("</w:tc>") {
            merged_top.insert_str(pos, &cell_content_without_props(bottom));
        }
        let continuation = set_cell_vmerge(bottom, Some("continue"));
        let new_table = format!(
            "{}{}{}{}{}",
            &table_xml[..top_start],
            merged_top,
            &table_xml[top_end..bottom_start],
            continuation,
            &table_xml[bottom_end..]
        );
        Ok(format!("{}{}{}", &xml[..ts], new_table, &xml[te..]))
    })
}

fn build_pdf(pages: &[(Vec<u8>, u32, u32)]) -> Vec<u8> {
    let mut out: Vec<u8> = b"%PDF-1.4\n%\xE2\xE3\xCF\xD3\n".to_vec();
    let object_count = 2 + pages.len() * 3;
    let mut offsets = vec![0usize; object_count + 1];
    let mut push_object = |number: usize, body: Vec<u8>, out: &mut Vec<u8>| {
        offsets[number] = out.len();
        out.extend_from_slice(format!("{number} 0 obj\n").as_bytes());
        out.extend_from_slice(&body);
        out.extend_from_slice(b"\nendobj\n");
    };
    push_object(
        1,
        b"<< /Type /Catalog /Pages 2 0 R >>".to_vec(),
        &mut out,
    );
    let kids = (0..pages.len())
        .map(|index| format!("{} 0 R", 3 + index * 3))
        .collect::<Vec<_>>()
        .join(" ");
    push_object(
        2,
        format!(
            "<< /Type /Pages /Kids [{kids}] /Count {} >>",
            pages.len()
        )
        .into_bytes(),
        &mut out,
    );
    for (index, (jpeg, width, height)) in pages.iter().enumerate() {
        let page_number = 3 + index * 3;
        let image_number = page_number + 1;
        let content_number = page_number + 2;
        let page_width = *width as f32 * 0.5;
        let page_height = *height as f32 * 0.5;
        push_object(
            page_number,
            format!(
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {page_width} {page_height}] /Resources << /XObject << /Im0 {image_number} 0 R >> >> /Contents {content_number} 0 R >>"
            )
            .into_bytes(),
            &mut out,
        );
        let mut image_object = format!(
            "<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {} >>\nstream\n",
            jpeg.len()
        )
        .into_bytes();
        image_object.extend_from_slice(jpeg);
        image_object.extend_from_slice(b"\nendstream");
        push_object(image_number, image_object, &mut out);
        let content = format!(
            "q\n{page_width} 0 0 {page_height} 0 0 cm\n/Im0 Do\nQ\n"
        );
        let content_object = format!(
            "<< /Length {} >>\nstream\n{}endstream",
            content.len(),
            content
        );
        push_object(content_number, content_object.into_bytes(), &mut out);
    }
    let xref_offset = out.len();
    out.extend_from_slice(format!("xref\n0 {}\n", object_count + 1).as_bytes());
    out.extend_from_slice(b"0000000000 65535 f \n");
    for number in 1..=object_count {
        out.extend_from_slice(format!("{:010} 00000 n \n", offsets[number]).as_bytes());
    }
    out.extend_from_slice(
        format!(
            "trailer\n<< /Size {} /Root 1 0 R >>\nstartxref\n{xref_offset}\n%%EOF\n",
            object_count + 1
        )
        .as_bytes(),
    );
    out
}

fn patch_docx_table_split_down(
    source: &[u8],
    table: usize,
    row: usize,
    col: usize,
) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (ts, te) = table_bounds(xml, table)?;
        let table_xml = &xml[ts..te];
        let (rs1, re1) = row_bounds(table_xml, row)?;
        let (cs1, ce1) = cell_bounds(&table_xml[rs1..re1], col)?;
        let top_start = rs1 + cs1;
        let top_end = rs1 + ce1;
        let (rs2, re2) = row_bounds(table_xml, row + 1)?;
        let (cs2, ce2) = cell_bounds(&table_xml[rs2..re2], col)?;
        let bottom_start = rs2 + cs2;
        let bottom_end = rs2 + ce2;
        let top = &table_xml[top_start..top_end];
        let bottom = &table_xml[bottom_start..bottom_end];
        if !top.contains("<w:vMerge") && !bottom.contains("<w:vMerge") {
            return Err("该单元格没有纵向合并".to_owned());
        }
        let new_top = set_cell_vmerge(top, None);
        let new_bottom = set_cell_vmerge(bottom, None);
        let new_table = format!(
            "{}{}{}{}{}",
            &table_xml[..top_start],
            new_top,
            &table_xml[top_end..bottom_start],
            new_bottom,
            &table_xml[bottom_end..]
        );
        Ok(format!("{}{}{}", &xml[..ts], new_table, &xml[te..]))
    })
}

#[derive(Clone, Copy)]
enum OfficeIcon {
    Print,
    SaveAs,
    ExportPdf,
    Open,
    Reveal,
}

struct IconButton {
    response: egui::Response,
}

impl IconButton {
    fn new(
        ui: &mut egui::Ui,
        p: &Palette,
        rect: egui::Rect,
        icon: OfficeIcon,
        tip: &str,
    ) -> Self {
        let resp = ui
            .interact(
                rect,
                egui::Id::new(("office-icon", tip, rect.left() as i32)),
                egui::Sense::click(),
            )
            .on_hover_text(tip);
        let bg = if resp.hovered() { p.hover } else { p.panel2 };
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::same(4), bg);
        ui.painter().rect_stroke(
            rect,
            egui::CornerRadius::same(4),
            egui::Stroke::new(1.0, p.line_soft),
            egui::StrokeKind::Inside,
        );
        let color = if resp.hovered() { p.txt } else { p.txt2 };
        let stroke = egui::Stroke::new(1.4, color);
        let center = rect.center();
        let s = rect.width().min(rect.height()) * 0.26;
        let painter = ui.painter();
        match icon {
            OfficeIcon::Print => {
                let paper = egui::Rect::from_center_size(
                    egui::pos2(center.x, center.y - s * 0.8),
                    egui::vec2(s * 1.15, s * 0.9),
                );
                painter.rect_stroke(
                    paper,
                    egui::CornerRadius::same(1),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                let body = egui::Rect::from_center_size(
                    center,
                    egui::vec2(s * 1.8, s * 1.0),
                );
                painter.rect_stroke(
                    body,
                    egui::CornerRadius::same(2),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                painter.rect_filled(
                    egui::Rect::from_center_size(
                        egui::pos2(center.x, center.y + s * 0.85),
                        egui::vec2(s * 1.2, s * 0.7),
                    ),
                    egui::CornerRadius::same(1),
                    color,
                );
            }
            OfficeIcon::SaveAs => {
                let outer = egui::Rect::from_center_size(
                    center,
                    egui::vec2(s * 1.7, s * 1.7),
                );
                painter.rect_stroke(
                    outer,
                    egui::CornerRadius::same(1),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                painter.line_segment(
                    [
                        egui::pos2(outer.left(), outer.top() + s * 0.45),
                        egui::pos2(outer.right(), outer.top() + s * 0.45),
                    ],
                    stroke,
                );
                painter.rect_filled(
                    egui::Rect::from_center_size(
                        egui::pos2(center.x, outer.bottom() - s * 0.35),
                        egui::vec2(s * 0.8, s * 0.45),
                    ),
                    egui::CornerRadius::same(1),
                    color,
                );
            }
            OfficeIcon::ExportPdf => {
                let page = egui::Rect::from_center_size(
                    egui::pos2(center.x, center.y - s * 0.2),
                    egui::vec2(s * 1.25, s * 1.6),
                );
                painter.rect_stroke(
                    page,
                    egui::CornerRadius::same(1),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                let arrow = egui::pos2(center.x, center.y + s * 1.15);
                painter.line_segment(
                    [egui::pos2(center.x, page.bottom() + s * 0.1), arrow],
                    stroke,
                );
                painter.line_segment(
                    [arrow, egui::pos2(arrow.x - s * 0.35, arrow.y - s * 0.35)],
                    stroke,
                );
                painter.line_segment(
                    [arrow, egui::pos2(arrow.x + s * 0.35, arrow.y - s * 0.35)],
                    stroke,
                );
            }
            OfficeIcon::Open => {
                let box_rect = egui::Rect::from_min_size(
                    egui::pos2(center.x - s * 0.75, center.y - s * 0.2),
                    egui::vec2(s * 1.4, s * 1.1),
                );
                painter.rect_stroke(
                    box_rect,
                    egui::CornerRadius::same(1),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x, center.y + s * 0.45),
                        egui::pos2(center.x, center.y - s * 1.1),
                    ],
                    stroke,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x, center.y - s * 1.1),
                        egui::pos2(center.x - s * 0.4, center.y - s * 0.7),
                    ],
                    stroke,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x, center.y - s * 1.1),
                        egui::pos2(center.x + s * 0.4, center.y - s * 0.7),
                    ],
                    stroke,
                );
            }
            OfficeIcon::Reveal => {
                let folder = egui::Rect::from_center_size(
                    center,
                    egui::vec2(s * 2.0, s * 1.3),
                );
                painter.rect_stroke(
                    folder,
                    egui::CornerRadius::same(1),
                    stroke,
                    egui::StrokeKind::Inside,
                );
                painter.line_segment(
                    [
                        egui::pos2(folder.left(), folder.top() + s * 0.35),
                        egui::pos2(folder.left() + s * 0.7, folder.top() + s * 0.35),
                    ],
                    stroke,
                );
            }
        }
        Self { response: resp }
    }
}

#[derive(Clone, Copy)]
enum FormatIcon {
    Bold,
    Italic,
    Underline,
    Strike,
    Painter,
    Clear,
}

struct FormatIconButton {
    response: egui::Response,
}

impl FormatIconButton {
    fn new(ui: &mut egui::Ui, p: &Palette, icon: FormatIcon, tip: &str) -> Self {
        let size = egui::vec2(24.0, 22.0);
        let (rect, response) =
            ui.allocate_exact_size(size, egui::Sense::click());
        let response = response.on_hover_text(tip);
        let bg = if response.hovered() { p.hover } else { p.panel };
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::same(3), bg);
        let color = if response.hovered() { p.txt } else { p.txt2 };
        let center = rect.center();
        let painter = ui.painter();
        match icon {
            FormatIcon::Bold => {
                painter.text(
                    center + egui::vec2(0.5, 0.0),
                    egui::Align2::CENTER_CENTER,
                    "B",
                    egui::FontId::proportional(14.0),
                    color,
                );
                painter.text(
                    center,
                    egui::Align2::CENTER_CENTER,
                    "B",
                    egui::FontId::proportional(14.0),
                    color,
                );
            }
            FormatIcon::Italic => {
                painter.text(
                    center,
                    egui::Align2::CENTER_CENTER,
                    "I",
                    egui::FontId::proportional(14.0),
                    color,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x + 3.0, center.y - 7.0),
                        egui::pos2(center.x - 3.0, center.y + 7.0),
                    ],
                    egui::Stroke::new(1.2, color),
                );
            }
            FormatIcon::Underline => {
                painter.text(
                    center - egui::vec2(0.0, 2.0),
                    egui::Align2::CENTER_CENTER,
                    "U",
                    egui::FontId::proportional(13.0),
                    color,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x - 5.0, center.y + 7.0),
                        egui::pos2(center.x + 5.0, center.y + 7.0),
                    ],
                    egui::Stroke::new(1.4, color),
                );
            }
            FormatIcon::Strike => {
                painter.text(
                    center,
                    egui::Align2::CENTER_CENTER,
                    "S",
                    egui::FontId::proportional(13.0),
                    color,
                );
                painter.line_segment(
                    [
                        egui::pos2(center.x - 6.0, center.y),
                        egui::pos2(center.x + 6.0, center.y),
                    ],
                    egui::Stroke::new(1.2, color),
                );
            }
            FormatIcon::Painter => {
                painter.line_segment(
                    [
                        egui::pos2(center.x - 5.0, center.y + 5.0),
                        egui::pos2(center.x + 5.0, center.y - 6.0),
                    ],
                    egui::Stroke::new(2.4, color),
                );
                let bristle = vec![
                    egui::pos2(center.x - 7.0, center.y + 7.0),
                    egui::pos2(center.x - 1.0, center.y + 4.0),
                    egui::pos2(center.x - 4.0, center.y + 1.0),
                ];
                painter.add(egui::Shape::convex_polygon(
                    bristle,
                    color,
                    egui::Stroke::NONE,
                ));
            }
            FormatIcon::Clear => {
                let body = vec![
                    egui::pos2(center.x - 6.0, center.y + 2.0),
                    egui::pos2(center.x, center.y - 6.0),
                    egui::pos2(center.x + 6.0, center.y - 2.0),
                    egui::pos2(center.x, center.y + 6.0),
                ];
                painter.add(egui::Shape::convex_polygon(
                    body,
                    p.panel,
                    egui::Stroke::new(1.2, color),
                ));
                painter.line_segment(
                    [
                        egui::pos2(center.x - 3.0, center.y + 6.0),
                        egui::pos2(center.x + 3.0, center.y + 6.0),
                    ],
                    egui::Stroke::new(1.4, color),
                );
            }
        }
        Self { response }
    }
}

fn remove_elements_with_id(xml: &str, tag: &str, id: &str) -> String {
    let mut result = xml.to_owned();
    let marker = format!("<{tag}");
    let needle = format!("w:id=\"{id}\"");
    let mut search = 0usize;
    while let Some(rel) = result[search..].find(&marker) {
        let start = search + rel;
        let Some(gt) = result[start..].find('>') else {
            break;
        };
        let end = start + gt + 1;
        if result[start..end].contains(&needle) {
            result.replace_range(start..end, "");
            search = start;
        } else {
            search = end;
        }
    }
    result
}

fn patch_docx_delete_comment(source: &[u8], id: &str) -> Result<Vec<u8>, String> {
    let document = read_zip_entry(source, "word/document.xml")?
        .ok_or("DOCX 缺少 word/document.xml")?;
    let mut new_document = document;
    for tag in [
        "w:commentRangeStart",
        "w:commentRangeEnd",
        "w:commentReference",
    ] {
        new_document = remove_elements_with_id(&new_document, tag, id);
    }
    let comments = read_zip_entry(source, "word/comments.xml")?;
    let mut replacements = vec![("word/document.xml".to_owned(), new_document)];
    if let Some(comments) = comments {
        let mut new_comments = comments;
        let marker = "<w:comment ";
        let needle = format!("w:id=\"{id}\"");
        if let Some(start) = new_comments.find(marker) {
            if let Some(close) = new_comments[start..].find("</w:comment>") {
                let end = start + close + "</w:comment>".len();
                if new_comments[start..end].contains(&needle) {
                    new_comments.replace_range(start..end, "");
                }
            }
        }
        replacements.push(("word/comments.xml".to_owned(), new_comments));
    }
    rewrite_docx_replacements(source, &replacements)
}

fn patch_docx_section_break(source: &[u8], ordinal: u32) -> Result<Vec<u8>, String> {
    rewrite_docx_document(source, &|xml| {
        let (_, pe) = paragraph_bounds(xml, ordinal)?;
        let start = xml.rfind("<w:sectPr").ok_or("找不到 sectPr")?;
        let end = start
            + xml[start..]
                .find("</w:sectPr>")
                .ok_or("sectPr 不完整")?
            + "</w:sectPr>".len();
        let section = &xml[start..end];
        let fragment = format!("<w:p><w:pPr>{section}</w:pPr></w:p>");
        Ok(format!("{}{}{}", &xml[..pe], fragment, &xml[pe..]))
    })
}

struct RectButton {
    clicked: bool,
}

impl RectButton {
    fn new(
        ui: &mut egui::Ui,
        p: &Palette,
        x: f32,
        y: f32,
        w: f32,
        label: &str,
    ) -> Self {
        let rect = egui::Rect::from_min_size(egui::pos2(x, y), egui::vec2(w, 22.0));
        let resp = ui.interact(
            rect,
            egui::Id::new(("office-btn", label, x as i32)),
            egui::Sense::click(),
        );
        let bg = if resp.hovered() { p.hover } else { p.panel2 };
        ui.painter()
            .rect_filled(rect, egui::CornerRadius::same(4), bg);
        ui.painter().rect_stroke(
            rect,
            egui::CornerRadius::same(4),
            egui::Stroke::new(1.0, p.line),
            egui::StrokeKind::Inside,
        );
        ui.painter().text(
            rect.center(),
            egui::Align2::CENTER_CENTER,
            label,
            egui::FontId::proportional(11.0),
            p.txt2,
        );
        Self {
            clicked: resp.clicked(),
        }
    }
}
