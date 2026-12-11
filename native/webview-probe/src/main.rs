use tao::event::{Event, WindowEvent};
use tao::event_loop::{ControlFlow, EventLoop};
use tao::window::WindowBuilder;
use wry::WebViewBuilder;

fn main() -> wry::Result<()> {
    let _ = std::fs::write("probe-start.txt", "start\n");
    eprintln!("[probe] start");
    let event_loop = EventLoop::new();
    eprintln!("[probe] event loop");
    let window = WindowBuilder::new()
        .with_title("FileMeow WebView2 probe")
        .with_inner_size(tao::dpi::LogicalSize::new(1100.0, 720.0))
        .build(&event_loop)
        .expect("window");
    eprintln!("[probe] window {:?}", window.id());
    let url = std::env::args()
        .nth(1)
        .unwrap_or_else(|| "http://127.0.0.1:4970/".to_owned());
    let _webview = WebViewBuilder::new()
        .with_url(&url)
        .with_devtools(true)
        .build(&window)?;
    eprintln!("[probe] webview built");
    event_loop.run(move |event, _, control_flow| {
        *control_flow = ControlFlow::Wait;
        if let Event::WindowEvent {
            event: WindowEvent::CloseRequested,
            ..
        } = event
        {
            *control_flow = ControlFlow::Exit;
        }
    });
}
