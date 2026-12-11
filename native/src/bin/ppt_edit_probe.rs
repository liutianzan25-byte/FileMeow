use std::path::PathBuf;

fn shape_lines(deck: &betteroffice_pptx::Presentation) -> Vec<(String, String, i64, i64, i64, i64)> {
    let mut out = Vec::new();
    if let Ok(snapshot) = deck.snapshot() {
        if let Some(slide) = snapshot.slides.first() {
            for shape in &slide.shapes {
                out.push((
                    shape.name.clone(),
                    shape.id.clone(),
                    shape.x,
                    shape.y,
                    shape.width,
                    shape.height,
                ));
            }
        }
    }
    out
}

fn main() {
    let path = PathBuf::from(std::env::args().nth(1).expect("path"));
    let bytes = std::fs::read(&path).unwrap();
    let deck = betteroffice_pptx::Presentation::open(&bytes).unwrap();
    let ids = deck.slide_ids().unwrap();
    let slide_id = ids[0].clone();
    let ctx = betteroffice_pptx::EditCtx::local("probe");

    let draft = betteroffice_pptx::ShapeDraft {
        name: "PROBE2".to_owned(),
        rect: betteroffice_pptx::ShapeRect {
            x: 2_000_000,
            y: 2_000_000,
            width: 3_000_000,
            height: 800_000,
        },
        text: "probe2".to_owned(),
        style: Default::default(),
    };
    deck.add_text_box(&ctx, &slide_id, &draft).unwrap();
    let shapes = shape_lines(&deck);
    println!("count after add: {}", shapes.len());
    let last = shapes.last().unwrap().clone();
    println!("last: {:?}", last);

    let rect = betteroffice_pptx::ShapeRect {
        x: 3_000_000,
        y: 3_000_000,
        width: 3_000_000,
        height: 800_000,
    };
    match deck.set_shape_rect(&ctx, &slide_id, &last.1, rect) {
        Ok(_) => println!("move ok"),
        Err(e) => println!("move err: {e}"),
    }
    let moved = shape_lines(&deck).last().unwrap().clone();
    println!("after move: {:?}", moved);

    match deck.remove_shape(&ctx, &slide_id, &last.1) {
        Ok(_) => println!("remove ok"),
        Err(e) => println!("remove err: {e}"),
    }
    println!("count after remove: {}", shape_lines(&deck).len());
}

