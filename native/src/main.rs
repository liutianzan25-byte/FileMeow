#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod app;
mod icons;
mod office;
mod pdf;
mod theme;
mod util;
mod viewer;

fn main() -> eframe::Result<()> {
    let options = eframe::NativeOptions {
        viewport: eframe::egui::ViewportBuilder::default()
            .with_inner_size([1000.0, 660.0])
            .with_min_inner_size([720.0, 480.0])
            .with_decorations(false)
            .with_title("FileMeow"),
        ..Default::default()
    };
    eframe::run_native(
        "FileMeow",
        options,
        Box::new(|cc| Ok(Box::new(app::FileMeowApp::new(cc)) as Box<dyn eframe::App>)),
    )
}
