// Render-coverage probe for the PPTX engine.
// Usage: ppt_probe <file-or-dir> [...]
// Prints one line per deck and per slide with timing + ink statistics.
use std::path::{Path, PathBuf};
use std::time::Instant;

fn collect(path: &Path, out: &mut Vec<PathBuf>) {
    if path.is_dir() {
        if let Ok(entries) = std::fs::read_dir(path) {
            for entry in entries.flatten() {
                let p = entry.path();
                if p.is_dir() {
                    collect(&p, out);
                } else if matches!(
                    p.extension().and_then(|e| e.to_str()).map(|e| e.to_ascii_lowercase()).as_deref(),
                    Some("pptx") | Some("pptm")
                ) {
                    out.push(p);
                }
            }
        }
    } else {
        out.push(path.to_path_buf());
    }
}

fn main() {
    let mut files = Vec::new();
    let mut out_dir: Option<PathBuf> = None;
    let mut args = std::env::args().skip(1).peekable();
    while let Some(arg) = args.next() {
        if arg == "--out" {
            if let Some(dir) = args.next() {
                out_dir = Some(PathBuf::from(dir));
            }
        } else {
            collect(Path::new(&arg), &mut files);
        }
    }
    if let Some(dir) = &out_dir {
        let _ = std::fs::create_dir_all(dir);
    }
    files.sort();
    files.dedup();
    let mut total_slides = 0usize;
    let mut total_blank = 0usize;
    let mut total_err = 0usize;
    let mut total_ms = 0u128;
    let mut decks_ok = 0usize;
    let mut decks_err = 0usize;
    for file in files {
        println!("== DECK {}", file.display());
        let bytes = match std::fs::read(&file) {
            Ok(b) => b,
            Err(e) => {
                println!("   READ-ERROR {e}");
                decks_err += 1;
                continue;
            }
        };
        let open_start = Instant::now();
        let deck = match betteroffice_pptx::Presentation::open(&bytes) {
            Ok(d) => d,
            Err(e) => {
                println!("   OPEN-ERROR {e}");
                decks_err += 1;
                continue;
            }
        };
        let open_ms = open_start.elapsed().as_millis();
        let count = deck.slides().len();
        println!("   opened in {open_ms}ms, slides={count}");
        decks_ok += 1;
        let mut deck_ms = 0u128;
        let mut deck_blank = 0usize;
        let mut deck_err = 0usize;
        for slide in 0..count {
            let start = Instant::now();
            let result = deck.render_png(
                betteroffice_pptx::PngTarget { slide },
                &betteroffice_pptx::RenderOptions {
                    scale: 1.0,
                    ..Default::default()
                },
            );
            let ms = start.elapsed().as_millis();
            deck_ms += ms;
            match result {
                Ok(png) => {
                    let bytes = png.bytes;
                    if let Some(dir) = &out_dir {
                        let stem = file
                            .file_stem()
                            .and_then(|s| s.to_str())
                            .unwrap_or("deck")
                            .to_owned();
                        let deck_dir = dir.join(&stem);
                        let _ = std::fs::create_dir_all(&deck_dir);
                        let _ = std::fs::write(
                            deck_dir.join(format!("slide-{:02}.png", slide + 1)),
                            &bytes,
                        );
                    }
                    let img = image::load_from_memory(&bytes);
                    match img {
                        Ok(img) => {
                            let rgba = img.to_rgba8();
                            let (w, h) = rgba.dimensions();
                            let mut ink = 0usize;
                            let mut colors = std::collections::HashSet::new();
                            let mut step_x = (w / 64).max(1);
                            let mut step_y = (h / 64).max(1);
                            if step_x == 0 { step_x = 1; }
                            if step_y == 0 { step_y = 1; }
                            for y in (0..h).step_by(step_y as usize) {
                                for x in (0..w).step_by(step_x as usize) {
                                    let p = rgba.get_pixel(x, y);
                                    if !(p[0] > 245 && p[1] > 245 && p[2] > 245) {
                                        ink += 1;
                                    }
                                    colors.insert((p[0] / 16, p[1] / 16, p[2] / 16));
                                }
                            }
                            let samples = ((h / step_y) * (w / step_x)).max(1);
                            let ink_ratio = ink as f64 / samples as f64;
                            let blank = ink_ratio < 0.002;
                            if blank { deck_blank += 1; }
                            println!(
                                "   slide {slide}: {ms}ms {w}x{h} {}B ink={:.3} colors={}{}",
                                bytes.len(),
                                ink_ratio,
                                colors.len(),
                                if blank { "  <-- BLANK" } else { "" }
                            );
                        }
                        Err(e) => {
                            println!("   slide {slide}: {ms}ms DECODE-ERROR {e}");
                            deck_err += 1;
                        }
                    }
                }
                Err(e) => {
                    println!("   slide {slide}: {ms}ms RENDER-ERROR {e}");
                    deck_err += 1;
                }
            }
        }
        total_slides += count;
        total_blank += deck_blank;
        total_err += deck_err;
        total_ms += deck_ms;
        println!(
            "   deck: {deck_ms}ms total, blank={deck_blank}, errors={deck_err}"
        );
    }
    println!("\n==== SUMMARY ====");
    println!("decks ok={decks_ok} open-errors={decks_err} slides={total_slides}");
    println!(
        "render errors={total_err} blank-slides={total_blank} render-total={}ms",
        total_ms
    );
}
